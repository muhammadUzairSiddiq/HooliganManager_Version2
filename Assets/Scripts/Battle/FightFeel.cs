using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fight readability + feel, all in SCREEN SPACE (one overlay canvas, no 3D world text): impact flash and sparks at the hit, a small
/// rising damage number above the unit, a red edge vignette when our crew is hit, a 40 ms hit-stop on a heavy blow and the
/// morale-break flash (crew icon blinks above the group, then the group runs). Everything is pooled and driven by one Update, no
/// per-effect coroutines or allocations in play. Client rule: the fight is understood through action, so the numbers stay small.
/// </summary>
public sealed class FightFeel : MonoBehaviour
{
    static FightFeel instance;
    public const float HitStopSeconds = .04f;
    static FightFeel Ensure()
    {
        if (instance) return instance;
        if (!Application.isPlaying) return null;
        var go = new GameObject("Fight Feel"); DontDestroyOnLoad(go);
        instance = go.AddComponent<FightFeel>(); instance.Build();
        return instance;
    }

    // ── events for SFX / other feedback (ui-juice-lane subscribes) ────────
    /// <summary>A blow landed. (world point, fraction of victim max hp, heavy, onCrew = our side was hit)</summary>
    public static event System.Action<Vector3, float, bool, bool> OnHit;
    /// <summary>A unit was knocked down. (world point, onCrew)</summary>
    public static event System.Action<Vector3, bool> OnKnockdown;
    /// <summary>A group broke and runs. (world point) Once per group burst.</summary>
    public static event System.Action<Vector3> OnRout;
    static void Raise<T1, T2, T3, T4>(System.Action<T1, T2, T3, T4> a, T1 p1, T2 p2, T3 p3, T4 p4) { try { a?.Invoke(p1, p2, p3, p4); } catch (System.Exception e) { Debug.LogException(e); } }

    /// <summary>The unit goes down (knockdown anim). Fires OnKnockdown, medium haptic when it is our crew.</summary>
    public static void Knockdown(Vector3 worldPoint, bool onCrew)
    {
        try { OnKnockdown?.Invoke(worldPoint, onCrew); } catch (System.Exception e) { Debug.LogException(e); }
        if (onCrew) HooliganManager.Haptics.Medium();
    }

    // ── public entry points ────────────────────────────────────────────────
    /// <summary>A blow landed: <paramref name="lost"/> hp taken, <paramref name="fraction"/> of the victim's max hp, onCrew = our side was hit.</summary>
    public static void Hit(Vector3 worldPoint, float lost, float fraction, bool heavy, bool onCrew, int unitId)
    {
        if (lost <= 0f) return;
        var f = Ensure(); if (!f) return;
        Raise(OnHit, worldPoint, fraction, heavy, onCrew);
        if (onCrew && !heavy) HooliganManager.Haptics.Light(); else if (onCrew) HooliganManager.Haptics.Medium();
        f.DoHit(worldPoint, lost, fraction, heavy, onCrew, unitId);
    }

    /// <summary>The group broke: its crew icon blinks above <paramref name="anchor"/>. Returns the seconds the run animation waits.</summary>
    public static float MoraleBreak(Vector3 worldPoint)
    {
        var f = Ensure(); if (!f) return 0f;
        if (Time.time - f.lastMoraleAt < 1.2f) return MoraleFlashSeconds;     // one icon per group burst, every member still waits
        f.lastMoraleAt = Time.time; f.OnMorale(worldPoint);
        try { OnRout?.Invoke(worldPoint); } catch (System.Exception e) { Debug.LogException(e); }
        return MoraleFlashSeconds;
    }
    public const float MoraleFlashSeconds = .55f;

    // ── internals ──────────────────────────────────────────────────────────
    sealed class Fx { public RectTransform rt; public Image img; public TextMeshProUGUI text; public float t, life, vx, vy, from, to; public bool live; public int kind; }
    const int Pool = 40;
    RectTransform root; Image vignette; Sprite dot, bar, ring, crewIcon;
    readonly List<Fx> fx = new List<Fx>();
    float vigAlpha, lastHitStop = -9f, lastMoraleAt = -9f; bool stopping;
    readonly Dictionary<int, float> lastTick = new Dictionary<int, float>();

    void Build()
    {
        var canvasGo = new GameObject("Fight Feel Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 9000;   // under the HUD edge buttons, over the world
        var scaler = canvasGo.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 24 Dec: one 16:9 rule
        root = canvasGo.GetComponent<RectTransform>();
        dot = MakeDot(); bar = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f));
        ring = MakeRing(); crewIcon = FindCrewIcon();
        var vg = new GameObject("Vignette", typeof(RectTransform), typeof(Image)); vg.transform.SetParent(root, false);
        vignette = vg.GetComponent<Image>(); vignette.sprite = MakeVignette(); vignette.color = new Color(.85f, .02f, .03f, 0f); vignette.raycastTarget = false;
        var r = vg.GetComponent<RectTransform>(); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        for (int i = 0; i < Pool; i++)
        {
            var g = new GameObject("fx", typeof(RectTransform), typeof(Image)); g.transform.SetParent(root, false);
            var img = g.GetComponent<Image>(); img.raycastTarget = false; g.SetActive(false);
            fx.Add(new Fx { rt = g.GetComponent<RectTransform>(), img = img });
        }
        for (int i = 0; i < 12; i++)
        {
            var g = new GameObject("tick", typeof(RectTransform), typeof(TextMeshProUGUI)); g.transform.SetParent(root, false);
            var t = g.GetComponent<TextMeshProUGUI>(); if (HooliganManager.UIKit.Wp15.Wp15Fonts.Display) t.font = HooliganManager.UIKit.Wp15.Wp15Fonts.Display; t.raycastTarget = false; t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold; t.outlineWidth = .25f; t.outlineColor = new Color32(0, 0, 0, 255);
            g.SetActive(false);
            fx.Add(new Fx { rt = g.GetComponent<RectTransform>(), text = t, kind = 1 });
        }
    }

    static Sprite FindCrewIcon()
    {
        try { return HooliganManager.UIKit.Wp15.Wp15Atlas.Get("icon_crew"); } catch { return null; }
    }

    static Sprite MakeDot()
    {
        const int n = 48; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d * .3f))); }
        tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
    }
    static Sprite MakeRing()
    {
        const int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - Mathf.Abs(d - .78f) * 7f))); }
        tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
    }
    static Sprite MakeVignette()
    {
        const int n = 128; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = (x / (n - 1f) - .5f) * 2f, dy = (y / (n - 1f) - .5f) * 2f; float d = Mathf.Sqrt(dx * dx * .85f + dy * dy);
            tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.8f, 1.3f, d))));
        }
        tex.Apply(); return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
    }

    Fx Take(int kind)
    {
        foreach (var f in fx) if (!f.live && f.kind == kind) return f;
        return null;
    }

    bool ToLocal(Vector3 world, out Vector2 local)
    {
        local = default; var cam = Camera.main; if (!cam) return false;
        var sp = cam.WorldToScreenPoint(world); if (sp.z <= 0f) return false;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out local);
    }

    static bool Reduced => HooliganManager.UIKit.Wp15.Wp15Motion.Reduced;

    void Show(Fx f, Vector2 at, Sprite sprite, Color c, Vector2 size, float life, float from, float to, float vx = 0, float vy = 0, float rot = 0)
    {
        f.live = true; f.t = 0; f.life = life; f.from = from; f.to = to; f.vx = vx; f.vy = vy;
        f.img.sprite = sprite; f.img.color = c; f.rt.sizeDelta = size; f.rt.anchoredPosition = at; f.rt.localEulerAngles = new Vector3(0, 0, rot); f.rt.localScale = Vector3.one * from;
        f.rt.gameObject.SetActive(true);
    }

    void DoHit(Vector3 world, float lost, float fraction, bool heavy, bool onCrew, int unitId)
    {
        if (ToLocal(world + Vector3.up * 1.1f, out var p))
        {
            // impact flash: a bright disc that pops and fades in ~0.12 s
            var flash = Take(0); if (flash != null) Show(flash, p, dot, onCrew ? new Color(1f, .55f, .45f, .95f) : new Color(1f, .96f, .75f, .95f), Vector2.one * (heavy ? 170f : 105f), .12f, .4f, 1.25f);
            if (heavy) { var r = Take(0); if (r != null) Show(r, p, ring, new Color(1, 1, 1, .8f), Vector2.one * 150f, .2f, .5f, 1.7f); }
            // sparks: short bright streaks flying outwards (3 light, 6 heavy)
            int n = heavy ? 6 : 3; float a0 = Random.value * 360f;
            for (int i = 0; i < n; i++)
            {
                var s = Take(0); if (s == null) break;
                float ang = a0 + i * (360f / n) + Random.Range(-18f, 18f); var dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                Show(s, p, bar, new Color(1f, .9f, .45f, 1f), new Vector2(heavy ? 34f : 24f, 5f), .2f, 1f, .6f, dir.x * (heavy ? 520f : 380f), dir.y * (heavy ? 520f : 380f), ang);
            }
            // damage tick: small number above the unit, rises and fades; one per unit per 0.15 s
            if (!lastTick.TryGetValue(unitId, out var last) || Time.time - last > .15f)
            {
                lastTick[unitId] = Time.time; if (lastTick.Count > 64) lastTick.Clear();
                var t = Take(1);
                if (t != null && ToLocal(world + Vector3.up * 2.3f, out var up))
                {
                    t.live = true; t.t = 0; t.life = .65f; t.vx = Random.Range(-18f, 18f); t.vy = 70f; t.from = 1f; t.to = 1f;
                    t.text.text = Mathf.Max(1, Mathf.RoundToInt(lost)).ToString(); t.text.fontSize = heavy ? 46 : 32;
                    t.text.color = onCrew ? new Color(1f, .35f, .3f, 1f) : new Color(1f, .95f, .8f, 1f);
                    t.rt.sizeDelta = new Vector2(160, 70); t.rt.anchoredPosition = up; t.rt.localScale = Vector3.one * (heavy ? 1.15f : 1f);
                    t.rt.gameObject.SetActive(true);
                }
            }
        }
        if (onCrew)
        {
            float add = Mathf.Clamp(.01f + fraction * .2f, .01f, .045f); if (Reduced) add = Mathf.Min(add, .025f);   // 25 Dec: a hint at the edge, never a red screen
            vigAlpha = Mathf.Max(vigAlpha, add);
        }
        if (heavy) HitStop();
    }

    void HitStop()
    {
        if (stopping || Time.timeScale <= 0f || Time.unscaledTime - lastHitStop < .3f) return;   // never while paused; heavy blows closer than 0.3 s apart do not chain freezes
        lastHitStop = Time.unscaledTime; StartCoroutine(Freeze());
    }
    IEnumerator Freeze()
    {
        stopping = true; float before = Time.timeScale, set = .02f;
        Time.timeScale = set;
        yield return new WaitForSecondsRealtime(HitStopSeconds);
        if (Mathf.Approximately(Time.timeScale, set)) Time.timeScale = before;   // someone else changed the scale meanwhile: leave theirs
        stopping = false;
    }

    void OnMorale(Vector3 world)
    {
        if (!ToLocal(world + Vector3.up * 2.9f, out var p)) return;
        var f = Take(0); if (f == null) return;
        Show(f, p, crewIcon ? crewIcon : ring, new Color(1f, .85f, .2f, 1f), Vector2.one * 120f, MoraleFlashSeconds, 1f, 1f);
        f.kind = 0; f.vy = float.NaN;           // NaN marks the blinking morale icon
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (vigAlpha > 0f)
        {
            vigAlpha = Mathf.Max(0f, vigAlpha - dt * .9f);
            var c = vignette.color; c.a = vigAlpha; vignette.color = c;
        }
        foreach (var f in fx)
        {
            if (!f.live) continue;
            f.t += dt; float k = f.t / f.life;
            if (k >= 1f) { f.live = false; f.rt.gameObject.SetActive(false); continue; }
            if (f.text != null)
            {
                f.rt.anchoredPosition += new Vector2(f.vx, f.vy) * dt;
                var c = f.text.color; c.a = 1f - Mathf.Clamp01((k - .45f) / .55f); f.text.color = c;
                continue;
            }
            if (float.IsNaN(f.vy)) { var mc = f.img.color; mc.a = Mathf.Sin(f.t * 28f) > 0 ? 1f : .15f; f.img.color = mc; if (k > .98f) f.vy = 0; continue; }   // morale icon blinks
            f.rt.localScale = Vector3.one * Mathf.Lerp(f.from, f.to, 1f - (1f - k) * (1f - k));
            f.rt.anchoredPosition += new Vector2(f.vx, f.vy) * dt;
            var col = f.img.color; col.a = 1f - k; f.img.color = col;
        }
    }
}
