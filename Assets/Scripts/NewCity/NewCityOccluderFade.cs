using System.Collections.Generic;
using UnityEngine;
using HooliganManager.NewCity.Police;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec (developer: "the view is blocked by a big building in the foreground", both modes). The owner rule is that a top-down game never hides a unit
    /// behind a roof or wall: while a crew member, officer team or van is behind a tall building seen from the camera, that building module is hidden,
    /// and it comes back half a second after the unit is clear. Hooligan and Police modes of the new city only; the old city has RtsBuildingVisibility.
    /// Coarse on purpose (renderer bounds, a ray per unit every 0.15 s); a building whose bounds contain the unit is never hidden for it.
    /// </summary>
    public sealed class NewCityOccluderFade : MonoBehaviour
    {
        static NewCityOccluderFade instance;
        /// <summary>Editor playtests read these: how many modules are hidden right now.</summary>
        public static int HiddenCount => instance ? instance.hidden.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("NewCityOccluderFade") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go); instance = go.AddComponent<NewCityOccluderFade>();
        }

        readonly List<Renderer> candidates = new List<Renderer>();
        readonly Dictionary<Renderer, float> hidden = new Dictionary<Renderer, float>();
        readonly List<Vector3> targets = new List<Vector3>();
        readonly List<Renderer> restore = new List<Renderer>();
        float nextScan, nextTick;

        void Update()
        {
            bool on = NewCityHooligan.Active || PoliceMode.Active;
            if (!on) { if (hidden.Count > 0) RestoreAll(); return; }
            if (Time.unscaledTime < nextTick) return; nextTick = Time.unscaledTime + .15f;
            var cam = Camera.main; if (!cam) return;
            if (Time.unscaledTime >= nextScan) { Scan(); nextScan = Time.unscaledTime + 6f; }
            Targets();
            var eye = cam.transform.position; float now = Time.unscaledTime;
            if (targets.Count > 0)
                for (int i = 0; i < candidates.Count; i++)
                {
                    var r = candidates[i]; if (!r) continue;
                    var b = r.bounds; bool occ = false;
                    for (int k = 0; k < targets.Count && !occ; k++)
                    {
                        var foot = targets[k]; var head = foot + Vector3.up * 1.7f;
                        if (b.max.y < head.y + 3f || (b.size.x < 40f && b.size.z < 40f && (b.Contains(foot) || b.Contains(head)))) continue;   // a big structure (stadium bowl, long terrace) is hidden even when its bounds hold the unit
                        var d = head - eye; float len = d.magnitude; if (len < 1f) continue;
                        if (b.IntersectRay(new Ray(eye, d / len), out float dist) && dist < len - 1f) occ = true;
                    }
                    if (!occ) continue;
                    hidden[r] = now; if (r.enabled) r.enabled = false;
                }
            restore.Clear();
            foreach (var kv in hidden) if (!kv.Key || now - kv.Value > .5f) restore.Add(kv.Key);
            foreach (var r in restore) { hidden.Remove(r); if (r && r.gameObject.activeInHierarchy) r.enabled = true; }
        }

        void Targets()
        {
            targets.Clear();
            var bm = BattleManager.instance;
            if (bm && NewCityHooligan.Active) foreach (var a in bm.PlayerAgents) if (a && a.IsAlive && a.gameObject.activeInHierarchy) targets.Add(a.transform.position);
            var op = PoliceOperation.Instance;
            if (op && PoliceMode.Active)
            {
                foreach (var t in op.Teams) if (t && t.Available > 0) targets.Add(t.Centre);
                foreach (var v in op.Vans) if (v && !v.Gone) targets.Add(v.transform.position);
            }
        }

        void Scan()
        {
            candidates.Clear();
            foreach (var area in FindObjectsByType<CityArea>(FindObjectsSortMode.None))
            {
                if (!area.gameObject.activeInHierarchy) continue;
                foreach (var path in new[] { "Buildings", "Dressing/Buildings (kit)", "Dressing/Stadium" })
                {
                    var g = area.transform.Find(path); if (!g) continue;
                    foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                        if (r && (r.enabled || hidden.ContainsKey(r)) && r.bounds.size.y > 4f) candidates.Add(r);
                }
            }
        }

        void RestoreAll()
        {
            foreach (var kv in hidden) if (kv.Key) kv.Key.enabled = true;
            hidden.Clear();
        }

        void OnDestroy() { RestoreAll(); if (instance == this) instance = null; }
    }
}
