using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec mobile pass: pedestrians and rival/police units far from the camera do not need local avoidance (the most expensive
    /// part of a NavMeshAgent) or animation. Beyond <see cref="farMetres"/> from the camera focus their avoidance is switched off
    /// and pedestrians' animators stop updating (CullCompletely); both are restored when the camera comes back, with a margin so
    /// nothing flickers. The player's crew is never touched. Slice of units per frame, no per-frame allocations (the unit lists are
    /// refreshed every few seconds). Added by <see cref="CityAreaStreamer"/>.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class CityFarTick : MonoBehaviour
    {
        [SerializeField] float farMetres = 48f;
        [SerializeField] float nearMetres = 40f;
        [SerializeField] int slicePerFrame = 48;
        [SerializeField] float refreshSeconds = 3f;

        sealed class U
        {
            public Component c; public NavMeshAgent agent; public Animator anim; public bool far, isPed;
            public ObstacleAvoidanceType avoid; public AnimatorCullingMode cull;
        }

        readonly Dictionary<Component, U> known = new Dictionary<Component, U>();
        readonly List<U> list = new List<U>();
        readonly List<Component> dead = new List<Component>();
        float nextRefresh; int cursor;
        public int FarCount { get; private set; }

        void OnDisable() { RestoreAll(); }

        void Update()
        {
            if (!CityStreamView.Active) return;
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + refreshSeconds; Refresh(); }
            int n = list.Count; if (n == 0) return;
            int steps = Mathf.Min(slicePerFrame, n);
            var focus = CityStreamView.Focus;
            for (int i = 0; i < steps; i++)
            {
                cursor = (cursor + 1) % n;
                var u = list[cursor];
                if (!u.c) continue;
                float d = CityStreamView.FocusDistance(u.c.transform.position);
                if (!u.far && d > farMetres) SetFar(u, true);
                else if (u.far && d < nearMetres) SetFar(u, false);
            }
        }

        void Refresh()
        {
            foreach (var p in FindObjectsByType<PedestrianController>(FindObjectsSortMode.None)) Track(p, true);
            foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Track(e, false);
            dead.Clear(); foreach (var kv in known) if (!kv.Key) dead.Add(kv.Key);
            foreach (var k in dead) known.Remove(k);
            list.Clear(); int far = 0;
            foreach (var kv in known) { list.Add(kv.Value); if (kv.Value.far) far++; }
            FarCount = far;
        }

        void Track(Component c, bool ped)
        {
            if (!c || known.ContainsKey(c)) return;
            var u = new U { c = c, isPed = ped, agent = c.GetComponent<NavMeshAgent>() };
            u.anim = c.GetComponentInChildren<Animator>(true);
            if (u.agent) u.avoid = u.agent.obstacleAvoidanceType;
            if (u.anim) u.cull = u.anim.cullingMode;
            known[c] = u;
        }

        static void SetFar(U u, bool far)
        {
            u.far = far;
            if (u.agent) u.agent.obstacleAvoidanceType = far ? ObstacleAvoidanceType.NoObstacleAvoidance : u.avoid;
            if (u.isPed && u.anim) u.anim.cullingMode = far ? AnimatorCullingMode.CullCompletely : u.cull;
        }

        void RestoreAll()
        {
            foreach (var kv in known) if (kv.Key && kv.Value.far) SetFar(kv.Value, false);
        }
    }
}
