#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using HooliganManager.NewCity;
using HooliganManager.NewCity.Police;
using HooliganManager.NewCity.EditorTools;
using HooliganManager.UIKit.Wp15;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.Frontend.EditorTools
{
    /// <summary>23 Dec client gameplay shots in Play mode at 2400x1080 (bridge: gp-shots:home | gp-shots:police). Isolated saves. Editor view only.</summary>
    [InitializeOnLoad]
    public static class Wp15GameplayShots
    {
        const string Dir = "Artifacts/NewCity/Captures/Client_23Dec/gameplay/";
        static readonly NewCityPlayRunner runner;
        static string Mode { get => SessionState.GetString("HM.GpShots.mode", "home"); set => SessionState.SetString("HM.GpShots.mode", value); }

        static Wp15GameplayShots()
        {
            runner = new NewCityPlayRunner("HM.GpShots", Run, Finish) { TimeoutSeconds = 400 };
            if (runner.Active && Mode == "home") SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Dir + "gp-home-save.json");
        }

        public static void Begin(string mode)
        {
            Directory.CreateDirectory(Dir); Mode = mode;
            File.WriteAllText(Dir + "_gp_" + mode + ".txt", "RUNNING " + DateTime.Now + "\n");
            if (mode == "home")
            {
                SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Dir + "gp-home-save.json");
                var d = new PlayerData { Money = 10000, Fans = 4, PlayerName = "QA", AcceptedPrivacyPolicy = true, MobileTutorialRequired = false };
                for (int i = 0; i < 5; i++) d.RecruitedAgents.Add(new AgentData("Crew " + (i + 1), i));
                SaveDataInLocal.DataSave(d);
            }
            runner.Begin();
        }

        static void Finish(string error)
        {
            File.AppendAllText(Dir + "_gp_" + Mode + ".txt", "DONE " + (error ?? "ok") + "\n");
            PoliceSave.OverridePath = null; SaveDataInLocal.EditorSaveOverride = null;
        }

        static void P(string s) { File.AppendAllText(Dir + "_gp_" + Mode + ".txt", s + "\n"); }

        static IEnumerator Shot(string name)
        {
            yield return .4f;
            ScreenCapture.CaptureScreenshot(Dir + name + ".png");
            yield return .6f;
            File.AppendAllText(Dir + "_gp_" + Mode + ".txt", "shot " + name + "\n");
        }

        static IEnumerator Run()
        {
            P("start"); var w = Wp15HudPlaytest.SetGameView(new Vector2Int(2400, 1080)); P("gameview " + w + " " + Screen.width + "x" + Screen.height);
            yield return NewCityPlayRunner.Until(() => Screen.width == 2400 && Screen.height == 1080, 8);
            P("sized " + Screen.width + "x" + Screen.height);
            if (Mode == "home")
            {
                CityGameplay.HomeMode = true;
                NewCityHooligan.Begin(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => BattleManager.instance && BattleManager.instance.BattleActive && AgentSelectionManager.instance && ModernCityHud.Instance, 300);
                P("battle active"); yield return 3f;
                yield return Shot("01_home_overview");
                try { HooliganManager.NewCity.EditorTools.NewCityRenderReport.Run(); File.Copy("Artifacts/NewCity/render-report.txt", "Artifacts/NewCity/render-report_Home.txt", true); P("render-report home"); } catch (Exception e) { P("render-report failed " + e.Message); }
                {   // 25 Dec perf-lane: neck close-up of a crew member ~2 m, lit, with the game camera's URP settings (Artifacts/NewCity/Captures/RenderDiag/neck_home.png)
                    var ag = UnityEngine.Object.FindObjectsByType<AgentController>(FindObjectsSortMode.None).FirstOrDefault(a => a && a.gameObject.activeInHierarchy);
                    var main = Camera.main;
                    if (ag && main)
                    {
                        var an = ag.GetComponentInChildren<Animator>(); var head = an && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                        var hp = (head ? head.position : ag.transform.position + Vector3.up * 1.6f) + Vector3.down * 0.1f;
                        var go = new GameObject("NeckCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.cullingMask &= ~(1 << LayerMask.NameToLayer("UI"));
                        var dir = Quaternion.Euler(8f, ag.transform.eulerAngles.y + 180f + 30f, 0f);
                        cam.transform.SetPositionAndRotation(hp - dir * Vector3.forward * 2f, dir); cam.fieldOfView = 28f; cam.nearClipPlane = .1f;
                        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt; cam.Render();
                        RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); RenderTexture.active = null;
                        Directory.CreateDirectory("Artifacts/NewCity/Captures/RenderDiag"); File.WriteAllBytes("Artifacts/NewCity/Captures/RenderDiag/neck_home.png", tex.EncodeToPNG());
                        UnityEngine.Object.Destroy(tex); RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.Destroy(go); P("neck shot of " + ag.name);
                    }
                    else P("neck: no agent/camera");
                }
                var sel = AgentSelectionManager.instance; var bm = BattleManager.instance;
                sel.SelectAll(); yield return .5f;
                var lead = bm.PlayerAgents.FirstOrDefault(a => a && a.IsAlive);
                if (lead) { var p = lead.transform.position + lead.transform.forward * 14f + lead.transform.right * 6f; if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 10f, -1)) sel.CommandSelectedGround(hit.position); }
                yield return 1.8f;
                yield return Shot("02_home_crew_selected_moving");
                Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Hooligan, title = "VICTORY", subtitle = "Market Street held", stats = new[] { ("Fights won", "3"), ("Crew standing", "5/5"), ("Time", "04:12") }, onContinue = () => { } });
                yield return .2f; yield return Shot("victory_1"); yield return .4f; yield return Shot("victory_2"); yield return .5f; yield return Shot("victory_3"); yield return .7f; yield return Shot("victory_4"); yield return .7f; yield return Shot("victory_5");   // 25 Dec motion strip: level-complete banner over its first ~2.5 s
                yield return Shot("12_result_victory_hooligan");
            }
            else
            {
                PoliceSave.OverridePath = Path.GetFullPath(Dir + "gp-police-save.json");
                var career = PoliceCareer.NewCareer(); career.tutorialDone = true; PoliceSave.Save(career);
                yield return NewCityPlayRunner.Until(() => AreaLoader.Instance && CityCameraRig.Instance, 60);
                yield return NewCityPlayRunner.Until(() => !AreaLoader.Instance.IsLoading && AreaLoader.Instance.CurrentArea, 120);
                PoliceMode.Run(CityAreaId.A1_MarketStreet);
                yield return NewCityPlayRunner.Until(() => PoliceMode.Op && PoliceMode.Hud && PoliceMode.Op.Teams.Count > 0, 180);
                var deploy = Wp15Ftue.FindButton("DEPLOY"); if (deploy) { Wp15FtuePlaytest.Click(deploy); yield return 1.5f; }
                yield return 6f;
                yield return Shot("20_police_a1_overview");
                var op = PoliceMode.Op; if (op && op.Teams.Count > 0) op.SelectTeam(op.Teams[0]);
                yield return 1.5f;
                yield return Shot("21_police_a1_team_selected_command_tiles");
                yield return 40f;
                yield return Shot("22_police_a1_after_40s");
                Wp15Result.Show(new Wp15ResultSpec { victory = true, mode = Wp15HudMode.Police, title = "SHIFT COMPLETE", subtitle = "Order kept", stats = new[] { ("Arrests", "4"), ("Injuries", "0") }, onContinue = () => { } });
                yield return .9f;
                yield return Shot("14_result_police_endshift");
            }
        }
    }
}
#endif
