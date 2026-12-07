#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor.Media;
using UnityEngine;

/// <summary>
/// Editor-only gameplay capture: grabs the final Game view (3D + HUD) each frame and writes
/// an H.264 MP4 at a fixed size with Unity's built-in MediaEncoder. Used for review videos;
/// never compiled into player builds.
/// </summary>
public sealed class GameplayVideoRecorder : MonoBehaviour
{
    public static GameplayVideoRecorder Active { get; private set; }
    public string OutputPath { get; private set; }
    public int Frames { get; private set; }
    public bool Paused { get; set; }
    /// <summary>Optional lower-third caption burned into the video (and shown in the Game view).</summary>
    public static string Caption;

    const int Width = 1280, Height = 720, Fps = 30;
    MediaEncoder encoder;
    RenderTexture screenRt, outRt;
    Texture2D frame;
    double nextFrameAt;
    GUIStyle captionStyle;

    public static GameplayVideoRecorder Begin(string path)
    {
        if (Active) return Active;
        var go = new GameObject("[GameplayVideoRecorder]");
        DontDestroyOnLoad(go);
        var rec = go.AddComponent<GameplayVideoRecorder>();
        rec.Open(path);
        return rec;
    }

    void Open(string path)
    {
        Active = this;
        OutputPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        if (File.Exists(OutputPath)) File.Delete(OutputPath);
        var attributes = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps),
            width = Width,
            height = Height,
            includeAlpha = false,
            bitRateMode = UnityEditor.VideoBitrateMode.High
        };
        encoder = new MediaEncoder(OutputPath, attributes);
        outRt = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
        frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        nextFrameAt = Time.realtimeSinceStartupAsDouble;
        StartCoroutine(Capture());
    }

    IEnumerator Capture()
    {
        var wait = new WaitForEndOfFrame();
        while (encoder != null)
        {
            yield return wait;
            if (encoder == null || Paused) { nextFrameAt = Time.realtimeSinceStartupAsDouble; continue; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextFrameAt) continue;
            int w = Screen.width, h = Screen.height;
            if (w < 16 || h < 16) continue;
            if (!screenRt || screenRt.width != w || screenRt.height != h)
            {
                if (screenRt) screenRt.Release();
                screenRt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(screenRt);
            // D3D/Metal/Vulkan capture comes out upside down; flip while scaling to 1280x720.
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(screenRt, outRt, new Vector2(1, -1), new Vector2(0, 1));
            else Graphics.Blit(screenRt, outRt);
            var previous = RenderTexture.active;
            RenderTexture.active = outRt;
            frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            frame.Apply(false);
            RenderTexture.active = previous;
            // Keep video time equal to wall time: repeat the frame if the editor fell behind (max 4).
            int copies = 0;
            while (nextFrameAt <= now && copies < 4) { encoder.AddFrame(frame); Frames++; copies++; nextFrameAt += 1.0 / Fps; }
            if (nextFrameAt <= now) nextFrameAt = now + 1.0 / Fps;
        }
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(Caption)) return;
        captionStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        captionStyle.fontSize = Mathf.RoundToInt(Screen.height * .028f);
        captionStyle.normal.textColor = Color.white;
        // Lower third, between the squad panel and the minimap, above the command bar: keeps the HUD readable.
        var rect = new Rect(Screen.width * .22f, Screen.height * .735f, Screen.width * .5f, Screen.height * .07f);
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, .72f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(rect, Caption, captionStyle);
    }

    public void Finish()
    {
        if (encoder != null) { encoder.Dispose(); encoder = null; }
        if (screenRt) screenRt.Release();
        if (outRt) outRt.Release();
        if (Active == this) Active = null;
        Caption = null;
    }

    void OnDestroy() => Finish();
    void OnApplicationQuit() => Finish();
}
#endif
