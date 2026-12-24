using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Professional faded scene transitions with a loading bar.
///
/// Every scene change routes through <see cref="Transition"/>: the screen fades
/// to a themed loading overlay, the target scene loads asynchronously with a real
/// progress bar, then the overlay fades away. Built entirely at runtime and kept
/// alive across scenes (DontDestroyOnLoad), so no scene wiring is required.
///
/// For the battle scene the overlay is held until <see cref="NotifyBattleReady"/>
/// is called (after the additive map finishes loading), so players never see a
/// half-loaded map — it hands straight off to the pre-battle cutscene.
/// </summary>
public class SceneTransitionManager : MonoBehaviour
{
    private static SceneTransitionManager _instance;
    public static SceneTransitionManager Instance
    {
        get
        {
            if (_instance == null) Bootstrap();
            return _instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;
        var go = new GameObject("SceneTransitionManager");
        _instance = go.AddComponent<SceneTransitionManager>();
        DontDestroyOnLoad(go);
        _instance.BuildOverlay();
    }

    // ── Tunables ───────────────────────────────────────────────────────────
    private const float FadeDuration   = 0.35f;
    private const float MinShowSeconds = 0.8f;

    // ── UI ─────────────────────────────────────────────────────────────────
    private CanvasGroup _group;
    private Image _barFill;
    private Image _backgroundImage;
    private Image _backgroundBlackout;
    private bool _artFading;
    private TextMeshProUGUI _percentLabel;
    private TextMeshProUGUI _titleLabel;
    private TextMeshProUGUI _subtitleLabel;
    private Sprite[] _loadingArt;
    private int _artIndex;
    private float _nextArtSwap;

    private bool _battleHold;
    private bool _battleReady;
    private bool _transitioning;

    private string _pendingTitle;
    private string _pendingSubtitle;

    private static readonly string[] LoadingTips =
    {
        "Keep your firm tight — lone lads get picked off.",
        "The longer you scrap, the hotter the police get.",
        "Bung the coppers a few quid to make them walk away.",
        "Take the turf, take the cash. Hold the streets.",
        "Recruit on the road to keep your numbers up.",
        "Bigger rivals, bigger reputation. Pick your fights.",
    };

    // ── Public API ───────────────────────────────────────────────────────
    /// <summary>Fade out, load the scene async with a progress bar, fade back in.</summary>
    public void Transition(string sceneName) => Transition(sceneName, null, null);

    /// <summary>Themed transition with an optional title and subtitle/tip line.</summary>
    public void Transition(string sceneName, string title, string subtitle)
    {
        // No scene should inherit a pause or a callback/overlay owned by the scene
        // being left. This also prevents a delayed WASTED callback from firing in
        // the menu or in a freshly reloaded gameplay scene.
        Time.timeScale = 1f;
        ModalPresentation.ResetForSceneChange();
        GameplayOutcomePresentation.ResetForSceneChange();
        GamePopup.ResetForSceneChange();

        // Allow intentional reloads (Try Again) to interrupt a stuck/finished gate.
        if (_transitioning)
        {
            StopAllCoroutines();
            _transitioning = false;
            _artFading = false;
            _battleHold = false;
            _battleReady = false;
            if (_backgroundBlackout) _backgroundBlackout.color = new Color(0f, 0f, 0f, 0f);
        }
        _transitioning = true;
        GameAudio.Play("loading");
        bool isBattle = sceneName == GameManager.SCENE_BATTLE;
        _pendingTitle = string.IsNullOrEmpty(title) ? "LOADING" : title;
        _pendingSubtitle = string.IsNullOrEmpty(subtitle)
            ? LoadingTips[Random.Range(0, LoadingTips.Length)]
            : subtitle;
        StartCoroutine(TransitionRoutine(sceneName, isBattle));
    }

    /// <summary>Called by BattleManager once the map is loaded and the battle is ready.</summary>
    public void NotifyBattleReady() => _battleReady = true;
    /// <summary>True while a scene transition routine runs (the WP15 loading safety net waits for it).</summary>
    public static bool Busy => _instance && _instance._transitioning;
    HooliganManager.UIKit.Wp15.Wp15LoadingScreen _wp15;

    // ── Transition flow ──────────────────────────────────────────────────
    private IEnumerator TransitionRoutine(string sceneName, bool isBattle)
    {
        _battleHold  = isBattle;
        _battleReady = false;

        if (_titleLabel != null) _titleLabel.text = _pendingTitle ?? "LOADING";
        if (_subtitleLabel != null) _subtitleLabel.text = _pendingSubtitle ?? "";
        if (HooliganManager.UIKit.Wp15.Wp15HudBridge.Enabled) _wp15 = HooliganManager.UIKit.Wp15.Wp15LoadingScreen.OpenTransition(HooliganManager.NewCity.Police.PoliceMode.Active, _pendingTitle);   // 23 Dec HUD pass 2: WP15 loading (key art, tips) above the old overlay
        ShowLegacyArt(!_wp15);
        SwapLoadingArt(true);

        yield return Fade(1f);            // fade to loading overlay
        SetProgress(0f);

        float startTime = Time.unscaledTime;

        var op = SceneManager.LoadSceneAsync(HooliganManager.NewCity.NewCityHooliganEntry.Resolve(sceneName));   // 24 Dec: Hooligan matches skip the old city
        op.allowSceneActivation = false;
        bool city = sceneName == "NewCity_Persistent";   // loads its area after activation

        while (op.progress < 0.9f)
        {
            SwapLoadingArt(false);
            SetProgress(Mathf.Clamp01(op.progress / 0.9f) * (isBattle ? 0.7f : .95f));
            yield return null;
        }

        // Respect a minimum display time so the bar never just flashes.
        while (Time.unscaledTime - startTime < MinShowSeconds)
        {
            SwapLoadingArt(false);
            yield return null;
        }

        // 24 Dec: menus fill the bar before the scene switches, so the switch never stalls a moving bar. Battle / city scenes still load after it.
        if (_wp15 && !isBattle && !city) yield return HooliganManager.UIKit.Wp15.Wp15LoadingScreen.FinishBar();
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;
        if (city)
        {   // one loader for the scene and its first area (AreaLoader finishes the bar itself)
            float until = Time.unscaledTime + 5f;
            while (Time.unscaledTime < until && !(HooliganManager.NewCity.AreaLoader.Instance && (HooliganManager.NewCity.AreaLoader.Instance.IsLoading || HooliganManager.NewCity.AreaLoader.Instance.LoadsCompleted > 0))) yield return null;
            while (HooliganManager.NewCity.AreaLoader.Instance && HooliganManager.NewCity.AreaLoader.Instance.IsLoading) yield return null;
        }

        if (isBattle)
        {
            // Keep the overlay up until the additive map is ready; animate the
            // last stretch of the bar so it reads as "finishing loading the map".
            float t = 0.7f;
            while (_battleHold && !_battleReady)
            {
                SwapLoadingArt(false);
                t = Mathf.Min(0.97f, t + Time.unscaledDeltaTime * 0.15f);
                SetProgress(t);
                yield return null;
            }
        }

        if (!HooliganManager.ShaderWarmup.Done && HooliganManager.ShaderWarmup.Running) { if (_wp15) _wp15.SetStatus("Preparing effects"); yield return HooliganManager.ShaderWarmup.WaitUntilDone(3f); }   // 23 Dec: first fight/FX without shader hitches
        SetProgress(1f);
        if (_wp15) yield return HooliganManager.UIKit.Wp15.Wp15LoadingScreen.FinishBar();
        if (_wp15) { HooliganManager.UIKit.Wp15.Wp15LoadingScreen.CloseIfOpen(); _wp15 = null; }
        yield return Fade(0f);            // reveal the new scene
        HideOverlay();
        _transitioning = false;
    }

    /// <summary>24 Dec: under the WP15 loader the old overlay is only a plain dark cover (its old art, title and bar flashed when the loader faded).</summary>
    void ShowLegacyArt(bool on)
    {
        if (_backgroundImage) { _backgroundImage.enabled = on; }
        if (_backgroundBlackout) _backgroundBlackout.color = on ? new Color(0f, 0f, 0f, 0f) : new Color(.02f, .04f, .07f, 1f);
        if (_titleLabel) _titleLabel.enabled = on;
        if (_subtitleLabel) _subtitleLabel.enabled = on;
        if (_percentLabel) _percentLabel.enabled = on;
        if (_barFill) { _barFill.enabled = on; var bg = _barFill.transform.parent.GetComponent<Image>(); if (bg) bg.enabled = on; }
    }

    void HideOverlay()
    {
        if (_group != null)
        {
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
        }
        if (_titleLabel != null) _titleLabel.text = "";
        if (_subtitleLabel != null) _subtitleLabel.text = "";
        if (_percentLabel != null) _percentLabel.text = "";
        SetProgress(0f);
    }

    private IEnumerator Fade(float targetAlpha)
    {
        _group.blocksRaycasts = targetAlpha > 0.01f;
        float start = _group.alpha;
        float t = 0f;
        while (t < FadeDuration)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(start, targetAlpha, t / FadeDuration);
            yield return null;
        }
        _group.alpha = targetAlpha;
        _group.blocksRaycasts = targetAlpha > 0.01f;
    }

    private void SetProgress(float value01)
    {
        if (_barFill != null) _barFill.fillAmount = Mathf.Clamp01(value01);
        if (_wp15) _wp15.SetProgress(value01);
        if (_percentLabel != null) _percentLabel.text = Mathf.RoundToInt(Mathf.Clamp01(value01) * 100f) + "%";
    }

    // ── Overlay construction (runtime) ─────────────────────────────────────
    private void BuildOverlay()
    {
        var canvasGo = new GameObject("TransitionCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // above everything

        LandscapeUI.ConfigureLandscapeScaler(canvasGo.GetComponent<CanvasScaler>());

        _group = canvasGo.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        // Full-screen background
        var bg = NewImage("Background", canvasGo.transform);
        Stretch(bg.rectTransform);
        bg.color = Color.white;
        bg.preserveAspect = false;
        var cover = bg.gameObject.AddComponent<AspectRatioFitter>();
        cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        _backgroundImage = bg;
        var black = NewImage("BackgroundBlackout", canvasGo.transform);
        Stretch(black.rectTransform);
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;
        _backgroundBlackout = black;
        LoadLoadingArt();
        SwapLoadingArt(true);
        // 24 Dec fix: no WP15 loading screen here. This runs at game start (AfterSceneLoad bootstrap) and nothing closed it: Login -> menu stayed on "loading" forever. TransitionRoutine opens and closes it.
        var shade=NewImage("Readability",canvasGo.transform);
        Stretch(shade.rectTransform);shade.color=new Color(.02f,.04f,.07f,.3f);

        // Title — kept small so it never reads like a giant in-game banner if the overlay lingers.
        _titleLabel = NewText("Title", canvasGo.transform, "LOADING", 34f, FontStyles.Bold);
        var tr = _titleLabel.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = new Vector2(0f, -320f);
        tr.sizeDelta = new Vector2(900f, 48f);
        _titleLabel.color = new Color(0.92f, 0.94f, 1f, 1f);
        _titleLabel.alignment = TextAlignmentOptions.Center;

        // Progress bar background
        var barBg = NewImage("BarBg", canvasGo.transform);
        var bbr = barBg.rectTransform;
        bbr.anchorMin = bbr.anchorMax = new Vector2(0.5f, 0.5f);
        bbr.pivot = new Vector2(0.5f, 0.5f);
        bbr.anchoredPosition = new Vector2(0f, -350f);
        bbr.sizeDelta = new Vector2(1200f, 8f);
        barBg.color = new Color(1f, 1f, 1f, 0.10f);

        // Progress bar fill
        _barFill = NewImage("BarFill", barBg.transform);
        Stretch(_barFill.rectTransform);
        _barFill.type = Image.Type.Filled;
        _barFill.fillMethod = Image.FillMethod.Horizontal;
        _barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        _barFill.fillAmount = 0f;
        _barFill.color = LandscapeUI.Gold;

        // Percent label
        _percentLabel = NewText("Percent", canvasGo.transform, "0%", 26f, FontStyles.Normal);
        var pr = _percentLabel.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
        pr.pivot = new Vector2(0.5f, 0.5f);
        pr.anchoredPosition = new Vector2(0f, -391f);
        pr.sizeDelta = new Vector2(400f, 40f);
        _percentLabel.color = new Color(0.75f, 0.78f, 0.85f, 1f);
        _percentLabel.alignment = TextAlignmentOptions.Center;

        // Subtitle / rotating tip line, sits below the bar.
        _subtitleLabel = NewText("Subtitle", canvasGo.transform, "", 24f, FontStyles.Italic);
        var sr = _subtitleLabel.rectTransform;
        sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
        sr.pivot = new Vector2(0.5f, 0.5f);
        sr.anchoredPosition = new Vector2(0f, -455f);
        sr.sizeDelta = new Vector2(1300f, 40f);
        _subtitleLabel.color = new Color(0.62f, 0.66f, 0.74f, 1f);
        _subtitleLabel.alignment = TextAlignmentOptions.Center;
    }

    private void LoadLoadingArt()
    {
        var theme = LandscapeTheme.Current;
        _loadingArt = theme != null ? theme.presentationBackgrounds : null;
        _artIndex = _loadingArt != null && _loadingArt.Length > 0 ? Random.Range(0, _loadingArt.Length) : 0;
    }

    private void SwapLoadingArt(bool force)
    {
        if (_wp15 || _artFading || _backgroundImage == null || _loadingArt == null || _loadingArt.Length == 0) return;
        if (!force && Time.unscaledTime < _nextArtSwap) return;
        if (force)
        {
            ApplyLoadingArt(_loadingArt[_artIndex]);
            _nextArtSwap = Time.unscaledTime + Random.Range(3f, 6f);
            return;
        }
        StartCoroutine(FadeLoadingArt());
    }

    private IEnumerator FadeLoadingArt()
    {
        _artFading = true;
        _artIndex = (_artIndex + 1) % _loadingArt.Length;
        var next = _loadingArt[_artIndex];
        const float outTime = 0.62f;
        const float hold = 0.14f;
        const float inTime = 0.78f;
        if (_backgroundBlackout != null)
        {
            for (float t = 0f; t < outTime; t += Time.unscaledDeltaTime)
            {
                _backgroundBlackout.color = new Color(0f, 0f, 0f, EaseBlackout(t / outTime));
                yield return null;
            }
            _backgroundBlackout.color = Color.black;
        }
        ApplyLoadingArt(next);
        yield return new WaitForSecondsRealtime(hold);
        if (_backgroundBlackout != null)
        {
            for (float t = 0f; t < inTime; t += Time.unscaledDeltaTime)
            {
                _backgroundBlackout.color = new Color(0f, 0f, 0f, 1f - EaseBlackout(t / inTime));
                yield return null;
            }
            _backgroundBlackout.color = new Color(0f, 0f, 0f, 0f);
        }
        _nextArtSwap = Time.unscaledTime + Random.Range(3f, 6f);
        _artFading = false;
    }

    static float EaseBlackout(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    void ApplyLoadingArt(Sprite art)
    {
        if (!art || _backgroundImage == null) return;
        _backgroundImage.sprite = art;
        _backgroundImage.color = Color.white;
        var cover = _backgroundImage.GetComponent<AspectRatioFitter>();
        if (cover && art.rect.height > 1f) cover.aspectRatio = art.rect.width / art.rect.height;
    }

    private static Image NewImage(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        return go.GetComponent<Image>();
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
