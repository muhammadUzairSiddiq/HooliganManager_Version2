using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

public enum IapKind { CurrencyPack, ResourcePack, StarterBundle, LimitedOffer, NoAds, Cosmetic }

[Serializable]
public sealed class IapProduct
{
    [Tooltip("Internal key, also the Unity IAP product id.")] public string id = "gems_small";
    public string title = "HANDFUL OF GEMS";
    public string description = "";
    [Tooltip("Leave empty: real store ids live in MonetizationConfig only (never commit them).")]
    public string androidId = "";
    public string iosId = "";
    public bool consumable = true;
    [Min(0)] public int gems;
    [Min(0)] public int cash;
    public bool removeAds;
    // WP16 catalogue fields (additive; old assets load with 0 / false)
    [Min(0)] public int supplies;
    [Min(0)] public int intel;
    public IapKind kind = IapKind.CurrencyPack;
    [Tooltip("One per account: owned after the first delivery (store type stays consumable so a restore never repeats the currency).")] public bool oneTime;
    [Tooltip("Cosmetic ids unlocked by this product (ownership only; the look is applied by the UI).")] public string[] cosmetics;
    [Tooltip("Limited offer: only sold inside its saved time window (ShopService).")] public bool limited;
    public string fallbackPrice = "-";
    public string StoreId(bool ios)
    {
        // MonetizationConfig holds the real store ids; the catalog values are the fallback.
        var fromConfig = MonetizationConfig.Load().StoreId(id, ios);
        return string.IsNullOrWhiteSpace(fromConfig) ? (ios ? iosId : androidId) : fromConfig;
    }
}

/// <summary>Product catalog with placeholder IDs. Assets > Create > Hooligan Manager > IAP Catalog.</summary>
[CreateAssetMenu(menuName = "Hooligan Manager/IAP Catalog", fileName = "IapCatalog")]
public sealed class IapCatalog : ScriptableObject
{
    public const string ResourcePath = "Shop/IapCatalog";
    public List<IapProduct> products = Defaults();

    /// <summary>Raise with the defaults: an older catalogue asset is replaced in memory (its real store ids are kept). See WP16_Economy_Design.md section 8.</summary>
    public const int CurrentVersion = 2;
    [Tooltip("0 = asset predates WP16; defaults are used in memory.")] public int catalogVersion;

    static IapProduct P(string id, string title, string desc, string price, IapKind kind, int gems = 0, int cash = 0, int supplies = 0, int intel = 0,
        bool consumable = true, bool oneTime = false, bool limited = false, bool removeAds = false, params string[] cosmetics) =>
        new IapProduct
        {
            id = id, title = title, description = desc, fallbackPrice = price, kind = kind, gems = gems, cash = cash, supplies = supplies, intel = intel,
            consumable = consumable, oneTime = oneTime, limited = limited, removeAds = removeAds, cosmetics = cosmetics,
            androidId = "", iosId = "",
        };

    public static List<IapProduct> Defaults() => new List<IapProduct>
    {
        P("gems_small",  "HANDFUL OF GEMS", "50 gems",    "£0.99",  IapKind.CurrencyPack, gems: 50),
        P("gems_medium", "BAG OF GEMS",     "280 gems",   "£4.99",  IapKind.CurrencyPack, gems: 280),
        P("gems_large",  "CRATE OF GEMS",   "600 gems",   "£9.99",  IapKind.CurrencyPack, gems: 600),
        P("gems_huge",   "PALLET OF GEMS",  "1,400 gems", "£19.99", IapKind.CurrencyPack, gems: 1400),
        P("gems_vault",  "GEM VAULT",       "3,800 gems", "£49.99", IapKind.CurrencyPack, gems: 3800),
        P("cash_small",  "POCKET MONEY",    "£6,000 cash",  "£1.99",  IapKind.CurrencyPack, cash: 6000),
        P("cash_pack",   "FIRM CASH",       "£15,000 cash", "£4.99",  IapKind.CurrencyPack, cash: 15000),
        P("cash_large",  "WAR CHEST",       "£42,000 cash", "£12.99", IapKind.CurrencyPack, cash: 42000),
        P("supplies_pack", "SUPPLY CRATE",  "12 supplies",  "£1.99",  IapKind.ResourcePack, supplies: 12),
        P("intel_pack",    "INTEL FILE",    "12 intel",     "£1.99",  IapKind.ResourcePack, intel: 12),
        P("starter_bundle", "STARTER BUNDLE", "£15,000 + 150 gems + 5 supplies + 5 intel + scarf", "£4.99", IapKind.StarterBundle, gems: 150, cash: 15000, supplies: 5, intel: 5, oneTime: true, cosmetics: new[] { "cos_starter_scarf" }),
        P("limited_weekend", "MATCHDAY WEEKEND", "£12,000 + 60 gems + 3 supplies + 3 intel (48 h)", "£2.99", IapKind.LimitedOffer, gems: 60, cash: 12000, supplies: 3, intel: 3, limited: true),
        P("remove_ads",  "NO INTERRUPTIONS", "Removes forced ads for good", "£3.99", IapKind.NoAds, consumable: false, removeAds: true),
        P("cos_outfit_ultras",  "ULTRAS OUTFIT",  "Cosmetic outfit, no stat effect", "£2.99", IapKind.Cosmetic, consumable: false, oneTime: true, cosmetics: new[] { "cos_outfit_ultras" }),
        P("cos_outfit_casuals", "CASUALS OUTFIT", "Cosmetic outfit, no stat effect", "£2.99", IapKind.Cosmetic, consumable: false, oneTime: true, cosmetics: new[] { "cos_outfit_casuals" }),
        P("cos_banner_pack",    "BANNER PACK",    "Cosmetic banners, no stat effect", "£1.99", IapKind.Cosmetic, consumable: false, oneTime: true, cosmetics: new[] { "cos_banner_pack" }),
    };


    /// <summary>
    /// Client rule (Client_Messages_December_09 section 10, manager 22 Dec): real money buys only starter packs, money/resource packs,
    /// cosmetics and fair optional content. Recruit tokens, healing kits, speed-ups, heat reducers, lay-low, upgrades and any other
    /// strategic action are paid with in-game currency only (earned in play or via rewarded ads), never sold directly. This guard
    /// removes such a product from the catalogue even if an asset or a future edit adds one.
    /// </summary>
    static readonly string[] ForbiddenPaidWords = { "recruit", "heal", "medic", "speed", "skip", "heat", "laylow", "lay_low", "upgrade", "boost", "unit", "agent", "token" };
    public static bool IsAllowedPaidProduct(IapProduct p)
    {
        if (p == null || string.IsNullOrEmpty(p.id)) return false;
        string id = p.id.ToLowerInvariant();
        foreach (var w in ForbiddenPaidWords) if (id.Contains(w)) return false;
        return true;   // grants are limited to cash, gems, supplies, intel and cosmetic ids by IapProduct itself
    }
    static IapCatalog cached;
    public static IapCatalog Load()
    {
        if (cached) return cached;
        var asset = Resources.Load<IapCatalog>(ResourcePath);
        if (asset && asset.catalogVersion >= CurrentVersion) { asset.products?.RemoveAll(x => !IsAllowedPaidProduct(x)); return cached = asset; }
        // WP16: no asset, or one from before the new catalogue: defaults in memory (a copy, the asset on disk is never touched), keeping real store ids already set
        var fresh = asset ? Instantiate(asset) : CreateInstance<IapCatalog>();
        var old = asset?.products;
        fresh.products = Defaults();
        if (old != null) foreach (var p in fresh.products)
        {
            var o = old.FirstOrDefault(x => x != null && x.id == p.id); if (o == null) continue;
            if (!string.IsNullOrWhiteSpace(o.androidId) && !o.androidId.Contains("placeholder") && !o.androidId.Contains("REPLACE_ME")) p.androidId = o.androidId;
            if (!string.IsNullOrWhiteSpace(o.iosId) && !o.iosId.Contains("placeholder") && !o.iosId.Contains("REPLACE_ME")) p.iosId = o.iosId;
        }
        fresh.products.RemoveAll(x => !IsAllowedPaidProduct(x));
        fresh.catalogVersion = CurrentVersion;
        return cached = fresh;
    }
    public IapProduct Find(string id) => products?.FirstOrDefault(p => p != null && p.id == id);
}

/// <summary>
/// Unity IAP 5.x purchase service for the shop. Grants go through EconomyService and are idempotent per transaction:
/// "shop:{product}:{transaction}" is stored in PlayerData.FulfilledPurchaseTransactions in the same save as the grant.
/// In the editor (or when the store is unavailable) SimulatePurchase delivers locally so the shop is testable.
/// Only one store consumer should initialize in a build; this service ignores products that are not in its catalog,
/// and leaves them unconfirmed for the legacy GamePurchasesService.
/// </summary>
public sealed class IapService : MonoBehaviour
{
    static IapService instance;
    public static IapService Instance
    {
        get { if (!instance) instance = new GameObject("Shop IAP Service").AddComponent<IapService>(); return instance; }
    }
    public static event Action<string> StatusChanged;
    public static event Action<IapProduct> Delivered;
    /// <summary>The store reported a cancelled or failed purchase (text for a toast). Nothing was charged or granted.</summary>
    public static event Action<string> PurchaseFailed;
    public void NotifyPurchaseFailed(string text) { Status = text; PurchaseFailed?.Invoke(text); }
    bool waitingToRetry; float nextRetryAt;
    /// <summary>A paid order whose delivery had to wait (Police mode, full wallet, no save yet) is fetched again and delivered once it can be.</summary>
    void Update()
    {
        if (!waitingToRetry || !ready || store == null || Time.realtimeSinceStartup < nextRetryAt) return;
        nextRetryAt = Time.realtimeSinceStartup + 60f;
        if (PoliceCityMode.Active || GameManager.Data == null) return;
        waitingToRetry = false;
        try { store.FetchPurchases(); } catch (Exception e) { Status = "Store retry failed: " + e.Message; waitingToRetry = true; }
    }

    IapCatalog catalog;
    StoreController store;
    bool connecting, ready, bound;
    string status = "Store not connected.";
    public string Status { get => status; private set { status = value; StatusChanged?.Invoke(value); } }
    public bool Ready => ready;
    static bool Ios => Application.platform == RuntimePlatform.IPhonePlayer;
    public static bool RestoreVisible => Ios || Application.isEditor;   // iOS requires a Restore button; the editor shows it to test the flow
    public static bool UseSimulator => Application.isEditor || !Application.isMobilePlatform;

    void Awake()
    {
        if (instance && instance != this) { Destroy(gameObject); return; }
        instance = this; DontDestroyOnLoad(gameObject);
        catalog = IapCatalog.Load();
    }

    public IapCatalog Catalog => catalog ? catalog : (catalog = IapCatalog.Load());

    public async void Initialize()
    {
        if (UseSimulator) { Status = "SIMULATED STORE - no payment is taken."; return; }
        if (ready || connecting) return;
        if (!Catalog.products.Any(p => !MonetizationConfig.IsPlaceholder(p.StoreId(Ios)))) { Status = "Store product IDs are not set yet (MonetizationConfig)."; return; }
        connecting = true; Status = "Connecting to the store...";
        try
        {
            store ??= UnityIAPServices.StoreController();
            if (!bound)
            {
                bound = true;
                store.OnPurchasePending += OnPending;
                store.OnPurchaseFailed += o => NotifyPurchaseFailed("Purchase failed or cancelled. Nothing was charged or granted.");
                store.OnPurchaseDeferred += o => { Status = "Purchase is awaiting approval. It is delivered once the store confirms it."; waitingToRetry = true; };
                store.OnStoreDisconnected += f => { ready = connecting = false; Status = "Store unavailable."; };
                store.OnProductsFetchFailed += f => { ready = connecting = false; Status = "Products unavailable. Check the store product ids."; };
                store.OnProductsFetched += p => { connecting = false; ready = true; Status = "Store connected."; store.FetchPurchases(); };
                store.OnPurchasesFetched += OnPurchasesFetched;
            }
            await store.Connect();
            store.FetchProducts(Catalog.products.Where(p => !MonetizationConfig.IsPlaceholder(p.StoreId(Ios))).Select(p =>
                new ProductDefinition(p.id, p.StoreId(Ios), p.consumable ? ProductType.Consumable : ProductType.NonConsumable)).ToList());
        }
        catch (Exception e) { connecting = ready = false; Status = "Store connection failed: " + e.Message; }
    }

    public string PriceOf(IapProduct p)
    {
        if (UseSimulator) return "TEST · " + p.fallbackPrice;
        var fetched = store?.GetProducts()?.FirstOrDefault(x => x.definition.id == p.id);
        return ready && fetched != null && fetched.availableToPurchase ? fetched.metadata.localizedPriceString : "UNAVAILABLE";
    }

    public bool CanBuy(IapProduct p) => EconomyService.Ready && (UseSimulator || ready) && !(p.removeAds && Owned(p)) && !OwnedOneTime(p) && !PoliceCityMode.Active && IapCatalog.IsAllowedPaidProduct(p) && ShopService.IsSellable(p);
    public bool Owned(IapProduct p) => (p.removeAds && GameManager.Data?.RemoveAdsEntitlement == true) || OwnedOneTime(p);

    public bool Buy(string productId)
    {
        var p = Catalog.Find(productId);
        if (p == null || !CanBuy(p)) return false;
        if (UseSimulator) return Deliver(p, "sim-" + Guid.NewGuid().ToString("N"));
        var fetched = store?.GetProducts()?.FirstOrDefault(x => x.definition.id == productId && x.availableToPurchase);
        if (fetched == null) { Status = "This product is not available from the store."; return false; }
        try { store.PurchaseProduct(fetched); Status = "Waiting for the store..."; return true; }
        catch (Exception e) { Status = "Purchase could not start: " + e.Message; return false; }
    }

    /// <summary>iOS: ask the store for owned non-consumables again; ownership is re-delivered idempotently.</summary>
    public void Restore()
    {
        if (UseSimulator)
        {   // editor: re-apply what this save already owns (non-consumables only); consumables are never re-granted
            var d = GameManager.Data; int n = 0;
            if (d != null) foreach (var p in Catalog.products) if (p != null && !p.consumable && OwnedOneTime(p)) { if (p.removeAds) { d.RemoveAdsEntitlement = true; AdsService.Instance.SetRemoveAds(true); } n++; }
            Status = "SIMULATED RESTORE: " + n + " owned item(s) checked, nothing re-granted.";
            Restored?.Invoke(n); return;
        }
        if (!Ios || !ready || store == null) { Status = Ios ? "Store not ready. Try again in a moment." : "Restore is an iOS feature."; Restored?.Invoke(0); return; }
        Status = "Restoring purchases...";
        store.RestoreTransactions((ok, message) =>
        {
            Status = ok ? "Restore requested." : "Restore unavailable: " + message;
            if (ok) store.FetchPurchases();
            Restored?.Invoke(ok ? 1 : 0);
        });
    }
    public static event Action<int> Restored;

    /// <summary>Receipts kept in the save (one marker per delivered transaction). Used by the shop's purchase history and by support.</summary>
    public IReadOnlyList<string> Receipts()
    {
        var list = GameManager.Data?.FulfilledPurchaseTransactions; var res = new List<string>();
        if (list != null) foreach (var t in list) if (t != null && t.StartsWith("shop:", StringComparison.Ordinal)) res.Add(t);
        return res;
    }

    void OnPending(PendingOrder order)
    {
        var items = order?.CartOrdered?.Items();
        if (items == null || items.Count != 1 || items[0].Quantity != 1) return;
        var p = Catalog.Find(items[0].Product.definition.id);
        if (p == null) return; // not a shop product: leave it for another consumer
        if (Deliver(p, order.Info.TransactionID)) store.ConfirmPurchase(order);
        else waitingToRetry = true;                 // stays pending in the store; Update() retries when delivery is possible
    }

    void OnPurchasesFetched(Orders orders)
    {
        if (orders == null) return;
        if (orders.PendingOrders != null) foreach (var o in orders.PendingOrders) OnPending(o);
        if (orders.ConfirmedOrders == null) return;
        foreach (var o in orders.ConfirmedOrders)
            foreach (var item in o.CartOrdered.Items())
            {
                var p = Catalog.Find(item.Product.definition.id);
                if (p != null && !p.consumable) Deliver(p, o.Info.TransactionID); // restore only ever re-grants non-consumables
            }
    }

    /// <summary>Grant a product once per transaction. Returns true when delivered now or already delivered earlier.</summary>
    public bool Deliver(IapProduct p, string transactionId)
    {
        var d = GameManager.Data;
        if (d == null || p == null || string.IsNullOrEmpty(transactionId)) { Status = "Delivery waits for a loaded save."; return false; }
        // Police never receives a firm's (delayed) purchase: the order stays pending in the store and is retried in a firm campaign.
        if (PoliceCityMode.Active) { Status = "Purchase delivery waits until you are back in your firm."; return false; }
        var shop = EconomyService.Shop;                       // also runs the additive WP16 migration
        if (shop == null) { Status = "Delivery waits for a loaded save."; return false; }
        d.FulfilledPurchaseTransactions ??= new List<string>();
        string token = "shop:" + p.id + ":" + transactionId;
        if (d.FulfilledPurchaseTransactions.Contains(token)) return true;
        bool ownedBefore = OwnedOneTime(p);
        // Currency is granted once per product for one-time offers, and a restored non-consumable (cosmetic, no ads) never repeats currency.
        bool grantCurrency = !ownedBefore;
        if (grantCurrency)
        {
            // atomic: check every balance first, then grant all (no half delivery)
            if (!Fits(Currency.Gems, p.gems) || !Fits(Currency.Cash, p.cash) || !Fits(Currency.Supplies, p.supplies) || !Fits(Currency.Intel, p.intel)) { Status = "Wallet is full: delivery waits."; return false; }
            if (p.gems > 0) EconomyService.Grant(Currency.Gems, p.gems, "iap:" + p.id, false);
            if (p.cash > 0) EconomyService.Grant(Currency.Cash, p.cash, "iap:" + p.id, false);
            if (p.supplies > 0) EconomyService.Grant(Currency.Supplies, p.supplies, "iap:" + p.id, false);
            if (p.intel > 0) EconomyService.Grant(Currency.Intel, p.intel, "iap:" + p.id, false);
        }
        bool anythingNew = grantCurrency;
        if (p.cosmetics != null) foreach (var c in p.cosmetics) if (!string.IsNullOrEmpty(c) && !shop.ownedCosmetics.Contains(c)) { shop.ownedCosmetics.Add(c); anythingNew = true; }
        if (p.removeAds) { if (!d.RemoveAdsEntitlement) anythingNew = true; d.RemoveAdsEntitlement = true; AdsService.Instance.SetRemoveAds(true); }
        if (p.limited) shop.limitedBought = true;
        d.FulfilledPurchaseTransactions.Add(token);
        GameManager.Save(); // grant and receipt marker share one save
        EconomyService.NotifyExternalChange("iap:" + p.id);
        Status = p.title + " delivered.";
        if (anythingNew) Delivered?.Invoke(p);   // a restored, already-owned item re-applies silently
        return true;
    }

    static bool Fits(Currency c, int amount) => amount <= 0 || EconomyService.Balance(c) <= EconomyService.MaxBalance - amount;

    /// <summary>One-time offers (starter bundle, cosmetics): true once any transaction of the product was delivered.</summary>
    public bool OwnedOneTime(IapProduct p)
    {
        if (p == null || !p.oneTime) return false;
        var list = GameManager.Data?.FulfilledPurchaseTransactions; if (list == null) return false;
        string prefix = "shop:" + p.id + ":";
        for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].StartsWith(prefix, StringComparison.Ordinal)) return true;
        return false;
    }
}
