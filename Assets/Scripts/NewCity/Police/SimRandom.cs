using System;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// The Police simulation's own random source (flee and bash rolls, who throws the flare, formation jitter, avoidance priority).
    /// UnityEngine.Random is one global stream shared with every visual and UI system, so its order depends on frame timing and the
    /// same scenario diverges between runs (A2: grade C vs B). In normal play this behaves exactly like Random (unseeded, new
    /// sequence each operation). A playtest sets Deterministic and the operation seed, and the Police AI then rolls the same
    /// numbers in the same order every run.
    /// </summary>
    public static class SimRandom
    {
        public static bool Deterministic;
        static Random rng = new Random();

        /// <summary>Start of an operation: seeded when Deterministic, otherwise a fresh random sequence.</summary>
        public static void Begin(int seed) => rng = Deterministic ? new Random(seed) : new Random(Environment.TickCount ^ seed);

        public static float Value => (float)rng.NextDouble();
        public static float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
        public static int Range(int min, int max) => rng.Next(min, max);   // max exclusive, like UnityEngine.Random.Range(int, int)
    }
}
