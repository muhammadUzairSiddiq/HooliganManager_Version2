using System;
using TMPro;
using UnityEngine;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// Voice-like typed line: reveals a TMP text with maxVisibleCharacters (no per-frame allocation),
    /// plays the existing UI press sfx as a soft tick every few letters, pauses briefly on punctuation.
    /// Finish() shows the whole line at once (tap to skip). Honours GameFeedback.ReducedMotion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Wp15TypedText : MonoBehaviour
    {
        public float CharsPerSecond = 38f;
        public int TickEvery = 2;
        public bool Sound = true;
        public bool Typing { get; private set; }
        public event Action Completed;

        TextMeshProUGUI label; float shown; int total, lastTick; float hold;

        public static Wp15TypedText On(TextMeshProUGUI t)
        {
            var w = t.GetComponent<Wp15TypedText>() ?? t.gameObject.AddComponent<Wp15TypedText>();
            w.label = t; return w;
        }

        public void Play(string text)
        {
            if (!label) label = GetComponent<TextMeshProUGUI>();
            label.text = text ?? ""; label.ForceMeshUpdate();
            total = label.textInfo.characterCount; shown = 0; lastTick = 0; hold = 0;
            if (GameFeedback.ReducedMotion || total == 0) { Finish(); return; }
            label.maxVisibleCharacters = 0; Typing = true; enabled = true;
        }

        public void Finish()
        {
            if (!label) return;
            label.maxVisibleCharacters = 99999; bool was = Typing; Typing = false; enabled = false;
            if (was || total == 0) Completed?.Invoke();
        }

        void Update()
        {
            if (!Typing) { enabled = false; return; }
            if (hold > 0) { hold -= Time.unscaledDeltaTime; return; }
            shown += CharsPerSecond * Time.unscaledDeltaTime;
            int n = Mathf.Min(total, Mathf.FloorToInt(shown));
            if (n != label.maxVisibleCharacters)
            {
                label.maxVisibleCharacters = n;
                if (n > 0)
                {
                    char c = label.textInfo.characterInfo[n - 1].character;
                    if (c == '.' || c == ',' || c == '!' || c == '?' || c == ':') hold = c == ',' ? .08f : .18f;
                    if (Sound && !char.IsWhiteSpace(c) && n - lastTick >= TickEvery) { lastTick = n; GameFeedback.Emit(GameFeedbackEvent.UiPress); }
                }
            }
            if (n >= total) Finish();
        }
    }
}
