using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 25 Dec: the "Upper" layer (cuffing, radio, line stance...) used to stand at weight 1 all the time. With nothing to play it still wrote Unity's
    /// zero pose, so every person stood and walked with both hands up, as if carrying something. The layer now rests at weight 0;
    /// this sits on each upper-body action and raises the weight only while that action plays. Costs nothing while no action runs.
    /// </summary>
    public sealed class UpperBodyLayer : StateMachineBehaviour
    {
        public override void OnStateUpdate(Animator animator, AnimatorStateInfo state, int layer)
        {
            float w = 1f;
            if (animator.IsInTransition(layer))
            {
                float t = animator.GetAnimatorTransitionInfo(layer).normalizedTime;
                if (animator.GetNextAnimatorClipInfoCount(layer) == 0) w = 1f - t;             // back to nothing
                else if (animator.GetCurrentAnimatorClipInfoCount(layer) == 0) w = t;          // from nothing
            }
            animator.SetLayerWeight(layer, w);
        }

        public override void OnStateExit(Animator animator, AnimatorStateInfo state, int layer)
        {
            if (animator.GetCurrentAnimatorClipInfoCount(layer) == 0 && animator.GetNextAnimatorClipInfoCount(layer) == 0) animator.SetLayerWeight(layer, 0f);
        }
    }
}
