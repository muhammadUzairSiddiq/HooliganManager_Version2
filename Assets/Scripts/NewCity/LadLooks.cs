using System;
using System.Collections.Generic;
using HooliganManager.NewCity;
using UnityEngine;

/// <summary>
/// 24 Dec developer: every lad has his own face. 50 looks (body, skin, hair, beard, headwear, kit cut), rendered in Blender by
/// Tools/Blender/NewCity/avatars/lad_avatars.py. One look = the avatar (Resources/LadAvatars), the street body's albedo and,
/// when he wears one, his hat (Resources/LadLooks). Look 0 is the firm leader (first in the roster); every other member keeps the
/// look he got first (AgentData.LookId), never one a crew mate already has. Same source for the Crew page and the match.
/// </summary>
public static class LadLooks
{
    /// <summary>Body per look, same order as L in lad_avatars.py: J(osh) R(emy) B(rian) M(egan).</summary>
    const string Bodies = "JRBMBRBRMB" + "RJMBRBRMJB" + "RBMRBJRBMR" + "BRMBJBRBMB" + "RBJRMBRBMR";
    public static int Count => Bodies.Length;

    static readonly Sprite[] avatars = new Sprite[50];
    static readonly Material[] materials = new Material[50];
    static readonly Mesh[] hats = new Mesh[50];
    static readonly bool[] hatTried = new bool[50];

    public static string BodyName(int look)
    {
        switch (Bodies[look]) { case 'J': return "WP6b_Josh_Home"; case 'R': return "WP6b_Remy_Home"; case 'M': return "WP6b_Megan_Home"; default: return "WP6b_Brian_Home"; }
    }

    /// <summary>The look of a crew member; gives him a free one on first use. -1 = not one of the player's crew.</summary>
    public static int Of(AgentData lad)
    {
        var roster = GameManager.Data != null ? GameManager.Data.RecruitedAgents : null;
        if (lad == null || roster == null) return -1;
        int at = roster.IndexOf(lad); if (at < 0) return -1;
        if (at == 0) return 0;
        if (lad.LookId > 0 && lad.LookId < Count) return lad.LookId;
        ulong used = 0; foreach (var o in roster) if (o != null && o.LookId > 0 && o.LookId < Count) used |= 1ul << o.LookId;
        int pick = 1; while (pick < Count && (used & (1ul << pick)) != 0) pick++;
        return lad.LookId = pick < Count ? pick : 1 + at % (Count - 1);   // saved with the next save of the game
    }

    public static Sprite Avatar(AgentData lad)
    {
        int i = Of(lad); if (i < 0) return null;
        return avatars[i] ? avatars[i] : avatars[i] = Resources.Load<Sprite>($"LadAvatars/Lad_{i:00}");
    }

    /// <summary>Dresses a freshly spawned street body (still in its bind pose) like the avatar: own albedo, own hat.</summary>
    public static void Dress(GameObject body, AgentData lad)
    {
        int i = Of(lad); if (body && i >= 0) Dress(body, i);
    }

    public static void Dress(GameObject body, int i)
    {
        var skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true); if (skins.Length == 0) return;
        if (!materials[i])
        {
            var tex = Resources.Load<Texture2D>($"LadLooks/T_Lad_{i:00}"); if (!tex) return;
            var src = skins[0].sharedMaterial;
            materials[i] = new Material(src) { name = src.name }; materials[i].SetTexture("_BaseMap", tex);
            if (materials[i].HasProperty("_RimColor")) { materials[i].SetColor("_RimColor", new Color(.13f, .17f, .14f, 1f)); materials[i].SetFloat("_RimPower", .7f); }   // 25 Dec: the crew stays readable in the shade of a wall at dusk
        }
        foreach (var s in skins) s.sharedMaterial = materials[i];

        var mesh = Hat(i); var anim = body.GetComponentInChildren<Animator>();
        var head = anim ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
        if (!mesh || !head) return;
        var hat = new GameObject("Hat") { layer = skins[0].gameObject.layer };
        hat.transform.SetPositionAndRotation(head.position, body.transform.rotation * Quaternion.Euler(0, 180, 0));   // the WP6b bind pose looks along -Z
        hat.transform.localScale = body.transform.lossyScale * (Bodies[i] == 'R' ? 1.1f : 1f);   // Remy has the thickest hair
        hat.transform.SetParent(head, true);
        hat.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = hat.AddComponent<MeshRenderer>(); r.sharedMaterial = materials[i]; r.renderingLayerMask = RenderingLayerMask.GetMask("Default", "Agent Light Layer");
        r.reflectionProbeUsage = skins[0].reflectionProbeUsage; r.lightProbeUsage = skins[0].lightProbeUsage; r.shadowCastingMode = skins[0].shadowCastingMode;   // lit exactly like the body
    }

    [Serializable] sealed class HatData { public float[] v = null, uv = null; public int[] t = null; }

    /// <summary>About 900 triangles, metres from the head joint, facing +Z; its two colours are swatches in the lad's albedo.</summary>
    static Mesh Hat(int i)
    {
        if (hatTried[i] && (hats[i] || ReferenceEquals(hats[i], null))) return hats[i];
        hatTried[i] = true;
        var json = Resources.Load<TextAsset>($"LadLooks/Hat_{i:00}"); if (!json) return null;
        var d = JsonUtility.FromJson<HatData>(json.text); int n = d.v.Length / 3;
        var v = new Vector3[n]; var uv = new Vector2[n];
        for (int k = 0; k < n; k++) { v[k] = new Vector3(d.v[k * 3], d.v[k * 3 + 1], d.v[k * 3 + 2]); uv[k] = new Vector2(d.uv[k * 2], d.uv[k * 2 + 1]); }
        var m = new Mesh { name = $"Hat_{i:00}", vertices = v, uv = uv, triangles = d.t }; m.RecalculateNormals(); m.RecalculateBounds(); m.UploadMeshData(true);
        return hats[i] = m;
    }
}
