using System.Linq;
using UnityEngine;

/// <summary>Extraction is a physical regroup, requested by the player.</summary>
public sealed class AwayExtractionSystem : MonoBehaviour
{
    public static AwayExtractionSystem Instance { get; private set; }
    public const float HoldSeconds=8f;
    public bool IsExtracting { get; private set; }
    public string Status { get; private set; }="Complete the rival objective, then extract at ARRIVAL.";
    void Awake(){Instance=this;if(!GetComponent<AwayMatchdayDirector>())gameObject.AddComponent<AwayMatchdayDirector>();}
    void OnDestroy(){if(Instance==this)Instance=null;}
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
        if(sel){sel.SelectAll(false);sel.CommandSelectedMoveTo(city.Home);}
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
        if(d.AwayExtractionSeconds<HoldSeconds)return;
        IsExtracting=false;
        CampaignMissions.RecordAction(d,"extraction","departed");
        BattleManager.instance.PersistBattleProgress();
        CityGameplay.Instance.CheckCampaignCompletion();
    }
}
