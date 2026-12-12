using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// One small glowing ring under every member of a selected squad, all in ONE mesh (one draw call per squad).
    /// Assign members (or call SetMembers); positions are refreshed every frame. Place this object at the world origin
    /// with no rotation or scale, or anywhere: rings are built in this object's local space.
    /// </summary>
    public sealed class WorldUISquadRings : WorldUIElement
    {
        public WorldUITeam team = WorldUITeam.Police;
        public List<Transform> members = new List<Transform>();
        [Min(0.05f)] public float radius = 0.48f;
        [Min(0.01f)] public float width = 0.13f;
        public float height = 0.04f;
        public bool follow = true;

        public void SetMembers(IEnumerable<Transform> list)
        {
            members.Clear();
            members.AddRange(list);
            Rebuild();
        }

        protected override void Update()
        {
            base.Update();
            if (follow && Application.isPlaying) Rebuild();
        }

        protected override void Build(WorldUIMesh m)
        {
            var c = WorldUIStyle.Of(team);
            var uv = atlas.UV("band_glow");
            foreach (var t in members)
            {
                if (!t) continue;
                var p = transform.InverseTransformPoint(t.position);
                p.y += height;
                m.Ring(p, radius, width, 1, uv, 0, _ => c, 14);
            }
        }
    }
}
