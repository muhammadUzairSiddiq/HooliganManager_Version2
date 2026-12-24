using UnityEngine;

/// <summary>
/// One gait rule for every WP6b human (AC_Fan, AC_Police): the plain Mixamo Walking / Running clips, never a blend of
/// idle and walk, and the playback rate follows the body's real ground speed so planted feet do not skate.
/// The Locomotion tree is Idles 0, MX_Walk 1.4, MX_Run 3.5 / 6; this maps a measured speed (m/s) to the blend value and rate.
/// Used by <see cref="AgentAnimController"/> (Hooligan mode) and PoliceBody (Police mode).
/// </summary>
public static class GaitBlend
{
    /// <summary>Authored ground speed of MX_Walk and MX_Run (the blend thresholds).</summary>
    public const float WalkRef = 1.4f, RunRef = 3.5f;
    /// <summary>Below this the body is standing (no tread in place); a moving body leaves idle above <see cref="MoveOn"/>.</summary>
    public const float MoveOff = .15f, MoveOn = .3f;
    /// <summary>Pure walk up to this speed, pure run from the second value, a short blend between (never a half-speed mix).</summary>
    public const float WalkTo = 2.1f, RunFrom = 2.9f;
    /// <summary>Damping of the blend value (s): idle to walk and back is a short blend, no pop, no T-pose.</summary>
    public const float Damp = .09f;
    /// <summary>Playback rate of the walk when a standing body turns in place (no authored turn clip): a short slow step.</summary>
    public const float TurnRate = .45f;

    static float Mix(float metres) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(WalkTo, RunFrom, metres));

    /// <summary>Blend value for the Speed parameter: 0 idle, 1.4 walk, 3.5 run. A moving body is never between idle and walk.</summary>
    public static float Param(float metres, bool moving) => !moving ? 0f : Mathf.Lerp(WalkRef, RunRef, Mix(metres));

    /// <summary>Animator playback rate that keeps the feet on the ground at this speed (1 = the authored stride).</summary>
    public static float Rate(float metres)
    {
        float walk = Mathf.Clamp(metres / WalkRef, .55f, 1.45f), run = Mathf.Clamp(metres / RunRef, .75f, 1.45f);
        return Mathf.Lerp(walk, run, Mix(metres));
    }

    /// <summary>Moving with hysteresis, so a speed that hovers at the threshold does not flicker between idle and walk.</summary>
    public static bool Moving(float metres, bool wasMoving) => metres > (wasMoving ? MoveOff : MoveOn);
}
