using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 25 Dec, approved by the developer: the minimap shows a real picture of the city (buildings, roads, trees; a bit dark) instead of the live camera feed. The picture is baked by the bridge command
    /// "minimap-bake" from the minimap camera's own direction (pitch 60, yaw 45), so every icon still lands on the right spot, and the map costs no second city render any more.
    /// A world point's place in the picture is its distance along the view's right / up axes: X0..X1, Y0..Y1 are the numbers of the PLANE line in Artifacts/NewCity/Minimap/bake.txt.
    /// </summary>
    public static class CityMinimapPicture
    {
        public const float X0 = -301.9138f, X1 = 506.9748f, Y0 = -367.176f, Y1 = 450.9132f, DefaultHalf = 62f;
        const string Path = "NewCityMap/CityMinimap";
        public static readonly Quaternion View = Quaternion.Euler(60, 45, 0);
        static readonly Vector3 Right = View * Vector3.right, Up = View * Vector3.up;
        static Texture2D texture; static ResourceRequest request;

        /// <summary>The picture, or null while it is still loading in the background (first call starts that).</summary>
        public static Texture2D Texture
        {
            get
            {
                if (texture) return texture;
                if (request == null) request = Resources.LoadAsync<Texture2D>(Path);
                if (request.isDone) { texture = request.asset as Texture2D; if (texture) request = null; }
                return texture;
            }
        }

        /// <summary>World point → metres in the picture plane.</summary>
        public static Vector2 Plane(Vector3 world) => new Vector2(Vector3.Dot(world, Right), Vector3.Dot(world, Up));

        /// <summary>Picture plane → the ground (y 0) under it.</summary>
        public static Vector3 Ground(Vector2 p)
        {
            // on the ground: x = (wx - wz) * r, y = (wx + wz) * r * sin 60, r = sqrt(1/2)
            float a = p.x / .70710678f, b = p.y / (.70710678f * .8660254f); return new Vector3((a + b) * .5f, 0, (b - a) * .5f);
        }

        /// <summary>Texture crop for a view of <paramref name="half"/> metres half height around a plane point.</summary>
        public static Rect Crop(Vector2 centre, float half, float aspect)
        {
            float w = X1 - X0, h = Y1 - Y0; return new Rect((centre.x - half * aspect - X0) / w, (centre.y - half - Y0) / h, 2 * half * aspect / w, 2 * half / h);
        }

        /// <summary>World → clip space of the whole picture (checks that icons and picture agree).</summary>
        public static Matrix4x4 WorldToClip
        {
            get
            {
                float sx = 2 / (X1 - X0), sy = 2 / (Y1 - Y0); var m = Matrix4x4.zero;
                m.SetRow(0, new Vector4(Right.x * sx, Right.y * sx, Right.z * sx, -X0 * sx - 1)); m.SetRow(1, new Vector4(Up.x * sy, Up.y * sy, Up.z * sy, -Y0 * sy - 1)); m.SetRow(3, new Vector4(0, 0, 0, 1)); return m;
            }
        }
    }
}
