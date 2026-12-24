using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HooliganManager.UIKit.Wp15
{
    /// <summary>
    /// 24 Dec theme: full-screen backdrop for big moments (level complete).
    /// - In play with a live game camera: one blurred, small snapshot of the game, taken once (no per-frame cost) with the same Gaussian
    ///   shader the tutorial uses.
    /// - Otherwise (front end, edit-mode shots, shader missing): the menu key art, darkened like the shop.
    /// The caller puts its dim on top.
    /// </summary>
    public static class Wp15Backdrop
    {
        public static Graphic Create(Transform parent, Color tint)
        {
            var shot = Application.isPlaying ? Snapshot() : null;
            if (shot)
            {
                var ri = new GameObject("BlurredGame", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                ri.transform.SetParent(parent, false); Wp15Ui.Fill(ri.rectTransform);
                ri.texture = shot; ri.color = tint; ri.raycastTarget = false; ri.transform.SetAsFirstSibling();
                ri.gameObject.AddComponent<Release>().rt = shot;
                return ri;
            }
            var cover = Wp15CoverImage.Create(parent, Resources.Load<Texture2D>(Wp15CoverImage.MenuBackgroundPath), "KeyArt");
            cover.image.color = new Color(tint.r * .7f, tint.g * .7f, tint.b * .7f, 1f); cover.transform.SetAsFirstSibling();
            return cover.image;
        }

        static RenderTexture Snapshot()
        {
            var cam = Camera.main; if (!cam || !cam.isActiveAndEnabled) return null;
            var gauss = Resources.Load<Shader>("Presentation/TutorialGaussian"); if (!gauss || !gauss.isSupported) return null;
            int w = Mathf.Min(384, Mathf.Max(64, Screen.width)), h = Mathf.Max(1, Mathf.RoundToInt(w * (float)Screen.height / Mathf.Max(1, Screen.width)));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Level backdrop", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            rt.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (!RenderPipeline.SupportsRenderRequest(cam, request)) { rt.Release(); Object.Destroy(rt); return null; }
            RenderPipeline.SubmitRenderRequest(cam, request);
            var mat = new Material(gauss) { hideFlags = HideFlags.DontSave };
            var tmp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); tmp.filterMode = FilterMode.Bilinear;
            var prev = RenderTexture.active;
            try { for (int i = 0; i < 3; i++) { Graphics.Blit(rt, tmp, mat, 0); Graphics.Blit(tmp, rt, mat, 1); } }   // 3 rounds = a strong, soft blur
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(tmp); Object.Destroy(mat); }
            return rt;
        }

        sealed class Release : MonoBehaviour
        {
            public RenderTexture rt;
            void OnDestroy() { if (rt) { rt.Release(); Destroy(rt); } }
        }
    }
}
