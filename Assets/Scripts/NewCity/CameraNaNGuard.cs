using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 24 Dec safety net (ship-blocker "white glowing tree blobs"): URP "Stop NaN" on every game camera, so a NaN/Inf from any shader is
    /// replaced by black before bloom spreads it. The source (foliage lamp attenuation overflow) is fixed in HC_FoliagePass.hlsl; this only guards the rest.
    /// </summary>
    public static class CameraNaNGuard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("Camera NaN guard") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go); go.AddComponent<Runner>();
        }

        sealed class Runner : MonoBehaviour
        {
            float next;
            void Update()
            {
                if (Time.unscaledTime < next) return; next = Time.unscaledTime + 2f;
                foreach (var cam in Camera.allCameras)
                {
                    if (cam.cameraType != CameraType.Game) continue;
                    var d = cam.GetUniversalAdditionalCameraData();
                    if (d && d.renderPostProcessing && !d.stopNaN) d.stopNaN = true;
                }
            }
        }
    }
}
