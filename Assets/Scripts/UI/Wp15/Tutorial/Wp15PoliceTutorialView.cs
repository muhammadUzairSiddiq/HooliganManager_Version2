using System;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// WP15 hand-holding view for the 7-step Police tutorial (logic stays in HooliganManager.NewCity.Police.PoliceTutorial).
    /// Read  : game paused, full dim that blocks input, centred card, GOT IT / Skip step / Skip tutorial.
    /// Do    : game runs, soft dim with a hole on the REAL button (taps go through to it and to the street), gold ring, hand, slim card.
    ///         Watch-only steps (arrest, escort) drop the dim entirely and pin the offender so the player follows the action.
    /// Result: green tick card for ~2 s, no dim.
    /// The real HUD button is found by name once and cached (re-searched at most every 0.25 s while missing): no per-frame FindObjects.
    /// </summary>
    public sealed class Wp15PoliceTutorialView : MonoBehaviour
    {
        Wp15Coach coach; Wp15Button van, end; Wp15WorldPin pin;
        string targetName; Button targetButton; float nextSearch; Canvas ownCanvas;
        Action sendVan, endShift;

        public static Wp15PoliceTutorialView Create(Transform parent, Action ok, Action skipStep, Action skipAll, Action sendVan, Action endShift)
        {
            var coach = Wp15Coach.Create("Police Tutorial Canvas", 60, parent);
            var v = coach.gameObject.AddComponent<Wp15PoliceTutorialView>(); v.coach = coach; v.ownCanvas = coach.Canvas;
            v.sendVan = sendVan; v.endShift = endShift;
            coach.PrimaryPressed = ok; coach.SkipStepPressed = skipStep; coach.SkipAllPressed = skipAll;
            coach.Primary.gameObject.name = "Tutorial GOT IT"; coach.SkipStepButton.gameObject.name = "Tutorial SKIP STEP"; coach.SkipAllButton.gameObject.name = "Tutorial SKIP ALL";
            // SEND VAN / END SHIFT: tutorial-owned buttons (the HUD has no SEND VAN control yet), right edge above the minimap
            v.van = Wp15Ui.Button(coach.Safe, "Send van", "escort", Wp15Accent.Police, Wp15ButtonSize.Medium, Wp15Anchor.Right, 40, 120, 340);
            v.van.gameObject.name = "Tutorial SEND VAN"; v.van.Clicked += () => v.sendVan?.Invoke();
            v.end = Wp15Ui.Button(coach.Safe, "End shift", "flag", Wp15Accent.Reward, Wp15ButtonSize.Medium, Wp15Anchor.Right, 40, 120, 340);
            v.end.gameObject.name = "Tutorial END SHIFT"; v.end.Clicked += () => v.endShift?.Invoke();
            v.van.gameObject.SetActive(false); v.end.gameObject.SetActive(false);
            return v;
        }

        static string Progress(int i, int n) => "Step " + (i + 1) + " / " + n;

        public void ShowRead(int index, int count, string title, string read)
        {
            ClearTarget(); coach.UnlockDock();
            coach.Veil(Wp15VeilMode.Block, .66f);
            coach.Card(Wp15Coach.CardKind.Read, Progress(index, count), title, read, "Got it", true, true);
        }

        public void ShowDo(int index, int count, string title, string goal, bool watchOnly)
        {
            coach.UnlockDock();
            coach.Veil(watchOnly ? Wp15VeilMode.None : Wp15VeilMode.Soft, .38f);
            coach.Card(Wp15Coach.CardKind.Compact, Progress(index, count), title, goal, null, true, false);
        }

        public void ShowResult(int index, int count, string title, string result)
        {
            ClearTarget(); SetActionButtons(false, false);
            coach.Veil(Wp15VeilMode.None);
            coach.Card(Wp15Coach.CardKind.Result, Progress(index, count), title, result, null, false, false);
            SettingsService.Vibrate();
        }

        /// <summary>Name of the real HUD Button to point at (e.g. "Button PATROL", "TeamA"); null = no button.</summary>
        public void SetTargetButton(string buttonName)
        {
            if (!string.Equals(buttonName, targetName)) { targetName = buttonName; targetButton = null; nextSearch = 0f; }
        }

        /// <summary>World pin over a person the player should watch or tap (the tutorial offender). null removes it.</summary>
        public void SetWorldPin(Transform person, string iconId = "arrest")
        {
            if (!person) { if (pin) { Destroy(pin.gameObject); pin = null; } return; }
            if (pin && pin.target == person) return;
            if (pin) Destroy(pin.gameObject);
            pin = Wp15WorldPin.Create(coach.Root, person, iconId, Wp15Theme.Current.rival);
        }

        public void SetActionButtons(bool showVan, bool showEnd)
        {
            if (van.gameObject.activeSelf != showVan) { van.gameObject.SetActive(showVan); if (showVan) Wp15Motion.Pop((RectTransform)van.transform, 0f, .6f); }
            if (end.gameObject.activeSelf != showEnd) { end.gameObject.SetActive(showEnd); if (showEnd) Wp15Motion.Pop((RectTransform)end.transform, 0f, .6f); }
        }

        public void Hide() { ClearTarget(); SetWorldPin(null); coach.Hide(); }

        void ClearTarget() { targetName = null; targetButton = null; coach.ClearTarget(); }

        void LateUpdate()
        {
            // the hand goes to the tutorial's own action button first, then to the real HUD button
            if (van.gameObject.activeSelf) { coach.Target((RectTransform)van.transform); return; }
            if (end.gameObject.activeSelf) { coach.Target((RectTransform)end.transform); return; }
            if (string.IsNullOrEmpty(targetName)) { coach.ClearTarget(); return; }
            if ((!targetButton || !targetButton.gameObject.activeInHierarchy) && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + .25f; targetButton = null;
                foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
                    if (b && b.name == targetName && !b.transform.IsChildOf(ownCanvas.transform)) { targetButton = b; break; }
            }
            if (targetButton && targetButton.gameObject.activeInHierarchy) coach.Target((RectTransform)targetButton.transform);
            else coach.ClearTarget();
        }
    }
}
