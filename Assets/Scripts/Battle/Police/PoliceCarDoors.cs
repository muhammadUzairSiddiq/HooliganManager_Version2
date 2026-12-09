using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Swinging doors on the police car (client, 09 Dec 2026: "door open close and sit animation").
/// The car model is split in Blender (Tools/Blender/police_car_doors.py) into the body plus four door meshes
/// named Door_FL / Door_FR / Door_RL / Door_RR whose origins sit on the hinge line. This rig finds them under
/// the car and swings them open/closed around the hinge with a short ease. A car without doors is a no-op.
/// </summary>
public sealed class PoliceCarDoors : MonoBehaviour
{
    public const int FrontLeft=0,FrontRight=1,RearLeft=2,RearRight=3;
    static readonly string[] names={"Door_FL","Door_FR","Door_RL","Door_RR"};
    readonly Transform[] doors=new Transform[4];
    readonly Quaternion[] closed=new Quaternion[4];
    readonly float[] openness=new float[4];
    readonly Coroutine[] running=new Coroutine[4];
    public const float OpenAngle=68f,Seconds=.35f;
    public bool HasDoors {get;private set;}
    public Transform DoorTransform(int door)=>door>=0&&door<4?doors[door]:null;
    public int OpenCount {get;private set;}
    /// <summary>Door clips that have played (playtest evidence).</summary>
    public static readonly HashSet<string> Fired=new HashSet<string>();

    void Awake()
    {
        foreach(var t in GetComponentsInChildren<Transform>(true))
            for(int i=0;i<4;i++)if(t.name==names[i]||t.name.StartsWith(names[i]+".")){doors[i]=t;closed[i]=t.localRotation;HasDoors=true;}
    }
    public static PoliceCarDoors Ensure(GameObject car){if(!car)return null;var rig=car.GetComponentInChildren<PoliceCarDoors>();if(!rig)rig=car.AddComponent<PoliceCarDoors>();return rig;}
    public static int Side(Transform car,Vector3 from,bool rear)=>Vector3.Dot(from-car.position,car.right)<0?(rear?RearLeft:FrontLeft):(rear?RearRight:FrontRight);
    public void Open(int door)=>Swing(door,1);
    public void Close(int door)=>Swing(door,0);
    public void CloseAll(){for(int i=0;i<4;i++)Swing(i,0);}
    void Swing(int door,float target)
    {
        if(door<0||door>3||!doors[door])return;
        Fired.Add(names[door]+(target>0?" open":" close"));
        if(running[door]!=null)StopCoroutine(running[door]);
        running[door]=StartCoroutine(Animate(door,target));
    }
    IEnumerator Animate(int door,float target)
    {
        float from=openness[door];
        // Front-edge hinge, vertical axis: +yaw swings a left door rearward-out, -yaw a right door.
        float sign=door==FrontLeft||door==RearLeft?1:-1;
        for(float t=0;t<1;t+=Time.deltaTime/Seconds)
        {
            float e=Mathf.SmoothStep(0,1,t);openness[door]=Mathf.Lerp(from,target,e);
            doors[door].localRotation=closed[door]*Quaternion.Euler(0,sign*OpenAngle*openness[door],0);
            yield return null;
        }
        openness[door]=target;doors[door].localRotation=closed[door]*Quaternion.Euler(0,sign*OpenAngle*target,0);
        int count=0;foreach(var o in openness)if(o>.5f)count++;OpenCount=count;running[door]=null;
    }
}
