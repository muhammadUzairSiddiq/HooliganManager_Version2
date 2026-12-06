#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Verifies the installed supplied rigs and the actual Gameplay spawn paths with an isolated save.</summary>
[InitializeOnLoad]
public static class NewCharacterChecks
{
    const string Key = "HM.NewCharacterChecks";
    static string Report => SessionState.GetBool(Key + ".police", false) ? "Artifacts/Recovery/police-intervention-checks.txt" : "Artifacts/Recovery/new-character-checks.txt";
    const string Save = "Artifacts/Recovery/new-character-check-save.json";
    static readonly List<string> rows = new();
    static bool running, finished;
    static double deadline;

    static NewCharacterChecks()
    {
        if (SessionState.GetBool(Key, false)) SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        EditorApplication.playModeStateChanged += Changed;
        EditorApplication.update += Tick;
    }

    public static void Begin()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit Mode.");
        Directory.CreateDirectory("Artifacts/Recovery");
        rows.Clear();
        if (!SessionState.GetBool(Key + ".police", false)) { CheckAssets(); CaptureModels(); }
        else File.WriteAllText(Report, "RUNNING police intervention regression\n");
        SessionState.SetString(Key + ".save", SaveDataInLocal.EditorSaveOverride ?? "");
        SessionState.SetFloat(Key + ".time", Time.timeScale);
        SessionState.SetBool(Key + ".installExists", PlayerPrefs.HasKey(GameCacheBootstrap.InstallMarkerKey));
        SessionState.SetInt(Key + ".install", PlayerPrefs.GetInt(GameCacheBootstrap.InstallMarkerKey));
        PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, 1);
        PlayerPrefs.Save();
        SaveDataInLocal.EditorSaveOverride = Path.GetFullPath(Save);
        var data = new PlayerData { PlayerName = "Supplied character QA", Money = 5000, Fans = 6 };
        RecoveryProgression.Begin(data);
        foreach (string name in new[] { "Ash", "Snake", "Shanon", "Olivia", "Ninja", "Remy" })
            data.RecruitedAgents.Add(new AgentData(name, hp: 1500, speed: 2.5f));
        if (SessionState.GetBool(Key + ".police", false))
            for (int i = 0; i < 6; i++) data.RecruitedAgents.Add(new AgentData("Reserve " + i, hp: 1500, speed: 2.5f));
        SaveDataInLocal.DataSave(data);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    public static void BeginPolice()
    {
        SessionState.SetBool(Key + ".police", true);
        Begin();
    }

    static void Check(bool ok, string message)
    {
        rows.Add((ok ? "PASS " : "FAIL ") + message);
        File.WriteAllLines(Report, rows);
    }

    static void CheckAssets()
    {
        var roles = RoleCharacterModels.Current;
        Check(roles && roles.gangs && roles.civilians && roles.police, "All three role registries installed.");
        if (!roles || !roles.gangs || !roles.civilians || !roles.police) throw new InvalidOperationException("Missing role registry.");
        Check(roles.gangs.entries.Count == 3 && roles.civilians.entries.Count == 3 && roles.police.entries.Count == 1,
            "Three supplied gangs, three locals and one SWAT role.");
        foreach (var entry in roles.gangs.entries.Concat(roles.civilians.entries).Concat(roles.police.entries))
        {
            string name = entry.modelPrefab ? entry.modelPrefab.name : "MISSING";
            Check(AssetDatabase.GetAssetPath(entry.modelPrefab).StartsWith(NewCharacterPipeline.Output + "/"), "New prefab: " + name);
            var instance = Object.Instantiate(entry.modelPrefab);
            try
            {
                var animator = instance.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                Check(animator && animator.avatar && animator.avatar.isHuman && animator.avatar.isValid, "Valid humanoid rig: " + name);
                Check(animator.runtimeAnimatorController == entry.animatorController, "Shared new animation controller: " + name);
                var lods = instance.GetComponent<LODGroup>().GetLODs();
                int near = lods[0].renderers.Cast<SkinnedMeshRenderer>().Sum(s => s.sharedMesh.triangles.Length / 3);
                int far = lods[1].renderers.Cast<SkinnedMeshRenderer>().Sum(s => s.sharedMesh.triangles.Length / 3);
                Check(near <= 8000 && far <= 3000 && far < near, $"Reduced meshes: {name} near={near}, far={far}");
                Check(instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(s => !s.updateWhenOffscreen && s.quality == SkinQuality.Bone2), "Bounded skinning: " + name);
                var controller = entry.animatorController as UnityEditor.Animations.AnimatorController;
                foreach (string state in new[] { "Idle", "Walking", "Running", "Punching", "Cross Punch", "Punch Combo", "Quad Punch", "Kicking", "Mma Kick", "Mma Kick 2", "Hit To Body", "Rib Hit", "Dying", "Dying Backwards", "Falling Back Death", "Clapping", "Taunt", "Taunt Gesture", "Cheering" })
                {
                    var clip = controller.layers[0].stateMachine.states.First(s => s.state.name == state).state.motion as AnimationClip;
                    bool humanoid = clip && clip.humanMotion && AnimationUtility.GetAnimationEvents(clip).Length == 0;
                    var skin = lods[0].renderers.Cast<SkinnedMeshRenderer>().First(s => s.sharedMesh.vertexCount > 100);
                    var mesh = new Mesh();
                    animator.Play(Animator.StringToHash(state), 0, .11f);
                    animator.Update(0);
                    skin.BakeMesh(mesh);
                    var before = mesh.vertices;
                    animator.Play(Animator.StringToHash(state), 0, .64f);
                    animator.Update(0);
                    skin.BakeMesh(mesh);
                    var after = mesh.vertices;
                    bool deforms = before.Where((p, i) => (p - after[i]).sqrMagnitude > .000001f).Any();
                    Object.DestroyImmediate(mesh);
                    Check(humanoid && deforms, name + " animated " + state);
                }
                var catalog = instance.GetComponent<CharacterMotionSet>();
                Check(catalog && catalog.TryGet("Punching", out var motion) && motion.contact > 0 && motion.seconds > 0,
                    "Strike contact metadata: " + name);
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }

    static void CaptureModels()
    {
        var roles = RoleCharacterModels.Current;
        var entries = roles.gangs.entries.Concat(roles.civilians.entries).Concat(roles.police.entries).ToArray();
        const int w = 240, h = 340;
        var sheet = new Texture2D(w * entries.Length, h, TextureFormat.RGB24, false);
        for (int i = 0; i < entries.Length; i++)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = Object.Instantiate(entries[i].modelPrefab);
                preview.AddSingleGO(instance);
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 165, 0));
                instance.transform.localScale = Vector3.one * instance.GetComponent<CharacterVisualProfile>().baseScale;
                instance.GetComponent<LODGroup>().ForceLOD(0);
                CrewKit.PaintShirt(instance.transform, i < 3 ? CrewKit.HomeColor : i == 6 ? CrewKit.PoliceColor : Color.white);
                var controller = entries[i].animatorController as UnityEditor.Animations.AnimatorController;
                var animator = instance.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind(); animator.Play("Idle", 0, .35f); animator.Update(0);
                preview.camera.orthographic = true;
                preview.camera.orthographicSize = 1.08f;
                preview.camera.transform.position = new Vector3(0, 1.0f, -4);
                preview.camera.transform.LookAt(new Vector3(0, .95f, 0));
                preview.camera.nearClipPlane = .01f;
                preview.camera.farClipPlane = 20;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.09f, .12f, .15f);
                preview.lights[0].intensity = 1.4f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35, 160, 0);
                preview.lights[1].intensity = .8f;
                preview.ambientColor = new Color(.55f, .55f, .55f);
                preview.BeginStaticPreview(new Rect(0, 0, w, h));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                sheet.SetPixels(i * w, 0, w, h, texture.GetPixels());
                Object.DestroyImmediate(texture);
            }
            finally { preview.Cleanup(); }
        }
        sheet.Apply();
        File.WriteAllBytes("Artifacts/Recovery/supplied-characters.png", sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
    }

    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            rows.Clear();
            rows.AddRange(File.ReadAllLines(Report));
            running = finished = false;
            deadline = EditorApplication.timeSinceStartup + 180;
            Time.timeScale = 1;
            CityGameplay.HomeMode = true;
            LandscapeSceneBuilder.SetGameViewSize("1280x720");
            SceneManager.LoadScene("Gameplay");
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            SessionState.SetBool(Key + ".police", false);
            SaveDataInLocal.EditorSaveOverride = SessionState.GetString(Key + ".save", "");
            if (SessionState.GetBool(Key + ".installExists", false)) PlayerPrefs.SetInt(GameCacheBootstrap.InstallMarkerKey, SessionState.GetInt(Key + ".install", 0));
            else PlayerPrefs.DeleteKey(GameCacheBootstrap.InstallMarkerKey);
            PlayerPrefs.Save();
            Time.timeScale = SessionState.GetFloat(Key + ".time", 1);
        }
    }

    static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying || finished) return;
        if (EditorApplication.timeSinceStartup > deadline) { Finish("Watchdog expired."); return; }
        if (running || !BattleManager.instance || !BattleManager.instance.BattleActive || !CityGameplay.Instance || !CameraPanTouchOnly.Instance) return;
        running = true;
        new GameObject("Supplied Character QA").AddComponent<NewCharacterCheckRunner>().StartCoroutine(Observe(Run()));
    }

    static IEnumerator Observe(IEnumerator test)
    {
        while (true)
        {
            bool more; object current = null;
            try { more = test.MoveNext(); if (more) current = test.Current; }
            catch (Exception ex) { Finish(ex.ToString()); yield break; }
            if (!more) { Finish(null); yield break; }
            yield return current;
        }
    }

    static void Finish(string error)
    {
        if (finished) return;
        finished = true;
        if (error != null) rows.Add("FAIL " + error);
        rows.Add($"RESULT {rows.Count(s => s.StartsWith("PASS "))} passed, {rows.Count(s => s.StartsWith("FAIL "))} failed");
        rows.Add("Isolated Unity editor rig, spawn, navigation and animation check. No Android FPS or device certification.");
        rows.Add(DateTime.UtcNow.ToString("O"));
        File.WriteAllLines(Report, rows);
        EditorApplication.isPlaying = false;
    }

    static IEnumerator Run()
    {
        if (SessionState.GetBool(Key + ".police", false))
        {
            var test = RunPolice();
            while (test.MoveNext()) yield return test.Current;
            yield break;
        }
        yield return new WaitForSeconds(2);
        if (GamePopup.AnyOpen) GamePopup.Instance.Hide();
        CityUiSheets.CloseCurrent();
        foreach (var director in Object.FindObjectsByType<LivingRivalDirector>(FindObjectsSortMode.None)) director.enabled = false;
        var crew = BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive).ToArray();
        Check(crew.Length == 6 && crew.All(a => AssetDatabase.GetAssetPath(a.modelPrefab).StartsWith(NewCharacterPipeline.Output + "/")), "Six live crew use supplied gang prefabs.");
        Check(crew.Select(a => a.modelPrefab).Distinct().Count() > 1, "Crew keep stable, varied supplied appearances.");
        bool green = true; int tinted = 0;
        foreach (var member in crew)
        foreach (var skin in member.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        for (int slot = 0; slot < skin.sharedMaterials.Length; slot++)
        {
            var material = skin.sharedMaterials[slot];
            if (!material || !material.HasProperty("_FactionMask") || !material.GetTexture("_FactionMask")) continue;
            var block = new MaterialPropertyBlock(); skin.GetPropertyBlock(block, slot);
            green &= Vector4.Distance(block.GetColor("_BaseColor"), CrewKit.HomeColor) < .01f; tinted++;
        }
        Check(green && tinted >= crew.Length, "Every Home crew member has green clothing using material properties only.");
        var animators = Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Where(a => a.GetComponentInParent<AgentController>() || a.GetComponentInParent<EnemyController>() || a.GetComponentInParent<PedestrianController>()).ToArray();
        Check(animators.Length > 6 && animators.All(a => AssetDatabase.GetAssetPath(a.runtimeAnimatorController).StartsWith(NewCharacterPipeline.Output + "/")), "All live crew, rivals, police and pedestrians use the new controller. Actors=" + animators.Length);
        Check(animators.All(a => a.GetComponent<CharacterMotionSet>() && a.avatar && a.avatar.isValid && a.avatar.isHuman), "All spawned actors retain new humanoid animation metadata.");
        foreach (var group in animators.GroupBy(a => a.GetComponentInParent<AgentController>() ? "CREW" : a.GetComponentInParent<PedestrianController>() ? "LOCAL" : a.GetComponentInParent<EnemyController>().firmName))
            rows.Add("SPAWN " + group.Key + " count=" + group.Count() + " models=" + string.Join(",", group.Select(a => a.avatar.name).Distinct()));
        Check(CityCharacterBudget.TravelPace(2, true) < .5f && CityCharacterBudget.TravelPace(20, true) > .99f, "Near orders walk; long orders run.");
        var actor = crew[0];
        foreach (var enemy in BattleManager.instance.EnemyAgents) if (enemy) { enemy.SetCinematicIdle(true); enemy.isHostile = false; }
        if (LivePoliceSystem.Instance) { LivePoliceSystem.Instance.StopAllCoroutines(); LivePoliceSystem.Instance.enabled = false; }
        var nav = actor.GetComponent<NavMeshAgent>();
        Vector3 origin = actor.transform.position, destination = origin;
        var path = new NavMeshPath();
        for (int i = 0; i < 16; i++)
        {
            var requested = origin + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 28;
            if (NavMesh.SamplePosition(requested, out var hit, 5, nav.areaMask) && nav.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete && Vector3.Distance(origin, hit.position) > 15)
            { destination = hit.position; break; }
        }
        Check(destination != origin && actor.TryCommandMoveTo(destination, 2), "New rig accepts a reachable long RTS order.");
        CameraPanTouchOnly.Instance.FocusOn(origin);
        float peakSpeed = 0;
        var animator = actor.GetComponentInChildren<Animator>();
        bool runSeen = false;
        for (int i = 0; i < 120; i++)
        {
            peakSpeed = Mathf.Max(peakSpeed, nav.velocity.magnitude);
            var state = animator.GetCurrentAnimatorStateInfo(0);
            runSeen |= state.IsName("Running") || state.IsName("Unarmed Run Forward");
            yield return null;
        }
        Check(Vector3.Distance(origin, actor.transform.position) > 2 && peakSpeed > 3 && runSeen, $"Actual travel with new running animation: moved={Vector3.Distance(origin, actor.transform.position):0.0}m, peak={peakSpeed:0.0}m/s");
        CameraPanTouchOnly.Instance.FocusOn(actor.transform.position);
        yield return new WaitForSeconds(.3f);
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/supplied-characters-gameplay.png");
        Check(animators.All(a => a.GetComponent<CityCharacterVisibility>()), "Every interactive character has independent visual culling.");
        rows.Add("QA scope: isolated initial Home spawns and real locomotion. Combat regression follows separately.");
    }

    static IEnumerator RunPolice()
    {
        yield return new WaitForSeconds(2);
        if (GamePopup.AnyOpen) GamePopup.Instance.Hide(); CityUiSheets.CloseCurrent();
        foreach (var director in Object.FindObjectsByType<LivingRivalDirector>(FindObjectsSortMode.None)) director.enabled = false;
        foreach (var enemy in BattleManager.instance.EnemyAgents) if (enemy) { enemy.SetCinematicIdle(true); enemy.isHostile = false; }
        var police = LivePoliceSystem.Instance;
        police.StopAllCoroutines(); police.enabled = false;
        var crew = BattleManager.instance.PlayerAgents.Where(a => a && a.IsAlive).ToArray();
        Check(crew.Length == 12, "Incident starts with twelve crew.");
        var rivals = BattleManager.instance.EnemyAgents.Where(e => e && e.IsAlive && e.firmName != "POLICE" && !e.IsAmbientMatchdayUnit).Take(16).ToArray();
        Check(rivals.Length == 16, "Sixteen real rival actors participate in the fixture.");
        for (int i = 0; i < 8; i++) crew[i].TakeDamage(100000);
        yield return new WaitForSeconds(4);
        var survivors = crew.Where(a => a && a.IsAlive).ToArray();
        Check(survivors.Length == 4, "Eight downed crew leave four survivors before the police stop.");
        var primary = survivors[0]; Vector3 point = primary.transform.position;
        for (int i = 0; i < survivors.Length; i++) Arrange(survivors[i], point + Vector3.right * (i * 1.8f));
        for (int i = 0; i < rivals.Length; i++)
        {
            var nav = rivals[i].GetComponent<NavMeshAgent>();
            if (NavMesh.SamplePosition(point + new Vector3(i % 4 * 1.4f, 0, i / 4 * 1.4f + 1.5f), out var hit, 4, nav.areaMask)) nav.Warp(hit.position);
            rivals[i].SetCinematicIdle(false); rivals[i].isHostile = true; rivals[i].AlertToTarget(primary);
        }
        foreach (var actor in survivors) actor.CommandAttackTarget(rivals[0]);
        yield return new WaitForSeconds(.5f);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(LivePoliceSystem).GetMethod("GatherGroup", flags).Invoke(police, new object[] { primary });
        typeof(LivePoliceSystem).GetMethod("HoldTrouble", flags).Invoke(police, new object[] { true });
        typeof(LivePoliceSystem).GetMethod("SpawnOfficersAround", flags).Invoke(police, new object[] { point + Vector3.forward * 6, Vector3.forward });
        var stateField = typeof(LivePoliceSystem).GetField("_state", flags);
        stateField.SetValue(police, Enum.Parse(stateField.FieldType, "AwaitingChoice"));
        CameraPanTouchOnly.Instance.FocusOn(point);
        typeof(LivePoliceSystem).GetMethod("ShowPopup", flags).Invoke(police, null);
        yield return new WaitForSeconds(.5f);
        var stop = police.GetComponentInChildren<PoliceIntervention>();
        var group = (List<AgentController>)typeof(LivePoliceSystem).GetField("_trouble", flags).GetValue(police);
        Check(stop && group.Count == 4 && group.All(a => a.IsAlive), "Police stop covers the four surviving group members.");
        Check(survivors.All(a => a.CurrentState == AgentController.State.Idle) && rivals.All(e => !e.isHostile), "Both sides stop immediately when officers intervene.");
        int initialHeat = GameManager.Data.PoliceHeat;
        BattleManager.instance.AttackGang(rivals[0].firmName, survivors);
        primary.CommandAttackTarget(rivals[0]);
        Check(primary.CurrentState == AgentController.State.Idle && GameManager.Data.PoliceHeat == initialHeat && rivals.All(r => !r.isHostile),
            "Manual attack during a stop is rejected without restarting the fight or increasing heat.");
        var anchor = (GameObject)typeof(LivePoliceSystem).GetField("localPoliceChoice", flags).GetValue(police);
        var bar = anchor.GetComponent<WorldChoiceBar>();
        var buttons = (List<RectTransform>)typeof(WorldChoiceBar).GetField("_buttons", flags).GetValue(bar);
        Check(bar.IsOpen && bar.PriorityInteraction && buttons.Count == 2 && buttons.All(b => b.gameObject.activeInHierarchy), "Fight and Pay world buttons appear automatically and remain visible over the group.");
        float[] before = survivors.Select(a => a.CurrentHp).ToArray();
        float rivalHp = rivals[0].CurrentHp;
        foreach (var actor in survivors) { actor.TakeDamage(5000, rivals[0]); actor.AnimEvent_DealDamage(); }
        rivals[0].TakeDamage(5000, survivors[0]);
        foreach (var rival in rivals) { rival.isHostile = true; rival.AlertToTarget(primary); rival.AnimEvent_DealDamage(); }
        yield return new WaitForSeconds(3);
        Check(survivors.Select(a => a.CurrentHp).SequenceEqual(before) && rivals[0].CurrentHp == rivalHp, "No pending impact, counterattack or stray rival hit damages either side during the decision.");
        Check(survivors.All(a => a.IsAlive) && rivals.All(e => !e.isHostile), "Rival re-aggression waits while the police are present; the remaining crew is not wiped.");
        ScreenCapture.CaptureScreenshot("Artifacts/Recovery/police-intervention-world-choice.png"); yield return null;
        int money = GameManager.Data.Money; GameManager.Data.Money = 0;
        buttons[1].GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;
        buttons = (List<RectTransform>)typeof(WorldChoiceBar).GetField("_buttons", flags).GetValue(bar);
        Check(bar.IsOpen && buttons.All(b => b.gameObject.activeInHierarchy) && GameManager.Data.Money == 0, "Insufficient cash keeps the police choices available and charges nothing.");
        GameManager.Data.Money = money;
        buttons[0].GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return null;
        var officers = (List<EnemyController>)typeof(LivePoliceSystem).GetField("_waveOfficers", flags).GetValue(police);
        Check(!PoliceIntervention.BlocksCombat(primary, officers[0]) && PoliceIntervention.BlocksCombat(primary, rivals[0]) && PoliceIntervention.BlocksCombat(rivals[0], primary), "Explicit Resist permits police combat only; rivals cannot join it.");
        foreach (var officer in officers) { officer.StandDown(); officer.HoldFire(true); }
        foreach (var actor in survivors) actor.SetCinematicIdle(true);
        var van = new GameObject("Police departure QA"); van.transform.position = point;
        stop.Depart(van.transform, Array.Empty<EnemyController>());
        yield return null;
        Check(PoliceIntervention.BlocksCombat(rivals[0], primary), "Ceasefire remains while the departing police vehicle is still on site.");
        van.transform.position = point + Vector3.right * 100;
        yield return null; yield return null;
        Check(!stop && !PoliceIntervention.BlocksCombat(rivals[0], primary), "The local restriction ends after the police vehicle leaves the area.");
        Object.Destroy(van);
        foreach (var actor in survivors) actor.SetCinematicIdle(false);
        // A split crew must produce a local one-member decision, never pull in distant reserves.
        for (int i = 1; i < survivors.Length; i++) Arrange(survivors[i], point + Vector3.right * (70 + 8 * i));
        typeof(LivePoliceSystem).GetMethod("GatherGroup", flags).Invoke(police, new object[] { primary });
        group = (List<AgentController>)typeof(LivePoliceSystem).GetField("_trouble", flags).GetValue(police);
        Check(group.Count == 1 && group[0] == primary, "A separated member gets an individual police stop; distant crew stay independent.");
        police.GetComponentInChildren<PoliceIntervention>().Release();
        typeof(LivePoliceSystem).GetMethod("HoldTrouble", flags).Invoke(police, new object[] { false });
        var street = StadiumMatchdayActivity.Instance.StreetOperations;
        street.enabled = false;
        var pursuitType = typeof(MatchdayStreetOperations).GetNestedType("Pursuit", BindingFlags.NonPublic);
        var pursuit = Activator.CreateInstance(pursuitType, true);
        pursuitType.GetField("member").SetValue(pursuit, primary);
        var detail = officers[0];
        var detailNav = detail.GetComponent<NavMeshAgent>();
        if (NavMesh.SamplePosition(primary.transform.position + Vector3.forward, out var post, 3, detailNav.areaMask)) detailNav.Warp(post.position);
        var pursuits = (System.Collections.IDictionary)typeof(MatchdayStreetOperations).GetField("pursuits", flags).GetValue(street);
        pursuits.Add(detail, pursuit);
        typeof(MatchdayStreetOperations).GetMethod("TickArrests", flags).Invoke(street, null);
        yield return null; yield return null;
        var matchStop = (PoliceIntervention)pursuitType.GetField("stop").GetValue(pursuit);
        var matchChoice = (GameObject)pursuitType.GetField("choice").GetValue(pursuit);
        Check(matchStop && matchChoice && PoliceIntervention.HoldsCrew(primary), "Actual Matchday pursuit stops the fight before booking and offers a local decision.");
        if (matchChoice)
        {
            var matchBar = matchChoice.GetComponent<WorldChoiceBar>();
            var matchButtons = (List<RectTransform>)typeof(WorldChoiceBar).GetField("_buttons", flags).GetValue(matchBar);
            Check(matchBar.IsOpen && matchButtons.All(b => b.gameObject.activeInHierarchy), "Matchday Cooperate and Pay buttons remain visible at the stopped member.");
            float hp = primary.CurrentHp; primary.TakeDamage(10000, rivals[0]);
            Check(primary.CurrentHp == hp, "Random rivals cannot hit a member during a Matchday arrest decision.");
            int cash = GameManager.Data.Money;
            matchButtons[1].GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            Check(!pursuits.Contains(detail) && GameManager.Data.Money == cash - 100 && !primary.IsActivityLocked && !PoliceIntervention.HoldsCrew(primary),
                "Matchday payment charges once and releases the member without forced custody.");
            Check(PoliceIntervention.BlocksCombat(rivals[0], primary), "Matchday ceasefire remains until the response officer leaves.");
        }
        foreach (var local in Object.FindObjectsByType<PoliceIntervention>(FindObjectsSortMode.None)) local.Release();
        yield return null;
        typeof(LivePoliceSystem).GetMethod("HidePopup", flags).Invoke(police, null);
        police.StopAllCoroutines();
        stateField.SetValue(police, Enum.Parse(stateField.FieldType, "Idle"));
        officers.Clear();
        detail.EndEscort(); detail.HoldFire(false); detail.StandDown(); detail.SetCinematicIdle(false);
        var assigned = detail.assignedCrew; assigned.Clear();
        rivals[0].SetCinematicIdle(true); rivals[0].isHostile = true;
        primary.CommandAttackTarget(rivals[0]);
        typeof(EnemyController).GetField("_scanTimer", flags).SetValue(detail, 100f);
        yield return null; yield return null; yield return null;
        Check(police.IsAwaitingPlayerChoice && PoliceIntervention.HoldsCrew(primary) && !detail.isHostile,
            "Actual ordinary patrol scan stops local fighters without attacking the crew.");
        var patrolAnchor = (GameObject)typeof(LivePoliceSystem).GetField("localPoliceChoice", flags).GetValue(police);
        Check(patrolAnchor && patrolAnchor.GetComponent<WorldChoiceBar>().IsOpen,
            "Foot patrol opens the same world choices immediately, without waiting for its backup van.");
        float patrolHp = primary.CurrentHp;
        primary.TakeDamage(10000, rivals[0]); yield return new WaitForSeconds(.4f);
        Check(primary.CurrentHp == patrolHp && primary.CurrentState == AgentController.State.Idle,
            "Ordinary patrol stop also blocks stray hits and cancels the player's attack.");
        typeof(LivePoliceSystem).GetMethod("OnFight", flags).Invoke(police, null);
        primary.TakeDamage(100000, detail);
        yield return null; yield return null; yield return null;
        Check(!police.IsAwaitingPlayerChoice && survivors.Skip(1).All(member => member.IsAlive && !PoliceIntervention.HoldsCrew(member)),
            "Completed foot stop does not escalate into a search for uninvolved distant crew.");
        police.StopAllCoroutines();
        rows.Add("Native reproduction: twelve crew, eight already down, sixteen rivals; live group choice and direct/queued damage gates. No device FPS claim.");
    }

    static void Arrange(AgentController actor, Vector3 point)
    {
        var nav = actor.GetComponent<NavMeshAgent>();
        if (NavMesh.SamplePosition(point, out var hit, 5, nav.areaMask)) nav.Warp(hit.position);
    }
}

public sealed class NewCharacterCheckRunner : MonoBehaviour { }
#endif
