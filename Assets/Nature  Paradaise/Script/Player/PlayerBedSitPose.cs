using UnityEngine;

/// <summary>Blends into an existing seated bed pose; active only during the short sleep transition.</summary>
[DefaultExecutionOrder(1400),DisallowMultipleComponent]
public sealed class PlayerBedSitPose : MonoBehaviour
{
    [SerializeField,Range(0,1),Tooltip("Seated moment in Wake Up Bed. The original animation asset is sampled once and remains unchanged.")]
    float seatedMoment=.8f;
    struct Pose
    {
        public Vector3 position,scale;public Quaternion rotation;
        public Pose(Transform bone){position=bone.localPosition;rotation=bone.localRotation;scale=bone.localScale;}
    }
    Animator rig;
    Transform visual,hips;
    Transform[] bones;
    Pose[] from,to;
    Vector3 visualPosition,startHips,targetHips;
    Quaternion visualRotation;
    bool wasEnabled,active;
    float elapsed,duration;
    public bool IsSeated=>active&&!rising&&elapsed>=duration;
    public bool IsActive=>active;
    /// <summary>Where the pelvis is now, for tests.</summary>
    public Vector3 Hips=>hips!=null?hips.position:transform.position;

    /// <summary>How somebody sits, in degrees: leaning back, thighs down against that, lower legs stretched.</summary>
    public struct Lean{public float back,thighs,shins;}
    Lean lean;
    bool rising,breathes;
    Vector3 standHips;
    Transform spine;
    /// <summary>The seat moved (a swing): the pelvis goes with it.</summary>
    public void Follow(Vector3 seat)=>targetHips=seat;
    /// <summary>Sits down on any seat outdoors; the body must be turned to the front of the seat by the caller.</summary>
    public bool Begin(Animator animator,Vector3 seat,float seconds,Lean how)
    {
        next=how;outdoors=true;
        bool ok=Begin(animator,seat,seconds);
        outdoors=false;next=default;
        return ok;
    }
    Lean next;
    bool outdoors;
    /// <summary>The way back: up from the seat to where the player's feet are now.</summary>
    public void Rise(float seconds)
    {
        if(!active||rising)return;
        rising=true;elapsed=0;duration=Mathf.Max(.01f,seconds);
        startHips=transform.TransformPoint(standHips);
    }
    void Bend(string part,float degrees)
    {
        if(Mathf.Abs(degrees)<.01f)return;
        foreach(var bone in bones)
            if(bone.name.EndsWith("Left"+part)||bone.name.EndsWith("Right"+part)) // LeftLeg is not LeftUpLeg
                bone.rotation=Quaternion.AngleAxis(degrees,transform.right)*bone.rotation;
    }

    /// <summary>Captures the current pose and blends the pelvis onto the mattress edge.</summary>
    public bool Begin(Animator animator,Vector3 seat,float seconds)
    {
        End();
        if(animator==null||animator.runtimeAnimatorController==null)return false;
        AnimationClip clip=null;
        foreach(var candidate in animator.runtimeAnimatorController.animationClips)
            if(candidate.name.Replace(" ","").Replace("_","").ToLowerInvariant().Contains("wakeupbed")){clip=candidate;break;}
        if(clip==null)return false;
        rig=animator;bones=rig.GetComponentsInChildren<Transform>();
        foreach(var bone in bones)if(bone.name is "mixamorig:Hips" or "Hips"){hips=bone;break;}
        if(hips==null){rig=null;return false;}
        visual=rig.transform;while(visual.parent!=null&&visual.parent!=transform)visual=visual.parent;
        visualPosition=visual.localPosition;visualRotation=visual.localRotation;
        wasEnabled=rig.enabled;startHips=hips.position;targetHips=seat;
        from=new Pose[bones.Length];to=new Pose[bones.Length];
        for(int i=0;i<bones.Length;i++)from[i]=new Pose(bones[i]);
        rig.enabled=false;
        clip.SampleAnimation(rig.gameObject,clip.length*seatedMoment);
        lean=next;breathes=outdoors;spine=null;
        if(outdoors)
        {
            Bend("UpLeg",lean.thighs);Bend("Leg",-lean.shins);
            foreach(var bone in bones)if(bone.name.EndsWith("Spine1")){spine=bone;break;}
        }
        for(int i=0;i<bones.Length;i++)to[i]=new Pose(bones[i]);
        active=true;elapsed=0;duration=Mathf.Max(.01f,seconds);rising=false;standHips=transform.InverseTransformPoint(startHips);Apply(0);
        return true;
    }
    void LateUpdate()
    {
        if(!active)return;
        if(rig==null||hips==null){End();return;}
        elapsed+=Mathf.Min(Time.unscaledDeltaTime,.05f);
        float weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/duration));
        if(rising&&elapsed>=duration){End();return;}
        Apply(rising?1-weight:weight);
    }
    void Apply(float weight)
    {
        visual.localPosition=visualPosition;visual.localRotation=visualRotation;
        for(int i=0;i<bones.Length;i++)if(bones[i]!=null)
        {
            bones[i].localPosition=Vector3.Lerp(from[i].position,to[i].position,weight);
            bones[i].localRotation=Quaternion.Slerp(from[i].rotation,to[i].rotation,weight);
            bones[i].localScale=Vector3.Lerp(from[i].scale,to[i].scale,weight);
        }
        if(lean.back!=0)visual.rotation=Quaternion.AngleAxis(-lean.back*weight,transform.right)*visual.rotation;
        if(breathes&&spine!=null)spine.rotation=Quaternion.AngleAxis(Mathf.Sin(Time.time*1.7f)*1.3f*weight,transform.right)*spine.rotation;
        visual.position+=Vector3.Lerp(startHips,targetHips,weight)-hips.position;
    }
    /// <summary>Restores normal animation and the original visual offset before standing on the floor.</summary>
    public void End()
    {
        if(!active)return;
        active=rising=false;
        for(int i=0;i<bones.Length;i++)if(bones[i]!=null)
        {bones[i].localPosition=from[i].position;bones[i].localRotation=from[i].rotation;bones[i].localScale=from[i].scale;}
        if(visual!=null){visual.localPosition=visualPosition;visual.localRotation=visualRotation;}
        if(rig!=null){rig.enabled=wasEnabled;if(wasEnabled){rig.Rebind();rig.Update(0);}}
        rig=null;hips=null;visual=null;bones=null;from=to=null;
    }
    void OnDisable()=>End();
}
