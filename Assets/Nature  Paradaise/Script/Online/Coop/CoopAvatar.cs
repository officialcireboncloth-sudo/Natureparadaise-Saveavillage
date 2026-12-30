using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Copies what one animator shows: its place, the state it plays and its settings. Sent as text by the player's own game
/// and played back on a lookalike, so every present and future animation is visible to others without a list of actions.
/// </summary>
public sealed class CoopPuppet
{
    readonly Animator rig;
    readonly AnimatorControllerParameter[] settings;
    int shown;

    public Animator Rig => rig;
    public CoopPuppet(Animator rig)
    {
        this.rig = rig;
        settings = rig.runtimeAnimatorController != null
            ? rig.parameters.Where(p => p.type != AnimatorControllerParameterType.Trigger && !rig.IsParameterControlledByCurve(p.nameHash)).ToArray()
            : new AnimatorControllerParameter[0];
    }

    public string Write()
    {
        var at = rig.transform;
        var text = new StringBuilder();
        int state = 0;
        if (rig.isActiveAndEnabled && rig.runtimeAnimatorController != null)
            state = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0).fullPathHash : rig.GetCurrentAnimatorStateInfo(0).fullPathHash;
        text.AppendFormat(CultureInfo.InvariantCulture, "{0:0.00},{1:0.00},{2:0.00},{3:0},{4}", at.position.x, at.position.y, at.position.z, at.eulerAngles.y, state);
        foreach (var p in settings)
            text.Append(',').Append(p.type switch
            {
                AnimatorControllerParameterType.Bool => rig.GetBool(p.nameHash) ? "1" : "0",
                AnimatorControllerParameterType.Int => rig.GetInteger(p.nameHash).ToString(CultureInfo.InvariantCulture),
                _ => rig.GetFloat(p.nameHash).ToString("0.0#", CultureInfo.InvariantCulture),
            });
        return text.ToString();
    }

    public void Read(string text, out Vector3 place, out float yaw)
    {
        var part = text.Split(',');
        place = new Vector3(F(part[0]), F(part[1]), F(part[2]));
        yaw = F(part[3]);
        if (!rig.isActiveAndEnabled || rig.runtimeAnimatorController == null) return;
        for (int i = 0; i < settings.Length && i + 5 < part.Length; i++)
            switch (settings[i].type)
            {
                case AnimatorControllerParameterType.Bool: rig.SetBool(settings[i].nameHash, part[i + 5] == "1"); break;
                case AnimatorControllerParameterType.Int: rig.SetInteger(settings[i].nameHash, (int)F(part[i + 5])); break;
                default: rig.SetFloat(settings[i].nameHash, F(part[i + 5])); break;
            }
        int state = int.Parse(part[4], CultureInfo.InvariantCulture);
        if (state == 0 || state == shown || !rig.HasState(0, state)) return;
        shown = state;
        int now = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0).fullPathHash : rig.GetCurrentAnimatorStateInfo(0).fullPathHash;
        if (now != state) rig.CrossFadeInFixedTime(state, .12f, 0, 0f);
    }

    static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>A copy of how something looks: bones, meshes and animator, but no scripts, colliders, sounds or lights.</summary>
    public static Animator Lookalike(Animator source, Transform parent)
    {
        // Under an inactive parent none of the copied scripts wakes up before it is removed.
        var crate = new GameObject("Crate");
        crate.SetActive(false);
        var copy = Object.Instantiate(source.gameObject, crate.transform);
        foreach (var t in copy.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == "ToolGrip_Right") Object.DestroyImmediate(t.gameObject);
        for (int round = 0; round < 4; round++)
        {
            var scripts = copy.GetComponentsInChildren<MonoBehaviour>(true);
            if (scripts.Length == 0) break;
            foreach (var script in scripts.Reverse()) if (script != null) Object.DestroyImmediate(script);
        }
        foreach (var joint in copy.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(joint);
        foreach (var body in copy.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);
        foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (var sound in copy.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(sound);
        foreach (var light in copy.GetComponentsInChildren<Light>(true)) light.enabled = false;
        copy.name = source.name;
        copy.SetActive(true);
        copy.transform.SetParent(parent, false);
        // The player's own scale can come from its parents.
        copy.transform.localScale = source.transform.lossyScale;
        Object.Destroy(crate);
        var rig = copy.GetComponent<Animator>();
        rig.applyRootMotion = false;
        rig.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        return rig;
    }
}

/// <summary>Another player on the shared farm: a lookalike that walks where its owner walks, with a name above it.</summary>
public sealed class CoopAvatar : MonoBehaviour
{
    CoopPuppet body, mount;
    Transform hand;
    GameObject held;
    PlayerToolType heldTool;
    string mountId;
    CoopPlate plate;
    float health = -1f, energy = 1f;
    Vector3 place, mountPlace;
    float yaw, mountYaw, heardAt;
    bool placed, away;
    /// <summary>Where they stand, also while this game's player is indoors and nobody is shown.</summary>
    public Transform Feet { get; private set; }
    public bool Outside => placed && !away;
    public bool Riding => mountId != null;
    public bool Awake => health != 0f;
    public Vector3 Position => body != null ? body.Rig.transform.position : transform.position;

    public static CoopAvatar Create(PlayerController like, string name, int portrait, bool owner)
    {
        if (like == null || like.CharacterAnimator == null) return null;
        var go = new GameObject("Pemain " + name);
        DontDestroyOnLoad(go);
        var avatar = go.AddComponent<CoopAvatar>();
        avatar.body = new CoopPuppet(CoopPuppet.Lookalike(like.CharacterAnimator, go.transform));
        avatar.hand = avatar.body.Rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name is "mixamorig:RightHand" or "RightHand");
        avatar.Feet = new GameObject("Tempat").transform;
        avatar.Feet.SetParent(go.transform, false);
        avatar.plate = new CoopPlate(name, portrait, owner);
        return avatar;
    }

    /// <summary>"body;tool,level,indoors,health,energy;mount id;mount"</summary>
    public void Show(string message)
    {
        var part = message.Split(';');
        heardAt = Time.unscaledTime;
        body.Read(part[0], out place, out yaw);
        var tool = part[1].Split(',');
        away = tool[2] == "1";
        if (tool.Length > 4) { health = float.Parse(tool[3], CultureInfo.InvariantCulture); energy = float.Parse(tool[4], CultureInfo.InvariantCulture); }
        Hold((PlayerToolType)int.Parse(tool[0], CultureInfo.InvariantCulture), int.Parse(tool[1], CultureInfo.InvariantCulture));
        Ride(part.Length > 3 ? part[2] : null, part.Length > 3 ? part[3] : null);
        if (!placed || (place - body.Rig.transform.position).sqrMagnitude > 64f)
        {
            placed = true;
            Feet.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            body.Rig.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            if (mount != null) mount.Rig.transform.SetPositionAndRotation(mountPlace, Quaternion.Euler(0f, mountYaw, 0f));
        }
    }

    void Hold(PlayerToolType tool, int level)
    {
        if (tool == heldTool) return;
        heldTool = tool;
        if (held != null) Destroy(held);
        held = null;
        if (tool == PlayerToolType.None || hand == null) return;
        var entry = Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath)?.Find(tool);
        var prefab = entry != null ? entry.PrefabForLevel(level) : null;
        if (prefab == null) return;
        held = Instantiate(prefab, hand);
        foreach (var script in held.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
        foreach (var collider in held.GetComponentsInChildren<Collider>(true)) Destroy(collider);
        Vector3 scale = hand.lossyScale;
        held.transform.localPosition = hand.InverseTransformVector(hand.rotation * (PlayerHeldTools.PalmOffset(hand) + entry.handPosition));
        held.transform.localRotation = Quaternion.Euler(entry.workGrip ? entry.carryHandEuler : entry.handEuler);
        held.transform.localScale = new Vector3(entry.scale / Mathf.Max(.0001f, scale.x), entry.scale / Mathf.Max(.0001f, scale.y), entry.scale / Mathf.Max(.0001f, scale.z));
    }

    void Ride(string id, string message)
    {
        if (id != mountId)
        {
            mountId = id;
            if (mount != null) Destroy(mount.Rig.gameObject);
            mount = null;
            // Every farm knows the same horses, so the guest's own one shows how the host's looks.
            var like = id == null ? null : PersonalAnimal.Active.FirstOrDefault(a => a != null && a.CompanionId == id);
            var rig = like != null ? like.GetComponentInChildren<Animator>(true) : null;
            if (rig != null) mount = new CoopPuppet(CoopPuppet.Lookalike(rig, transform));
            if (mount != null) { mount.Read(message, out mountPlace, out mountYaw); mount.Rig.transform.SetPositionAndRotation(mountPlace, Quaternion.Euler(0f, mountYaw, 0f)); return; }
        }
        mount?.Read(message, out mountPlace, out mountYaw);
    }

    void Update()
    {
        if (placed) Glide(Feet, place, yaw);
        // Indoors is another place on the same map, so nobody there is shown out here.
        bool visible = placed && !away && (SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsInsideInterior);
        if (body.Rig.gameObject.activeSelf != visible) body.Rig.gameObject.SetActive(visible);
        if (mount != null && mount.Rig.gameObject.activeSelf != visible) mount.Rig.gameObject.SetActive(visible);
        if (!visible) return;
        Glide(body.Rig.transform, place, yaw);
        if (mount != null) Glide(mount.Rig.transform, mountPlace, mountYaw);
    }

    static void Glide(Transform at, Vector3 to, float yaw)
    {
        // Positions come ten times a second; easing towards the newest hides the steps at the cost of a tenth of a second.
        float share = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        at.SetPositionAndRotation(Vector3.Lerp(at.position, to, share), Quaternion.Slerp(at.rotation, Quaternion.Euler(0f, yaw, 0f), share));
    }

    void LateUpdate()
    {
        bool visible = placed && body.Rig.gameObject.activeSelf && !WorldInteractionPrompt.IsSuppressed;
        // Silent for a while: their game is paused or the connection hesitates.
        plate?.Show(Camera.main, Position + Vector3.up * (mount != null ? 1.5f : 2.05f), visible, health, energy, Time.unscaledTime - heardAt > 6f);
    }

    void OnDestroy() => plate?.Drop();
}

public sealed partial class CoopSession
{
    void SendMove(float now)
    {
        if (peers.Count == 0 || link.Busy) return;
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null || player.CharacterAnimator == null) return;
        if (puppet == null || puppet.Rig != player.CharacterAnimator) puppet = new CoopPuppet(player.CharacterAnimator);
        var tool = player.GetComponent<PlayerToolHotbar>()?.SelectedTool ?? PlayerToolType.None;
        var status = player.GetComponent<PlayerStatusSystem>();
        int level = status != null ? status.GetToolLevel(tool) : 1;
        bool indoors = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        string text = puppet.Write() + ";" + (int)tool + "," + level + "," + (indoors ? 1 : 0);
        if (status != null) text += string.Format(CultureInfo.InvariantCulture, ",{0:0.00},{1:0.00}", Share(status.Health, status.MaxHealth), Share(status.Stamina, status.MaxStamina));
        var animal = PersonalAnimal.MountOf(player);
        var rig = animal != null ? animal.GetComponentInChildren<Animator>() : null;
        if (rig != null)
        {
            if (mountPuppet == null || mountPuppet.Rig != rig) mountPuppet = new CoopPuppet(rig);
            text += ";" + animal.CompanionId + ";" + mountPuppet.Write();
        }
        // Standing still is said once every two seconds, so the others know the connection lives.
        if (text == lastMove && now < nextBeat) return;
        lastMove = text;
        nextBeat = now + 2f;
        link.Send("*", "mv", text);
    }

    // Never rounded down to nothing: 0 means fainted.
    static float Share(float now, float most) => now <= 0f ? 0f : Mathf.Clamp(now / Mathf.Max(1f, most), .01f, 1f);

    void Move(Peer peer, string payload)
    {
        if (peer.body == null)
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            peer.body = CoopAvatar.Create(player, peer.name, peer.avatar, peer.id == hostId);
        }
        if (peer.body != null) peer.body.Show(payload);
    }
}
