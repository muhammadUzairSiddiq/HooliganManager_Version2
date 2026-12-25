#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>
    /// Runs an editor-side routine inside Play mode with NewCity_Persistent as the start scene,
    /// surviving the domain reload (SessionState). The routine yields null (next editor tick),
    /// a float (seconds, real time) or a Func&lt;bool&gt; (wait until true). The previous Play-mode start
    /// scene is restored afterwards. No save data is read or written.
    /// </summary>
    public sealed class NewCityPlayRunner
    {
        readonly string key;
        readonly Func<IEnumerator> factory;
        readonly Action<string> onFinish;
        IEnumerator routine;
        readonly Stack<IEnumerator> outer = new Stack<IEnumerator>();   // 19 Dec: nested coroutines (yield return SomeRoutine())
        double waitUntil, deadline;
        Func<bool> waitFor;
        bool finished;
        public float TimeoutSeconds = 900;
        /// <summary>Optional Play start scene; default is the new-city persistent scene.</summary>
        public string StartScenePath;

        public NewCityPlayRunner(string sessionKey, Func<IEnumerator> routineFactory, Action<string> finish)
        {
            key = sessionKey; factory = routineFactory; onFinish = finish;
            EditorApplication.playModeStateChanged += Changed;
            EditorApplication.update += Tick;
        }

        /// <summary>25 Dec: the "everything unlocked" switch of a playtest stayed on in the editor session, so the developer's own Play got the old tutorial and no lock.
        /// It now ends with the run.</summary>
        [InitializeOnLoadMethod]
        static void ResetSwitches()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Off();
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) Off(); };
            void Off() { SessionState.SetBool("HM.Prog.UnlockAll", false); SessionState.SetBool("HM.Prog.RealGates", false); }
        }

        public bool Active => SessionState.GetBool(key, false);

        public void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            SessionState.SetBool("HM.Prog.UnlockAll", true);   // playtests keep the full command set (PlayerProgression.UnlockAll); the progression test turns it off
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Open scene has unsaved changes; save or discard them first.");
            string startPath = string.IsNullOrEmpty(StartScenePath) ? NewCityBuilder.PersistentPath : StartScenePath;
            var start = AssetDatabase.LoadAssetAtPath<SceneAsset>(startPath);
            if (!start) throw new InvalidOperationException("Missing start scene " + startPath + " (build it first).");
            var previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString(key + ".prevStart", previous ? AssetDatabase.GetAssetPath(previous) : "");
            SessionState.SetBool(key, true);
            SessionState.SetBool(key + ".running", false);
            EditorSceneManager.playModeStartScene = start;
            EditorApplication.isPlaying = true;
        }

        void Changed(PlayModeStateChange state)
        {
            if (!Active) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                finished = false; waitFor = null; waitUntil = 0;
                deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
                outer.Clear(); routine = factory();
                SessionState.SetBool(key + ".running", true);
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(key, false);
                SessionState.SetBool(key + ".running", false);
                string prev = SessionState.GetString(key + ".prevStart", "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prev) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prev);
            }
        }

        void Tick()
        {
            if (!Active || !EditorApplication.isPlaying || finished) return;
            if (routine == null)
            {
                // A script reload during Play mode drops the running routine; fail fast instead of hanging.
                if (SessionState.GetBool(key + ".running", false)) Finish("interrupted by a script reload during Play mode; run the command again");
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            if (now > deadline) { Finish("watchdog expired after " + TimeoutSeconds + " s"); return; }
            if (waitFor != null) { bool ok; try { ok = waitFor(); } catch (Exception e) { Finish(e.ToString()); return; } if (!ok) return; waitFor = null; }
            if (now < waitUntil) return;
            try
            {
                if (!routine.MoveNext()) { if (outer.Count > 0) { routine = outer.Pop(); return; } Finish(null); return; }
                var current = routine.Current;
                if (current is float f) waitUntil = now + f;
                else if (current is Func<bool> condition) waitFor = condition;
                else if (current is IEnumerator nested) { outer.Push(routine); routine = nested; }
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        void Finish(string error)
        {
            if (finished) return;
            finished = true;
            if (error != null) Debug.LogWarning("[PlayRunner] " + key + ": " + error);
            try { onFinish(error); }
            catch (Exception e) { Debug.LogException(e); }
            finally { EditorApplication.isPlaying = false; }
        }

        /// <summary>Wait until the condition holds or the timeout passes (check the condition after).</summary>
        public static Func<bool> Until(Func<bool> condition, float timeoutSeconds)
        {
            double end = EditorApplication.timeSinceStartup + timeoutSeconds;
            return () => condition() || EditorApplication.timeSinceStartup > end;
        }

        /// <summary>Render a camera into a PNG at an exact size (world only; overlay UI is not drawn).</summary>
        public static void Capture(Camera cam, string path, int width, int height)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previousTarget = cam.targetTexture; var previousActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.aspect = (float)width / height;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
            finally
            {
                cam.targetTexture = previousTarget; cam.ResetAspect();
                RenderTexture.active = previousActive;
                rt.Release(); UnityEngine.Object.Destroy(rt);
            }
        }

        /// <summary>Straight-down orthographic overview of a ground rect (fog off for the shot).</summary>
        public static void CaptureOverview(Rect ground, string path, int width)
        {
            int height = Mathf.RoundToInt(width * ground.height / ground.width);
            var go = new GameObject("Overview Capture Camera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true; cam.orthographicSize = ground.height * .5f;
                cam.transform.SetPositionAndRotation(new Vector3(ground.center.x, 250f, ground.center.y), Quaternion.Euler(90, 0, 0));
                cam.nearClipPlane = 1; cam.farClipPlane = 400; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.2f, .2f, .22f);
                bool fog = RenderSettings.fog; RenderSettings.fog = false;
                try { Capture(cam, path, width, height); } finally { RenderSettings.fog = fog; }
            }
            finally { UnityEngine.Object.Destroy(go); }
        }
    }
}
#endif
