using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Upright freestanding barrier shared by the stadium gates and Matchday road crews.
/// Uses the Blender-built props in Resources/HooliganProps (Tools/Blender/build_matchday_props.py)
/// and falls back to the original procedural mesh when they are missing.
/// The returned transform is a slot; its child "Model" may be animated
/// (placing, toppling) without fighting code that positions the slot.
/// </summary>
internal static class CordonBarrier
{
    public enum Kind { Roadblock, Crowd }
    static Mesh mesh;
    static Material[] materials;
    static readonly Dictionary<string, Material> shared = new Dictionary<string, Material>();

    public static Transform Create(Transform parent, Vector3 offset, Kind kind = Kind.Roadblock)
    {
        var slot = new GameObject(kind == Kind.Crowd ? "Police crowd barrier" : "Upright 3D road barricade").transform;
        slot.SetParent(parent, false);
        slot.localPosition = offset;
        var model = CreateModel(slot, kind);
        model.name = "Model";
        return slot;
    }

    public static Transform Model(Transform slot) => slot ? slot.Find("Model") : null;

    /// <summary>A loose barrier model (carried by an officer, or a van-side stack).</summary>
    public static Transform CreateModel(Transform parent, Kind kind)
    {
        var prefab = Resources.Load<GameObject>("HooliganProps/" + (kind == Kind.Crowd ? "PoliceCrowdBarrier" : "PoliceRoadblock"));
        if (prefab)
        {
            var model = Object.Instantiate(prefab, parent, false).transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            Prepare(model.gameObject);
            return model;
        }
        if (!mesh) BuildMesh();
        var fallback = new GameObject("Procedural barricade", typeof(MeshFilter), typeof(MeshRenderer)).transform;
        fallback.SetParent(parent, false);
        fallback.GetComponent<MeshFilter>().sharedMesh = mesh;
        fallback.GetComponent<MeshRenderer>().sharedMaterials = materials;
        return fallback;
    }

    public static GameObject CreateStack(Transform parent, Vector3 localPosition)
    {
        var prefab = Resources.Load<GameObject>("HooliganProps/PoliceBarrierStack");
        if (!prefab) return null;
        var stack = Object.Instantiate(prefab, parent, false);
        stack.name = "Barrier stack";
        stack.transform.localPosition = localPosition;
        Prepare(stack);
        return stack;
    }

    /// <summary>Props are scenery: no colliders, shared city materials by Blender material name.</summary>
    internal static void Prepare(GameObject model)
    {
        foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            var current = renderer.sharedMaterials;
            for (int i = 0; i < current.Length; i++)
            {
                var swap = Shared(current[i] ? current[i].name.Replace(" (Instance)", "") : "");
                if (swap) current[i] = swap;
            }
            renderer.sharedMaterials = current;
        }
    }

    static Material Shared(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        // Club colours follow the player's firm, so their cache key includes the colour.
        string key = name;
        Color club = new Color(.1f, .48f, .2f), clubSecond = new Color(.92f, .93f, .9f);
        if (name == "ClubGreen" || name == "ClubWhite")
        {
            var data = GameManager.Data;
            if (data != null)
            {
                ColorUtility.TryParseHtmlString(data.PrimaryColor, out club);
                ColorUtility.TryParseHtmlString(data.SecondaryColor, out clubSecond);
            }
            key = name + ColorUtility.ToHtmlStringRGB(name == "ClubGreen" ? club : clubSecond);
        }
        if (shared.TryGetValue(key, out var cached) && cached) return cached;
        Material result = null;
        var template = Resources.Load<Material>("CityIncidents/ReflectiveWhite");
        switch (name)
        {
            case "RubberBase": result = Resources.Load<Material>("CityIncidents/RubberBase"); break;
            case "ReflectiveWhite": result = template; break;
            case "PoliceBlue": result = Tinted(template, name, new Color(.06f, .2f, .66f)); break;
            case "Steel": result = Tinted(template, name, new Color(.6f, .63f, .67f)); break;
            case "LampAmber": result = Tinted(template, name, new Color(1f, .58f, .08f), true); break;
            case "SafetyOrange":
                result = Resources.Load<Material>("CityIncidents/SafetyOrange");
                if (!result) result = Tinted(template, name, new Color(1f, .36f, .04f));
                break;
            case "ClubGreen": result = Tinted(template, key, club); break;
            case "ClubWhite": result = Tinted(template, key, clubSecond); break;
            case "RivalRed": result = Tinted(template, name, new Color(.72f, .08f, .08f)); break;
            case "VanCream": result = Tinted(template, name, new Color(.93f, .86f, .66f)); break;
            case "Glass": result = Tinted(template, name, new Color(.2f, .28f, .34f)); break;
            case "DarkPlastic": result = Tinted(template, name, new Color(.13f, .15f, .14f)); break;
            case "Wood": result = Tinted(template, name, new Color(.45f, .3f, .17f)); break;
            case "Canvas": result = Tinted(template, name, new Color(.95f, .8f, .18f)); break;
        }
        shared[key] = result;
        return result;
    }

    static Material Tinted(Material template, string name, Color color, bool glow = false)
    {
        if (!template) return null;
        var material = new Material(template) { name = "Hooligan " + name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.6f);
        }
        return material;
    }

    static void BuildMesh()
    {
        var vertices = new List<Vector3>();
        var colors = new[] { new List<int>(), new List<int>(), new List<int>() };
        var corners = new[]
        {
            new Vector3(-1,-1,-1), new Vector3(1,-1,-1), new Vector3(1,1,-1), new Vector3(-1,1,-1),
            new Vector3(-1,-1,1), new Vector3(1,-1,1), new Vector3(1,1,1), new Vector3(-1,1,1)
        };
        int[] faces = {0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5,3,7,6,3,6,2,0,1,5,0,5,4};
        void Box(Vector3 center, Vector3 size, int material)
        {
            int start = vertices.Count;
            foreach (var corner in corners) vertices.Add(center + Vector3.Scale(corner, size * .5f));
            foreach (int index in faces) colors[material].Add(start + index);
        }
        foreach (int side in new[] {-1, 1})
        {
            Box(new Vector3(side * 1.35f, .06f, 0), new Vector3(.4f, .12f, 1.05f), 0);
            Box(new Vector3(side * 1.35f, .64f, 0), new Vector3(.14f, 1.16f, .16f), 0);
        }
        for (int row = 0; row < 2; row++)
        for (int band = 0; band < 7; band++)
            Box(new Vector3((band - 3) * .47f, .56f + row * .48f, 0),
                new Vector3(.471f, .24f, .16f), band % 2 == 0 ? 1 : 2);
        mesh = new Mesh { name = "Striped crowd and road barrier", subMeshCount = colors.Length };
        mesh.SetVertices(vertices);
        for (int i = 0; i < colors.Length; i++) mesh.SetTriangles(colors[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var surface = new Material[3];
        var keys = new[] { "RubberBase", "SafetyOrange", "ReflectiveWhite" };
        for (int i = 0; i < keys.Length; i++) surface[i] = Resources.Load<Material>("CityIncidents/" + keys[i]);
        materials = surface;
    }
}
