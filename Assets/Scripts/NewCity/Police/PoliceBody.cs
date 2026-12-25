using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HooliganManager.NewCity.Police
{
    /// <summary>
    /// WP10: one live person, horse or dog. The root is a NavMeshAgent at true scale; the model is a child that joins
    /// the zoom display scale (Camera_Match option A). Speed drives the WP6 locomotion blend; actions are triggers and
    /// bools on the WP6 controllers (AC_Police, AC_Fan, AC_Horse/AC_Rider). Every action also runs on a timer in code,
    /// so it completes off screen (Animators cull completely).
    /// </summary>
    public sealed class PoliceBody : MonoBehaviour
    {
        public NavMeshAgent Agent { get; private set; }
        public Animator Anim { get; private set; }
        public Animator Rider { get; private set; }
        public DogAnimator Dog { get; private set; }
        public Transform Model { get; private set; }
        public float WalkSpeed = 1.4f, RunSpeed = 3.5f, SprintSpeed = 6f;
        /// <summary>Every trigger/bool sent, in order (the playtest checks the arrest chain from this).</summary>
        public readonly List<string> ActionLog = new List<string>();
        readonly HashSet<string> parameters = new HashSet<string>();
        public bool Frozen;
        /// <summary>Every live body (20 Dec: <see cref="PoliceRenderBudget"/> walks this each frame).</summary>
        public static readonly List<PoliceBody> All = new List<PoliceBody>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        /// <summary>scale sentinels: measure the model and fit it to the adult height (FitPerson) or the horse + rider height (FitMounted), see CharacterSizing.</summary>
        public const float FitPerson = -1f, FitMounted = -2f;
        public static PoliceBody Spawn(string name, GameObject prefab, Vector3 at, float yaw, Transform parent, float radius = .32f, float scale = FitPerson)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            at = PoliceMode.StreetSnap(at, 6f);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var body = root.AddComponent<PoliceBody>();
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius; agent.height = 1.8f; agent.speed = 1.4f; agent.acceleration = 14f; agent.angularSpeed = 600f;
            agent.stoppingDistance = .15f; agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = SimRandom.Range(30, 70);
            body.Agent = agent;
            GameObject model;
            if (prefab) model = Instantiate(prefab, root.transform, false);
            else
            {   // player builds until WP9 step 7 references the prefabs: a plain capsule keeps the logic testable
                model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(root.transform, false); model.transform.localPosition = Vector3.up * .9f;
            }
            model.name = "Model";
            model.transform.localRotation = Quaternion.identity;
            body.Model = model.transform;
            foreach (var a in model.GetComponentsInChildren<Animator>(true))
            {
                a.cullingMode = AnimatorCullingMode.CullCompletely;
                var ctrl = a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "";
                if (ctrl == "AC_Rider") body.Rider = a;
                else if (!body.Anim) body.Anim = a;
            }
            // 19 Dec: the horse and its rider always animate (CullCompletely on the generic horse left it frozen while it slid)
            if (body.Rider) foreach (var a in model.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (body.Anim)
            {
                foreach (var p in body.Anim.parameters) body.parameters.Add(p.name);
                // WP6b clip map: crowd desync is a per-agent start offset (agent id x 0.37 s), never a different clip
                body.Id = nextId++;
                if (body.parameters.Contains("CycleOffset")) body.Anim.SetFloat("CycleOffset", body.Id * .37f / 2.5f % 1f);
            }
            if (scale <= 0f) scale = prefab ? HooliganManager.NewCity.CharacterSizing.Fit(model.gameObject, prefab, scale <= FitMounted ? HooliganManager.NewCity.CharacterSizing.MountedBindHeight : HooliganManager.NewCity.CharacterSizing.TargetHeight) : NewCityHooligan.CharacterScale;
            model.transform.localScale = Vector3.one * scale;
            NewCityHooligan.RegisterDisplay(model.transform, scale);
            return body;
        }

        /// <summary>The police dog (WP4c addendum, Generic rig, 6 looping clips) driven by a Playables mixer.</summary>
        public static PoliceBody SpawnDog(string name, Vector3 at, float yaw, Transform parent)
        {
            var body = Spawn(name, DogAnimator.Model(), at, yaw, parent, .3f, 1f);
            body.Agent.height = .8f;
            body.WalkSpeed = 1.4f; body.RunSpeed = 3.5f; body.SprintSpeed = 7f;
            if (body.Model) body.Dog = DogAnimator.Attach(body.Model.gameObject);
            return body;
        }

        public bool Has(string parameter) => parameters.Contains(parameter) || Rider && parameter == "Point";   // a mounted officer points from the saddle (AC_Rider)

        /// <summary>Spawn order (deterministic desync, idle style).</summary>
        public int Id { get; private set; }
        static int nextId;
        int strikes;
        static readonly string[] Combo = { "Punch_Jab", "Punch_Cross", "Punch_Hook" };
        /// <summary>WP6b S17: strike n uses clip n mod 3 (a combo counter, not chance). Returns the matching hit
        /// reaction by zone for the target: the hook lands on the head, jab and cross on the chest.</summary>
        public string Strike()
        {
            var clip = Combo[strikes++ % Combo.Length];
            Trigger(clip);
            return clip == "Punch_Hook" ? "Hit_Head" : "Hit_Chest";
        }

        public void Trigger(string name)
        {
            ActionLog.Add(name);
            if (Anim && parameters.Contains(name)) Anim.SetTrigger(name);
            if (Rider && name == "Point") Rider.SetTrigger("Point");
            if (Dog) Dog.Play(name);
        }

        readonly Dictionary<string, bool> bools = new Dictionary<string, bool>();
        /// <summary>Only sends (and logs) a change; crowd ticks call this every 0.25 s.</summary>
        public void SetBoolOnce(string name, bool on)
        {
            if (bools.TryGetValue(name, out var was) ? was == on : !on) return;
            SetBool(name, on);
        }
        public bool GetBool(string name) => bools.TryGetValue(name, out var v) && v;

        public void SetBool(string name, bool on)
        {
            bools[name] = on;
            ActionLog.Add(name + (on ? "+" : "-"));
            if (Anim && parameters.Contains(name)) Anim.SetBool(name, on);
            if (Dog) Dog.Hold(name, on);
        }

        /// <summary>IdleStyle index of the WP6 idle tree (police: 0 Idle, 1 FoldArms, 2 Talk, 3 Phone; fans: 0 Idle,
        /// 1 Talk, 2 FoldArms, 3 Phone, 4 No, 5 Crouch, 6 Sit).</summary>
        public void IdleStyle(int index)
        {
            ActionLog.Add("IdleStyle" + index);
            if (Anim && parameters.Contains("IdleStyle")) Anim.SetFloat("IdleStyle", index);
        }

        Vector3 asked = new Vector3(1e6f, 0, 0); float askedAt;
        public void MoveTo(Vector3 target, float speed)
        {
            if (Frozen || !Agent || !Agent.isOnNavMesh) return;
            Agent.isStopped = false; Agent.speed = speed;
            // 25 Dec: called every frame. The agent's own destination lies on the NavMesh, the target often a little beside it, so a new route was asked every frame and a longer
            // one never got ready: the prisoner stood still for 40 s. Now by what was asked last and how long ago.
            float since = Time.time - askedAt, moved = (asked - target).sqrMagnitude;
            bool ask = moved > 2.25f || (moved > .04f ? since >= (Agent.pathPending ? 1f : .25f) : since > .3f && !Agent.pathPending && (!Agent.hasPath && (Agent.nextPosition - target).sqrMagnitude > .09f || (Agent.destination - target).sqrMagnitude > 9f));
            if (ask) { asked = target; askedAt = Time.time; Agent.SetDestination(target); }
        }
        NavMeshPath ownPath;
        /// <summary>25 Dec: the escort's walk. The shared route queue starts again whenever a parked vehicle cuts the NavMesh, and a prisoner next to the van waited in it for a
        /// minute ("path none pending"). His route is worked out at once instead: when the goal moved, or twice a second while he has none.</summary>
        public void WalkNow(Vector3 target, float speed)
        {
            if (Frozen || !Agent || !Agent.isOnNavMesh) return;
            Agent.isStopped = false; Agent.speed = speed;
            float since = Time.time - askedAt;
            if ((asked - target).sqrMagnitude < .25f && (since < .5f || Agent.hasPath && !Agent.isPathStale) || since < .1f) return;
            asked = target; askedAt = Time.time;
            if (!NavMesh.SamplePosition(target, out var to, 4f, Agent.areaMask)) { Agent.SetDestination(target); return; }
            if (ownPath == null) ownPath = new NavMeshPath();
            if (NavMesh.CalculatePath(Agent.nextPosition, to.position, Agent.areaMask, ownPath) && ownPath.corners.Length > 1) Agent.SetPath(ownPath); else Agent.SetDestination(to.position);
        }
        public string OwnRoute => ownPath == null ? "none" : $"{ownPath.status} {ownPath.corners.Length} corners, ends {(ownPath.corners.Length > 0 ? ownPath.corners[ownPath.corners.Length - 1].ToString("F0") : "-")}";

        /// <summary>25 Dec: an agent that lost the NavMesh under its feet (the van that stopped beside it cuts its own hole) or is held by the crowd starts again from
        /// the nearest walkable spot, at most one step away, and no longer waits for others. Returns what was wrong, for the log.</summary>
        public string Unstick()
        {
            if (!Agent) return "no agent";
            string was = $"mesh {Agent.isOnNavMesh}, frozen {Frozen}, path {(Agent.isOnNavMesh ? Agent.pathStatus + (Agent.hasPath ? "" : " none") + (Agent.pathPending ? " pending" : "") : "-")}, v {Agent.velocity.magnitude:0.0}, route {OwnRoute}, blocked {(Agent.isOnNavMesh && NavMesh.SamplePosition(Agent.nextPosition + transform.forward, out _, .3f, Agent.areaMask) ? "no" : "ahead")}";
            Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            if (!Agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var h, 3f, NavMesh.AllAreas)) { Agent.enabled = false; Agent.enabled = true; Agent.Warp(h.position); }
            asked = new Vector3(1e6f, 0, 0); return was;
        }
        public void Walk(Vector3 target) => MoveTo(target, WalkSpeed);
        public void Run(Vector3 target) => MoveTo(target, RunSpeed);
        public void Sprint(Vector3 target) => MoveTo(target, SprintSpeed);

        public void Stop()
        {
            asked = new Vector3(1e6f, 0, 0);
            if (Agent && Agent.isOnNavMesh) { Agent.isStopped = true; Agent.ResetPath(); Agent.velocity = Vector3.zero; }
        }

        public bool Arrived(float within = .45f)
        {
            if (!Agent || !Agent.isOnNavMesh) return true;
            if (Agent.pathPending) return false;
            return !Agent.hasPath || Agent.remainingDistance <= Agent.stoppingDistance + within;
        }

        bool turning; Quaternion turnTo;
        /// <summary>24 Dec: a standing human turning more than 60 degrees steps round at 360 degrees per second (low-rate walk, see Update); smaller turns and teleports snap.</summary>
        public void Face(Vector3 point, bool instant = false)
        {
            var d = point - transform.position; d.y = 0;
            if (d.sqrMagnitude <= .01f) return;
            var rot = Quaternion.LookRotation(d);
            if (!instant && humanGait && !Paired && !gaitMoving && Quaternion.Angle(transform.rotation, rot) > 60f) { turnTo = rot; turning = true; }
            else { transform.rotation = rot; turning = false; }
        }

        /// <summary>Snap (paired clips: the suspect is held 0.55 m in front of the officer).</summary>
        public void Place(Vector3 at, Vector3 face)
        {
            if (Agent && Agent.isOnNavMesh) Agent.Warp(at); else transform.position = at;
            Face(face, true);
        }

        /// <summary>Horse check: the base-layer clip playing now (Horse_Idle, Horse_WalkSlow, Horse_Walk, Horse_Gallop by weight).</summary>
        public string LocoClip { get { if (!Anim) return ""; var c = Anim.GetCurrentAnimatorClipInfo(0); return c.Length == 0 ? "" : c.OrderByDescending(x => x.weight).First().clip.name; } }
        // ------------------------------------------------------------------ WP6b 5.6 paired arrest chain

        /// <summary>True while this body plays a paired arrest step (NavMesh steering off).</summary>
        public bool Paired { get; private set; }
        PairHandIK handIK;
        static readonly Vector3 PairOffset = new Vector3(.42f, 0f, -.20f);

        /// <summary>The suspect this officer is snapped to (null for the suspect side).</summary>
        public PoliceBody Partner { get; private set; }
        AnimatorCullingMode pairCulling;

        public void PairStart()
        {
            Stop();
            if (Agent) { Agent.updatePosition = false; Agent.updateRotation = false; }
            // both bodies must advance on the same frame even off-screen, or the pair drifts out of step
            if (Anim && !Paired) { pairCulling = Anim.cullingMode; Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            Paired = true;
        }

        static readonly string[] ArrestStates = { "Arrest_Grab", "Arrest_Takedown", "Arrest_Cuff", "Arrest_Stand", "Arrest_Escort", "Arrest_Van" };
        float pairMissSince;

        void LateUpdate()
        {   // the officer follows his suspect after the suspect's NavMesh move this frame (no one-frame lag on turns)
            if (Paired && Partner && Partner.gameObject.activeInHierarchy) { SnapTo(Partner); SyncPairState(); }
        }

        /// <summary>22 Dec (A3 "P6 pair offset: state mismatches 1"): the two animators switch on different frames and a
        /// non-looping step (Stand, Van) can end on one body first. If the officer has been in a different Arrest_ state than
        /// his suspect for more than 0.25 s, the suspect leads: the officer is put into the suspect's state at the same
        /// normalized time (no crossfade), exactly as PairPlay does at the start of a step.</summary>
        void SyncPairState()
        {
            if (!Anim || !Partner.Anim || Anim.IsInTransition(0)) { pairMissSince = 0; return; }   // 23 Dec: a suspect stuck in a transition (Idle_Talk) must still be pulled into the officer's state
            var mine = Anim.GetCurrentAnimatorStateInfo(0); var theirs = Partner.Anim.GetCurrentAnimatorStateInfo(0);
            string his = null, my = null;
            foreach (var n in ArrestStates) { if (his == null && theirs.IsName(n)) his = n; if (my == null && mine.IsName(n)) my = n; }
            if (my != null && his == null)
            {   // 23 Dec (A1 "officer in Arrest_Takedown, suspect still Idle_FoldArms"): the suspect missed the paired state, so it enters the officer's
                if (pairMissSince == 0) { pairMissSince = Time.time; return; }
                if (Time.time - pairMissSince < .25f) return;
                Partner.Anim.Play(my, 0, mine.normalizedTime); pairMissSince = 0; return;
            }
            if (Partner.Anim.IsInTransition(0)) { pairMissSince = 0; return; }
            if (his == null || my == null || his == my) { pairMissSince = 0; return; }
            if (pairMissSince == 0) { pairMissSince = Time.time; return; }
            if (Time.time - pairMissSince < .25f) return;
            Anim.Play(his, 0, theirs.normalizedTime); pairMissSince = 0;
        }

        /// <summary>Starts the paired state on this frame with no crossfade (the partner calls it on the same frame).</summary>
        public void PairPlay(string step)
        {
            ActionLog.Add("@Arrest_" + step);
            if (Anim) Anim.Play("Arrest_" + step, 0, 0f);
        }

        /// <summary>The officer's place in the pair: suspect.pos + suspect.rot * (0.42, 0, -0.20), the suspect's rotation.</summary>
        public void SnapTo(PoliceBody suspect)
        {
            if (!suspect) return;
            Partner = suspect;
            var t = suspect.transform;
            transform.SetPositionAndRotation(t.position + t.rotation * PairOffset, t.rotation);
        }

        /// <summary>Escort: the suspect walks on the NavMesh again (the officer stays snapped).</summary>
        public void PairSteer(bool on)
        {
            if (!Agent) return;
            if (on && Agent.isOnNavMesh) Agent.Warp(transform.position);
            Agent.updatePosition = on; Agent.updateRotation = on;
            // 25 Dec: the escort pair pushes through the crowd at the van doors (top avoidance priority, careful avoidance) instead of stalling behind it
            Agent.avoidancePriority = on ? 5 : SimRandom.Range(30, 70); Agent.obstacleAvoidanceType = on ? ObstacleAvoidanceType.HighQualityObstacleAvoidance : ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        }

        /// <summary>Escort clip speed: walk speed / 0.8 m/s (the BL escort is authored at 0.8 m/s).</summary>
        public void PairSpeed(float k) { if (Anim) Anim.speed = Mathf.Clamp(k, .25f, 1.5f); }

        /// <summary>Left-hand IK to a target (the suspect's right hand during Cuff, Stand and Escort).</summary>
        public void HandTo(Transform target, float weight)
        {
            if (!Anim) return;
            if (!handIK) { if (!target) return; handIK = Anim.gameObject.AddComponent<PairHandIK>(); }
            handIK.Target = target; handIK.Weight = target ? weight : 0f;
        }

        public bool HandIKOn => handIK && handIK.Target && handIK.Weight > 0f;
        /// <summary>The blended IK weight this frame (eases in and out over 0.25 s).</summary>
        public float HandIKWeight => handIK ? handIK.Current : 0f;
        /// <summary>Largest distance from this officer's real LeftHand bone to the suspect's real posed RightHand bone since the last reset, measured in LateUpdate (after every Animator and IK pass of the frame) while the IK weight is above 0.95. Independent of the IK target the hand was driven to.</summary>
        public float HandGapPeak => handIK ? handIK.GapPeak : 0f;
        public int HandGapSamples => handIK ? handIK.GapSamples : 0;
        public float HandGapSum => handIK ? handIK.GapSum : 0f;
        public void ResetHandGap() { if (handIK) { handIK.GapPeak = 0f; handIK.GapSamples = 0; handIK.GapSum = 0f; } }

        public void PairEnd()
        {
            if (Anim && Paired) Anim.cullingMode = pairCulling;
            Paired = false; Partner = null;
            HandTo(null, 0f);
            if (Anim) { Anim.speed = 1f; Anim.Play("Locomotion", 0, 0f); }
            if (Agent) { Agent.updatePosition = true; Agent.updateRotation = true; if (Agent.isOnNavMesh) Agent.Warp(transform.position); }
        }


        public float Speed => Agent && Agent.isOnNavMesh ? Agent.velocity.magnitude : 0f;

        bool gaitMoving, gaitRated, humanGait, humanGaitKnown;

        void Update()
        {
            float s = Speed;
            if (Anim && parameters.Contains("Speed"))
            {
                if (!humanGaitKnown)
                {   // AC_Fan / AC_Police (WP6b humans): the shared gait rule. The horse keeps its own gait thresholds.
                    humanGaitKnown = true;
                    var ctrl = Anim.runtimeAnimatorController ? Anim.runtimeAnimatorController.name : "";
                    humanGait = ctrl == "AC_Fan" || ctrl == "AC_Police";
                }
                if (!humanGait) Anim.SetFloat("Speed", s);
                else
                {   // 24 Dec animation audit: plain Walking / Running by the real speed, no idle-walk mix, stride-matched rate
                    float metres = s / Mathf.Max(.01f, Model ? Model.lossyScale.x : 1f);
                    gaitMoving = GaitBlend.Moving(metres, gaitMoving);
                    if (gaitMoving || Paired) turning = false;
                    if (turning)
                    {   // turn in place: no authored turn clip, so the walk plays at a low rate (a short step) while the root turns at a fixed 360 degrees per second
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, turnTo, 360f * Time.deltaTime);
                        if (Quaternion.Angle(transform.rotation, turnTo) < 1f) { transform.rotation = turnTo; turning = false; }
                    }
                    bool step = turning;
                    Anim.SetFloat("Speed", GaitBlend.Param(metres, gaitMoving || step), GaitBlend.Damp, Time.deltaTime);
                    if (!Paired)
                    {   // the rate only rides the Locomotion walk/run; every action and special gait plays at its own rate
                        bool loco = (gaitMoving || step) && !Anim.IsInTransition(0) && Anim.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
                        if (loco) { Anim.speed = gaitMoving ? GaitBlend.Rate(metres) : GaitBlend.TurnRate; gaitRated = true; }
                        else if (gaitRated) { Anim.speed = 1f; gaitRated = false; }
                    }
                }
            }
            if (Dog) Dog.Locomotion(s);
            // the rider rides the gait: Ride_Idle plays faster (bigger bob per second) as the horse walks, trots, gallops
            if (Rider) Rider.speed = Mathf.Lerp(.7f, 1.9f, Mathf.Clamp01(s / 6f));
        }
    }

    /// <summary>
    /// Runtime animation for the WP4c police dog without an AnimatorController asset: one Playables mixer over the six
    /// clips (Dog_Idle, Dog_Alert, Dog_Walk, Dog_Trot, Dog_Run, Dog_Bark) with short cross-fades.
    /// </summary>
    public sealed class DogAnimator : MonoBehaviour
    {
        public const string ModelPath = "Assets/NewCity/Art/Characters/Police_Dog.fbx";
        static readonly string[] ClipNames = { "Dog_Idle", "Dog_Alert", "Dog_Walk", "Dog_Trot", "Dog_Run", "Dog_Bark" };
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly float[] weights = new float[ClipNames.Length];
        int target;
        bool barking, alert;
        public string Current => ClipNames[target];

        public static GameObject Model()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
#else
            return null;
#endif
        }

        static AnimationClip[] Clips()
        {
            var clips = new AnimationClip[ClipNames.Length];
#if UNITY_EDITOR
            foreach (var o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(ModelPath))
                if (o is AnimationClip c && !c.name.StartsWith("__preview"))
                {
                    int i = System.Array.IndexOf(ClipNames, c.name);
                    if (i >= 0) clips[i] = c;
                }
#endif
            return clips;
        }

        public static DogAnimator Attach(GameObject model)
        {
            var clips = Clips();
            if (clips[0] == null) return null;
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            var dog = model.AddComponent<DogAnimator>();
            dog.graph = PlayableGraph.Create("WP10 dog " + model.StableId());
            dog.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            dog.mixer = AnimationMixerPlayable.Create(dog.graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                if (!clips[i]) continue;
                var p = AnimationClipPlayable.Create(dog.graph, clips[i]);
                p.SetTime(Random.value * clips[i].length);   // visual only (animation phase)
                dog.graph.Connect(p, 0, dog.mixer, i);
            }
            dog.weights[0] = 1f; dog.mixer.SetInputWeight(0, 1f);
            var output = AnimationPlayableOutput.Create(dog.graph, "Dog", animator);
            output.SetSourcePlayable(dog.mixer);
            dog.graph.Play();
            return dog;
        }

        public void Locomotion(float speed)
        {
            if (barking) { target = 5; return; }
            target = speed > 5f ? 4 : speed > 2.4f ? 3 : speed > .25f ? 2 : alert ? 1 : 0;
        }
        public void Play(string action) { if (action == "Bark") barking = true; }
        public void Hold(string action, bool on)
        {
            if (action == "Bark") barking = on;
            else if (action == "Alert") alert = on;
        }

        void LateUpdate()
        {
            if (!graph.IsValid()) return;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Mathf.MoveTowards(weights[i], i == target ? 1f : 0f, Time.deltaTime * 6f);
                mixer.SetInputWeight(i, weights[i]);
            }
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}

namespace HooliganManager.NewCity.Police
{
    /// <summary>WP6b 5.6: OnAnimatorIK on the officer's model holds the left hand on the cuffs (base layer IK pass).</summary>
    public sealed class PairHandIK : MonoBehaviour
    {
        public Transform Target;
        public float Weight;
        /// <summary>The applied weight: eases toward Weight over 0.25 s so the hand never pops onto or off the cuffs.</summary>
        public float Current { get; private set; }
        Animator animator;
        Vector3 lastTarget;
        void Awake() { animator = GetComponent<Animator>(); }
        Transform targetRoot; Vector3 targetLocal, localVelocity; bool haveLocal;
        public float GapPeak, GapSum; public int GapSamples;
        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || !animator) return;
            if (Target)
            {   // the suspect's wrist relative to his root: the pair root moves this frame without the one-frame bone lag
                if (!targetRoot || !Target.IsChildOf(targetRoot)) { var b = Target.GetComponentInParent<PoliceBody>(); targetRoot = b ? b.transform : Target.root; haveLocal = false; localVelocity = Vector3.zero; }
                if (!haveLocal) lastTarget = Target.position;
                else
                {   // P6: if the suspect's Animator already posed this frame his wrist is current; otherwise it is one frame stale, so
                    // extrapolate it by the wrist's own velocity (root space). Fast phases (Stand, Escort, slow frames at timeScale 3 in
                    // busy areas) used to leave the hand a full frame behind the cuff.
                    var now = targetRoot.InverseTransformPoint(Target.position);
                    var local = (now - targetLocal).sqrMagnitude > 1e-8f ? now : targetLocal + Vector3.ClampMagnitude(localVelocity * Time.deltaTime, .25f);
                    lastTarget = targetRoot.TransformPoint(local);
                }
            }
            // reach: past the arm's length the hand lets go smoothly instead of stretching or snapping
            float reach = 1f;
            var shoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); var elbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm); var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (shoulder && elbow && hand)
            {
                float arm = Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);
                // 24 Dec (wp10-a2: 0 samples, the weight never passed 0.95 because the cuffs sat just past 95 % of the arm): the hand reaches
                // as far as the arm goes (target clamped to 97 % of it, never stretches) and lets go only when the cuffs are far out of reach.
                var toTarget = lastTarget - shoulder.position; float dist = toTarget.magnitude, max = arm * .995f;
                if (dist > max) lastTarget = shoulder.position + toTarget / Mathf.Max(dist, .001f) * max;
                reach = Mathf.Clamp01((arm * 1.15f - dist) / Mathf.Max(.01f, arm * .15f));   // 24 Dec bulk round: full weight only while the cuffs are within the arm (was 1.35: weight .95 at up to 1.2 arm = 11-13 cm gap)
            }
            Current = Mathf.Min(Mathf.MoveTowards(Current, Target ? Weight * reach : 0f, Time.deltaTime * 4f), Target ? Weight * reach : 1f);   // eases in, follows the reach ramp down at once
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, Current);
            if (Current > 0f) animator.SetIKPosition(AvatarIKGoal.LeftHand, lastTarget);
        }

        void LateUpdate()
        {   // after every Animator has posed this frame: cache the wrist in the suspect's root space for the next IK pass
            if (Target && Current > .95f && animator)
            {   // the honest metric: real hand bone vs real posed wrist, after all animation and IK of this frame
                var lh = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                if (lh) { float g = Vector3.Distance(lh.position, Target.position); GapPeak = Mathf.Max(GapPeak, g); GapSum += g; GapSamples++; }
            }
            if (Target && targetRoot)
            {
                var now = targetRoot.InverseTransformPoint(Target.position);
                localVelocity = haveLocal ? Vector3.ClampMagnitude((now - targetLocal) / Mathf.Max(Time.deltaTime, 1e-4f), 3f) : Vector3.zero;
                targetLocal = now; haveLocal = true;
            }
        }
    }
}
