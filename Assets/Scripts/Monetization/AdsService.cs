using System;
using System.Collections;
using HooliganManager.Frontend;
using UnityEngine;

/// <summary>
/// AppLovin MAX ads: rewarded, interstitial and an optional banner. The real SDK code is compiled only with the
/// APPLOVIN_MAX scripting define (set it after importing the MAX Unity plugin). Without it, in the editor and on any
/// build lacking the SDK, ads are SIMULATED: they finish after MonetizationConfig.simulatedAdSeconds and rewarded
/// ads report success, so the whole reward flow is testable.
/// Remove Ads (IAP, persisted in the save and mirrored in PlayerPrefs) suppresses interstitials and banners, never rewarded ads.
/// The GDPR choice is passed to MAX before initialisation (SetHasUserConsent / SetDoNotSell).
/// Runs alongside the legacy GameAdsService (AdMob); use one network per placement.
/// </summary>
public sealed class AdsService : MonoBehaviour
{
    static AdsService instance;
    public static AdsService Instance
    {
        get { if (!instance) instance = new GameObject("Ads Service (MAX)").AddComponent<AdsService>(); return instance; }
    }

    const string KeySessions = "HM.Ads.Sessions", KeyRemoveAds = "HM.Ads.RemoveAds";

    MonetizationConfig config;
    bool initialised, sessionCounted, rewardedBusy;
    float lastInterstitialAt = -9999f;
    int interstitialsThisSession;
    Action<bool> pendingRewarded;
    bool rewardEarned;

    public static event Action<string> StatusChanged;
    public string Status { get; private set; } = "Ads not initialised.";
    void SetStatus(string s) { Status = s; StatusChanged?.Invoke(s); }

    public bool Initialised => initialised;
    static bool Ios => Application.platform == RuntimePlatform.IPhonePlayer;

#if APPLOVIN_MAX
    public static bool UsingRealSdk => !Application.isEditor;
#else
    public static bool UsingRealSdk => false;
#endif

    /// <summary>True when the player owns Remove Ads (save flag or the persisted mirror).</summary>
    public static bool RemoveAds
    {
        get
        {
            if (GameManager.Data != null && GameManager.Data.RemoveAdsEntitlement) { if (PlayerPrefs.GetInt(KeyRemoveAds, 0) == 0) { PlayerPrefs.SetInt(KeyRemoveAds, 1); PlayerPrefs.Save(); } return true; }
            return PlayerPrefs.GetInt(KeyRemoveAds, 0) == 1;
        }
    }
    /// <summary>Call after a Remove Ads purchase or restore. IapService.Deliver sets the save flag; this mirrors it and hides the banner.</summary>
    public void SetRemoveAds(bool value)
    {
        PlayerPrefs.SetInt(KeyRemoveAds, value ? 1 : 0); PlayerPrefs.Save();
        if (value) HideBanner();
    }

    public int Sessions => PlayerPrefs.GetInt(KeySessions, 0);

    void Awake()
    {
        if (instance && instance != this) { Destroy(gameObject); return; }
        instance = this; DontDestroyOnLoad(gameObject);
        config = MonetizationConfig.Load();
    }

    // ── Init ────────────────────────────────────────────────────────────
    public void Initialize()
    {
        if (initialised) return;
        config = MonetizationConfig.Load();
        if (!sessionCounted) { sessionCounted = true; PlayerPrefs.SetInt(KeySessions, Sessions + 1); PlayerPrefs.Save(); }
        ApplyConsent();
#if APPLOVIN_MAX
        if (!Application.isEditor && !MonetizationConfig.IsPlaceholder(config.maxSdkKey))
        {
            InitMax();
            return;
        }
#endif
        initialised = true;
        SetStatus(UsingRealSdk ? "Ads waiting for real MAX keys (simulated)." : "SIMULATED ADS - no network.");
    }

    /// <summary>Pass the GDPR choice to MAX. Safe to call any time; before init it is applied during init.</summary>
    public void ApplyConsent()
    {
#if APPLOVIN_MAX
        MaxSdk.SetHasUserConsent(ConsentService.PersonalisedAds);
        MaxSdk.SetDoNotSell(!ConsentService.PersonalisedAds);
#endif
    }

    // ── Gates ───────────────────────────────────────────────────────────
    public bool InterstitialAllowed(out string why)
    {
        why = "";
        config = MonetizationConfig.Load();
        if (!config.interstitialsEnabled) { why = "interstitials-disabled"; return false; }   // client 9 Dec: rewarded ads only
        if (RemoveAds) { why = "remove-ads"; return false; }
        if (Sessions <= config.noAdsFirstSessions) { why = "grace-sessions"; return false; }
        if (interstitialsThisSession >= config.maxInterstitialsPerSession) { why = "session-cap"; return false; }
        if (Time.realtimeSinceStartup - lastInterstitialAt < config.minSecondsBetweenInterstitials) { why = "cooldown"; return false; }
        return true;
    }
    /// <summary>Client rule (9 Dec): no banner advertisements anywhere. Permanently false; the old bannerEnabled switch is ignored.</summary>
    public bool BannerAllowed => false;

    // ── Rewarded ────────────────────────────────────────────────────────
    public bool RewardedReady
    {
        get
        {
            if (rewardedBusy) return false;
#if APPLOVIN_MAX
            if (UsingRealSdk && initialised && realActive) return MaxSdk.IsRewardedAdReady(Units.rewarded);
#endif
            return true; // simulated ads are always ready
        }
    }

    /// <summary>Show a rewarded ad. onDone(true) only if the reward was earned. Never blocked by Remove Ads.</summary>
    public void ShowRewarded(string placement, Action<bool> onDone)
    {
        if (!initialised) Initialize();
        if (rewardedBusy || onDone == null) { onDone?.Invoke(false); return; }
        rewardedBusy = true; pendingRewarded = onDone; rewardEarned = false;
        StartCoroutine(RewardWatchdog(rewardEpoch));
#if APPLOVIN_MAX
        if (UsingRealSdk && realActive)
        {
            if (MaxSdk.IsRewardedAdReady(Units.rewarded)) { MaxSdk.ShowRewardedAd(Units.rewarded, placement); return; }
            FinishRewarded(false); return;
        }
#endif
        if (!Application.isEditor) { SetStatus("Ads are not available on this build (no MAX SDK or keys)."); FinishRewarded(false); return; }   // a device build never fakes a reward
        StartCoroutine(SimulateAd(() => FinishRewarded(true), placement));
    }

    /// <summary>Ends the one open rewarded attempt exactly once. A late or repeated SDK callback (hidden after the watchdog, a second
    /// display-failed) finds no open attempt and is ignored, so the reward can never be paid twice or pay a newer attempt.</summary>
    void FinishRewarded(bool earned)
    {
        if (!rewardedBusy) return;
        rewardedBusy = false; rewardEpoch++;
        var cb = pendingRewarded; pendingRewarded = null;
        try { cb?.Invoke(earned); }
        catch (Exception e) { Debug.LogWarning("[Ads] reward callback failed: " + e.Message); }
#if APPLOVIN_MAX
        if (realActive) MaxSdk.LoadRewardedAd(Units.rewarded);
#endif
    }

    int rewardEpoch;
    /// <summary>If the SDK never reports back (killed ad activity, lost callback) the attempt closes after 3 minutes with no reward and the button works again.</summary>
    IEnumerator RewardWatchdog(int epoch)
    {
        yield return new WaitForSecondsRealtime(180f);
        if (rewardedBusy && rewardEpoch == epoch) { SetStatus("Ad did not respond. Try again later."); FinishRewarded(false); }
    }

    // ── WP16 rewarded offers ────────────────────────────────────────────
    /// <summary>True only with the real MAX SDK initialised (APPLOVIN_MAX defined, real keys, not the editor).</summary>
    public bool RealRewardedActive
    {
        get
        {
#if APPLOVIN_MAX
            return UsingRealSdk && initialised && realActive;
#else
            return false;
#endif
        }
    }
    public bool RewardedBusy => rewardedBusy;
    /// <summary>The offers may reward only on a real MAX completion or on the labelled editor simulation. A device build without the SDK or
    /// with placeholder keys must never "complete" a simulated ad, so it reports false here (the generic simulation in ShowRewarded stays for old callers).</summary>
    public bool OfferRewardedAvailable => !rewardedBusy && (Application.isEditor || RealRewardedActive);
    /// <summary>Forced ad formats that Remove Ads would remove. False in the shipped configuration (rewarded only).</summary>
    public static bool ForcedAdsEnabled { get { var c = MonetizationConfig.Load(); return c.interstitialsEnabled || c.bannerEnabled; } }

    // ── Interstitial ────────────────────────────────────────────────────
    /// <summary>Show an interstitial at a natural break if every cap allows it. Returns true if one was shown.</summary>
    public bool TryShowInterstitial(string placement, Action onClosed = null)
    {
        if (!initialised) Initialize();
        if (!InterstitialAllowed(out string why)) { onClosed?.Invoke(); return false; }
#if APPLOVIN_MAX
        if (UsingRealSdk && realActive)
        {
            if (!MaxSdk.IsInterstitialReady(Units.interstitial)) { onClosed?.Invoke(); return false; }
            interstitialClosed = onClosed; MarkInterstitial(); MaxSdk.ShowInterstitial(Units.interstitial, placement); return true;
        }
#endif
        MarkInterstitial();
        StartCoroutine(SimulateAd(() => onClosed?.Invoke()));
        return true;
    }
    void MarkInterstitial() { lastInterstitialAt = Time.realtimeSinceStartup; interstitialsThisSession++; }

    // ── Banner ──────────────────────────────────────────────────────────
    public void ShowBanner()
    {
        if (!BannerAllowed) return;
#if APPLOVIN_MAX
        if (UsingRealSdk && realActive) MaxSdk.ShowBanner(Units.banner);
#endif
    }
    public void HideBanner()
    {
#if APPLOVIN_MAX
        if (UsingRealSdk && realActive) MaxSdk.HideBanner(Units.banner);
#endif
    }

    IEnumerator SimulateAd(Action done, string placement = "ad")
    {
        float seconds = Mathf.Max(0f, MonetizationConfig.Load().simulatedAdSeconds);
        SetStatus("SIMULATED AD...");
        if (Application.isPlaying) SimulatedAdOverlay.Show(placement, seconds);
        yield return new WaitForSecondsRealtime(seconds);
        SimulatedAdOverlay.Hide();
        SetStatus("Simulated ad finished.");
        done?.Invoke();
    }

#if APPLOVIN_MAX
    bool realActive;
    Action interstitialClosed;
    AdUnitIds Units => config.Units(Ios);

    void InitMax()
    {
        MaxSdkCallbacks.OnSdkInitializedEvent += cfg =>
        {
            initialised = true; realActive = true;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += (u, i) => { var c = interstitialClosed; interstitialClosed = null; MaxSdk.LoadInterstitial(Units.interstitial); c?.Invoke(); };
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += (u, e, i) => { var c = interstitialClosed; interstitialClosed = null; MaxSdk.LoadInterstitial(Units.interstitial); c?.Invoke(); };
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += (u, r, i) => rewardEarned = true;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += (u, i) => FinishRewarded(rewardEarned);
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += (u, e, i) => FinishRewarded(false);
            MaxSdk.LoadInterstitial(Units.interstitial);
            MaxSdk.LoadRewardedAd(Units.rewarded);
            if (BannerAllowed) { MaxSdk.CreateBanner(Units.banner, MaxSdk.BannerPosition.BottomCenter); MaxSdk.SetBannerBackgroundColor(Units.banner, Color.black); }
            SetStatus("MAX ready.");
            if (config.showMediationDebugger) MaxSdk.ShowMediationDebugger();
        };
        ApplyConsent();                 // consent first, then init
        MaxSdk.SetSdkKey(config.maxSdkKey);
        MaxSdk.InitializeSdk();
        SetStatus("MAX initialising...");
    }
#endif
}
