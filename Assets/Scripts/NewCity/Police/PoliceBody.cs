using System.Collections.Generic;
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

        public static PoliceBody Spawn(string name, GameObject prefab, Vector3 at, float yaw, Transform parent, float radius = .32f, float scale = NewCityHooligan.CharacterScale)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            if (NavMesh.SamplePosition(at, out var hit, 6f, NavMesh.AllAreas)) at = hit.position;
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var body = root.AddComponent<PoliceBody>();
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius; agent.height = 1.8f; agent.speed = 1.4f; agent.acceleration = 14f; agent.angularSpeed = 600f;
            agent.stoppingDistance = .15f; agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = Random.Range(30, 70);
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
            if (body.Anim)
            {
                foreach (var p in body.Anim.parameters) body.parameters.Add(p.name);
                // WP6b clip map: crowd desync is a per-agent start offset (agent id x 0.37 s), never a different clip
                body.Id = nextId++;
                if (body.parameters.Contains("CycleOffset")) body.Anim.SetFloat("CycleOffset", body.Id * .37f / 2.5f % 1f);
            }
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

        public void MoveTo(Vector3 target, float speed)
        {
            if (Frozen || !Agent || !Agent.isOnNavMesh) return;
            Agent.isStopped = false; Agent.speed = speed;
            if ((Agent.destination - target).sqrMagnitude > .04f || !Agent.hasPath) Agent.SetDestination(target);
        }
        public void Walk(Vector3 target) => MoveTo(target, WalkSpeed);
        public void Run(Vector3 target) => MoveTo(target, RunSpeed);
        public void Sprint(Vector3 target) => MoveTo(target, SprintSpeed);

        public void Stop()
        {
            if (Agent && Agent.isOnNavMesh) { Agent.isStopped = true; Agent.ResetPath(); Agent.velocity = Vector3.zero; }
        }

        public bool Arrived(float within = .45f)
        {
            if (!Agent || !Agent.isOnNavMesh) return true;
            if (Agent.pathPending) return false;
            return !Agent.hasPath || Agent.remainingDistance <= Agent.stoppingDistance + within;
        }

        public void Face(Vector3 point)
        {
            var d = point - transform.position; d.y = 0;
            if (d.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>Snap (paired clips: the suspect is held 0.55 m in front of the officer).</summary>
        public void Place(Vector3 at, Vector3 face)
        {
            if (Agent && Agent.isOnNavMesh) Agent.Warp(at); else transform.position = at;
            Face(face);
        }

        public float Speed => Agent && Agent.isOnNavMesh ? Agent.velocity.magnitude : 0f;

        void Update()
        {
            float s = Speed;
            if (Anim && parameters.Contains("Speed")) Anim.SetFloat("Speed", s);
            if (Dog) Dog.Locomotion(s);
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
            dog.graph = PlayableGraph.Create("WP10 dog " + model.GetInstanceID());
            dog.graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            dog.mixer = AnimationMixerPlayable.Create(dog.graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                if (!clips[i]) continue;
                var p = AnimationClipPlayable.Create(dog.graph, clips[i]);
                p.SetTime(Random.value * clips[i].length);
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
