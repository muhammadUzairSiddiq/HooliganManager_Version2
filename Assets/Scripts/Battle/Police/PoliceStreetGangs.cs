using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Street gangs around the city in Police Mode (client, 09 Dec 2026: "itne bare city me srf 3 police wale ... and
/// 3 gang wale"). Groups of gang lads hang about at city hotspots away from the station, shouting. Each one is a
/// red-ring, tappable person: tap → ARREST / TALK (PoliceStreetArrest). When one of a group is arrested the rest
/// scatter; a cleared hotspot is refilled by a new group after a while so the city never goes quiet.
/// </summary>
public sealed class PoliceStreetGangs : MonoBehaviour
{
    public static PoliceStreetGangs Instance {get;private set;}
    static readonly string[] firms={"RIVERSIDE","EASTGATE","NORTH END"};
    static readonly Color[] colors={new Color(.75f,.15f,.15f),new Color(.55f,.18f,.6f),new Color(.2f,.5f,.25f)};
    public const int Groups=3,PerGroup=3;
    sealed class Group{public string firm;public Vector3 spot;public readonly List<EnemyController> lads=new List<EnemyController>();public float refill;public bool scattered;}
    readonly List<Group> groups=new List<Group>();
    PoliceCityMode mode;
    public int Alive=>groups.Sum(g=>g.lads.Count(l=>l&&l.IsAlive&&l.gameObject.activeInHierarchy));
    public IEnumerable<EnemyController> Lads=>groups.SelectMany(g=>g.lads).Where(l=>l&&l.IsAlive&&l.gameObject.activeInHierarchy);

    public static PoliceStreetGangs Begin(PoliceCityMode mode)
    {
        if(Instance)return Instance;
        var go=new GameObject("Police street gangs");Instance=go.AddComponent<PoliceStreetGangs>();Instance.mode=mode;
        Instance.StartCoroutine(Instance.Run());return Instance;
    }
    void OnDestroy(){if(Instance==this)Instance=null;}

    IEnumerator Run()
    {
        while(!mode||!mode.Ready||!BattleManager.instance||!CityGameplay.Instance)yield return null;
        yield return new WaitForSeconds(2f);
        var spots=Hotspots();
        for(int i=0;i<Mathf.Min(Groups,spots.Count);i++){var g=new Group{firm=firms[i%firms.Length],spot=spots[i]};groups.Add(g);Fill(g,i);}
        Debug.Log($"[PoliceGangs] {groups.Count} groups, {Alive} lads at "+string.Join(" | ",groups.Select(g=>$"{g.firm} {Vector3.Distance(g.spot,mode.Station):0}m")));
        while(true)
        {
            for(int i=0;i<groups.Count;i++)
            {
                var g=groups[i];
                // One of the group was arrested: the rest scatter (and leave).
                if(!g.scattered&&g.lads.Any(l=>!l||!l.gameObject.activeInHierarchy||!l.isHostile||PoliceStreetArrest.IsEngaged(l)))
                {
                    g.scattered=true;g.refill=Time.time+90;
                    foreach(var l in g.lads.Where(l=>l&&l.gameObject.activeInHierarchy&&l.isHostile&&!PoliceStreetArrest.IsEngaged(l)))StartCoroutine(Scatter(l));
                    mode.Report($"{g.firm} lads scatter.");
                }
                if(g.scattered&&Time.time>g.refill&&g.lads.All(l=>!l||!l.gameObject.activeInHierarchy)){g.lads.Clear();g.scattered=false;Fill(g,i);mode.Report($"New trouble: {g.firm} lads gathering.");}
            }
            yield return new WaitForSeconds(.5f);
        }
    }

    List<Vector3> Hotspots()
    {
        // Street corners on rings around the station, reachable on foot from it and visible to the camera.
        var station=mode.Station;var avoid=mode.Story?mode.Story.Anchor:station;
        var list=new List<Vector3>();var spare=new List<Vector3>();var path=new UnityEngine.AI.NavMeshPath();
        int noMesh=0,rejected=0,noPath=0,hidden=0;
        // The station point itself can sit on a kerb edge: path from the nearest walkable point.
        var from=UnityEngine.AI.NavMesh.SamplePosition(station,out var sHit,8f,UnityEngine.AI.NavMesh.AllAreas)?sHit.position:station;
        float start=Random.Range(0f,360f);
        foreach(float reach in new[]{95f,130f,170f,210f,260f})
        for(int i=0;i<12&&list.Count<Groups;i++)
        {
            var guess=station+Quaternion.Euler(0,start+i*30+reach,0)*Vector3.forward*reach;
            if(!UnityEngine.AI.NavMesh.SamplePosition(guess,out var hit,20f,UnityEngine.AI.NavMesh.AllAreas)){noMesh++;continue;}
            var p=hit.position;
            if(Mathf.Abs(p.y-from.y)>4f||Flat(p,avoid)<45||Flat(p,station)<70||list.Concat(spare).Any(q=>Flat(q,p)<60)){rejected++;continue;}
            if(!UnityEngine.AI.NavMesh.CalculatePath(from,p,UnityEngine.AI.NavMesh.AllAreas,path)||path.status==UnityEngine.AI.NavMeshPathStatus.PathInvalid){noPath++;continue;}
            if(!PoliceCityMode.CameraClear(p)){hidden++;spare.Add(p);continue;}
            list.Add(p);
        }
        // Camera-clear corners first; otherwise any reachable street corner (the camera pans to it).
        foreach(var p in spare)if(list.Count<Groups)list.Add(p);
        Debug.Log($"[PoliceGangs] hotspots {list.Count} (no navmesh {noMesh}, too close/high {rejected}, no path {noPath}, camera-hidden {hidden})");
        return list;
    }

    void Fill(Group g,int index)
    {
        var color=colors[index%colors.Length];
        for(int k=0;k<PerGroup;k++)
        {
            var p=g.spot+Quaternion.Euler(0,k*120+index*40,0)*Vector3.forward*2.2f;
            var e=BattleManager.instance.SpawnMatchdayFighter(p,g.firm,color,100,0,MatchdayUnitRole.RivalSupporter,g.firm+" CORNER",true,true);
            if(!e)continue;
            e.HoldFire(true);e.isHostile=true;var march=e.GetComponent<MatchdayMarch>();if(march)march.enabled=false;
            e.SetCinematicIdle(true);PoliceChapterOne.Face(e.transform,g.spot);
            PoliceChapterOne.Gait(e,null,k==0?"Suspect Shout":"Suspect Drink");
            PoliceChapterOne.Ring(e,2);
            if(k==0)PoliceChapterOne.Label(e.transform,g.firm+" GANG · TAP TO ARREST",color*1.4f);
            g.lads.Add(e);
        }
    }

    IEnumerator Scatter(EnemyController l)
    {
        l.isHostile=false;l.SetCinematicIdle(false);PoliceChapterOne.Gait(l,null,null);
        var away=CityGameplay.ReachableApproach(l.transform.position,l.transform.position+Quaternion.Euler(0,Random.Range(-60f,60f),0)*(l.transform.position-mode.Station).normalized*40);
        l.TryBeginEscort(away,true);
        float until=Time.time+15;while(l&&Time.time<until&&Flat(l.transform.position,away)>2)yield return null;
        if(l)l.gameObject.SetActive(false);
    }
    static float Flat(Vector3 a,Vector3 b){a.y=0;b.y=0;return Vector3.Distance(a,b);}
}
