using UnityEngine;

namespace HooliganManager.Frontend
{
    /// <summary>
    /// PlayFab login behaviour. The TITLE ID itself lives in MonetizationConfig.playFabTitleId (the single place for every external ID);
    /// the optional Titleid field here is only a legacy override and stays empty in the repo.
    /// An empty title id means "not configured": the game runs offline as a guest and carries on.
    /// </summary>
    [CreateAssetMenu(menuName = "Hooligan/PlayFab Config", fileName = "PlayFabConfig")]
    public sealed class PlayFabConfig : ScriptableObject
    {
        [Tooltip("Legacy override. Leave EMPTY: set MonetizationConfig.playFabTitleId instead.")]
        public string titleId = "";
        [Tooltip("Login as a device guest as soon as the Login scene opens.")]
        public bool autoGuestLogin = true;
        [Tooltip("Show the optional email sign-in on the Login scene.")]
        public bool allowEmail = true;
        [Tooltip("Seconds before an unanswered login falls back to offline guest play.")]
        public float timeoutSeconds = 8f;

        /// <summary>The title id in use: MonetizationConfig first, then the legacy field. Empty when not configured.</summary>
        public static string EffectiveTitleId
        {
            get
            {
                string id = MonetizationConfig.Load().playFabTitleId;
                if (MonetizationConfig.IsPlaceholder(id)) id = Load() != null ? Load().titleId : "";
                return MonetizationConfig.IsPlaceholder(id) ? "" : id.Trim();
            }
        }
        public bool Configured => EffectiveTitleId.Length > 0;

        static PlayFabConfig cached;
        public static PlayFabConfig Load() => cached ? cached : cached = Resources.Load<PlayFabConfig>("PlayFabConfig");
    }
}
