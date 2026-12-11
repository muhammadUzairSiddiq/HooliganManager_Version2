using System.Collections;
using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>Full-screen black fade used while one area unloads and the next loads.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] float defaultDuration = .35f;
        CanvasGroup group;

        public float Alpha => Group.alpha;
        public float DefaultDuration => defaultDuration;
        CanvasGroup Group => group ? group : group = GetComponent<CanvasGroup>();

        public void SetInstant(float alpha)
        {
            Group.alpha = alpha;
            Group.blocksRaycasts = alpha > .01f;
        }

        public IEnumerator Fade(float to, float duration = -1)
        {
            if (duration < 0) duration = defaultDuration;
            float from = Group.alpha;
            Group.blocksRaycasts = true;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                Group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / duration));
                yield return null;
            }
            SetInstant(to);
        }
    }
}
