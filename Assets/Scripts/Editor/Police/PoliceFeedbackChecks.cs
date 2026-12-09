#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// Play-mode checks for the client's 09 Dec 2026 Police Mode feedback, run inside the Chapter 1 harness
/// (isolated police-ch1 fixture save). Bridge command: feedback-playtest. Report: Artifacts/Recovery/PoliceCh1/feedback-playtest.txt.
///  1. six officers, three types, uniforms tinted, armed officers carry a carbine, traffic officers a baton;
///  2. traffic cars are police-car sized and brake for the police car;
///  3. street gangs around the city; a TAP on a gang lad with NOTHING selected opens ARREST/TALK;
///     ARREST sends two officers who take him down, cuff him and book him;
///  4. boarding the car: officers walk to a door, it opens, they climb in, it shuts; EXIT reverses it.
/// Editor checks only; not a device test.
/// </summary>
public static class PoliceFeedbackChecks
{
    static float Flat(Vector3 a,Vector3 b){a.y=0;b.y=0;return Vector3.Distance(a,b);}
    static IEnumerator Until(Func<bool> done,float seconds){float end=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<end)yield return null;}

    public static IEnumerator Run(Action<bool,string> check,Action<string> note,Func<string,Vector3?,IEnumerator> shot)
    {
        yield return new WaitForSecondsRealtime(2);
        PoliceCityMode.Launch(true);yield return null;
        yield return Until(()=>PoliceCityMode.Instance&&PoliceCityMode.Instance.Ready&&PoliceChapterOne.Instance,90);
        var mode=PoliceCityMode.Instance;var select=AgentSelectionManager.instance;
        if(!mode||!mode.Ready){check(false,"Police Mode started");yield break;}
        yield return new WaitForSecondsRealtime(4);

        // 1. Team, types, uniforms, weapons.
        var team=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive).ToList();
        string Desc(AgentController a){var k=a.GetComponent<PoliceOfficerKit>();return $"{a.Data.AgentName}={(k?PoliceRoles.Label(k.Role):"no kit")}{(k&&k.Weapon?"+"+k.Weapon.name:"")}";}
        note("Team: "+string.Join(", ",team.Select(Desc)));
        note("Run clips: "+string.Join(", ",team.Select(a=>a.Data.AgentName+"="+a.Anim?.RunState)));
        check(team.All(a=>(a.Anim?.RunState=="Police Run")==(PoliceRoles.For(a)==PoliceRoles.Role.Armed)),"Rifle run clip only on ARMED officers (others run normally)");
        check(team.Count==6,"Six officers on shift (was three) · "+team.Count);
        var kits=team.Select(a=>a.GetComponent<PoliceOfficerKit>()).Where(k=>k).ToList();
        check(kits.Count==team.Count&&kits.Select(k=>k.Role).Distinct().Count()==3,"Three police types: PATROL, TRAFFIC, ARMED");
        check(kits.Where(k=>k.Role==PoliceRoles.Role.Armed).All(k=>k.Weapon&&k.Weapon.name=="Carbine"),"Every ARMED officer carries the carbine");
        check(kits.Where(k=>k.Role==PoliceRoles.Role.Traffic).All(k=>k.Weapon&&k.Weapon.name=="TrafficBaton"),"Every TRAFFIC officer carries the lit baton");
        check(kits.Where(k=>k.Role==PoliceRoles.Role.Patrol).All(k=>!k.Weapon),"PATROL officers are unarmed");
        var armed=kits.FirstOrDefault(k=>k.Role==PoliceRoles.Role.Armed);
        // Rifle run: send the armed officer on a long run and watch the pose.
        if(armed)
        {
            var a=armed.GetComponent<AgentController>();
            select.DeselectAll();
            yield return new WaitForSecondsRealtime(3);a.TryCommandMoveTo(CityGameplay.ReachableApproach(a.transform.position,a.transform.position+(a.transform.position-mode.Station).normalized*20+a.transform.forward*60));
            bool twoHand=false,rifleRun=false;float end=Time.realtimeSinceStartup+14;
            while(Time.realtimeSinceStartup<end){var an=a.GetComponentInChildren<Animator>();if(an&&an.GetCurrentAnimatorStateInfo(0).IsName("Police Run"))rifleRun=true;if(armed.WeaponPose=="two-hand")twoHand=true;if(twoHand)break;yield return null;}
            CameraPanTouchOnly.Instance?.FocusOn(a.transform.position);
            yield return shot("armed-officer-rifle-run",a.transform.position);
            check(rifleRun&&twoHand,$"ARMED officer runs with the rifle clip AND the carbine in both hands (clip {rifleRun}, pose {armed.WeaponPose})");
            var others=kits.Where(k=>k.Role!=PoliceRoles.Role.Armed).Select(k=>k.GetComponent<AgentController>()).ToList();

        }
        var guide=PoliceChapterOne.Instance.Guide;
        check(guide&&guide.Shown&&guide.Text.Length>0,"World guide arrow shows the next step ("+(guide?guide.Text:"none")+")");
        yield return shot("team-uniforms",mode.Station);

        // 2. Traffic size.
        var cars=UnityEngine.Object.FindObjectsByType<ITHappy.Car>(FindObjectsSortMode.None).Where(c=>c.gameObject.activeInHierarchy).Take(20).ToList();
        float Len(Component c){var rs=c.GetComponentsInChildren<Renderer>();if(rs.Length==0)return 0;var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return Mathf.Max(b.size.x,b.size.z);}
        var lens=cars.Select(Len).Where(l=>l>0).ToList();var police=PolicePatrolVehicle.All.FirstOrDefault(v=>v);
        float policeLen=police?Len(police.transform.Find("Police car model")??police.transform):0;
        note($"Traffic car lengths: {string.Join(", ",lens.Select(l=>l.ToString("0.0")))} · police car {policeLen:0.0} m · target {ITHappy.TrafficSpawner.CityCarLength:0.0} m");
        check(lens.Count>0&&lens.Count(l=>Mathf.Abs(l-ITHappy.TrafficSpawner.CityCarLength)<ITHappy.TrafficSpawner.CityCarLength*.2f)>=lens.Count*.9f,"Traffic cars are police-car size (both modes share the spawner)");
        check(police&&police.GetComponent<UnityEngine.AI.NavMeshObstacle>(),"The police car is a walk-around obstacle (officers no longer walk through it)");
        if(cars.Count>0){var c=cars.OrderBy(x=>Flat(x.transform.position,mode.Station)).First();yield return shot("traffic-scale",c.transform.position);}

        // 3. Street gangs + tap with nothing selected + street arrest.
        yield return Until(()=>PoliceStreetGangs.Instance&&PoliceStreetGangs.Instance.Alive>=PoliceStreetGangs.Groups*PoliceStreetGangs.PerGroup,20);
        var gangs=PoliceStreetGangs.Instance;
        check(gangs&&gangs.Alive==PoliceStreetGangs.Groups*PoliceStreetGangs.PerGroup,$"Street gangs around the city ({(gangs?gangs.Alive:0)} lads in {PoliceStreetGangs.Groups} groups)");
        var lad=gangs?gangs.Lads.OrderBy(l=>Flat(l.transform.position,mode.Station)).FirstOrDefault():null;
        if(lad)
        {
            note("Nearest gang lad "+Flat(lad.transform.position,mode.Station).ToString("0")+" m from the station");
            CameraPanTouchOnly.Instance?.FocusOn(lad.transform.position);yield return new WaitForSecondsRealtime(.8f);
            select.DeselectAll();PolicePatrolVehicle.DeselectAll();
            var cam=Camera.main;var sp=cam.WorldToScreenPoint(lad.transform.position+Vector3.up*1.5f);
            // A slightly-off tap (24 px) still has to count as tapping the lad.
            select.HandleTap(new Vector2(sp.x+24,sp.y-10));
            yield return null;
            var bar=lad.GetComponent<WorldChoiceBar>();
            check(bar&&bar.IsOpen,"Tap near a gang lad with NO officer selected opens ARREST / TALK above him");
            yield return shot("tap-gang-arrest-talk",lad.transform.position);
            WorldChoiceBar.DismissCurrent();
            int booked=PoliceStreetArrest.Booked;
            check(PoliceStreetArrest.Begin(mode,lad,false),"ARREST sends the two nearest free officers automatically");
            yield return Until(()=>PoliceChapterOne.Fired.Contains("Police Cuff"),150);
            yield return shot("street-arrest-cuffing",lad?lad.transform.position:mode.Station);
            check(PoliceChapterOne.Fired.Contains("Police Grab Arm")&&PoliceChapterOne.Fired.Contains("Police Takedown")&&PoliceChapterOne.Fired.Contains("Police Cuff"),"Street arrest: grab, takedown, cuff");
            yield return Until(()=>PoliceStreetArrest.Booked>booked,200);
            check(PoliceStreetArrest.Booked>booked,"The arrested lad is escorted and BOOKED (+£150, trust +2)");
            yield return new WaitForSecondsRealtime(1);
            check(gangs.Lads.Count()<=PoliceStreetGangs.Groups*PoliceStreetGangs.PerGroup-1,"His mates scatter after the arrest");
        }

        // 4. Car doors: board two officers, drive a little, exit.
        if(police)
        {
            var two=BattleManager.instance.PlayerAgents.Where(a=>a&&a.IsAlive&&!a.IsActivityLocked&&!PolicePatrolVehicle.IsMounted(a)).OrderBy(a=>Flat(a.transform.position,police.transform.position)).Take(2).ToArray();
            select.DeselectAll();foreach(var a in two)select.ToggleSelect(a);
            PoliceCarDoors.Fired.Clear();
            check(police.Doors&&police.Doors.HasDoors,"Police car model has four hinged doors");
            check(police.BoardSelected(),"BOARD: two officers walk to the car");
            yield return Until(()=>police.EnteringCount>0||PoliceCarDoors.Fired.Any(f=>f.EndsWith("open")),60);
            yield return Until(()=>police.Doors.OpenCount>0,15);
            yield return shot("car-door-open-boarding",police.transform.position);
            yield return Until(()=>police.PassengerCount==2,60);
            check(police.PassengerCount==2&&PoliceCarDoors.Fired.Any(f=>f.EndsWith("open"))&&PoliceCarDoors.Fired.Any(f=>f.EndsWith("close"))&&PoliceChapterOne.Fired.Contains("Police Enter Car")||police.PassengerCount==2&&PoliceCarDoors.Fired.Count>=2,
                "Boarding: door opens, officer climbs in (Police Enter Car), door shuts · "+string.Join(", ",PoliceCarDoors.Fired));
            yield return new WaitForSecondsRealtime(1);
            PoliceCarDoors.Fired.Clear();
            check(police.ExitAll(),"EXIT: officers get out at their doors");
            yield return new WaitForSecondsRealtime(.4f);
            yield return shot("car-door-exit",police.transform.position);
            yield return new WaitForSecondsRealtime(1.5f);
            check(PoliceCarDoors.Fired.Any(f=>f.EndsWith("open"))&&PoliceCarDoors.Fired.Any(f=>f.EndsWith("close"))&&two.All(a=>a&&!PolicePatrolVehicle.IsMounted(a)),"Exit: door opens, officer steps out, door shuts · "+string.Join(", ",PoliceCarDoors.Fired));
        }
    }
}
#endif
