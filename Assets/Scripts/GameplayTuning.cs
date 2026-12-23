using UnityEngine;

[CreateAssetMenu(menuName = "Hooligan Manager/Gameplay Tuning")]
public sealed class GameplayTuning : ScriptableObject
{
    static GameplayTuning current;
    public static GameplayTuning Current => current ? current : (current = Resources.Load<GameplayTuning>("GameplayTuning") ?? CreateInstance<GameplayTuning>());
    [Header("Characters - all factions and civilians")]
    [Range(.5f, 3f)] public float characterScale = 2.25f;
    [Min(.7f)] public float attackInterval = 1.35f;
    [Range(.05f, .6f)] public float impactDelay = .28f;
    [Min(.1f)] public float playerDamageMultiplier = 1f;
    [Min(1)] public float turnSpeed = 420;
    [Range(.05f, .5f)] public float animationBlend = .18f;
    [Tooltip("Punching distance as a fraction of character scale (characters are ~1.8 m x characterScale tall).")]
    [Range(.3f, 1.2f)] public float meleeReach = .7f;
    public float[] enemyHealth = { .75f, .95f, 1.05f, 1.15f, 1.25f };
    public float[] enemyDamage = { .65f, .85f, .95f, 1.05f, 1.15f };
    [Header("Movement and fight spacing (world m/s; characters are scaled, so their natural walk is ~3.4 m/s)")]
    [Tooltip("Rivals, supporters and foot police walking around (was 0.8, which played the walk at 0.28x = slow motion).")]
    [Range(1.5f, 4.5f)] public float rivalWalkSpeed = 3.1f;
    [Tooltip("Rivals charging a target or chasing; above ~7 m/s the run cycle plays instead of a stretched walk.")]
    [Range(3f, 12f)] public float rivalRunSpeed = 8.2f;
    [Tooltip("Raiders and groups marching to an objective: a brisk walk.")]
    [Range(2f, 6f)] public float rivalMarchSpeed = 3.6f;
    [Tooltip("Crew never walks slower than this (a short tap used to crawl at ~1.9 m/s, playing the walk at half speed).")]
    [Range(2.5f, 5f)] public float crewWalkSpeed = 3.4f;
    [Tooltip("Minimum gap between fighters as a fraction of character scale.")]
    [Range(.3f, 1f)] public float fightSpacing = .62f;
    [Tooltip("How fast crowded fighters sidestep apart (m/s).")]
    [Range(.5f, 5f)] public float fightSpacingSpeed = 3f;
    [Header("Fight pace (23 Dec: fights last ~2-3x longer with visible back-and-forth; tune in the test round)")]
    [Tooltip("Multiplies every hit's damage, crew and rivals. 0.4 = about 2.5x longer fights.")]
    [Range(.15f, 1f)] public float fightDamageScale = .4f;
    [Tooltip("Same, but while a Police scenario is active (keeps Police balance separate from the Hooligan pacing).")]
    [Range(.15f, 2f)] public float policeFightDamageScale = 1f;
    /// <summary>Damage scale for the current mode.</summary>
    public static float FightScale => (HooliganManager.NewCity.Police.PoliceMode.Active || PoliceCityMode.Active) ? Current.policeFightDamageScale : Current.fightDamageScale;
    [Tooltip("After a non-lethal hit the victim cannot start a new swing for this long (stagger), then recovers.")]
    [Range(0f, 1.5f)] public float staggerSeconds = .55f;
    [Tooltip("Rival reinforcements arrive in waves of this many, with the pause below between waves.")]
    [Range(1, 12)] public int reinforceWaveSize = 3;
    [Range(0f, 30f)] public float reinforceWaveGapSeconds = 6f;
    [Header("Popups")]
    [Tooltip("A second modal with the same heading inside this window goes to the news feed instead.")]
    [Range(0f, 60f)] public float popupMergeSeconds = 20f;
    [Tooltip("While one modal is open, further non-critical modals go to the news feed (one modal per event chain).")]
    public bool oneModalPerChain = true;
    [Header("Camera")]
    [Range(18, 100)] public float explorationHeight = 32;
    [Range(18, 80)] public float combatHeight = 24;
    [Range(38, 85)] public float cameraPitch = 42;
    [Range(40, 85)] public float cameraFov = 42;
    public bool focusFights = true;
    [Header("Territory and recovery")]
    [Min(1)] public float captureSeconds = 8;
    [Min(1)] public int recoveryCost = 200;
    [Min(1)] public int healthPackageCost = 750;
    [Min(1)] public int powerPackageCost = 1000;
    [Range(1, 10)] public int maxPowerPackages = 3;
    [Min(.1f)] public float packageStrength = 1.5f;
    [Header("Android")]
    [Range(30, 60)] public int targetFps = 60;
    [Range(.5f, 1)] public float renderScale = .8f;
    [Range(10, 100)] public float shadowDistance = 35;
    [Range(2, 20)] public int maxPedestrians = 6;
    public float LevelValue(float[] values, int level) => values == null || values.Length == 0 ? 1 : Mathf.Max(.1f, values[Mathf.Clamp(level - 1, 0, values.Length - 1)]);
    /// <summary>Fighters stand at arm's length for their size instead of inside each other.</summary>
    public static float MeleeRange(float baseRange) => Mathf.Max(baseRange, Current.meleeReach * Current.characterScale);
    public static void ScaleModel(Transform model) { if (model) model.localScale = Vector3.one * Current.characterScale * (model.GetComponent<CharacterVisualProfile>()?.baseScale ?? 1f); }
}
