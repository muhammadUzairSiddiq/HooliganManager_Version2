using System.Collections.Generic;
using HooliganManager.NewCity.Police;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 25 Dec (developer: "outline shader on all characters, visible through buildings too"). Every new-city person gets a clean screen-space rim;
    /// crew, rivals, fans and police also show as a soft team-coloured silhouette while a wall or roof is in front of them.
    /// Green = our side, red = rivals, blue = police, dark = townspeople (rim only). Two shared materials per team, no per-frame work.
    /// </summary>
    public sealed class NewCityOutlines : MonoBehaviour
    {
        /// <summary>QA switch for before/after captures.</summary>
        public static bool Enabled = true;
        /// <summary>25 Dec performance: a rim is a second drawing of the whole body. Beyond this distance the 1 px dark rim of a passer-by cannot be seen, so he is drawn once.
        /// Crew, rivals and police keep theirs at every distance (they carry the information).</summary>
        public static float PasserByDistance = 45f;
        struct Dressed { public Renderer r; public Material[] plain, rim; public bool passerBy, on; }
        static readonly List<Dressed> all = new List<Dressed>();
        public static int Count { get; private set; }
        static Material mark; static readonly Material[] hull = new Material[4];
        static readonly HashSet<Animator> done = new HashSet<Animator>();
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            done.Clear(); all.Clear(); Count = 0;
            var go = new GameObject("NewCityOutlines") { hideFlags = HideFlags.DontSave }; DontDestroyOnLoad(go); go.AddComponent<NewCityOutlines>();
        }

        static bool Load()
        {
            if (mark) return true;
            var m = Resources.Load<Shader>("CharacterMark"); var h = Resources.Load<Shader>("CharacterOutline"); if (!m || !h) return false;
            mark = new Material(m) { name = "Character mark", renderQueue = 2980, enableInstancing = true };
            Color[] c = { new Color(.42f, .88f, .55f, .6f), new Color(.95f, .45f, .4f, .6f), new Color(.45f, .68f, .95f, .6f), new Color(.03f, .04f, .06f, .7f) };   // 25 Dec developer: green and red were too thick and bold
            for (int i = 0; i < 4; i++)
            {
                var x = hull[i] = new Material(h) { name = "Character outline " + i, renderQueue = 2990, enableInstancing = true };
                x.SetColor("_OutlineColor", c[i]); var see = c[i]; see.a = .34f; x.SetColor("_HiddenColor", see); x.SetFloat("_Width", i == 3 ? 1.1f : 1.25f);
                if (i == 3) x.SetShaderPassEnabled("UniversalForward", false);   // townspeople: the rim only
            }
            return true;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .5f;
            if (!(NewCityHooligan.Active || PoliceMode.Active) || !Load()) return;
            done.RemoveWhere(a => !a);
            foreach (var a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                if (done.Contains(a) || !a.runtimeAnimatorController || System.Array.IndexOf(NewCityHooligan.Wp6Controllers, a.runtimeAnimatorController.name) < 0) continue;
                done.Add(a); Dress(a);
            }
            Count = done.Count; Rims();
        }

        static void Rims()
        {
            var cam = Camera.main; if (!cam) return; var eye = cam.transform.position;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var d = all[i]; if (!d.r) { all.RemoveAt(i); continue; }
                float far = d.on ? PasserByDistance + 3f : PasserByDistance;   // 3 m of slack: no flicker at the edge
                bool want = Enabled && (!d.passerBy || (d.r.transform.position - eye).sqrMagnitude < far * far);
                if (want == d.on) continue; d.on = want; all[i] = d; d.r.sharedMaterials = want ? d.rim : d.plain;
            }
        }

        static int Team(Animator a)
        {
            var crew = a.GetComponentInParent<AgentController>(true); if (crew) return GameManager.IsPolicePlayer ? 2 : 0;
            var e = a.GetComponentInParent<EnemyController>(true); if (e) return e.firmName == "POLICE" ? 2 : e.IsHomeMatchdaySupporter ? 0 : 1;
            string n = a.name; for (var t = a.transform.parent; t; t = t.parent) n += "/" + t.name;
            var s = a.GetComponentInChildren<SkinnedMeshRenderer>(true); if (s && s.sharedMaterial) n += "/" + s.sharedMaterial.name;
            if (n.Contains("Police") && !n.Contains("Rival") && !n.Contains("Home") || a.runtimeAnimatorController.name != "AC_Fan") return 2;
            return n.Contains("_Rival") ? 1 : n.Contains("_Home") ? 0 : 3;
        }

        static void Dress(Animator a)
        {
            int team = Team(a);
            foreach (var r in a.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && r.name != "Hat") continue;
                var old = r.sharedMaterials; if (old.Length != 1 || !old[0]) continue;   // one-material bodies only (all WP6b people)
                all.Add(new Dressed { r = r, plain = old, rim = team == 3 ? new[] { old[0], hull[3] } : new[] { old[0], mark, hull[team] }, passerBy = team == 3 });   // Rims puts it on
            }
        }
    }
}
