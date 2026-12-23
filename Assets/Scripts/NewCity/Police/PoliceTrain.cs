using System;
using System.Collections;
using System.Collections.Generic;
using HooliganManager.NewCity.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10 A4 (design 7.3): the WP4c regional train (PoliceExtra/Train_Regional_2Car) on the platform-1 running line,
    /// and the level crossing on Station Road. Every 90 s a train passes: the barrier arms come down (pivot at the
    /// hinge), the crossing is shut for 25 s (two carved NavMesh obstacles), and a timer ring sits on the crossing.
    /// The away train arrives at 13:45, stops at platform 1 and the fans come off.
    /// </summary>
    public sealed class PoliceTrain : MonoBehaviour
    {
        public const float TrackZ = 31.55f;
        /// <summary>World shift of the area (XZ): zero before stream-layout:apply, the CityWorldLayout offset after. All coordinates in this file are area-local design values.</summary>
        Vector3 off;
        Vector3 W(float x, float y, float z) => new Vector3(x + off.x, y, z + off.z);
        public float CycleSeconds = 90f, ClosedSeconds = 25f;
        public bool Closed { get; private set; }
        void OnDestroy() => CityTraffic.StopZones.Remove(new Bounds(W(70f, 0, 34.5f), new Vector3(14f, 10f, 16f)));
        public bool Stopped { get; private set; }
        public int Passes { get; private set; }
        public int Closures { get; private set; }
        public float ArmAngle { get; private set; }
        public Transform Train => train;
        Transform train;
        readonly List<(Transform arm, Quaternion raised)> arms = new List<(Transform, Quaternion)>();
        readonly List<NavMeshObstacle> blocks = new List<NavMeshObstacle>();
        WorldUITension timer;
        PoliceOperation op;
        float nextPass, closedAt;
        bool busy;

        public static PoliceTrain Create(CityArea area, Transform root, PoliceOperation op)
        {
            var go = new GameObject("Regional train + level crossing");
            go.transform.SetParent(root, false);
            var t = go.AddComponent<PoliceTrain>();
            t.op = op;
            t.off = area ? new Vector3(area.GroundRect.center.x, 0, area.GroundRect.center.y) : Vector3.zero;   // baked groundRect is centred on the area; streamed areas are shifted
            var model = NewCityHooligan.KitModel("PoliceExtra/Train_Regional_2Car");
            if (model)
            {
                var m = Instantiate(model, go.transform, false);
                m.name = "Train_Regional_2Car";
                m.transform.SetPositionAndRotation(t.W(240, 0, TrackZ), Quaternion.identity);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                m.SetActive(false);
                t.train = m.transform;
            }
            foreach (var tr in area.GetComponentsInChildren<Transform>(true))
                if (tr.name == "Station_CrossingBarrierArm") t.arms.Add((tr, tr.rotation));
            foreach (var z in new[] { 27.6f, 41.6f })
            {
                var b = new GameObject("Crossing closed " + z).AddComponent<NavMeshObstacle>();
                b.transform.SetParent(go.transform, false);
                b.transform.position = t.W(70, 0, z);
                b.shape = NavMeshObstacleShape.Box; b.size = new Vector3(12.5f, 2f, .6f); b.center = Vector3.up;
                b.carving = true; b.carveOnlyStationary = false; b.enabled = false;
                t.blocks.Add(b);
            }
            var ring = PoliceMode.WorldUI("UI_TensionRing", go.transform);
            if (ring)
            {
                ring.name = "Crossing timer ring";
                ring.transform.position = t.W(70, .06f, 34.5f);
                t.timer = ring.GetComponent<WorldUITension>();
                t.timer.radius = 7f; t.timer.alarmAt = .8f; t.timer.Rebuild();
            }
            op.Note($"train {(model ? "model ok" : "MODEL MISSING")}, crossing arms {t.arms.Count}");
            return t;
        }

        void Start() { nextPass = Time.time + 45f; }

        void Update()
        {
            if (!busy && Time.time > nextPass && op && !op.Finished) StartCoroutine(PassThrough());
            if (timer)
            {
                float v = Closed ? 1f - Mathf.Clamp01((Time.time - closedAt) / ClosedSeconds) * .3f : 1f - Mathf.Clamp01((nextPass - Time.time) / CycleSeconds);
                timer.SetTension(v);
            }
        }

        IEnumerator Crossing(bool close)
        {
            if (close == Closed) yield break;
            Closed = close;
            var deck = new Bounds(W(70f, 0, 34.5f), new Vector3(14f, 10f, 16f));   // traffic waits at the barriers
            if (close) { if (!CityTraffic.StopZones.Contains(deck)) CityTraffic.StopZones.Add(deck); } else CityTraffic.StopZones.Remove(deck);
            if (close) { closedAt = Time.time; Closures++; op?.Feed("Level crossing closing", "icon_block", W(70, 0, 34.5f)); op?.Note("crossing closed"); }
            else op?.Note("crossing open");
            foreach (var b in blocks) if (b) b.enabled = close;
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / 2.5f;
                ArmAngle = Mathf.Lerp(close ? 0 : 85f, close ? 85f : 0, Mathf.SmoothStep(0, 1, t));
                foreach (var (arm, raised) in arms) if (arm) arm.rotation = raised * Quaternion.Euler(0, 0, ArmAngle);
                yield return null;
            }
        }

        IEnumerator Run(float fromX, float toX, float speed, bool brake)
        {
            if (!train) yield break;
            train.gameObject.SetActive(true);
            train.position = W(fromX, 0, TrackZ);
            float v = speed;
            while (Mathf.Abs(train.position.x - (toX + off.x)) > .05f)
            {
                float remain = Mathf.Abs(toX + off.x - train.position.x);
                if (brake) v = Mathf.Max(1.2f, Mathf.Min(speed, Mathf.Sqrt(2f * 1.1f * remain)));
                train.position = Vector3.MoveTowards(train.position, W(toX, 0, TrackZ), v * Time.deltaTime);
                if (Closed && !busyArrival && Mathf.Abs(train.position.x - off.x - 70f) > 40f && Time.time - closedAt > ClosedSeconds) yield return Crossing(false);
                yield return null;
            }
        }
        bool busyArrival;

        /// <summary>The away train: arms down, the train comes in from the east through the crossing and stops at
        /// platform 1 (centre at stopX); the crossing reopens behind it; the fans come off; it leaves west.</summary>
        public void Arrive(float stopX, Action onStopped) => StartCoroutine(ArriveRoutine(stopX, onStopped));

        IEnumerator ArriveRoutine(float stopX, Action onStopped)
        {
            while (busy) yield return null;
            busy = true; busyArrival = true;
            yield return Crossing(true);
            StartCoroutine(Run(220f, stopX, 15f, true));
            while (train && train.position.x - off.x > 70f - 26f) yield return null;   // tail clear of the crossing (unit 47.6 m)
            busyArrival = false;
            yield return new WaitForSeconds(1f);
            yield return Crossing(false);
            while (train && Mathf.Abs(train.position.x - off.x - stopX) > .1f) yield return null;
            Stopped = true; op?.Note("train stopped at platform 1");
            yield return new WaitForSeconds(1.5f);
            onStopped?.Invoke();
            yield return new WaitForSeconds(14f);
            Stopped = false;
            yield return Run(stopX, -240f, 14f, false);
            if (train) train.gameObject.SetActive(false);
            Passes++;
            nextPass = Time.time + CycleSeconds * .5f;
            busy = false;
        }

        /// <summary>A through train every 90 s: the crossing shuts for 25 s while it passes.</summary>
        IEnumerator PassThrough()
        {
            busy = true;
            yield return Crossing(true);
            float shut = Time.time;
            busyArrival = true;
            yield return Run(-240f, 240f, 24f, false);
            busyArrival = false;
            while (Time.time - shut < ClosedSeconds) yield return null;
            yield return Crossing(false);
            if (train) train.gameObject.SetActive(false);
            Passes++;
            nextPass = Time.time + CycleSeconds;
            busy = false;
        }
    }
}
