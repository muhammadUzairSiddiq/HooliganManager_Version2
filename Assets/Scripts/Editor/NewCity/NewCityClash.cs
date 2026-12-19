#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// 19 Dec, WP4e placement: the rebuilt building kit adds dormers, blade signs, deeper sills and bays, aerials and the
    /// station's roof plant. Before the merge, every dressing prop is tested against the LOD0 building meshes
    /// (temporary MeshColliders):
    /// - trees use their trunk (capsule) and canopy (sphere), so a canopy brushing past an eave is not a clash;
    /// - other props use their bounds shrunk 15%, so a board resting on a wall is not a clash.
    /// A clashing tree or street prop is nudged away from the building (up to 2 m, never onto the road), then shrunk
    /// 15%, then dropped. Every Shop_* must carry an Upper_* at its pivot (the takeaway duct climbs the upper floors).
    /// Report: Artifacts/NewCity/clash-&lt;code&gt;.txt (found, fixed, left).
    /// </summary>
    public sealed partial class Dresser
    {
        static readonly string[] ClashSkip = { "Dusk light pools", "Road markings", "Crowds", "Traffic (moving, visual only)", "Backdrop ring (visual only)", "Kerbs", "Buildings (kit)", "Turf dressing" };
        static readonly string[] Movable = { "Trees", "Props" };
        const int ClashLayer = 31;

        static bool IsBuildingMesh(Mesh m)
        {
            if (!m) return false;
            string p = AssetDatabase.GetAssetPath(m);
            return p.StartsWith(ArtRoot + "Models/Buildings/") || p.StartsWith(ArtRoot + "Models/PoliceStation/");
        }

        static Collider ClashHit(Renderer r, bool tree)
        {
            var b = r.bounds;
            if (tree)
            {
                var foot = new Vector3(b.center.x, b.min.y, b.center.z);
                var hits = Physics.OverlapCapsule(foot + Vector3.up * .4f, foot + Vector3.up * Mathf.Min(2.6f, b.size.y * .4f), .2f, 1 << ClashLayer, QueryTriggerInteraction.Collide);
                if (hits.Length > 0) return hits[0];
                float radius = .36f * Mathf.Min(b.size.x, b.size.z);
                var crown = new Vector3(b.center.x, b.min.y + b.size.y * .64f, b.center.z);
                hits = Physics.OverlapSphere(crown, radius, 1 << ClashLayer, QueryTriggerInteraction.Collide);
                return hits.Length > 0 ? hits[0] : null;
            }
            var half = Vector3.Max(b.extents * .85f, Vector3.one * .02f);
            var h = Physics.OverlapBox(b.center, half, Quaternion.identity, 1 << ClashLayer, QueryTriggerInteraction.Collide);
            return h.Length > 0 ? h[0] : null;
        }

        public string ClashCheck(string code)
        {
            var temp = new List<GameObject>();
            var owner = new Dictionary<Collider, Transform>();
            var lines = new List<string>();
            int shops = 0, paired = 0, found = 0, moved = 0, shrunk = 0, dropped = 0, left = 0, props = 0;
            try
            {
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (!IsBuildingMesh(mf.sharedMesh)) continue;
                    var r = mf.GetComponent<MeshRenderer>(); if (!r || !r.enabled) continue;
                    var lg = mf.GetComponentInParent<LODGroup>();
                    if (lg) { var l = lg.GetLODs(); if (l.Length > 0 && !l[0].renderers.Contains(r)) continue; }
                    var go = new GameObject("clash probe") { layer = ClashLayer, hideFlags = HideFlags.DontSave };
                    go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                    owner[mc] = lg ? lg.transform : mf.transform;
                    temp.Add(go);
                }
                Physics.SyncTransforms();
                foreach (Transform group in root.Cast<Transform>().ToList())
                {
                    if (ClashSkip.Contains(group.name)) continue;
                    bool movable = Movable.Contains(group.name), trees = group.name == "Trees";
                    // one item = a prefab instance (or a plain renderer)
                    var items = new List<(Transform t, Renderer r)>();
                    foreach (var r in group.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        var mf = r.GetComponent<MeshFilter>(); if (!mf || IsBuildingMesh(mf.sharedMesh)) continue;
                        var lg = r.GetComponentInParent<LODGroup>();
                        if (lg) { var l = lg.GetLODs(); if (l.Length > 0 && !l[0].renderers.Contains(r)) continue; }
                        var pr = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                        var t = pr ? pr.transform : (lg ? lg.transform : r.transform);
                        items.Add((t, r));
                    }
                    foreach (var grp in items.GroupBy(x => x.t).ToList())
                    {
                        props++;
                        var t = grp.Key; var rs = grp.Select(x => x.r).ToList();
                        Collider Hit() { foreach (var r in rs) { if (!r) continue; var h = ClashHit(r, trees); if (h) return h; } return null; }
                        var hit = Hit(); if (!hit) continue;
                        found++;
                        var host = owner.TryGetValue(hit, out var ht) ? ht : hit.transform;
                        string desc = $"{group.name} / {t.name} at ({t.position.x:0.0}, {t.position.z:0.0}) vs {host.name}";
                        if (group.name == "Signs")
                        {
                            // 20 Dec: a shop board sits on its own fascia: nudge it off the front (5 cm steps, up to
                            // 0.6 m out), then up (up to 0.4 m), so it clears canopies and fascia trims of the new kit
                            var s0 = t.position; var outward = t.position - hit.bounds.center; outward.y = 0;
                            outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z) ? new Vector3(Mathf.Sign(outward.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(outward.z));
                            bool nudged = false;
                            for (float up = 0; up <= .401f && !nudged; up += .1f)
                                for (float o = .05f; o <= .601f && !nudged; o += .05f)
                                {
                                    t.position = s0 + outward * o + Vector3.up * up; Physics.SyncTransforms();
                                    if (!Hit()) { nudged = true; moved++; lines.Add($"NUDGED {o:0.00} m out, {up:0.0} m up  {desc}"); }
                                }
                            if (nudged) continue;
                            t.position = s0; Physics.SyncTransforms();
                        }
                        if (!movable) { lines.Add("LEFT  " + desc); left++; continue; }
                        // away from the building along the dominant axis (rows run along x or z)
                        var away = t.position - hit.bounds.ClosestPoint(t.position); away.y = 0;
                        if (away.sqrMagnitude < 1e-4f) { away = t.position - hit.bounds.center; away.y = 0; }
                        away = Mathf.Abs(away.x) > Mathf.Abs(away.z) ? new Vector3(Mathf.Sign(away.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(away.z));
                        var start = t.position; bool fixedIt = false;
                        for (float step = .4f; step <= 2.01f && !fixedIt; step += .4f)
                        {
                            var p = start + away * step;
                            if (OnRoad(new Vector2(p.x, p.z), .3f)) break;
                            t.position = p; Physics.SyncTransforms();
                            if (!Hit()) { fixedIt = true; moved++; lines.Add($"MOVED {step:0.0} m  {desc}"); }
                        }
                        if (!fixedIt)
                        {
                            // narrow pavements: a smaller (younger) tree fits where a full canopy reaches the facade
                            t.position = start; var s0 = t.localScale;
                            foreach (float k in new[] { .85f, .7f, .55f })
                            {
                                t.localScale = s0 * k; Physics.SyncTransforms();
                                if (!Hit()) { fixedIt = true; shrunk++; lines.Add($"SHRUNK to {k * 100:0}%  {desc}"); break; }
                            }
                            if (!fixedIt) { Object.DestroyImmediate(t.gameObject); dropped++; lines.Add("DROPPED  " + desc); }
                        }
                    }
                }
                var tops = kit.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Upper_") && PrefabUtility.IsAnyPrefabInstanceRoot(x.gameObject)).Select(x => x.position).ToList();
                foreach (var s in kit.GetComponentsInChildren<Transform>(true))
                {
                    if (!s.name.StartsWith("Shop_") || !PrefabUtility.IsAnyPrefabInstanceRoot(s.gameObject)) continue;
                    shops++;
                    if (tops.Any(p => (p - s.position).sqrMagnitude < .0004f)) paired++;
                    else lines.Add($"SHOP WITHOUT UPPER at its pivot: {s.name} at ({s.position.x:0.0}, {s.position.z:0.0})");
                }
                lines.Insert(0, $"{code}: {found} prop/building clashes in {props} props vs {temp.Count} building meshes -> moved {moved}, shrunk {shrunk}, dropped {dropped}, left {left}; shops with Upper at pivot {paired}/{shops}");
            }
            finally { foreach (var go in temp) Object.DestroyImmediate(go); Physics.SyncTransforms(); }
            Directory.CreateDirectory("Artifacts/NewCity");
            File.WriteAllLines($"Artifacts/NewCity/clash-{code}.txt", lines);
            return "clash check: " + lines[0];
        }
    }
}
#endif
