using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>25 Dec: the baked reflection cubemaps held specular "fireflies" (up to 65504, normal values are about 1). Convolution spread them, so cars, roads and glass got a
    /// green / white glow. Every pixel above the limit takes the median of the good pixels around it. Bridge "reflection-clean" for the existing files; the builder calls Clean after each bake.</summary>
    static class NewCityReflectionClean
    {
        public const string Report = "Artifacts/NewCity/reflection-clean.txt";
        const float Limit = 4f;

        public static string Run()
        {
            var log = new List<string>();
            foreach (var p in Directory.GetFiles("Assets/NewCity/Scenes", "Reflection_*.exr", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p)) { log.Add(Clean(p)); AssetDatabase.ImportAsset(p); }
            File.WriteAllLines(Report, log); return $"{log.Count} cubemaps, {log.Count(l => l.Contains("cleaned"))} cleaned";
        }

        public static string Clean(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBAHalf, false, true);
            try
            {
                if (!t.LoadImage(File.ReadAllBytes(path)) || t.width < 64) return path + ": could not be read, left alone";
                int w = t.width, h = t.height, face = w == 6 * h ? h : w; var px = t.GetPixels(); var res = (Color[])px.Clone(); int bad = 0; float max = 0;
                bool Bad(Color c) => !(c.maxColorComponent <= Limit);   // also true for NaN
                var near = new List<Color>();
                for (int i = 0; i < px.Length; i++)
                {
                    if (!Bad(px[i])) continue; bad++; max = Mathf.Max(max, px[i].maxColorComponent); int x = i % w, y = i / w, f = x / face; near.Clear();
                    for (int r = 2; r <= 32 && near.Count < 8; r *= 2) { near.Clear(); for (int yy = Mathf.Max(0, y - r); yy <= Mathf.Min(h - 1, y + r); yy++) for (int xx = Mathf.Max(f * face, x - r); xx <= Mathf.Min((f + 1) * face - 1, x + r); xx++) if (!Bad(px[yy * w + xx])) near.Add(px[yy * w + xx]); }
                    res[i] = near.Count == 0 ? new Color(.4f, .4f, .4f, 1) : near.OrderBy(c => c.grayscale).ElementAt(near.Count / 2);
                }
                if (bad == 0) return path + ": already fine";
                var o = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true); o.SetPixels(res); o.Apply(); File.WriteAllBytes(path, o.EncodeToEXR(Texture2D.EXRFlags.CompressZIP)); Object.DestroyImmediate(o);
                return $"{path}: cleaned {bad} of {px.Length} pixels ({w}x{h}, {t.format}), highest was {max:0}";
            }
            finally { Object.DestroyImmediate(t); }
        }
    }
}
