using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Things traffic must brake for that are not road incidents: the player's police car and anyone on foot standing
/// in a lane (client, 09 Dec: "car ke andar se car guzr rahi he", officers walking through cars).
/// TrafficManager asks <see cref="Blocks"/> per car; followers then queue through the existing GPU spacing.
/// </summary>
public static class TrafficBlockers
{
    static readonly List<Transform> vehicles=new List<Transform>();
    static readonly List<NavMeshAgent> walkers=new List<NavMeshAgent>();
    static float walkerScan=-1;

    /// <summary>Register a player-controlled vehicle (police car, van). Removed automatically when destroyed.</summary>
    public static void AddVehicle(Transform t){if(t&&!vehicles.Contains(t))vehicles.Add(t);}
    public static void RemoveVehicle(Transform t){vehicles.Remove(t);}

    public static bool Any
    {
        get
        {
            vehicles.RemoveAll(v=>!v);
            if(Time.time>walkerScan){walkerScan=Time.time+.5f;walkers.Clear();walkers.AddRange(Object.FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None));}
            return vehicles.Count>0||walkers.Count>0;
        }
    }

    /// <summary>True when a car at <paramref name="position"/> heading <paramref name="forward"/> would hit a blocker.</summary>
    public static bool Blocks(Vector3 position,Vector3 forward)
    {
        forward.y=0;if(forward.sqrMagnitude<.01f)return false;forward.Normalize();
        float carLength=ITHappy.TrafficSpawner.CityCarLength;
        // Cars: a full car length of clearance ahead, ~a lane wide.
        foreach(var v in vehicles)
            if(v&&v.gameObject.activeInHierarchy&&Ahead(v.position-position,forward,carLength*.5f,carLength*1.25f,carLength*.32f))return true;
        // People: only when they are actually in this car's lane, not on the pavement beside it.
        foreach(var w in walkers)
        {
            if(!w||!w.isActiveAndEnabled||!w.gameObject.activeInHierarchy)continue;
            if(Ahead(w.transform.position-position,forward,carLength*.3f,carLength*.5f+3.5f,carLength*.2f))return true;
        }
        return false;
    }

    static bool Ahead(Vector3 delta,Vector3 forward,float behind,float ahead,float halfWidth)
    {
        if(Mathf.Abs(delta.y)>3f)return false;
        delta.y=0;
        float along=Vector3.Dot(delta,forward);
        if(along<-behind||along>ahead)return false;
        return Vector3.Cross(delta,forward).sqrMagnitude<halfWidth*halfWidth;
    }
}
