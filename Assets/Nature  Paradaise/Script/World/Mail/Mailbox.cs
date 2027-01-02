using System.Collections;
using UnityEngine;

/// <summary>
/// The Kotak Surat in front of the house. Delivers due letters each morning, raises its little flag while a
/// letter is unread or a gift is waiting, and opens <see cref="MailboxUI"/> when the player interacts.
/// </summary>
[DisallowMultipleComponent]
public sealed class Mailbox : MonoBehaviour
{
    [Header("Interaction")]
    [SerializeField] KeyCode interactKey = KeyCode.E;
    [SerializeField, Min(0f)] float promptHeight = 1.9f;

    [Header("Moving parts (from KotakSurat.fbx)")]
    [SerializeField] Transform door;
    [SerializeField] Vector3 doorOpenEuler = new(-80f, 0f, 0f);
    [SerializeField] Transform flag;
    [SerializeField] Vector3 flagRaisedEuler = new(0f, 0f, 0f);
    [SerializeField] Vector3 flagLoweredEuler = new(0f, 0f, -90f);
    [SerializeField, Min(.05f)] float moveDuration = .35f;

    Inventory inventory;
    Quaternion doorClosed, flagBase;
    bool flagUp, doorOpen;
    float flagAmount, doorAmount, nextCheck;

    public bool IsOpen => MailboxUI.Instance != null && MailboxUI.Instance.Source == this;

    /// <summary>Connects the door and flag while the prefab is built.</summary>
    public void Configure(Transform doorPart, Transform flagPart)
    {
        door = doorPart;
        flag = flagPart;
    }

    void Awake()
    {
        if (door != null) doorClosed = door.localRotation;
        if (flag != null) flagBase = flag.localRotation;
    }

    void OnEnable()
    {
        TimeManager.OnDay += HandleMorning;
        MailService.Changed += RefreshFlag;
        // Give the save a moment to load before delivering, so a loaded game does not get its letters twice.
        nextCheck = Time.realtimeSinceStartup + 3f;
        RefreshFlag();
    }

    void OnDisable()
    {
        TimeManager.OnDay -= HandleMorning;
        MailService.Changed -= RefreshFlag;
        if (IsOpen) MailboxUI.Instance.Close();
    }

    void HandleMorning() => MailService.DeliverDue();

    void RefreshFlag() => flagUp = MailService.HasNews;

    void Update()
    {
        // Flags and quests can finish at any time; look for letters that became due every few seconds.
        if (Time.realtimeSinceStartup >= nextCheck)
        {
            nextCheck = Time.realtimeSinceStartup + 2.5f;
            MailService.DeliverDue();
            RefreshFlag();
        }
        Animate();

        if (inventory == null) inventory = FindFirstObjectByType<Inventory>();
        if (inventory == null || IsOpen || GameplayPauseMenu.BlocksGameplayInput) return;
        if (!PlayerInteractionTarget.Contains(inventory.transform, transform)) return;

        int unread = MailService.UnreadCount;
        string label = unread > 0 ? $"{interactKey}: baca surat — {unread} surat baru" : $"{interactKey}: buka kotak surat";
        float distance = Vector3.Distance(inventory.transform.position, transform.position);
        WorldInteractionPrompt.Request(this, transform, label, distance, promptHeight, Open);
        if (PlayerInteractionTarget.PressPrompt(this, interactKey)) Open();
    }

    public void Open()
    {
        if (IsOpen || GameplayPauseMenu.BlocksGameplayInput || WorldInteractionPrompt.IsSuppressed) return;
        if (inventory == null) inventory = FindFirstObjectByType<Inventory>();
        var movement = inventory != null ? inventory.GetComponent<PlayerController>() : null;
        if (movement != null && movement.IsMovementLocked) return;
        MailService.DeliverDue();
        if (MailboxUI.Show(this, inventory)) doorOpen = true;
    }

    /// <summary>Called by the UI when it closes.</summary>
    public void HandleClosed() => doorOpen = false;

    void Animate()
    {
        // Unscaled: the mailbox UI pauses the game clock while the door is open.
        float step = Time.unscaledDeltaTime / moveDuration;
        doorAmount = Mathf.MoveTowards(doorAmount, doorOpen ? 1f : 0f, step);
        flagAmount = Mathf.MoveTowards(flagAmount, flagUp ? 1f : 0f, step * .7f);
        if (door != null) door.localRotation = doorClosed * Quaternion.Euler(doorOpenEuler * Ease(doorAmount));
        if (flag != null)
            flag.localRotation = flagBase * Quaternion.Slerp(Quaternion.Euler(flagLoweredEuler), Quaternion.Euler(flagRaisedEuler), Ease(flagAmount));
    }

    static float Ease(float t) => t * t * (3f - 2f * t);
}
