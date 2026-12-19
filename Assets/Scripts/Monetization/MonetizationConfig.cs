using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class IapProductIds
{
    [Tooltip("Internal product key. Must match IapCatalog / the shop (gems_small, remove_ads, ...).")] public string key;
    public string androidId = "REPLACE_ME_ANDROID_PRODUCT_ID";
    public string iosId = "REPLACE_ME_IOS_PRODUCT_ID";
    [Tooltip("True for the Remove Ads style non-consumable. The shop catalog decides what the product grants.")] public bool nonConsumable;
}

[Serializable]
public sealed class AdUnitIds
{
    public string banner = "REPLACE_ME_BANNER_AD_UNIT";
    public string interstitial = "REPLACE_ME_INTERSTITIAL_AD_UNIT";
    public string rewarded = "REPLACE_ME_REWARDED_AD_UNIT";
}

/// <summary>
/// The single place for every store and ad ID. Replace the REPLACE_ME_... strings once the developer supplies the real IDs.
/// Lives at Assets/Resources/Monetization/MonetizationConfig.asset. IapService reads product IDs from here;
/// AdsService reads the AppLovin MAX key, ad unit IDs and the frequency caps.
/// </summary>
[CreateAssetMenu(menuName = "Hooligan Manager/Monetization Config", fileName = "MonetizationConfig")]
public sealed class MonetizationConfig : ScriptableObject
{
    public const string ResourcePath = "Monetization/MonetizationConfig";

    [Header("IAP product IDs (match the shop catalogue)")]
    public List<IapProductIds> iapProducts = DefaultProducts();

    [Header("AppLovin MAX")]
    public string maxSdkKey = "REPLACE_ME_APPLOVIN_MAX_SDK_KEY";
    public AdUnitIds android = new AdUnitIds();
    public AdUnitIds ios = new AdUnitIds();
    public bool bannerEnabled = false;
    [Tooltip("Opens the MAX mediation debugger after init (test builds only).")] public bool showMediationDebugger = false;

    [Header("Ad frequency caps")]
    [Min(0)] public float minSecondsBetweenInterstitials = 120f;
    [Min(0)] public int maxInterstitialsPerSession = 6;
    [Tooltip("No interstitial or banner in the first N game sessions (rewarded ads are always allowed).")]
    [Min(0)] public int noAdsFirstSessions = 2;

    [Header("Editor / no-SDK simulated ads")]
    [Min(0)] public float simulatedAdSeconds = 1.5f;

    public static List<IapProductIds> DefaultProducts() => new List<IapProductIds>
    {
        new IapProductIds { key = "gems_small",  androidId = "REPLACE_ME_ANDROID_gems_small",  iosId = "REPLACE_ME_IOS_gems_small" },
        new IapProductIds { key = "gems_medium", androidId = "REPLACE_ME_ANDROID_gems_medium", iosId = "REPLACE_ME_IOS_gems_medium" },
        new IapProductIds { key = "gems_large",  androidId = "REPLACE_ME_ANDROID_gems_large",  iosId = "REPLACE_ME_IOS_gems_large" },
        new IapProductIds { key = "cash_pack",   androidId = "REPLACE_ME_ANDROID_cash_pack",   iosId = "REPLACE_ME_IOS_cash_pack" },
        new IapProductIds { key = "remove_ads",  androidId = "REPLACE_ME_ANDROID_remove_ads",  iosId = "REPLACE_ME_IOS_remove_ads", nonConsumable = true },
    };

    public string StoreId(string key, bool isIos)
    {
        var p = iapProducts?.FirstOrDefault(x => x != null && x.key == key);
        return p == null ? null : (isIos ? p.iosId : p.androidId);
    }

    public AdUnitIds Units(bool isIos) => isIos ? ios : android;
    public static bool IsPlaceholder(string id) => string.IsNullOrWhiteSpace(id) || id.StartsWith("REPLACE_ME", StringComparison.Ordinal);

    static MonetizationConfig cached;
    public static MonetizationConfig Load()
    {
        if (cached) return cached;
        cached = Resources.Load<MonetizationConfig>(ResourcePath);
        if (!cached) cached = CreateInstance<MonetizationConfig>(); // in-memory placeholders when the asset is missing
        return cached;
    }
}
