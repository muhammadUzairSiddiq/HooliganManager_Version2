using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Selects the lightest existing rig on mobile; preserves authored art and animation.</summary>
public static class CityCharacterBudget
{
    static readonly Dictionary<CharacterPortraitRegistry,int> smallest=new Dictionary<CharacterPortraitRegistry,int>();
    public static int PickIdentity(CharacterPortraitRegistry registry, string identity)
    {
        uint hash=2166136261;
        foreach(char c in identity??"Crew")hash=(hash^c)*16777619;
        return (int)(hash%(uint)registry.entries.Count);
    }
    public static int Pick(CharacterPortraitRegistry registry)
    {
        // Offline LOD variants retain variety without instantiating a high-poly rig.
        if(registry.entries.TrueForAll(e=>e.optimizedModelPrefab))return Random.Range(0,registry.entries.Count);
        if(!Application.isMobilePlatform)return Random.Range(0,registry.entries.Count);
        if(smallest.TryGetValue(registry,out int cached))return cached;
        int best=0,bestCount=int.MaxValue;
        for(int i=0;i<registry.entries.Count;i++)
        {
            var prefab=registry.entries[i].modelPrefab;if(!prefab)continue;
            int count=0;
            foreach(var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))if(r.sharedMesh)count+=r.sharedMesh.vertexCount;
            foreach(var m in prefab.GetComponentsInChildren<MeshFilter>(true))if(m.sharedMesh)count+=m.sharedMesh.vertexCount;
            if(count>0&&count<bestCount){bestCount=count;best=i;}
        }
        smallest[registry]=best;return best;
    }
    public static void Apply(GameObject model)
    {
        if(!model)return;
        foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.updateWhenOffscreen=false;r.quality=SkinQuality.Bone2;
            if(Application.isMobilePlatform){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
        }
    }

    public static float TravelPace(float remaining, bool allowRun)
    {
        return allowRun ? Mathf.Lerp(.46f, 1f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 8, remaining))) : .46f;
    }
}

/// <summary>Skips skinning for actors outside the world camera while leaving their RTS state active.</summary>
public sealed class CityCharacterVisibility : MonoBehaviour
{
    Animator animator;
    SkinnedMeshRenderer[] skins;
    bool visible = true;
    bool holdFall;
    int nextCheck;

    public static CityCharacterVisibility Attach(Animator target)
    {
        if (target.gameObject.scene.name != "Gameplay") return null;
        var budget = target.GetComponent<CityCharacterVisibility>();
        if (!budget)
        {
            budget = target.gameObject.AddComponent<CityCharacterVisibility>();
            budget.animator = target;
            budget.skins = target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }
        budget.holdFall = false;
        budget.SetVisible(true);
        budget.nextCheck = Time.frameCount + Mathf.Abs(target.GetInstanceID() % 7);
        return budget;
    }

    public void PreserveVisibleFall()
    {
        // Always play the fall. An off-screen death used to keep the animator
        // culled, so the body was baked standing (an upright "idle corpse")
        // that the camera could find before it vanished.
        holdFall = true;
        SetVisible(true);
        if (animator) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    void LateUpdate()
    {
        if (holdFall || Time.frameCount < nextCheck) return;
        nextCheck = Time.frameCount + 5;
        SetVisible(CityActivityStreaming.InView(transform.position + Vector3.up, visible ? .19f : .13f));
    }

    void SetVisible(bool value)
    {
        visible = value;
        foreach (var skin in skins)
            if (skin && skin.forceRenderingOff == value) skin.forceRenderingOff = !value;
    }
}
