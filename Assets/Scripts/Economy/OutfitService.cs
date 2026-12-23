using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// WP16 cosmetic outfits: purely visual (no stat effect). An owned outfit (bought in the shop, ownership saved in ShopState) can be
/// equipped; the WP6b crew then shows a colour tint on its clothing. Tint only: no new models or materials are created, so the
/// authored WP6b kit, animation and draw-call budget are unchanged. Banners and the scarf are ownership-only for now.
/// </summary>
public static class OutfitService
{
    public sealed class Outfit { public string id, label; public Color tint; }

    public static readonly Outfit[] All =
    {
        new Outfit { id = "cos_outfit_ultras",  label = "ULTRAS",  tint = new Color(.30f, .34f, .46f) },   // dark navy, ultras look
        new Outfit { id = "cos_outfit_casuals", label = "CASUALS", tint = new Color(.95f, .86f, .62f) },   // light stone, casuals look
    };

    public static event Action Changed;
    static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    static readonly string[] ClothKeys = { "shirt", "top", "jersey", "cloth", "hoodie", "hoody", "jacket", "kit", "sweater", "coat", "shorts", "trouser", "pant", "jean", "shoe" };
    static readonly string[] SkinKeys = { "head", "face", "hair", "eye", "brow", "lash", "teeth", "tongue", "beard", "skin", "hand", "mouth" };

    public static Outfit Find(string id) => All.FirstOrDefault(o => o.id == id);
    public static bool IsOutfit(string id) => Find(id) != null;
    public static bool Owned(string id) => ShopService.OwnedCosmetics.Contains(id);

    /// <summary>The equipped outfit id, "" = default WP6b kit. An outfit that is no longer owned counts as not equipped.</summary>
    public static string Equipped
    {
        get { var s = EconomyService.Shop; var id = s?.equippedOutfit ?? ""; return id.Length > 0 && Owned(id) ? id : ""; }
    }

    /// <summary>Equips an owned outfit, or "" for the default kit. Saves and re-dresses the live crew.</summary>
    public static bool Equip(string id)
    {
        var s = EconomyService.Shop;
        if (s == null || PoliceCityMode.Active) return false;
        if (!string.IsNullOrEmpty(id) && (!IsOutfit(id) || !Owned(id))) return false;
        s.equippedOutfit = id ?? "";
        GameManager.Save();
        ApplyToLiveCrew();
        Changed?.Invoke();
        return true;
    }

    public static void ApplyToLiveCrew()
    {
        foreach (var a in UnityEngine.Object.FindObjectsByType<AgentController>(FindObjectsSortMode.None))
            if (a) Apply(a.transform);
    }

    /// <summary>Tints (or restores) the clothing of one crew model. Safe to call repeatedly; only touches property blocks.</summary>
    public static void Apply(Transform model)
    {
        if (!model || PoliceCityMode.Active) return;
        var outfit = Find(Equipped);
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        bool anyCloth = renderers.Any(r => r is SkinnedMeshRenderer && IsCloth(r));
        foreach (var r in renderers)
        {
            if (!(r is SkinnedMeshRenderer)) continue;
            if (outfit == null) { r.SetPropertyBlock(null); continue; }                     // default kit: authored materials untouched
            bool cloth = IsCloth(r);
            if (anyCloth && !cloth) { r.SetPropertyBlock(null); continue; }
            // no recognisable clothing renderer: tint the whole body gently so the outfit is still visible, never the face or hair
            if (!anyCloth && IsSkin(r)) { r.SetPropertyBlock(null); continue; }
            var c = anyCloth ? outfit.tint : Color.Lerp(Color.white, outfit.tint, .6f);
            block.Clear(); block.SetColor("_BaseColor", c); block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }
    }

    static bool IsCloth(Renderer r)
    {
        string n = r.name.ToLowerInvariant();
        if (ClothKeys.Any(n.Contains)) return true;
        foreach (var m in r.sharedMaterials) if (m && ClothKeys.Any(m.name.ToLowerInvariant().Contains)) return true;
        return false;
    }

    static bool IsSkin(Renderer r)
    {
        string n = r.name.ToLowerInvariant();
        return SkinKeys.Any(n.Contains);
    }
}
