using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class IapProductIds
{
    [Tooltip("Internal product key. Must match IapCatalog / the shop (gems_small, remove_ads, ...).")] public string key;
    public string androidId = "";
    public string iosId = "";
    [Tooltip("True for the Remove Ads style non-consumable. The shop catalog decides what the product grants.")] public bool nonConsumable;
}

[Serializable]
public sealed class AdUnitIds
{
    public string banner = "";
    public string interstitial = "";
    public string rewarded = "";
}

/// <summary>
/// The single place for every external ID: PlayFab title, the 16 store product IDs, the MAX SDK key and the ad units.
/// All are EMPTY in the repo (never commit real IDs). Empty = the editor simulates ads and purchases, a device build disables the feature.
/// Lives at Assets/Resources/Monetization/MonetizationConfig.asset. IapService reads product IDs from here;
/// AdsService reads the AppLovin MAX key, ad unit IDs and the frequency caps.
/// </summary>
[CreateAssetMenu(menuName = "Hooligan Manager/Monetization Config", fileName = "MonetizationConfig")]
public sealed class MonetizationConfig : ScriptableObject
{
    public const string ResourcePath = "Monetization/MonetizationConfig";

    [Header("PlayFab (login + cloud save). Empty = offline guest play")]
    [Tooltip("PlayFab Title ID from the PlayFab Game Manager. Leave EMPTY in the repo; the developer fills it locally / in the build config.")]
    public string playFabTitleId = "";

    [Header("IAP product IDs (match the shop catalogue)")]
    public List<IapProductIds> iapProducts = DefaultProducts();

    [Header("AppLovin MAX")]
    public string maxSdkKey = "";
    public AdUnitIds android = new AdUnitIds();
    public AdUnitIds ios = new AdUnitIds();
    public bool bannerEnabled = false;
    [Tooltip("Opens the MAX mediation debugger after init (test builds only).")] public bool showMediationDebugger = false;

    [Header("Ad frequency caps")]
    [Tooltip("Client rule: rewarded ads only. Keep false; interstitials never show while false, and the No Interruptions product stays hidden.")]
    public bool interstitialsEnabled = false;
    [Min(0)] public float minSecondsBetweenInterstitials = 120f;
    [Min(0)] public int maxInterstitialsPerSession = 6;
    [Tooltip("No interstitial or banner in the first N game sessions (rewarded ads are always allowed).")]
    [Min(0)] public int noAdsFirstSessions = 2;

    [Header("Editor / no-SDK simulated ads")]
    [Min(0)] public float simulatedAdSeconds = 3f;

    /// <summary>Product keys of the WP16 catalogue (IapCatalog defaults). The developer replaces every REPLACE_ME id with the store id.</summary>
    public static readonly string[] CatalogueKeys =
    {
        "gems_small", "gems_medium", "gems_large", "gems_huge", "gems_vault", "cash_small", "cash_pack", "cash_large", "supplies_pack", "intel_pack",
        "starter_bundle", "limited_weekend", "remove_ads", "cos_outfit_ultras", "cos_outfit_casuals", "cos_banner_pack",
    };
    static readonly string[] NonConsumableKeys = { "remove_ads", "cos_outfit_ultras", "cos_outfit_casuals", "cos_banner_pack" };

    public static List<IapProductIds> DefaultProducts() => CatalogueKeys.Select(k => new IapProductIds
    {
        key = k, androidId = "", iosId = "", nonConsumable = NonConsumableKeys.Contains(k),
    }).ToList();

    public string StoreId(string key, bool isIos)
    {
        var p = iapProducts?.FirstOrDefault(x => x != null && x.key == key);
        return p == null ? null : (isIos ? p.iosId : p.androidId);
    }

    public AdUnitIds Units(bool isIos) => isIos ? ios : android;
    public static bool IsPlaceholder(string id) => string.IsNullOrWhiteSpace(id) || id.StartsWith("REPLACE_ME", StringComparison.Ordinal) || id.Contains(".REPLACE_ME.") || id.Contains("com.placeholder");

    static MonetizationConfig cached;
    public static MonetizationConfig Load()
    {
        if (cached) return cached;
        cached = Resources.Load<MonetizationConfig>(ResourcePath);
        if (!cached) cached = CreateInstance<MonetizationConfig>(); // in-memory placeholders when the asset is missing
        // WP16: keys missing from an older asset are added in memory with placeholder ids (a copy: the asset on disk is not touched)
        if (cached.iapProducts == null) cached.iapProducts = DefaultProducts();
        var missing = CatalogueKeys.Where(k => !cached.iapProducts.Any(p => p != null && p.key == k)).ToList();
        if (missing.Count > 0)
        {
            cached = Instantiate(cached);
            cached.iapProducts = new List<IapProductIds>(cached.iapProducts);
            foreach (var d in DefaultProducts()) if (missing.Contains(d.key)) cached.iapProducts.Add(d);
        }
        return cached;
    }
}
