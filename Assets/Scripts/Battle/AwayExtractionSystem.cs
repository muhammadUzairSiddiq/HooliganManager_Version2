using System.Linq;
using UnityEngine;

/// <summary>Extraction is a physical regroup, requested by the player.</summary>
public sealed class AwayExtractionSystem : MonoBehaviour
{
    public static AwayExtractionSystem Instance { get; private set; }
    public const float HoldSeconds=8f;
    public bool IsExtracting { get; private set; }
    public string LastRequestReport { get; private set; }
    public string Status { get; private set; }="Complete the rival objective, then extract at ARRIVAL.";
    void Awake(){Instance=this;if(!GetComponent<AwayMatchdayDirector>())gameObject.AddComponent<AwayMatchdayDirector>();}
    void OnDestroy(){if(Instance==this)Instance=null;}
    float nextReissue;
    public void RequestExtraction()
    {
        var city=CityGameplay.Instance;
        if(!city||CityGameplay.HomeMode)return;
        if(CampaignMissions.TripLost(GameManager.Data)){BattleUIController.instance?.ShowAlert("Trip lost: the crew was wiped. Nothing to extract; return to HQ.",3.5f);return;}
        CameraPanTouchOnly.Instance?.FocusOn(city.Home);
        if(!CampaignMissions.ReadyForExtraction(GameManager.Data))
        {
            bool matchPending=AwayMatchdayDirector.Instance&&!AwayMatchdayDirector.Instance.Done;
            BattleUIController.instance?.ShowAlert(matchPending?"Play the Away Matchday before extracting: get to the away end and hold it.":"Face the remaining rival firms before extracting.",3.5f);return;
        }
        IsExtracting=true;
        Status="Bring every surviving traveller to ARRIVAL. Hold the clear zone for 8 seconds.";
        ModernCityHud.PublishOrderFeedback(Status);
        // One tap: every standing, active traveller runs to ARRIVAL (their own orders are replaced; the move order shows its arrow).
        // If rivals chase them the normal combat applies on the way; the hold only counts once everyone is inside and the area is clear.
        var sel=AgentSelectionManager.instance;
        var crew=BattleManager.instance?BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive&&a.gameObject.activeInHierarchy).ToArray():new AgentController[0];
        // 22 Dec: members held by a fight/job (activity lock) refused the order silently and stayed behind: release them first
        foreach(var m in crew){m.SetCinematicIdle(false);m.SetActivityLocked(false,m.transform.position);m.EndJob();}
        int accepted=0;
        if(sel){sel.SelectAll(false);sel.CommandSelectedMoveTo(city.Home);accepted=sel.LastAcceptedOrderCount;}
        string why="";
        if(accepted<crew.Length)
        {   // the group order did not reach everyone: order each member on its own, trying approach points in widening rings around ARRIVAL
            // (the exact point can sit on an isolated NavMesh polygon); say why anyone is still refused instead of failing silently
            accepted=0;
            foreach(var a in crew)
            {
                bool ok=a.TryCommandMoveTo(city.Home);
                for(int ring=1;!ok&&ring<=5;ring++)
                    for(int k=0;!ok&&k<8;k++)
                    {
                        float ang=k*Mathf.PI/4f;
                        ok=a.TryCommandMoveTo(city.Home+new Vector3(Mathf.Cos(ang),0,Mathf.Sin(ang))*ring*4f);
                    }
                if(ok)accepted++;else why=a.name+": "+a.LastOrderFailure;
            }
        }
        LastRequestReport=$"EXTRACT ordered {accepted}/{crew.Length} standing members to ARRIVAL"+(accepted<crew.Length?" - refused: "+why:"");
        if(accepted<crew.Length){Debug.LogWarning("[Extraction] "+LastRequestReport);Status="Some travellers cannot find a route to ARRIVAL ("+why+").";}
    }
    void Update()
    {
        if(!IsExtracting||CityGameplay.HomeMode||!BattleManager.instance)return;
        var d=GameManager.Data;
        var alive=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive&&a.gameObject.activeInHierarchy).ToArray();
        bool covered=alive.Length>0&&alive.All(a=>CityBusinessSystem.HorizontalDistance(a.transform.position,CityGameplay.Instance.Home)<13f)
            &&!CityBusinessSystem.HostilesNear(CityGameplay.Instance.Home,18f);
        d.AwayExtractionSeconds=covered?d.AwayExtractionSeconds+Time.deltaTime:0f;
        Status=covered?$"EXTRACTION {d.AwayExtractionSeconds:0}/{HoldSeconds:0}s":"Regroup all surviving travellers at ARRIVAL; clear nearby rivals.";
        // 22 Dec: a one-shot move order is dropped when a member re-engages a rival or goes idle on the way (the crew stood still
        // short of ARRIVAL and the hold never counted): every 1.5 s send anyone not walking and not yet home back again.
        if(Time.time>=nextReissue)
        {
            nextReissue=Time.time+1.5f;
            foreach(var a in alive)
            {
                if(CityBusinessSystem.HorizontalDistance(a.transform.position,CityGameplay.Instance.Home)<10f)continue;
                if(a.CurrentState==AgentController.State.MovingToPoint&&a.CurrentOrder==AgentController.StandingOrder.None)continue;
                a.SetCinematicIdle(false);a.SetActivityLocked(false,a.transform.position);
                if(!a.TryCommandMoveTo(CityGameplay.Instance.Home))
                    for(int k=0;k<8;k++){float ang=k*Mathf.PI/4f;if(a.TryCommandMoveTo(CityGameplay.Instance.Home+new Vector3(Mathf.Cos(ang),0,Mathf.Sin(ang))*6f))break;}
            }
        }
        if(d.AwayExtractionSeconds<HoldSeconds)return;
        IsExtracting=false;
        CampaignMissions.RecordAction(d,"extraction","departed");
        BattleManager.instance.PersistBattleProgress();
        if(!CityGameplay.Instance.CheckCampaignCompletion())GameManager.instance?.ReturnToDashboard();   // 25 Dec: a trip without a reward left (Seafront, a repeat) still goes home
    }
}
