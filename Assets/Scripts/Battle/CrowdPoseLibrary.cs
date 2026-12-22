using UnityEngine;
[CreateAssetMenu(menuName="Hooligan/Crowd poses")]
public sealed class CrowdPoseLibrary : ScriptableObject
{
    [System.Serializable] public class Variant { public string name; public Mesh[] poses; public float duration=2f; }
    public Variant[] variants;
    [Tooltip("22 Dec: per-kit texture atlas (uv0 of every pose mesh indexes it). Empty = old vertex-colour libraries.")]
    public Texture2D atlas;
}
