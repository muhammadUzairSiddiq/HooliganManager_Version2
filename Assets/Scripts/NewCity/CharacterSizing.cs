using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 24 Dec developer: "all characters are ONE height". Every person in the game (crew, rivals, fans, pedestrians, police, protesters)
    /// is an adult of <see cref="TargetHeight"/> metres in the world, whatever the prefab was authored at; a mounted officer
    /// (horse + rider together) is <see cref="MountedHeight"/>. The rule is applied once when a body is created (never per frame):
    /// the skinned-mesh height of the model is measured once per prefab (cached by prefab name), and the model root gets
    /// scale = target / (height per unit scale). The zoom display scale (NewCityHooligan.RegisterDisplay) then multiplies ALL people alike.
    /// The editor report "scale-audit" lists every character prefab with its resulting height.
    /// </summary>
    public static class CharacterSizing
    {
        // 24 Dec: the bind-pose mesh of the mounted prefab measures 8.2% taller than the same model animated (rider seated, horse walking: Police P23 measured 2.31 m for a 2.50 m fit),
        // so the one-time fit aims at MountedBindHeight to make the LIVE horse+rider height 2.50 m.
        public const float TargetHeight = 1.80f, MountedHeight = 2.50f, MountedBindHeight = 2.705f, Tolerance = .03f;
        static readonly Dictionary<string, float> unitHeight = new Dictionary<string, float>(24);

        /// <summary>Prefab name of an instance ("WP6b_Remy_Home(Clone)" -> "WP6b_Remy_Home").</summary>
        public static string Key(GameObject go)
        {
            string n = go ? go.name : "";
            int i = n.IndexOf("(Clone)"); if (i >= 0) n = n.Substring(0, i);
            return n.Trim();
        }

        /// <summary>World height of the body: all skinned renderers (props such as batons are not skinned), else every renderer.</summary>
        public static float Height(GameObject go)
        {
            if (!go) return 0f;
            var rs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Bounds b = default; bool any = false;
            foreach (var r in rs) { if (!r || !r.sharedMesh) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!r) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            }
            return any ? b.size.y : 0f;
        }

        /// <summary>World height of the model at scale 1 (measured on the first instance of a prefab, then cached by name). 0 = not measurable.</summary>
        public static float UnitHeight(GameObject instance, GameObject prefab = null)
        {
            if (!instance) return 0f;
            string key = prefab ? prefab.name : Key(instance);
            if (unitHeight.TryGetValue(key, out var u)) return u;
            float h = Height(instance), s = instance.transform.lossyScale.y;
            u = h > .2f && s > 1e-4f ? h / s : 0f;
            if (u > 0f) unitHeight[key] = u;
            return u;
        }

        /// <summary>Local scale that makes this model <paramref name="target"/> metres tall (falls back to the old constant when it cannot be measured).</summary>
        public static float ScaleFor(GameObject instance, GameObject prefab = null, float target = TargetHeight)
        {
            float u = UnitHeight(instance, prefab);
            return u > 0f ? Mathf.Clamp(target / u, .05f, 8f) : NewCityHooligan.CharacterScale;
        }

        /// <summary>Sets the uniform root scale of a freshly created body and returns it (pass it to RegisterDisplay as the base scale).</summary>
        public static float Fit(GameObject instance, GameObject prefab = null, float target = TargetHeight)
        {
            float s = ScaleFor(instance, prefab, target);
            if (instance && !NewCityHooligan.IsDisplayRegistered(instance.transform)) instance.transform.localScale = Vector3.one * s;   // a reused body keeps its current display scale
            return s;
        }

        public static void ClearCache() => unitHeight.Clear();
    }
}
