using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

[Serializable]
public sealed class IapProduct
{
    [Tooltip("Internal key, also the Unity IAP product id.")] public string id = "gems_small";
    public string title = "HANDFUL OF GEMS";
    public string description = "";
    [Tooltip("PLACEHOLDER store ids. The developer supplies the real ones later.")]
    public string androidId = "com.placeholder.hooligan.gems_small";
    public string iosId = "com.placeholder.hooligan.gems_small";
    public bool consumable = true;
    [Min(0)] public int gems;
    [Min(0)] public int cash;
    public bool removeAds;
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

    public static List<IapProduct> Defaults() => new List<IapProduct>
    {
        new IapProduct { id = "gems_small",  title = "HANDFUL OF GEMS", description = "50 gems",  gems = 50,  androidId = "com.placeholder.hooligan.gems_small",  iosId = "com.placeholder.hooligan.gems_small",  fallbackPrice = "0.99" },
        new IapProduct { id = "gems_medium", title = "BAG OF GEMS",     description = "280 gems", gems = 280, androidId = "com.placeholder.hooligan.gems_medium", iosId = "com.placeholder.hooligan.gems_medium", fallbackPrice = "4.99" },
        new IapProduct { id = "gems_large",  title = "CRATE OF GEMS",   description = "600 gems", gems = 600, androidId = "com.placeholder.hooligan.gems_large",  iosId = "com.placeholder.hooligan.gems_large",  fallbackPrice = "9.99" },
        new IapProduct { id = "cash_pack",   title = "FIRM CASH",       description = "£25,000 cash", cash = 25000, androidId = "com.placeholder.hooligan.cash_pack", iosId = "com.placeholder.hooligan.cash_pack", fallbackPrice = "1.99" },
        new IapProduct { id = "remove_ads",  title = "NO INTERRUPTIONS", description = "Removes forced ads for good", consumable = false, removeAds = true, androidId = "com.placeholder.hooligan.remove_ads", iosId = "com.placeholder.hooligan.remove_ads", fallbackPrice = "2.99" },
    };

    static IapCatalog cached;
    public static IapCatalog Load()
    {
        if (cached) return cached;
        cached = Resources.Load<IapCatalog>(ResourcePath);
        if (!cached) cached = CreateInstance<IapCatalog>();
        return cached;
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

    IapCatalog catalog;
    StoreController store;
    bool connecting, ready, bound;
    string status = "Store not connected.";
    public string Status { get => status; private set { status = value; StatusChanged?.Invoke(value); } }
    public bool Ready => ready;
    static bool Ios => Application.platform == RuntimePlatform.IPhonePlayer;
    public static bool RestoreVisible => Ios;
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
        connecting = true; Status = "Connecting to the store...";
        try
        {
            store ??= UnityIAPServices.StoreController();
            if (!bound)
            {
                bound = true;
                store.OnPurchasePending += OnPending;
                store.OnPurchaseFailed += o => Status = "Purchase failed or cancelled. Nothing was charged or granted.";
                store.OnPurchaseDeferred += o => Status = "Purchase is awaiting approval.";
                store.OnStoreDisconnected += f => { ready = connecting = false; Status = "Store unavailable."; };
                store.OnProductsFetchFailed += f => { ready = connecting = false; Status = "Products unavailable. Check the store product ids."; };
                store.OnProductsFetched += p => { connecting = false; ready = true; Status = "Store connected."; store.FetchPurchases(); };
                store.OnPurchasesFetched += OnPurchasesFetched;
            }
            await store.Connect();
            store.FetchProducts(Catalog.products.Select(p =>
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

    public bool CanBuy(IapProduct p) => EconomyService.Ready && (UseSimulator || ready) && !(p.removeAds && Owned(p));
    public bool Owned(IapProduct p) => p.removeAds && GameManager.Data?.RemoveAdsEntitlement == true;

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
        if (!Ios || !ready || store == null) return;
        Status = "Restoring purchases...";
        store.RestoreTransactions((ok, message) =>
        {
            Status = ok ? "Restore requested." : "Restore unavailable: " + message;
            if (ok) store.FetchPurchases();
        });
    }

    void OnPending(PendingOrder order)
    {
        var items = order?.CartOrdered?.Items();
        if (items == null || items.Count != 1 || items[0].Quantity != 1) return;
        var p = Catalog.Find(items[0].Product.definition.id);
        if (p == null) return; // not a shop product: leave it for another consumer
        if (Deliver(p, order.Info.TransactionID)) store.ConfirmPurchase(order);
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
        d.FulfilledPurchaseTransactions ??= new List<string>();
        string token = "shop:" + p.id + ":" + transactionId;
        if (d.FulfilledPurchaseTransactions.Contains(token)) return true;
        if (p.gems > 0 && !EconomyService.Grant(Currency.Gems, p.gems, "iap:" + p.id, false)) return false;
        if (p.cash > 0 && !EconomyService.Grant(Currency.Cash, p.cash, "iap:" + p.id, false)) return false;
        if (p.removeAds) { d.RemoveAdsEntitlement = true; AdsService.Instance.SetRemoveAds(true); }
        d.FulfilledPurchaseTransactions.Add(token);
        GameManager.Save(); // grant and receipt marker share one save
        EconomyService.NotifyExternalChange("iap:" + p.id);
        Status = p.title + " delivered.";
        Delivered?.Invoke(p);
        return true;
    }
}
