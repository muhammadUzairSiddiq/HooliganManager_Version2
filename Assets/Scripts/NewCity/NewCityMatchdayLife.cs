using UnityEngine;

namespace HooliganManager.NewCity
{
    /// <summary>
    /// 23 Dec: the matchday crowd in the new city follows the Hooligan Matchday phases (client, 19 Sep: pubs and streets fill up,
    /// rival fans arrive, police presence rises, the crowd heads for the stadium at kick-off and pours out at full time).
    /// It only drives CityCrowd.KitDensity (share of each kit on the street) and CityCrowd.WalkSpeedScale; the phase comes from
    /// StadiumMatchdayActivity. Chants, flags and the arrival actions already come from that director (CityCrowd.Play).
    /// No allocations: a 0.4 s tick eases five floats. Outside a matchday (no director) everything stays at 1.
    /// </summary>
    public sealed class NewCityMatchdayLife : MonoBehaviour
    {
        static NewCityMatchdayLife instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("NewCityMatchdayLife");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NewCityMatchdayLife>();
        }

        // Kit order: Home, Rival, Police, Steward, Mounted. Targets per phase (share of the people on the street).
        static readonly float[] Preparation = { .30f, 0f, .35f, .5f, .5f };
        static readonly float[] Arrival = { .50f, 0f, .50f, .7f, .6f };
        static readonly float[] BuildUp = { .85f, 0f, .65f, .85f, .8f };      // pubs and pavements full
        static readonly float[] Pressure = { 1f, 1f, .90f, 1f, 1f };         // rival groups walk in from the station, police up
        static readonly float[] Kickoff = { .30f, .30f, 1f, 1f, 1f };        // the street empties into the stadium, police hold the routes
        static readonly float[] Dispersal = { 1f, 1f, 1f, 1f, 1f };          // pour out
        static readonly float[] Aftermath = { .60f, .40f, .75f, .8f, .8f };
        static readonly float[] Normal = { 1f, 1f, 1f, 1f, 1f };

        float next;

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .4f;
            var act = StadiumMatchdayActivity.Instance;
            float[] target = Normal; float walk = 1f;
            if (act != null && act.HasStarted)
            {
                switch (act.CurrentPhase)
                {
                    case "ARRIVAL": target = Arrival; break;
                    case "BUILDUP": target = BuildUp; break;
                    case "RIVALPRESSURE": target = Pressure; walk = 1.15f; break;
                    case "KICKOFF": target = Kickoff; walk = 1.6f; break;
                    case "DISPERSAL": target = Dispersal; walk = 1.5f; break;
                    case "AFTERMATH": target = Aftermath; break;
                    default: target = Preparation; break;
                }
            }
            var d = CityCrowd.KitDensity; float step = .4f * .12f;   // about 8 s from empty to full
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.MoveTowards(d[i], target[i], step);
            CityCrowd.WalkSpeedScale = Mathf.MoveTowards(CityCrowd.WalkSpeedScale, walk, .05f);
        }
    }
}
