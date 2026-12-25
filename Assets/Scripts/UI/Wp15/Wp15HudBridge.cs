using System;
using System.Collections.Generic;
using HooliganManager.NewCity.Police;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 23 Dec: puts the WP15 RTS HUD and result modal into the live modes.
    /// Hooligan (ModernCityHud, also in the new city): the 6-command dock becomes WP15 command tiles that press the
    /// old buttons (same orders, same "rts.cmd0..5" tutorial ids). Police (PoliceHud): the 11-task bar becomes WP15
    /// tiles named "Button &lt;TASK&gt;" that call PoliceHud.TaskTap; the report card becomes Wp15Result.
    /// ResultModal (Matchday / Away scorecards) presents through Wp15Result with the same choices and tutorial ids.
    /// The old screen UI (top panel, objectives rail, event feed, roster, minimap, sheets) stays: developer rule 19 Dec.
    /// Enabled = false restores every old piece.
    /// </summary>
    public static class Wp15HudBridge
    {
        public static bool Enabled = true;

        static Wp15RtsHud hooligan, police;
        static string[] hoolFeatures, policeFeatures; static bool gateHooked; static int lockMask;

        /// <summary>Shows only the unlocked command tiles in both modes; re-run on every unlock (Wp15HudGate.Refresh).</summary>
        static void FilterGated()
        {
            if (!gateHooked) { gateHooked = true; Wp15HudGate.Refresh += FilterGated; }
            if (hooligan && hoolFeatures != null) hooligan.FilterCommands(i => i >= hoolFeatures.Length || Wp15HudGate.On(hoolFeatures[i]));
            if (police && policeFeatures != null) police.FilterCommands(i => i >= policeFeatures.Length || (Wp15HudGate.On(policeFeatures[i]) && (lockMask & (1 << i)) == 0));
        }
        static TeamTask[] policeTasks;
        static bool resultOpen;

        /// <summary>Lifetime link: the WP15 HUD canvas (a root canvas, so its scaler works) dies with the old HUD.</summary>
        sealed class Link : MonoBehaviour
        {
            public GameObject target;
            void OnDestroy() { if (target) Destroy(target); }
        }

        static Wp15RtsHud Make(Wp15HudMode mode, Component owner)
        {
            var hud = Wp15RtsHud.Create(mode);
            hud.ShowPanels(false, false, false, false, false, false);
            owner.gameObject.AddComponent<Link>().target = hud.gameObject;
            return hud;
        }

        // ---------------- Hooligan ----------------

        /// <summary>Called by ModernCityHud after it built its command dock ("ReferenceCommands", buttons "Command0..5").</summary>
        public static void AttachHooligan(Component owner, RectTransform commandDock)
        {
            if (!Enabled || !commandDock) return;
            // 24 Dec: indices 6-10 are the campaign tools (L8-L12: h.scout, h.split, h.settle, h.run, h.leader); no old dock button, own actions below
            string[] icons = { "move", "attack", "guard", "patrol", "retreat", "special", "scout", "split", "settle", "run", "leader" };
            string[] extra = { "Scout", "Split", "Pay", "Run", "Leader" };
            string[] extraFeature = { PlayerProgression.F.Scout, PlayerProgression.F.Split, PlayerProgression.F.Settle, PlayerProgression.F.Run, PlayerProgression.F.Leader };
            var old = new Button[icons.Length]; var list = new Wp15Command[icons.Length];
            for (int i = 0; i < icons.Length; i++)
            {
                if (i >= 6) { list[i] = new Wp15Command(icons[i], extra[i - 6], "Button " + extra[i - 6].ToUpperInvariant()); continue; }
                var t = commandDock.Find("Command" + i); old[i] = t ? t.GetComponent<Button>() : null;
                var caption = t ? t.GetComponentInChildren<TMPro.TextMeshProUGUI>(true) : null;
                string label = caption && !string.IsNullOrEmpty(caption.text) ? caption.text : icons[i];
                if (old[i]) { var a = old[i].GetComponent<TutorialAnchor>(); if (a) UnityEngine.Object.Destroy(a); }   // the id moves to the WP15 tile
                list[i] = new Wp15Command(icons[i], Title(label), "Command" + i, "rts.cmd" + i);
            }
            if (hooligan) UnityEngine.Object.Destroy(hooligan.gameObject);
            hooligan = Make(Wp15HudMode.Hooligan, owner);
            hooligan.SetCommands(list, 8, 132f);   // up to 11 tiles: two rows of 8 max
            hoolFeatures = new string[list.Length]; for (int i = 0; i < list.Length; i++) hoolFeatures[i] = i >= 6 ? extraFeature[i - 6] : Wp15HudGate.Command(list[i].label ?? icons[i]);
            FilterGated();   // 23 Dec progression: locked tiles are hidden, the row closes up
            hooligan.CommandPressed += (i, _) => { if (i >= 0 && i < old.Length && old[i]) old[i].onClick.Invoke(); };
            hooligan.CommandPressed += (i, _) => { if (i >= 6) CampaignTool(i - 6); };
            hooligan.CommandPressed += (i, icon) => { Wp15OrderPings.LastCommand = icon; Wp15OrderPings.LastCommandAt = Time.unscaledTime; };   // the map ping shows this command
            // keep the order feedback line (it sits inside the dock), hide the old tiles
            var feedback = commandDock.Find("OrderFeedback");
            if (feedback && commandDock.parent) feedback.SetParent(commandDock.parent, true);
            if (feedback && Wp15SimpleHud.Enabled)
            {   // 23 Dec client rule: no confirmation bar. The map ping + unit pulse (Wp15OrderPings) show the order; the bar sat on the tiles and ate taps.
                var cg = feedback.GetComponent<CanvasGroup>(); if (!cg) cg = feedback.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; feedback.gameObject.SetActive(false);   // out of the dock now, so nothing re-enables it
            }
            commandDock.gameObject.SetActive(false);
        }

        /// <summary>24 Dec campaign tools on the Hooligan HUD: 0 Scout (arm, then tap a street), 1 Split (half the selection stays,
        /// half is released to give a second order), 2 Pay (settle with the nearest rival), 3 Run (retreat at once), 4 Leader (rally the whole crew).</summary>
        static void CampaignTool(int k)
        {
            var sel = AgentSelectionManager.instance; if (!sel) return;
            switch (k)
            {
                case 0: sel.ArmScoutCommand(); break;
                case 1:
                {
                    var picked = sel.SelectedAgents; int n = picked.Count;
                    if (n < 2) { Wp15Toast.Show("Select two or more lads to split the crew"); break; }
                    var drop = new List<AgentController>(); for (int i = n / 2; i < n; i++) drop.Add(picked[i]);
                    foreach (var a in drop) if (a) sel.ToggleSelect(a);
                    Wp15Toast.Show($"Crew split: {n - drop.Count} on this order, {drop.Count} waiting");
                    AgentSelectionManager.RaiseOrder("SPLIT", drop[0] ? drop[0].transform.position : Vector3.zero);
                    break;
                }
                case 2:
                {
                    var a = sel.SelectedAgents.Count > 0 ? sel.SelectedAgents[0] : null;
                    if (!a) { Wp15Toast.Show("Select your crew, then tap PAY near the rivals"); break; }
                    RivalSettlement.Offer(a.transform);
                    break;
                }
                case 3: sel.CommandSelectedRetreat(); break;
                case 4: sel.SelectAll(false); Wp15Toast.Show("Captain's call: the whole crew is with you"); break;
            }
        }

        /// <summary>ModernCityHud calls this every refresh instead of re-enabling its old dock: true = the WP15 tiles own the commands.</summary>
        public static bool HooliganCommandsVisible(bool want)
        {
            if (!Enabled || !hooligan) return false;
            if (lastHooliganCommands != (want ? 1 : 0)) { lastHooliganCommands = want ? 1 : 0; hooligan.ShowCommands(want); }
            return true;
        }
        static int lastHooliganCommands = -1;

        static string Title(string s) { s = (s ?? "").Trim(); return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant(); }

        // ---------------- Police ----------------

        /// <summary>Called by PoliceHud after it built its task bar (same task order as the old bar).</summary>
        public static void AttachPolice(PoliceHud owner, TeamTask[] tasks)
        {
            if (!Enabled || !owner || tasks == null) return;
            policeTasks = tasks;
            var list = new Wp15Command[tasks.Length];
            for (int i = 0; i < tasks.Length; i++)
            {
                string up = tasks[i].ToString().ToUpperInvariant();
                list[i] = new Wp15Command(Icon(tasks[i]), Title(up), "Button " + up);   // same name as the old bar: tutorials find "Button PATROL"
            }
            if (police) UnityEngine.Object.Destroy(police.gameObject);
            police = Make(Wp15HudMode.Police, owner);
            police.SetCommands(list, 6, 128f);
            lockMask = 0;
            policeFeatures = new string[tasks.Length]; for (int i = 0; i < tasks.Length; i++) policeFeatures[i] = Wp15HudGate.Command(tasks[i].ToString());
            FilterGated();
            police.ShowCommands(false);
            police.CommandPressed += (i, _) => { if (owner && i >= 0 && i < policeTasks.Length) owner.TaskTap(policeTasks[i]); };
        }

        public static string Icon(TeamTask t)
        {
            switch (t)
            {
                case TeamTask.Move: return "move";
                case TeamTask.Patrol: return "patrol";
                case TeamTask.Intervene: return "intervene";
                case TeamTask.Separate: return "separate";
                case TeamTask.Arrest: return "arrest";
                case TeamTask.Retreat: return "retreat";
                case TeamTask.Guard: return "guard";
                case TeamTask.Disperse: return "disperse";
                case TeamTask.Escort: return "escort";
                case TeamTask.Support: return "support";
                case TeamTask.Block: return "block";
                default: return "special";
            }
        }

        /// <summary>
        /// Called from PoliceHud's refresh with its own "show the task bar" answer. Returns true when the WP15 bar
        /// handled it (PoliceHud then keeps its old bar hidden). Mirrors armed / allowed / PUSH like the old bar.
        /// </summary>
        public static bool PoliceTaskBar(PoliceOperation op, bool show)
        {
            if (!Enabled || !police || policeTasks == null || !op) return false;
            { int mask = 0; for (int i = 0; i < policeTasks.Length && i < 31; i++) if (op.TaskLocked(policeTasks[i])) mask |= 1 << i; if (mask != lockMask) { lockMask = mask; FilterGated(); } }   // lesson locks (police-lane 9fd64d63): only the taught orders show
            if (police.CommandsShown != show) police.ShowCommands(show);
            if (!show || !op.Selected) return true;
            for (int i = 0; i < policeTasks.Length && i < police.CommandCount; i++)
            {
                var task = policeTasks[i];
                bool armed = op.PendingTask == task;
                police.SetCommandArmed(i, armed);
                var b = police.Command(i); bool can = op.CannotDo(op.Selected, task) == null;
                if (b && b.Interactable != can) b.Interactable = can;
                police.SetCommandLabel(i, armed ? "Tap target" : task == TeamTask.Separate && op.Selected.OnLine ? "Push" : Title(task.ToString()));
            }
            return true;
        }

        /// <summary>Called once when the shift ends. Shows Wp15Result instead of the old report card (returns true).</summary>
        public static bool PoliceReport(PoliceHud hud, PoliceOperation op)
        {
            if (!Enabled || !hud || !op) return false;
            if (police) police.ShowCommands(false);
            int nt = hud.NextTarget();
            string next = nt == 0 ? "Next shift" : nt == op.MissionNo ? (op.Failed ? "Retry mission" : "Replay") : "Next mission";
            if (op.MissionNo >= PoliceLessons.First && op.MissionNo < PoliceLessons.Last)
            {   // 25 Dec: a first-time player gets one result and one button, not four
                int n = op.MissionNo - PoliceLessons.First + 1;
                if (!op.Failed && Wp15LevelBanner.TakeOver(hud.NextTap)) return true;
                Wp15Result.Show(new Wp15ResultSpec
                {
                    victory = !op.Failed, mode = Wp15HudMode.Police, title = op.Failed ? "Try again" : "Level " + n + " complete", subtitle = op.Failed ? (n == 3 ? "He got away. One more go." : "Not yet. One more go.") : StoryLines.Outro(PlayerProgression.Mode.Police, n),
                    stats = new[] { ("Public order", op.PublicOrder.ToString("0")), ("Arrests", op.Arrests.ToString()) },
                    choices = new[] { new Wp15ResultChoice(op.Failed ? "Retry" : "Next level", Wp15Accent.Police, hud.NextTap, "police.report.next", "play") },
                });
                return true;
            }
            Wp15Result.Show(new Wp15ResultSpec
            {
                victory = !op.Failed && op.Grade != "D", mode = Wp15HudMode.Police,   // 25 Dec: a D had a gold cup, two stars and "Shift complete" while the next mission stayed shut
                stars = op.Grade == "A" ? 3 : op.Grade == "B" ? 2 : 1,
                title = op.Failed ? "Operation failed" : op.Grade == "D" ? "Not enough" : "Shift complete",
                subtitle = op.Failed ? "Public order reached 0" : op.Grade == "D" ? "Grade D \u00B7 " + (op.PublicOrder < 40f ? "public order 40" : "one more goal") + " gives you a C" : op.Title + " \u00B7 grade " + op.Grade,
                stats = new[]
                {
                    ("Public order", op.PublicOrder.ToString("0")),
                    ("Arrests", op.Arrests.ToString()),
                    ("Booked \u00B7 bailed", op.Booked + " \u00B7 " + op.Bailed),
                    ("Force used", op.ForceCount.ToString()),
                },
                choices = new[]
                {
                    new Wp15ResultChoice("Retry", Wp15Accent.Steel, () => PoliceMode.Retry(), "police.report.retry", "regroup"),
                    new Wp15ResultChoice("Station", Wp15Accent.Steel, () => { if (op && op.Career != null) PoliceStationPanel.Show(op.Career, hud.transform, () => PoliceReport(hud, op)); }, "police.report.station"),
                    new Wp15ResultChoice("Menu", Wp15Accent.Steel, () => { var s = UnityEngine.Object.FindFirstObjectByType<PoliceScreenHud>(); if (s) s.ExitToMenu(); }, "police.report.continue"),   // 25 Dec: "Continue" only closed the result and left the player in a finished mission
                    new Wp15ResultChoice(next, Wp15Accent.Police, hud.NextTap, "police.report.next", "play"),
                },
            });
            return true;
        }

        // ---------------- ResultModal (Matchday / Away scorecards) ----------------

        /// <summary>
        /// ResultModal hands its card here: first line = title, rest = body, same choices with the same tutorial ids.
        /// <paramref name="pick"/> presses the matching (invisible) ResultModal button, so its close + action logic and QA lookups stay.
        /// </summary>
        public static bool PresentResult(string heading, string body, bool bad, IList<ResultModal.Choice> choices, Action<int> pick)
        {
            if (!Enabled) return false;
            int n = choices != null ? Mathf.Min(choices.Count, 3) : 0;
            var list = new Wp15ResultChoice[Mathf.Max(1, n)];
            if (n == 0) list[0] = new Wp15ResultChoice("Continue", Wp15Accent.Firm, () => pick?.Invoke(0));
            for (int i = 0; i < n; i++)
            {
                int k = i; var c = choices[i];
                var accent = c.Role == UiKitTheme.ButtonRole.Primary ? (bad ? Wp15Accent.Steel : Wp15Accent.Firm) : Wp15Accent.Steel;
                list[i] = new Wp15ResultChoice(Title(c.Label), accent, () => pick?.Invoke(k), c.TutorialId);
            }
            resultOpen = true;
            Wp15Result.Show(new Wp15ResultSpec
            {
                victory = !bad, mode = PoliceOperation.Instance ? Wp15HudMode.Police : Wp15HudMode.Hooligan,
                title = Title(heading), body = body, choices = list,
                onClosedByChoice = () => resultOpen = false,
            });
            return true;
        }

        /// <summary>ResultModal closed some other way (scene change, QA button): close the WP15 card too.</summary>
        public static void CloseResult()
        {
            if (!resultOpen) return; resultOpen = false;
            if (Wp15Popups.IsOpen) Wp15Popups.Close();
        }
    }
}
