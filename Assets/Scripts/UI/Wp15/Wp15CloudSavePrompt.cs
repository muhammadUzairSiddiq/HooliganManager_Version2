using HooliganManager.Frontend;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// "Newer cloud save found" popup (WP15 style): Use cloud / Keep local. Shown when <see cref="CloudSaveService"/> finds a newer cloud
    /// copy of the firm campaign or the Police career while a local save exists. Nothing is replaced without the player's tap.
    /// </summary>
    public static class Wp15CloudSavePrompt
    {
        static Wp15Theme T => Wp15Theme.Current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Wire() { CloudSaveService.NewerFound -= Show; CloudSaveService.NewerFound += Show; }

        public static void Show(CloudSaveService.Kind kind)
        {
            string what = kind == CloudSaveService.Kind.Firm ? "firm campaign" : "Police career";
            var panel = Wp15Popups.Frame("CloudSavePopup", 1000, 560, 0);
            Wp15Motion.Pop(panel.rectTransform, 0f, .85f, .22f);
            Wp15Ui.Ribbon(panel.transform, "Newer cloud save found", Wp15Accent.Reward, Wp15Anchor.Top, 0, -38, 760, 80, 44);
            Wp15Ui.Text(panel.transform, "Your " + what, Wp15Anchor.Top, 0, 120, 900, 70, 48, T.text, true, TMPro.TextAlignmentOptions.Center);
            Wp15Ui.Text(panel.transform, "The cloud holds a more recent copy than this device.\nUse it to continue from there, or keep the save on this device.", Wp15Anchor.Top, 0, 200, 900, 140, 30, T.textMuted, false, TMPro.TextAlignmentOptions.Center);
            var keep = Wp15Ui.Button(panel.transform, "Keep local", null, Wp15Accent.Steel, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, -192, 40, 360);
            keep.Clicked += () => { Wp15Popups.Close(); CloudSaveService.KeepLocal(kind); };
            var use = Wp15Ui.Button(panel.transform, "Use cloud", "check", Wp15Accent.Firm, Wp15ButtonSize.Medium, Wp15Anchor.Bottom, 192, 40, 360);
            use.Clicked += () => { Wp15Popups.Close(); CloudSaveService.UseCloud(kind); };
        }
    }
}
