using System.Collections.Generic;
using UnityEngine;

/// <summary>Bone-following rod, bend, splash and temporary catch presentation.</summary>
[DefaultExecutionOrder(1200)]
public sealed class FishingPresentation : MonoBehaviour
{
    FishingSystem owner;
    PlayerHeldTools heldTools;
    PlayerToolVisualCatalog toolVisuals;
    PlayerToolVisualCatalog.Entry rodEntry;
    GameObject rodPrefab;
    Animator animator;
    Transform rightHand, leftHand, head, rod, catchVisual;
    // Catch show-off: the catch leaps from the water to over the head; the rod is twirled.
    Vector3 catchFrom;
    float catchStart, catchLength, twirlStart = -1f, nextSparkle;
    FishRarity catchRarity;
    bool catchIsJunk;
    // A small reel on the rod that spins while reeling.
    Transform reelRoot, reelSpinner;
    float rodLean;
    public bool HasCatchDisplay => catchVisual != null;
    public Vector3 CatchLabelPoint => catchVisual != null ? catchVisual.position : transform.position + Vector3.up * 1.2f;
    public Vector3 BodyPoint => transform.position + Vector3.up * 1.1f;
    public Vector3 HeadPoint => head != null ? head.position + Vector3.up * 0.35f : transform.position + Vector3.up * 2.1f;
    Transform importedRodTip;
    Mesh importedRodMesh;
    MeshFilter importedRodFilter;
    Vector3[] rodRestVertices, rodVertices, rodRestNormals, rodNormals;
    Vector3 rodRestTip;
    float previousBend=-1f;
    LineRenderer rodCurve;
    Material rodCurveMaterial;
    LineRenderer castMarker;
    Material bobberMaterial;
    readonly List<Material> materials = new();
    readonly List<Material> catchMaterials = new();
    readonly Dictionary<Color, Material> sharedColors = new();
    public Vector3 RodTip => importedRodTip != null ? importedRodTip.position : rodCurve != null ? rod.TransformPoint(rodCurve.GetPosition(rodCurve.positionCount - 1)) : transform.position + Vector3.up * 2f;

    public void Bind(FishingSystem system, Animator rig)
    {
        owner = system; animator = rig;
        heldTools=GetComponent<PlayerHeldTools>();
        rightHand = Bone(HumanBodyBones.RightHand, "mixamorig:RightHand");
        leftHand = Bone(HumanBodyBones.LeftHand, "mixamorig:LeftHand");
        head = Bone(HumanBodyBones.Head, "mixamorig:Head");
    }
    Transform Bone(HumanBodyBones bone, string name)
    {
        if(animator == null) return null;
        if(animator.isHuman) return animator.GetBoneTransform(bone);
        foreach(Transform child in animator.GetComponentsInChildren<Transform>(true)) if(child.name == name) return child;
        return null;
    }
    Material MakeMaterial(Color color, bool temporary = false)
    {
        // Persistent parts (rod, reel, every new bobber) share one material per colour.
        if (!temporary && sharedColors.TryGetValue(color, out Material shared) && shared != null) return shared;
        Material material = ToonWorldStyle.CreateMaterial(color); (temporary ? catchMaterials : materials).Add(material);
        if (!temporary) sharedColors[color] = material;
        return material;
    }
    GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type); part.name = name;
        part.transform.SetParent(parent, false); part.transform.localPosition = position; part.transform.localScale = scale;
        part.GetComponent<Collider>().enabled = false;
        part.GetComponent<Renderer>().sharedMaterial = MakeMaterial(color, parent == catchVisual); return part;
    }
    public GameObject CreateRod(int level)
    {
        toolVisuals ??= heldTools != null && heldTools.Catalog != null ? heldTools.Catalog :
            Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath);
        var entry = toolVisuals?.Find(PlayerToolType.FishingRod);
        GameObject prefab = entry?.PrefabForLevel(level);
        if (rod != null && rodPrefab == prefab) return rod.gameObject;

        ClearRod();
        rodPrefab = prefab;
        rodEntry = entry;
        if(prefab!=null)
        {
            rod=Instantiate(prefab,transform,false).transform;rod.name="HeldTool_FishingRod";
            foreach (Collider collider in rod.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            importedRodTip=rod.Find("RodTip");
            importedRodFilter=rod.GetComponentInChildren<MeshFilter>();
            if(importedRodFilter!=null && importedRodTip!=null &&
               importedRodFilter.sharedMesh!=null && importedRodFilter.sharedMesh.isReadable)
            {
                importedRodMesh=Instantiate(importedRodFilter.sharedMesh);importedRodFilter.sharedMesh=importedRodMesh;importedRodMesh.MarkDynamic();
                rodRestVertices=importedRodMesh.vertices;rodVertices=new Vector3[rodRestVertices.Length];rodRestNormals=importedRodMesh.normals;rodNormals=new Vector3[rodRestNormals.Length];rodRestTip=importedRodTip.localPosition;
            }
            LateUpdate();return rod.gameObject;
        }
        rod = new GameObject("Fishing Rod").transform;
        rod.SetParent(transform,false);
        Part(rod,"Handle",PrimitiveType.Cylinder,new Vector3(0f,0f,0.18f),new Vector3(0.055f,0.2f,0.055f),new Color(0.3f,0.16f,0.06f)).transform.localRotation=Quaternion.Euler(90f,0f,0f);
        rodCurve = new GameObject("Bendable Rod").AddComponent<LineRenderer>();
        rodCurve.transform.SetParent(rod,false); rodCurve.useWorldSpace=false; rodCurve.positionCount=16;
        rodCurve.startWidth=0.045f; rodCurve.endWidth=0.009f;
        rodCurveMaterial = new(Shader.Find("Sprites/Default")); rodCurve.sharedMaterial=rodCurveMaterial;
        rodCurve.startColor=new Color(0.45f,0.23f,0.08f); rodCurve.endColor=new Color(0.8f,0.62f,0.3f);
        LateUpdate(); return rod.gameObject;
    }

    void ClearRod()
    {
        if (rod != null) { rod.gameObject.SetActive(false); Destroy(rod.gameObject); }
        if (reelRoot != null) Destroy(reelRoot.gameObject);
        reelRoot = reelSpinner = null;
        if (importedRodMesh != null) Destroy(importedRodMesh);
        if (rodCurveMaterial != null) Destroy(rodCurveMaterial);
        rod = null;
        rodCurve = null;
        rodCurveMaterial = null;
        importedRodTip = null;
        importedRodFilter = null;
        importedRodMesh = null;
        rodRestVertices = rodVertices = rodRestNormals = rodNormals = null;
        previousBend = -1f;
    }
    void LateUpdate()
    {
        if(owner == null) return;
        UpdateCastMarker();
        // A hidden rod must not reposition the shared palm socket of the equipped work tool.
        if(rod != null && rod.gameObject.activeInHierarchy)
        {
            Vector3 facing = owner.RodFacing;
            facing.y = 0f;
            if(facing.sqrMagnitude < 0.01f) facing = transform.forward;
            Quaternion carryRotation = Quaternion.LookRotation(facing.normalized, Vector3.up) * Quaternion.Euler(-owner.CarryRodElevation, 0f, 0f);
            if(rodEntry!=null && heldTools!=null && heldTools.GripPoint!=null)
            {
                heldTools.SnapToGrip(rod,rodEntry);
                if(owner.State!=FishingState.Idle)rod.localRotation=owner.RodGripRotation;
            }
            else
            {
                rod.rotation=rightHand!=null?rightHand.rotation*owner.RodGripRotation:carryRotation;
                Vector3 gripPosition=rightHand!=null?rightHand.position:transform.position+Vector3.up*1.5f;
                rod.position=importedRodTip!=null?gripPosition:gripPosition-rod.forward*.18f;
                Vector3 parentScale=transform.lossyScale;
                rod.localScale=new Vector3(1f/Mathf.Max(.0001f,Mathf.Abs(parentScale.x)),1f/Mathf.Max(.0001f,Mathf.Abs(parentScale.y)),1f/Mathf.Max(.0001f,Mathf.Abs(parentScale.z)));
            }
            // Fighting a fish: the rod swings to the side it is pulled (against a run, or dragged along by it).
            rodLean=Mathf.Lerp(rodLean,owner.RodLean,Time.deltaTime*6f);
            if(Mathf.Abs(rodLean)>0.1f)rod.rotation=Quaternion.AngleAxis(rodLean,Vector3.up)*rod.rotation;
            float bend=owner.State==FishingState.Charging?owner.CastPower*0.45f:owner.State==FishingState.Casting?(0.2f+owner.CastPower*0.6f):0.05f+owner.RodLoad*0.55f;
            // A heavy fish makes the rod tip shudder; a leap leaves it bouncing slack.
            if(owner.FishRunning)bend+=Mathf.Sin(Time.time*(owner.Countering?34f:22f))*(owner.Countering?0.06f:0.04f);
            else if(owner.FishJumping)bend+=Mathf.Sin(Time.time*12f)*0.05f;
            else if(owner.State==FishingState.Minigame&&owner.IsReeling)bend+=Mathf.Sin(Time.time*18f)*0.015f;
            if(rodCurve!=null)for(int i=0;i<16;i++) { float t=i/15f; rodCurve.SetPosition(i,new Vector3(0f,-bend*t*t,2.1f*t)); }
            if(importedRodMesh!=null && rod.gameObject.activeInHierarchy && Mathf.Abs(previousBend-bend)>.002f) BendImportedRod(bend);
            // Celebration: the rod is twirled twice around the hand.
            if(twirlStart>=0f)
            {
                float t=(Time.time-twirlStart)/0.9f;
                if(t>=1f)twirlStart=-1f;
                else rod.rotation=Quaternion.AngleAxis(720f*Mathf.SmoothStep(0f,1f,t),Vector3.up)*rod.rotation;
            }
            UpdateReel();
            if(rodEntry!=null && heldTools!=null)heldTools.HoldRod(rod);
        }
        else if(reelRoot!=null)reelRoot.gameObject.SetActive(false);
        if(catchVisual != null) UpdateCatchDisplay();
    }

    void UpdateReel()
    {
        if(reelRoot==null)
        {
            reelRoot=new GameObject("Fishing Reel").transform;reelRoot.SetParent(transform,false);
            reelSpinner=new GameObject("Spool").transform;reelSpinner.SetParent(reelRoot,false);
            Part(reelRoot,"Reel Seat",PrimitiveType.Cube,new Vector3(0f,0.03f,0f),new Vector3(0.025f,0.04f,0.06f),new Color(0.2f,0.2f,0.22f));
            Part(reelSpinner,"Spool",PrimitiveType.Cylinder,Vector3.zero,new Vector3(0.075f,0.022f,0.075f),new Color(0.75f,0.76f,0.8f)).transform.localRotation=Quaternion.Euler(0f,0f,90f);
            Part(reelSpinner,"Handle Arm",PrimitiveType.Cube,new Vector3(0.03f,0f,0.022f),new Vector3(0.008f,0.012f,0.05f),new Color(0.2f,0.2f,0.22f));
            Part(reelSpinner,"Handle Knob",PrimitiveType.Sphere,new Vector3(0.042f,0f,0.045f),Vector3.one*0.018f,new Color(0.85f,0.3f,0.15f));
        }
        reelRoot.gameObject.SetActive(rod.gameObject.activeInHierarchy);
        Vector3 tip=RodTip;Vector3 along=tip-rod.position;
        if(along.sqrMagnitude<0.0001f)along=rod.forward;
        along.Normalize();
        Vector3 up=Vector3.ProjectOnPlane(rod.up,along);if(up.sqrMagnitude<0.0001f)up=Vector3.up;
        reelRoot.SetPositionAndRotation(rod.position+along*0.2f-up.normalized*0.045f,Quaternion.LookRotation(along,up));
        HeldItemVisuals.NormalizeAnchor(reelRoot);
        float speed=owner.IsReeling?(owner.FishTired?1500f:1100f):owner.FishRunning&&!owner.Countering?-1400f:owner.State==FishingState.Catching?700f:owner.State==FishingState.Casting?-900f:0f;
        if(speed!=0f)reelSpinner.Rotate(Vector3.right,speed*Time.deltaTime,Space.Self);
    }

    void UpdateCatchDisplay()
    {
        if(worldCamera==null||!worldCamera.isActiveAndEnabled)worldCamera=Camera.main;
        Vector3 across=worldCamera!=null?worldCamera.transform.right:transform.right;across.y=0f;
        if(across.sqrMagnitude<0.001f)across=transform.right;
        across.Normalize();
        Vector3 toCamera=worldCamera!=null?-worldCamera.transform.forward:-transform.forward;toCamera.y=0f;toCamera=toCamera.sqrMagnitude>0.001f?toCamera.normalized:Vector3.back;
        // Held in the free (left) hand in front of the body, gripped near the tail, its side turned to the camera.
        Vector3 hand=leftHand!=null?leftHand.position:transform.position+Vector3.up*1.15f-across*0.25f;
        float held=Mathf.Min(catchLength,1.9f);
        Vector3 inHand=hand+toCamera*0.18f+Vector3.up*0.05f-across*(held*0.32f);
        float t=Mathf.Clamp01((Time.time-catchStart)/0.65f);
        Vector3 position;
        if(t<1f)
        {
            // Out of the water in an arc, into the hand.
            position=Vector3.Lerp(catchFrom,inHand,Mathf.SmoothStep(0f,1f,t))+Vector3.up*(Mathf.Sin(t*Mathf.PI)*(0.9f+held*0.3f));
        }
        else position=inHand+Vector3.up*(Mathf.Sin((Time.time-catchStart)*3.2f)*0.015f);
        float wiggle=catchIsJunk?Mathf.Sin(Time.time*2f)*4f:Mathf.Sin(Time.time*(t<1f?18f:6f))*(t<1f?30f:9f);
        Vector3 screenUp=worldCamera!=null?worldCamera.transform.up:Vector3.up;
        Quaternion rotation=Quaternion.LookRotation(across,screenUp)*Quaternion.Euler(0f,wiggle*0.4f,catchIsJunk?0f:Mathf.Sin(Time.time*4f)*5f);
        if(t<1f&&!catchIsJunk)rotation*=Quaternion.Euler(Mathf.Lerp(-70f,0f,t),0f,0f);
        float pop=t<1f?1f:1f+Mathf.Max(0f,0.12f-(Time.time-catchStart-0.65f)*0.5f);
        catchVisual.SetPositionAndRotation(position,rotation);
        catchVisual.localScale=Vector3.one*pop;
        if(t>=1f&&catchRarity>=FishRarity.Rare&&Time.time>=nextSparkle&&!catchIsJunk)
        {
            nextSparkle=Time.time+(catchRarity==FishRarity.Legendary?0.35f:0.8f);
            FarmActionEffects.Burst(FarmEffect.Harvest,position+Random.insideUnitSphere*catchLength*0.4f,sound:false);
        }
    }
    Camera worldCamera;
    void BendImportedRod(float bend)
    {
        previousBend=bend;float length=Mathf.Max(.1f,rodRestTip.z);
        for(int i=0;i<rodVertices.Length;i++)
        {
            float t=Mathf.Clamp01(rodRestVertices[i].z/length);rodVertices[i]=rodRestVertices[i]+Vector3.down*(bend*t*t);
            if(i<rodNormals.Length){Vector3 n=rodRestNormals[i];n.z+=2f*bend*t/length*n.y;rodNormals[i]=n.normalized;}
        }
        importedRodMesh.vertices=rodVertices;if(rodNormals.Length==rodVertices.Length)importedRodMesh.normals=rodNormals;importedRodMesh.RecalculateBounds();
        importedRodTip.localPosition=rodRestTip+Vector3.down*bend;
    }
    public void ShowCatch(ItemSO item, Vector3 from, float sizeCm, FishRarity rarity, bool junk)
    {
        HideCatch(); if(item==null) return;
        catchVisual=new GameObject("Fishing Catch Display").transform;
        catchFrom=from; catchStart=Time.time; catchRarity=rarity; catchIsJunk=junk; nextSparkle=0f;
        twirlStart=Time.time+0.55f;
        bool fish=item.category==ItemCategory.Fish&&!junk;
        catchLength=fish?FishVisual.DisplayLength(sizeCm*1.8f,0.6f,1.6f)*(rarity==FishRarity.Legendary?1.25f:1f):0.55f;
        if(item.worldPrefab != null)
        {
            // Body along the camera's right axis (see UpdateCatchDisplay), so the model's +Z must point there.
            var visual=FishVisual.Create(item,catchVisual,catchLength,fish,fish&&rarity>=FishRarity.Rare);
            visual.transform.localRotation=Quaternion.identity;
        }
        else if(JunkModels.Has(item))
        {
            var visual=FishVisual.Create(item,catchVisual,catchLength,false);
            visual.transform.localRotation=Quaternion.identity;
        }
        else if(item.category==ItemCategory.Fish)
        {
            Part(catchVisual,"Fish Body",PrimitiveType.Sphere,Vector3.zero,new Vector3(0.18f,0.23f,0.65f),new Color(0.42f,0.68f,0.65f));
            Part(catchVisual,"Tail",PrimitiveType.Cube,new Vector3(0f,0f,-0.36f),new Vector3(0.06f,0.23f,0.16f),new Color(0.23f,0.42f,0.4f));
        }
        else if(item.Id.Contains("tin_can"))
            Part(catchVisual,"Tin Can",PrimitiveType.Cylinder,Vector3.zero,new Vector3(0.22f,0.16f,0.22f),new Color(0.55f,0.58f,0.6f));
        else if(item.Id.Contains("fish_bone"))
        {
            Part(catchVisual,"Spine",PrimitiveType.Cube,Vector3.zero,new Vector3(0.035f,0.035f,0.5f),Color.white);
            for(int i=0;i<5;i++) Part(catchVisual,"Rib",PrimitiveType.Cube,new Vector3(0f,0f,-0.18f+i*0.09f),new Vector3(0.24f,0.02f,0.025f),Color.white);
        }
        else
        {
            Color color=item.Id.Contains("sock")?new Color(0.65f,0.67f,0.48f):new Color(0.35f,0.22f,0.12f);
            Part(catchVisual,"Foot",PrimitiveType.Cube,Vector3.zero,new Vector3(0.19f,0.12f,0.35f),color);
            if(!item.Id.Contains("slipper")) Part(catchVisual,"Ankle",PrimitiveType.Cube,new Vector3(0f,0.13f,-0.12f),new Vector3(0.17f,0.22f,0.12f),color);
        }
        foreach(var renderer in catchVisual.GetComponentsInChildren<Renderer>(true))renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        FarmActionEffects.Burst(FarmEffect.FishCatch,from,sound:false);
        UpdateCatchDisplay();
    }

    /// <summary>A red-and-white float with a small antenna.</summary>
    public GameObject CreateBobber()
    {
        var root=new GameObject("Bobber");
        Part(root.transform,"Bottom",PrimitiveType.Sphere,new Vector3(0f,-0.01f,0f),new Vector3(0.15f,0.12f,0.15f),new Color(0.92f,0.18f,0.12f));
        Part(root.transform,"Top",PrimitiveType.Sphere,new Vector3(0f,0.045f,0f),new Vector3(0.11f,0.08f,0.11f),new Color(0.97f,0.96f,0.92f));
        Part(root.transform,"Antenna",PrimitiveType.Cylinder,new Vector3(0f,0.11f,0f),new Vector3(0.014f,0.05f,0.014f),new Color(0.97f,0.96f,0.92f));
        Part(root.transform,"Antenna Tip",PrimitiveType.Sphere,new Vector3(0f,0.165f,0f),Vector3.one*0.024f,new Color(1f,0.78f,0.1f));
        foreach(var renderer in root.GetComponentsInChildren<Renderer>())renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    public void StyleBobber(GameObject bobber)
    {
        if (bobberMaterial == null)
        {
            bobberMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            bobberMaterial.color = new Color(1f, 0.25f, 0.08f);
            materials.Add(bobberMaterial);
        }
        bobber.GetComponent<Renderer>().sharedMaterial = bobberMaterial;
    }
    void UpdateCastMarker()
    {
        bool visible = owner.State == FishingState.Charging && owner.HasCastPreview;
        if (!visible) { if (castMarker != null) castMarker.enabled = false; return; }
        if (castMarker == null)
        {
            castMarker = new GameObject("Cast Landing Preview_Runtime").AddComponent<LineRenderer>();
            castMarker.transform.SetParent(transform, false);
            castMarker.useWorldSpace = true;
            castMarker.loop = true;
            castMarker.positionCount = 32;
            castMarker.startWidth = castMarker.endWidth = .035f;
            Material markerMaterial = new(Shader.Find("Sprites/Default"));
            materials.Add(markerMaterial);
            castMarker.sharedMaterial = markerMaterial;
        }
        castMarker.enabled = true;
        castMarker.startColor = castMarker.endColor = Color.Lerp(new Color(.2f, .85f, 1f), new Color(1f, .75f, .15f), owner.CastPower);
        Vector3 center = owner.CastPreviewPoint + Vector3.up * .04f;
        for (int i = 0; i < 32; i++)
        {
            float angle = i * Mathf.PI * 2f / 32f;
            castMarker.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .3f);
        }
    }
    public void HideCatch() { if(catchVisual!=null) Destroy(catchVisual.gameObject); catchVisual=null; foreach(var material in catchMaterials) if(material!=null) Destroy(material); catchMaterials.Clear(); }
    public void Splash(Vector3 position)
    {
        FarmActionEffects.Burst(FarmEffect.FishCast,position);
        WaterRipples.Emit(position, 1f);
    }
    void OnDestroy() { HideCatch(); ClearRod(); foreach(var material in materials) if(material!=null) Destroy(material); }
}
