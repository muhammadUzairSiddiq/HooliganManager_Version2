using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace HooliganManager.NewCity.EditorTools
{
    /// <summary>26 Dec: stops a player build at once when a streamed area is missing from Build Settings (levels 8-12 could not run on a phone).</summary>
    public sealed class AreaScenesBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report)
        {
            var missing = NewCityBuildAudit.MissingAreaScenes();
            if (missing.Length > 0) throw new BuildFailedException("Area scenes missing from Build Settings (bridge command build-scenes adds them): " + string.Join(", ", missing));
        }
    }
}
