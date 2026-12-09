using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// One-tap street arrest for ANY gang member in Police Mode (client, 09 Dec 2026: "gangs pe click nhi ho rha",
/// "arrest ki koi proper setting nahi"). Tap a person, press ARREST: the two nearest free officers run in,
/// grab, take down, cuff and stand the suspect up, then one officer walks them to the station (or the nearest
/// parked police car) where they are booked. Every beat uses the authored police action clips.
/// </summary>
public sealed class PoliceStreetArrest : MonoBehaviour
{
    static PoliceStreetArrest host;
    static readonly HashSet<Object> engaged=new HashSet<Object>();
    public static int Booked {get;private set;}
    public static bool IsEngaged(Component c)=>c&&engaged.Contains(c);

    static PoliceStreetArrest Host{get{if(!host){host=new GameObject("Police street arrests").AddComponent<PoliceStreetArrest>();}return host;}}

    /// <summary>Opens the ARREST / TALK / LEAVE bar above a gang member that is not part of a story scene or a call.</summary>
    public static void Offer(PoliceCityMode mode,EnemyController e)
    {
        if(!e||!e.IsAlive)return;
        if(engaged.Contains(e)){mode.Report("Officers are already dealing with "+Name(e)+".");return;}
        WorldChoiceBar.Present(e.transform,Name(e)+(e.isHostile?" · LOOKING FOR TROUBLE · ARREST (sends 2)":" · TALK moves him on"),
            ("ARREST",new Color(.78f,.16f,.14f),()=>Begin(mode,e,false)),
            ("TALK",new Color(.16f,.42f,.78f),()=>Begin(mode,e,true)),
            ("LEAVE",new Color(.3f,.32f,.36f),()=>mode.Report("Left alone.")));
    }

    public static bool Begin(PoliceCityMode mode,EnemyController e,bool talk)
    {
        if(!e||!e.IsAlive||engaged.Contains(e))return false;
        var team=Team(e.transform.position,talk?1:2);
        if(team.Count==0){mode.Report("No free officer on foot. EXIT the car or finish the current job.");return false;}
        Host.StartCoroutine(Host.Run(mode,team,e,talk));return true;
    }

    static List<AgentController> Team(Vector3 near,int count)
    {
        var selected=AgentSelectionManager.instance?AgentSelectionManager.instance.SelectedAgents.Where(Free).OrderBy(a=>(a.transform.position-near).sqrMagnitude).ToList():new List<AgentController>();
        if(BattleManager.instance)
            foreach(var a in BattleManager.instance.PlayerAgents.Where(Free).OrderBy(a=>(a.transform.position-near).sqrMagnitude))
                if(!selected.Contains(a))selected.Add(a);
        return selected.Take(count).ToList();
    }
    static bool Free(AgentController a)=>a&&a.IsAlive&&a.gameObject.activeInHierarchy&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)&&!engaged.Contains(a);
    static string Name(EnemyController e)=>e?(string.IsNullOrEmpty(e.firmName)?"Suspect":e.firmName.ToUpperInvariant()+" LAD"):"Suspect";
    static float Flat(Vector3 a,Vector3 b){a.y=0;b.y=0;return Vector3.Distance(a,b);}

    IEnumerator Run(PoliceCityMode mode,List<AgentController> team,EnemyController s,bool talk)
    {
        engaged.Add(s);foreach(var a in team)engaged.Add(a);
        try
        {
            mode.Report(talk?$"{team[0].Data.AgentName} going to TALK.":$"{string.Join(" + ",team.Select(a=>a.Data.AgentName))} moving to ARREST.");
            RtsOrderVisual.Attack(s,team);
            // Approach: officers close in from different sides; the suspect is held in place once they are near.
            float until=Time.time+40,next=0;
            while(true)
            {
                if(!s||!s.IsAlive||team.Any(a=>!a||!a.IsAlive)){yield break;}
                if(Time.time>until){mode.Report("Could not reach the suspect.");yield break;}
                var target=s.transform.position;
                if(team.All(a=>Flat(a.transform.position,target)<2.6f))break;
                if(team.Any(a=>Flat(a.transform.position,target)<6f))s.SetCinematicIdle(true);
                if(Time.time>=next)
                {
                    next=Time.time+.4f;
                    for(int i=0;i<team.Count;i++)
                    {
                        var side=Quaternion.Euler(0,i*120-(team.Count-1)*60,0)*(team[i].transform.position-target).normalized;
                        var spot=target+side*1.2f;
                        if(Flat(team[i].CommandDestination,spot)>1.2f)team[i].TryCommandMoveTo(spot);
                    }
                }
                yield return null;
            }
            foreach(var a in team)a.SetActivityLocked(true,s.transform.position);
            s.SetCinematicIdle(true);s.EndEscort();
            var o=team[0];var b=team.Count>1?team[1]:null;
            PoliceChapterOne.Face(s.transform,o.transform.position);
            if(talk)
            {
                PoliceChapterOne.Face(o.transform,s.transform.position);
                PoliceChapterOne.Play(o,"Police Calm Palms");PoliceChapterOne.Play(s,"Suspect Shout",1.2f);yield return new WaitForSeconds(1.3f);
                PoliceChapterOne.Play(s,"Suspect Calm Down");yield return new WaitForSeconds(.7f);
                PoliceChapterOne.Play(o,"Police Talk",2.2f);yield return new WaitForSeconds(1.6f);
                PoliceChapterOne.Play(o,"Police Point Away");yield return new WaitForSeconds(.9f);
                foreach(var a in team)a.SetActivityLocked(false,s.transform.position);
                mode.Report("Talked down. He walks away.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,s.transform.position);
                if(PoliceCityMode.Career!=null)PoliceCityMode.Career.trust=Mathf.Min(100,PoliceCityMode.Career.trust+1);
                s.isHostile=false;s.SetCinematicIdle(false);
                var away=CityGameplay.ReachableApproach(s.transform.position,s.transform.position+(s.transform.position-o.transform.position).normalized*30);
                s.TryBeginEscort(away,false);
                float leave=Time.time+14;while(s&&Time.time<leave&&Flat(s.transform.position,away)>1.5f)yield return null;
                if(s)s.gameObject.SetActive(false);
                yield break;
            }
            // ARREST: stage the officers, grab, take down, cuff, stand up.
            var fwd=s.transform.position-o.transform.position;fwd.y=0;if(fwd.sqrMagnitude<.01f)fwd=Vector3.forward;fwd.Normalize();
            var right=Vector3.Cross(Vector3.up,fwd);
            PoliceChapterOne.Face(s.transform,s.transform.position+fwd);
            PoliceChapterOne.Place(o,s.transform.position-fwd*.75f+right*.35f);PoliceChapterOne.Face(o.transform,s.transform.position);
            if(b){PoliceChapterOne.Place(b,s.transform.position-fwd*.45f-right*.85f);PoliceChapterOne.Face(b.transform,s.transform.position);}
            PoliceChapterOne.Play(o,"Police Grab Arm");if(b)PoliceChapterOne.Play(b,"Police Grab Arm");PoliceChapterOne.Play(s,"Suspect Seized");
            yield return new WaitForSeconds(.8f);
            PoliceChapterOne.Play(o,"Police Takedown");PoliceChapterOne.Play(s,"Suspect Kneel Cuffed",8f);
            yield return new WaitForSeconds(1f);
            PoliceChapterOne.Play(o,"Police Cuff");if(b)PoliceChapterOne.Play(b,"Police Radio");
            yield return new WaitForSeconds(1.2f);
            if(s)PoliceChapterOne.AttachCuffs(s);GameFeedback.Emit(GameFeedbackEvent.Arrest,s.transform.position);
            yield return new WaitForSeconds(.8f);
            PoliceChapterOne.Play(o,"Police Lift Up");yield return new WaitForSeconds(.5f);
            s.Anim?.EndAction();PoliceChapterOne.Gait(s,"Suspect Cuffed Walk","Suspect Cuffed Stand");
            s.isHostile=false;
            if(PoliceCityMode.Career!=null)PoliceCityMode.Career.arrests++;
            mode.Report("ARRESTED. "+o.Data.AgentName+" walks him to custody. "+(b?b.Data.AgentName+" is free again.":""));
            if(b){b.SetActivityLocked(false,b.transform.position);engaged.Remove(b);}
            o.SetActivityLocked(false,o.transform.position);
            // Escort: the officer walks, the suspect follows one step behind. A parked car nearby takes him instead.
            PoliceChapterOne.Gait(o,"Police Escort Walk","Police Escort Stand");
            var station=mode.Station;o.TryCommandMoveTo(CityGameplay.ReachableApproach(station,station+Vector3.right*2));
            s.SetCinematicIdle(false);
            float escortUntil=Time.time+120;
            while(s&&o&&o.IsAlive&&Time.time<escortUntil)
            {
                var car=PolicePatrolVehicle.All.FirstOrDefault(c=>c&&!c.IsDriving&&Flat(c.transform.position,s.transform.position)<9f);
                if(car)
                {
                    var door=car.transform.position-car.transform.right*2.2f;
                    o.SetActivityLocked(true,door);PoliceChapterOne.Place(s,door);PoliceChapterOne.Face(s.transform,car.transform.position);
                    PoliceChapterOne.Place(o,door-car.transform.forward*.9f);PoliceChapterOne.Face(o.transform,door);
                    var doorRig=car.GetComponentInChildren<PoliceCarDoors>();doorRig?.Open(PoliceCarDoors.RearLeft);
                    PoliceChapterOne.Play(o,"Police Seat Suspect");PoliceChapterOne.Play(s,"Suspect Into Car");
                    yield return new WaitForSeconds(1.4f);
                    doorRig?.Close(PoliceCarDoors.RearLeft);
                    o.SetActivityLocked(false,door);break;
                }
                if(Flat(s.transform.position,station)<6f)break;
                var behind=o.transform.position-o.transform.forward*1.3f;float d=Flat(s.transform.position,behind);
                if(Time.frameCount%12==0&&d>1.4f)s.TryBeginEscort(behind,d>5f);
                if(Time.frameCount%60==0&&Flat(o.CommandDestination,station)>10f&&!o.IsActivityLocked)o.TryCommandMoveTo(CityGameplay.ReachableApproach(station,station+Vector3.right*2));
                yield return null;
            }
            if(o)PoliceChapterOne.Gait(o,null,null);
            if(s){s.gameObject.SetActive(false);}
            Booked++;
            if(PoliceCityMode.Career!=null){PoliceCityMode.Career.booked++;PoliceCityMode.Career.trust=Mathf.Min(100,PoliceCityMode.Career.trust+2);PoliceCityMode.Career.officers.Money+=150;}
            mode.Report("BOOKED · +£150 · trust +2.");GameFeedback.Emit(GameFeedbackEvent.TaskComplete,station);
            GameManager.Save();
        }
        finally
        {
            engaged.Remove(s);foreach(var a in team){engaged.Remove(a);if(a&&a.IsActivityLocked)a.SetActivityLocked(false,a.transform.position);}
        }
    }
}
