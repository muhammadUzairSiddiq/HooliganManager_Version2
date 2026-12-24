using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HooliganManager.NewCity;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using PoliceMode = HooliganManager.NewCity.Police.PoliceMode;
using PoliceSave = HooliganManager.NewCity.Police.PoliceSave;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>
    /// Bridge "loading-check": plays the real loads (login call to MainMenu, Home match, back to the menu, Police city) and samples the
    /// loading screen every editor tick: minimum time, full bar, no jump or step back, background and tip changes, menu art alive afterwards.
    /// Isolated campaign and police saves. Editor evidence only.
    /// </summary>
    [InitializeOnLoad]
    public static class LoadingScreenCheck
    {
        const string Key = "HM.LoadingScreenCheck", Report = "Artifacts/NewCity/loading-check.txt";
        const string SavePath = "Artifacts/NewCity/loading-check-save.json", PolicePath = "Artifacts/NewCity/loading-check-police.json";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly NewCityPlayRunner runner;
        static readonly List<string> body = new List<string>();
        static int failed;

        static LoadingScreenCheck()
        {
            runner = new NewCityPlayRunner(Key, Run, Finish) { StartScenePath = "Assets/Scenes/MainMenu.unity", TimeoutSeconds = 240 };
            if (SessionState.GetBool(Key, false)) Isolate();
        }

        static void Isolate() { SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(SavePath); PoliceSave.OverridePath = Path.GetFullPath(PolicePath); }

        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            foreach (var p in new[] { SavePath, SavePath + ".police.json", PolicePath }) if (File.Exists(p)) File.Delete(p);
            Isolate(); File.WriteAllText(Report, "RUNNING"); 
            try { runner.Begin(); } catch { SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null; throw; }
        }

        static void Finish(string error)
        {
            SaveDataInLocal.EditorSaveOverride = null; PoliceSave.OverridePath = null;
            if (error != null) { failed++; body.Add("FAIL runner: " + error); }
            body.Insert(0, "LOADING CHECK " + (failed == 0 ? "PASS" : "FAIL") + " " + DateTime.Now.ToString("s"));
            File.WriteAllLines(Report, body);
        }

        static void Check(bool ok, string what) { if (!ok) failed++; body.Add((ok ? "PASS " : "FAIL ") + what); }
        static T Get<T>(object o, string f) => (T)typeof(Wp15LoadingScreen).GetField(f, Any).GetValue(o);

        static IEnumerator Run()
        {
            body.Clear(); failed = 0;
            yield return NewCityPlayRunner.Until(() => UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>(), 30);
            yield return 1f;
            yield return Watch("login to menu", () => GameManager.LoadScene(GameManager.SCENE_MAIN_MENU), () => SceneManager.GetActiveScene().name == "MainMenu");
            MenuArt("after login");
            yield return Story();
            StartProfile();
            yield return Watch("home match", () => UnityEngine.Object.FindFirstObjectByType<MainMenuController>().Wp15Launch(false, true), () => NewCityHooligan.Ready);
            DumpProfile();
            yield return Lite();
            yield return Recruit("in Home territory", true);
            yield return Watch("match to menu", () => GameManager.LoadScene(GameManager.SCENE_MAIN_MENU), () => SceneManager.GetActiveScene().name == "MainMenu");
            MenuArt("after a match");
            { var r = GameManager.Data.RecruitedAgents; if (r.Count > 5) r.RemoveRange(5, r.Count - 5); }   // the city part filled the crew (isolated save)
            yield return Recruit("from the menu", false);
            yield return Watch("police city", () => PoliceMode.Begin(), () => AreaLoader.Instance && AreaLoader.Instance.CurrentArea && !AreaLoader.Instance.IsLoading);
        }

        // what the long frames of the Home load are made of (Artifacts/NewCity/loading-profile.txt)
        static int keepFrames;
        static readonly PropertyInfo history = (typeof(EditorWindow).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings") ?? typeof(EditorWindow).Assembly.GetType("UnityEditorInternal.ProfilerUserSettings"))?.GetProperty("frameCount", Any);   // not public in every Unity version
        static int HistoryFrames { get => history != null ? (int)history.GetValue(null) : 0; set => history?.SetValue(null, value); }
        static void StartProfile()
        {
            keepFrames = HistoryFrames; HistoryFrames = 2000;
            UnityEditorInternal.ProfilerDriver.ClearAllFrames(); UnityEditorInternal.ProfilerDriver.profileEditor = false; UnityEditorInternal.ProfilerDriver.enabled = true;
        }
        static void DumpProfile()
        {
            UnityEditorInternal.ProfilerDriver.enabled = false; var lines = new List<string>();
            for (int f = UnityEditorInternal.ProfilerDriver.firstFrameIndex; f >= 0 && f <= UnityEditorInternal.ProfilerDriver.lastFrameIndex; f++)
                using (var v = UnityEditorInternal.ProfilerDriver.GetHierarchyFrameDataView(f, 0, UnityEditor.Profiling.HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime, false))
                {
                    if (v == null || !v.valid || v.frameTimeMs < 150) continue;
                    lines.Add($"FRAME {f}: {v.frameTimeMs:F0} ms"); Dig(v, v.GetRootItemID(), 1, lines);
                }
            File.WriteAllLines("Artifacts/NewCity/loading-profile.txt", lines);
            HistoryFrames = keepFrames; UnityEditorInternal.ProfilerDriver.ClearAllFrames();
        }
        static void Dig(UnityEditor.Profiling.HierarchyFrameDataView v, int id, int depth, List<string> lines)
        {
            var kids = new List<int>(); v.GetItemChildren(id, kids);
            foreach (int k in kids)
            {
                float ms = v.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime); if (ms < 25) continue;
                lines.Add(new string(' ', depth * 2) + $"{ms:F0} ms (self {v.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnSelfTime):F0}, x{v.GetItemColumnData(k, UnityEditor.Profiling.HierarchyFrameDataView.columnCalls)}) {v.GetItemName(k)}");
                if (depth < 14) Dig(v, k, depth + 1, lines);
            }
        }

        static IEnumerator Lite()
        {
            var s = SceneManager.GetSceneByName("Gameplay");
            Check(s.path == NewCityHooliganEntry.LitePath, "home match uses the light scene (" + s.path + ")");
            yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.PlayerAgents.Count > 0, 20);
            Check(BattleManager.instance && BattleManager.instance.PlayerAgents.Count > 0, "crew spawned: " + (BattleManager.instance ? BattleManager.instance.PlayerAgents.Count : 0));
            yield return 2f;
        }

        static IEnumerator Recruit(string where, bool city)
        {
            var d = GameManager.Data; string scene = SceneManager.GetActiveScene().path;
            foreach (var f in UnityEngine.Object.FindObjectsByType<Wp15Ftue>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(f.gameObject);
            foreach (var f in UnityEngine.Object.FindObjectsByType<Wp15StoryIntro>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(f.gameObject);
            yield return .5f;
            int lads = d.RecruitedAgents.Count, cash = d.Money, price = HomeTerritorySystem.RecruitCost(d), street = city ? BattleManager.instance.PlayerAgents.Count : 0, today = CrewRecruitment.JoinedToday(d);
            if (city) RecruitPackagePanel.Instance.Show(CityGameplay.Instance.Home); else Wp15Router.Request("squad");
            yield return 1.2f;
            Check(Wp15CrewScreen.IsUp, "recruit " + where + ": the Crew page opens"); if (!Wp15CrewScreen.IsUp) yield break;
            var slot = GameObject.Find("FreeSlot"); Check(slot, "recruit " + where + ": free slot shown"); if (!slot) yield break;
            slot.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return .6f;
            ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/recruit_" + (city ? "city" : "menu") + ".png"); yield return .3f;
            Wp15Button ok = null; foreach (var b in UnityEngine.Object.FindObjectsByType<Wp15Button>(FindObjectsSortMode.None)) if (b.label && b.label.text == "Recruit" && b.GetComponentInParent<Canvas>().rootCanvas.name == "WP15 Popups") ok = b;
            Check(ok, "recruit " + where + ": confirm popup with the price"); if (!ok) yield break;
            ok.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return .6f;
            Check(d.RecruitedAgents.Count == lads + 1 && d.Money == cash - price, $"recruit {where}: one lad, {price} paid ({lads} to {d.RecruitedAgents.Count}, cash {cash} to {d.Money})");
            Check(CrewRecruitment.JoinedToday(d) == today + 1, "recruit " + where + ": counts for the daily objective");
            if (city) Check(BattleManager.instance.PlayerAgents.Count == street + 1, "recruit in Home territory: he is on the street");
            Check(SceneManager.GetActiveScene().path == scene && !Wp15LoadingScreen.Up && Wp15CrewScreen.IsUp, "recruit " + where + ": stays on the Crew page");
            if (city)
            {   // a full crew: everybody has his own face
                d.Money += 5000; string err = null; while (!CrewRecruitment.Full(d) && err == null) CrewRecruitment.Recruit(d, out err);
                Wp15CrewScreen.Open();
            }
            yield return 1.2f;
            var looks = new HashSet<int>(); int faces = 0; foreach (var a in d.RecruitedAgents) { looks.Add(LadLooks.Of(a)); if (LadLooks.Avatar(a)) faces++; }
            Check(looks.Count == d.RecruitedAgents.Count && faces == d.RecruitedAgents.Count, $"crew faces {where}: {looks.Count} different looks and {faces} avatars for {d.RecruitedAgents.Count} lads");
            ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/crew_faces_" + (city ? "city" : "menu") + ".png"); yield return .4f;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Wp15CrewScreen>(FindObjectsSortMode.None)) c.Hide();
            yield return .5f;
            if (city) { yield return 1f; ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/crew_faces_hud.png"); yield return .4f; Bodies(); yield return .2f; }
        }

        /// <summary>One photo per street body, same order as the roster: does he look like his avatar?</summary>
        static void Bodies()
        {
            const int S = 256; var crew = new List<AgentController>(BattleManager.instance.PlayerAgents); var sheet = new Texture2D(S * 6, S * 2, TextureFormat.RGB24, false);
            var go = new GameObject("BodyShot"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 46; cam.nearClipPlane = .05f; var rt = new RenderTexture(S, S, 24); cam.targetTexture = rt;
            for (int i = 0; i < Mathf.Min(12, crew.Count); i++)
            {
                var an = crew[i] ? crew[i].GetComponentInChildren<Animator>() : null; var head = an ? an.GetBoneTransform(HumanBodyBones.Head) : null; if (!head) continue;
                go.transform.position = head.position + Quaternion.Euler(0, 20, 0) * an.transform.forward * 1.1f * an.transform.lossyScale.y + Vector3.up * .15f; go.transform.LookAt(head.position - Vector3.up * .02f * an.transform.lossyScale.y);
                cam.Render(); var old = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, S, S), i % 6 * S, (1 - i / 6) * S); RenderTexture.active = old;
            }
            File.WriteAllBytes("Artifacts/NewCity/Captures/crew_bodies.png", sheet.EncodeToPNG()); cam.targetTexture = null; UnityEngine.Object.Destroy(go); rt.Release();
        }

        static IEnumerator Story()
        {
            var intro = Wp15StoryIntro.Play("Big Ray", "Firm leader \u00B7 North City Crew", "leader", "M2Presentation/MainMenuBackground", Wp15Accent.Firm, new[] { new Wp15StoryCard("Chapter 1 \u00B7 The firm", "North City used to fear us. Tonight we take it back, street by street.") }, null);
            yield return 4f;
            var rects = new List<KeyValuePair<string, Rect>>(); var corners = new Vector3[4];
            foreach (var g in intro.GetComponentsInChildren<UnityEngine.UI.Graphic>())
            {
                bool text = g is TMPro.TextMeshProUGUI && !g.GetComponentInParent<Wp15Button>(), button = g.GetComponent<Wp15Button>();
                if (!text && !button) continue;
                g.rectTransform.GetWorldCorners(corners); var r = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                if (text) { var b = ((TMPro.TextMeshProUGUI)g).textBounds; var a = g.transform.TransformPoint(b.min); var z = g.transform.TransformPoint(b.max); r = Rect.MinMaxRect(a.x, a.y, z.x, z.y); }
                rects.Add(new KeyValuePair<string, Rect>(g.name, r));
            }
            foreach (var r in rects) Check(r.Value.xMin >= 0 && r.Value.yMin >= 0 && r.Value.xMax <= Screen.width && r.Value.yMax <= Screen.height, "story: \"" + r.Key + "\" inside the screen");
            for (int i = 0; i < rects.Count; i++) for (int j = i + 1; j < rects.Count; j++) if (rects[i].Value.Overlaps(rects[j].Value)) Check(false, "story: " + rects[i].Key + " overlaps " + rects[j].Key);
            ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/story_intro.png"); yield return .4f;
            UnityEngine.Object.Destroy(intro.gameObject); yield return .3f;
        }

        static void MenuArt(string when)
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<Wp15MainMenuScreen>();
            var cover = menu ? menu.GetComponentInChildren<Wp15CoverImage>() : null;
            var tex = cover && cover.image ? cover.image.texture : null;
            Check(tex && tex.GetNativeTexturePtr() != IntPtr.Zero && cover.image.isActiveAndEnabled, "menu background alive " + when);
        }

        static IEnumerator Watch(string name, Action go, Func<bool> ready)
        {
            go();
            yield return NewCityPlayRunner.Until(() => Wp15LoadingScreen.Up, 15);
            Check(Wp15LoadingScreen.Up, name + ": loader opens"); if (!Wp15LoadingScreen.Up) yield break;
            float t0 = Time.unscaledTime, last = 0f, maxStep = 0f, maxFrame = 0f, end = 0f; int frame = -1, restarts = 0; bool readyAtClose = false, shot = false;
            var slides = new HashSet<string>(); var tips = new HashSet<int>(); var slow = new List<string>();
            var inst = (Wp15LoadingScreen)typeof(Wp15LoadingScreen).GetField("instance", Any).GetValue(null);
            yield return NewCityPlayRunner.Until(() =>
            {
                if (!Wp15LoadingScreen.Up) { readyAtClose = ready(); end = Time.unscaledTime; return true; }
                if (Time.frameCount == frame) return false; int passed = frame < 0 ? 1 : Time.frameCount - frame; frame = Time.frameCount;   // the editor tick can miss a frame
                float s = Get<float>(inst, "shown"); if (s < last - .0001f) restarts++; else maxStep = Mathf.Max(maxStep, (s - last) / passed); last = s;
                maxFrame = Mathf.Max(maxFrame, Time.unscaledDeltaTime);
                if (Time.unscaledDeltaTime > .2f) slow.Add($"{Time.unscaledDeltaTime * 1000:F0} ms at {s * 100:F0} % ({NewCityHooligan.Stage})");
                slides.Add(Get<string[]>(inst, "slidePath")[Get<int>(inst, "front")]); tips.Add(Get<int>(inst, "tipIndex"));
                if (!shot && s > .55f) { shot = true; ScreenCapture.CaptureScreenshot("Artifacts/NewCity/Captures/loading_check_" + name.Replace(' ', '_') + ".png"); }
                return false;
            }, 75);
            float took = end - t0;
            body.Add($"     {name}: {took:F1} s, bar {last * 100:F0} %, biggest step {maxStep * 100:F1} %, longest frame {maxFrame * 1000:F0} ms, backgrounds {slides.Count}, tips {tips.Count}; frames over 200 ms: {(slow.Count == 0 ? "none" : string.Join(", ", slow))}");
            Check(took >= Wp15LoadingScreen.MinSeconds, name + ": stays up at least " + Wp15LoadingScreen.MinSeconds + " s");
            Check(last >= 1f, name + ": bar reaches 100 %");
            Check(maxStep <= .025f && restarts == 0, name + ": bar never jumps or restarts");
            Check(slides.Count >= 3, name + ": background changes at least twice");
            Check(tips.Count >= 2, name + ": tip changes");
            Check(readyAtClose, name + ": target ready when the loader closes");
            yield return NewCityPlayRunner.Until(() => !SceneTransitionManager.Busy, 10);
        }
    }
}
