using System.Collections.Generic;
using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Turns a label or pin to face the camera and keeps it a constant fraction of the screen height, so it reads the
    /// same at 2400x1080 and 1672x941 and at every zoom. One mesh unit = screenHeight of the screen.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldUIFacing : MonoBehaviour
    {
        static readonly List<WorldUIFacing> all = new List<WorldUIFacing>();

        [Tooltip("Height of one mesh unit as a fraction of the screen height (0.034 = about 37 px at 1080).")]
        public float screenHeight = 0.034f;
        [Tooltip("Never smaller / larger than this in world units (keeps labels sane when zoomed far in or out).")]
        public float minWorldScale = 0.25f, maxWorldScale = 6f;
        [Tooltip("Camera to face; empty = Camera.main.")]
        public Camera targetCamera;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void LateUpdate()
        {
            var cam = targetCamera ? targetCamera : Camera.main;
            if (cam) Face(cam);
        }

        public void Face(Camera cam)
        {
            var ct = cam.transform;
            transform.rotation = ct.rotation;
            float h;
            if (cam.orthographic) h = cam.orthographicSize * 2f;
            else
            {
                float depth = Mathf.Max(0.1f, Vector3.Dot(transform.position - ct.position, ct.forward));
                h = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            }
            float s = Mathf.Clamp(h * screenHeight, minWorldScale, maxWorldScale);
            var parentScale = transform.parent ? transform.parent.lossyScale.x : 1f;
            transform.localScale = Vector3.one * (s / Mathf.Max(0.0001f, parentScale));
        }

        /// <summary>Faces every active marker to one camera now (captures, edit-mode previews).</summary>
        public static void FaceAll(Camera cam)
        {
            foreach (var f in all) if (f && f.isActiveAndEnabled) f.Face(cam);
        }
    }
}
