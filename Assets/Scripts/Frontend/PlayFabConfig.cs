using UnityEngine;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// PlayFab title settings. Create it once with Assets > Create > Hooligan > PlayFab Config and place it at
    /// Assets/Resources/PlayFabConfig.asset (the front-end builder does this with an EMPTY title id).
    /// An empty title id means "not configured": the game runs offline as a guest and carries on.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/PlayFab Config", fileName = "PlayFabConfig")]
    public sealed class PlayFabConfig : ScriptableObject
    {
        [Tooltip("PlayFab Title ID (Game Manager > Settings). Leave empty until the IDs are given.")]
        public string titleId = "";
        [Tooltip("Login as a device guest as soon as the Login scene opens.")]
        public bool autoGuestLogin = true;
        [Tooltip("Show the optional email sign-in on the Login scene.")]
        public bool allowEmail = true;
        [Tooltip("Seconds before an unanswered login falls back to offline guest play.")]
        public float timeoutSeconds = 8f;

        public bool Configured => !string.IsNullOrWhiteSpace(titleId);

        static PlayFabConfig cached;
        public static PlayFabConfig Load() => cached ? cached : cached = Resources.Load<PlayFabConfig>("PlayFabConfig");
    }
}
