using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    public struct Wp15StoryCard
    {
        public string chapter, line;
        public Wp15StoryCard(string chapter, string line) { this.chapter = chapter; this.line = line; }
    }

    /// <summary>
    /// Cinematic story intro (2-3 cards) before a tutorial: letterbox bars, key art with a slow push-in,
    /// one character portrait (firm leader / police commander) with name + role, one typed line per card with UI ticks.
    /// Tap the screen: finish the line, tap again: next card. "Skip intro" ends at once. Safe-area aware (lives under the coach canvas).
    /// Speaker visual: a big 3D emblem (police helmet / crew crest); 24 Dec developer: no characters in the UI.
    /// </summary>
    public sealed class Wp15StoryIntro : MonoBehaviour
    {
        public const string PortraitFolder = "Wp15/Portraits/";
        Wp15StoryCard[] cards; int index = -1; Action done;
        RectTransform root, art, portrait, textBlock; CanvasGroup group, textGroup;
        Image chapterTag; TextMeshProUGUI line; Wp15TypedText typer; Image[] dots; Wp15Accent accent; bool closing;

        public static bool Showing { get; private set; }

        /// <summary>Plays the cards on top of everything; <paramref name="onDone"/> runs once (also after Skip).</summary>
        public static Wp15StoryIntro Play(string speaker, string role, string portrait, string keyArtResource, Wp15Accent accent, Wp15StoryCard[] cards, Action onDone)
        {
            var T = Wp15Theme.Current;
            var safe = Wp15Ui.CanvasRoot("WP15 Story intro", null, 31000, out var canvas);
            var host = (RectTransform)canvas.transform; safe.SetAsLastSibling();
            var s = host.gameObject.AddComponent<Wp15StoryIntro>(); s.cards = cards ?? new Wp15StoryCard[0]; s.done = onDone; s.accent = accent; s.root = host;
            s.group = Wp15Ui.Group(host);
            var bg = Wp15Ui.Image("Background", host, null, T.ink0, true); Wp15Ui.Fill(bg.rectTransform); bg.transform.SetAsFirstSibling();
            // 24 Dec: the key arts are plain textures (Load<Sprite> returned null, so the cards had an empty dark back); cover-fit, never stretched
            var key = !string.IsNullOrEmpty(keyArtResource) ? Resources.Load<Texture2D>(keyArtResource) : null;
            var artImg = Wp15CoverImage.Create(host, key, "Key art"); artImg.image.color = key ? new Color(.42f, .42f, .47f, 1f) : T.ink1;
            s.art = (RectTransform)artImg.transform;
            var fade = Wp15Ui.Fade(host, false, 520, .9f); artImg.transform.SetSiblingIndex(1); fade.transform.SetSiblingIndex(2);
            var glow = Wp15Ui.Image("Glow", safe, Wp15Anchor.BottomLeft, 120, 40, 820, 900, Wp15Atlas.Get("glow"), T.Accent(accent) * new Color(1, 1, 1, .45f));
            glow.transform.SetParent(host, false); glow.transform.SetSiblingIndex(3);   // under the letterbox bars
            // 24 Dec developer: no characters in the UI. The speaker is shown as a big 3D emblem (police helmet / crew crest).
            var por = Wp15Ui.Image("Portrait", safe, Wp15Anchor.BottomLeft, 220, 160, 760, 760, Wp15Atlas.Icon(accent == Wp15Accent.Police ? "helmet" : "crest"), Color.white);
            { var sh = por.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .6f); sh.effectDistance = new Vector2(0, -30); }
            por.preserveAspect = true; s.portrait = por.rectTransform;
            // Wp15Ui positions grow inward from the anchor, so every offset here is positive (24 Dec: negatives pushed the text up over itself and the buttons off screen)
            var tb = Wp15Ui.Rect("Text", safe, Wp15Anchor.Right, 100, 20, 1160, 560); s.textBlock = tb; s.textGroup = Wp15Ui.Group(tb);
            Wp15Ui.Text(tb, speaker, Wp15Anchor.TopLeft, 0, 76, 1160, 96, 92, T.Accent(accent), true);
            Wp15Ui.Text(tb, role, Wp15Anchor.TopLeft, 0, 184, 1160, 44, 34, T.textMuted, true);
            s.line = Wp15Ui.Text(tb, "", Wp15Anchor.TopLeft, 0, 260, 1100, 220, 52, T.text, false, TextAlignmentOptions.TopLeft);
            s.line.textWrappingMode = TextWrappingModes.Normal;
            s.typer = Wp15TypedText.On(s.line);
            // Letterbox bars (cinema feel): slide in from outside.
            var top = Wp15Ui.Image("Bar top", host, Wp15Anchor.Top, 0, 0, 4000, 110, null, Color.black); var bottom = Wp15Ui.Image("Bar bottom", host, Wp15Anchor.Bottom, 0, 0, 4000, 110, null, Color.black);
            Wp15Motion.SlideIn(top.rectTransform, new Vector2(0, 110), 0f, .25f); Wp15Motion.SlideIn(bottom.rectTransform, new Vector2(0, -110), 0f, .25f); safe.SetAsLastSibling();
            // Controls.
            var dotsRow = Wp15Ui.Rect("Dots", safe, Wp15Anchor.BottomRight, 440, 190, 160, 14); Wp15Ui.Row(dotsRow, 10, TextAnchor.MiddleRight);
            s.dots = new Image[s.cards.Length];
            for (int i = 0; i < s.dots.Length; i++) { s.dots[i] = Wp15Ui.Image("Dot" + i, dotsRow, Wp15Atlas.Get("pill"), T.steel); Wp15Ui.Size(s.dots[i], 40, 10); }
            var next = Wp15Ui.Button(safe, "Next", "play", accent, Wp15ButtonSize.Large, Wp15Anchor.BottomRight, 100, 140, 300);
            next.Clicked += s.Advance;
            var skip = Wp15Ui.Button(safe, "Skip intro", null, Wp15Accent.Steel, Wp15ButtonSize.Small, Wp15Anchor.TopRight, 100, 140, 260);
            skip.Clicked += () => s.Close();
            // Tap anywhere = finish the line / next card.
            var tap = bg.gameObject.AddComponent<Button>(); tap.transition = Selectable.Transition.None; tap.onClick.AddListener(s.Advance);
            Showing = true; Wp15Motion.FadeTo(s.group, 0f, 1f, .3f);
            s.Advance();
            return s;
        }

        void Advance()
        {
            if (closing) return;
            if (typer.Typing) { typer.Finish(); return; }
            index++;
            if (index >= cards.Length) { Close(); return; }
            var T = Wp15Theme.Current;
            if (chapterTag) Destroy(chapterTag.gameObject);
            chapterTag = Wp15Ui.Tag(textBlock, cards[index].chapter ?? "", T.Accent(accent), T.OnAccent(accent), Wp15Anchor.TopLeft, 0, 0, 52, 30);
            for (int i = 0; i < dots.Length; i++) dots[i].color = i == index ? T.text : i < index ? T.Accent(accent) : T.steel;
            Wp15Motion.FadeTo(textGroup, 0f, 1f, .3f);
            Wp15Motion.SlideIn(textBlock, new Vector2(80, 0), 0f, .3f);
            if (index == 0) { Wp15Motion.SlideIn(portrait, new Vector2(0, -60), .05f, .35f); Wp15Motion.ScaleTo(art, 1f, 6f); art.localScale = Vector3.one * 1.06f; }
            else Wp15Motion.Punch(portrait, 1.03f);
            typer.Play("\u201C" + cards[index].line + "\u201D");
        }

        void Close()
        {
            if (closing) return; closing = true; typer.Finish();
            Wp15Motion.FadeTo(group, 1f, 0f, .25f);
            Destroy(root.gameObject, .3f);
            Showing = false;
            var d = done; done = null; d?.Invoke();
        }

        void OnDestroy() { if (!closing) { Showing = false; var d = done; done = null; d?.Invoke(); } }
    }
}
