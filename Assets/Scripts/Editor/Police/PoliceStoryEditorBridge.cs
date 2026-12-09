#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Police story (Docs/Recovery/Police_Mode_Story.md) editor bridge. Own command file so the shared
/// landscape bridge and the police-core bridge are untouched.
/// Write one command per file to .utmp/police-story-command.txt:
///   dump &lt;clip asset path&gt;          muscle ranges of a clip -> Artifacts/Recovery/PoliceCh1/dump-*.txt
///   author                          build every police action clip + controller states + previews
///   preview &lt;state&gt;[,&lt;state&gt;...]    render pose sheets for clips already in the controller
///   ch1-playtest                    Play-mode Chapter 1 playtest (PoliceChapterOnePlaytest)
/// Status: Artifacts/Recovery/PoliceCh1/bridge-status.txt
/// </summary>
[InitializeOnLoad]
public static class PoliceStoryEditorBridge
{
    public const string Command = ".utmp/police-story-command.txt";
    public const string Folder = "Artifacts/Recovery/PoliceCh1";
    public const string Status = Folder + "/bridge-status.txt";

    static PoliceStoryEditorBridge() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Command)) return;
        string text = File.ReadAllText(Command).Trim(); File.Delete(Command);
        Directory.CreateDirectory(Folder);
        string verb = text.Split(' ')[0], arg = text.Length > verb.Length ? text.Substring(verb.Length).Trim() : "";
        try
        {
            switch (verb)
            {
                case "dump": Dump(arg); break;
                case "author": PoliceActionAuthoring.BuildAll(); break;
                case "calibrate": PoliceActionAuthoring.Calibrate(); break;
                case "preview": foreach (var s in arg.Split(',')) PoliceActionAuthoring.PreviewState(s.Trim()); break;
                case "ch1-playtest": PoliceChapterOnePlaytest.Begin(); return;
                case "ch1-breach": PoliceChapterOnePlaytest.Begin(true); return;
                case "feedback-playtest": PoliceChapterOnePlaytest.BeginFeedback(); return;
                case "art-dump": PoliceArtBuilder.Dump(); break;
                case "art-preview": foreach (var s in arg.Split(',')) PoliceArtBuilder.PreviewPrefab(s.Trim()); break;
                case "art-build": PoliceArtBuilder.Build(); break;
                case "refresh": AssetDatabase.Refresh(); break;
                default: throw new ArgumentException("Unknown command " + text);
            }
            File.WriteAllText(Status, $"{DateTime.Now:s} OK {text}");
        }
        catch (Exception ex)
        {
            File.WriteAllText(Status, $"{DateTime.Now:s} FAIL {text}\n{ex}");
            Debug.LogException(ex);
        }
    }

    static void Dump(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (!clip) throw new FileNotFoundException(path);
        var sb = new StringBuilder($"{clip.name} length {clip.length:0.00} human {clip.humanMotion}\n");
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            var c = AnimationUtility.GetEditorCurve(clip, b);
            if (c == null || c.length == 0) continue;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i <= 20; i++) { float v = c.Evaluate(clip.length * i / 20f); min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
            sb.AppendLine($"{b.propertyName}\t{c.Evaluate(0):0.000}\t{c.Evaluate(clip.length * .5f):0.000}\t{c.Evaluate(clip.length):0.000}\tmin {min:0.000}\tmax {max:0.000}");
        }
        File.WriteAllText($"{Folder}/dump-{clip.name}.txt", sb.ToString());
    }
}
#endif
