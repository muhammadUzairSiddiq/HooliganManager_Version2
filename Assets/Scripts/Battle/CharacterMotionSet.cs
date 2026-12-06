using System;
using UnityEngine;

/// <summary>Clip timings for the shared humanoid controller. Root motion remains owned by navigation.</summary>
public sealed class CharacterMotionSet : MonoBehaviour
{
    [Serializable]
    public struct Motion
    {
        public string state;
        public float seconds;
        [Range(0f, 1f)] public float contact;
        /// <summary>
        /// Locomotion only: ground speed the clip's planted foot implies at 1x playback, in this model's
        /// local units per second (multiply by the model's world scale). 0 = not baked. See StrideSpeedBaker.
        /// </summary>
        public float groundSpeed;
    }

    [SerializeField] Motion[] motions = Array.Empty<Motion>();
    public Motion[] Motions { get => motions; set => motions = value; }

    public bool TryGet(string state, out Motion motion)
    {
        foreach (var candidate in motions)
        {
            if (candidate.state != state) continue;
            motion = candidate;
            return true;
        }
        motion = default;
        return false;
    }
}
