using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Flat, collision-free territory fill and border using the same bounds as the minimap.</summary>
public sealed class ReferenceTerritoryWash : MonoBehaviour
{
    public static readonly Color HomeColor = new Color(.21f, .94f, .45f);
    public static readonly Color RivalColor = new Color(1f, .24f, .20f);
    readonly Color[] colors = new Color[36];
    Mesh mesh;
    Material material;
    Bounds footprint;
    Color tint;

    public static ReferenceTerritoryWash Attach(GameObject owner, Color color)
    {
        var surface = new GameObject("Territory footprint", typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(owner.transform, false);
        var view = surface.AddComponent<ReferenceTerritoryWash>();
        view.CreateMesh();
        view.SetTint(color);
        return view;
    }

    void CreateMesh()
    {
        material = new Material(Shader.Find("Sprites/Default")) { name = "Territory ground overlay" };
        var renderer = GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.allowOcclusionWhenDynamic = false;

        var vertices = new Vector3[36];
        var indices = new int[54];
        var corners = new[]
        {
            new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f),
            new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f)
        };
        Quad(0, corners[0], corners[1], corners[2], corners[3]);
        for (int side = 0; side < 4; side++)
        {
            var a = corners[side];
            var b = corners[(side + 1) % 4];
            var outline = Vector3.up * .018f;
            var edge = Vector3.up * .034f;
            Quad(side + 1, a + outline, b + outline, b * .948f + outline, a * .948f + outline);
            Quad(side + 5, a * .986f + edge, b * .986f + edge, b * .962f + edge, a * .962f + edge);
        }

        mesh = new Mesh { name = "Filled XZ territory and inset border" };
        mesh.vertices = vertices;
        mesh.triangles = indices;
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        return;

        void Quad(int index, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int vertex = index * 4, triangle = index * 6;
            vertices[vertex] = a;
            vertices[vertex + 1] = b;
            vertices[vertex + 2] = c;
            vertices[vertex + 3] = d;
            indices[triangle] = vertex;
            indices[triangle + 1] = vertex + 1;
            indices[triangle + 2] = vertex + 2;
            indices[triangle + 3] = vertex;
            indices[triangle + 4] = vertex + 2;
            indices[triangle + 5] = vertex + 3;
        }
    }

    public void SetFootprint(Bounds bounds)
    {
        if (footprint == bounds) return;
        footprint = bounds;
        transform.position = bounds.center + Vector3.up * .21f;
        transform.localScale = new Vector3(bounds.size.x, 1f, bounds.size.z);
    }

    public void SetTint(Color color)
    {
        if (tint == color) return;
        tint = color;
        for (int i = 0; i < colors.Length; i++)
            colors[i] = i < 4 ? new Color(color.r, color.g, color.b, .22f) :
                i < 20 ? new Color(.047f, .054f, .061f, .73f) : new Color(color.r, color.g, color.b, .99f);
        mesh.colors = colors;
    }

    void OnDestroy()
    {
        if (mesh) Destroy(mesh);
        if (material) Destroy(material);
    }
}
