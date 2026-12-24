using System.Collections.Generic;
using UnityEngine;

/// <summary>Adapter tipis pada NPC/world object untuk memilih conversation berdasarkan condition.</summary>
[DisallowMultipleComponent]
public sealed class DialogueTrigger : MonoBehaviour
{
    [SerializeField] string speakerTargetId = "npc.new";
    [SerializeField] KeyCode interactKey = KeyCode.E;
    [SerializeField] float promptHeight = 1.7f;
    [SerializeField] string promptText = "E: Bicara";
    [SerializeField] DialogueConversationSO defaultConversation;
    [Tooltip("Urutan atas memiliki prioritas lebih tinggi.")]
    [SerializeField] List<ConditionalConversation> conditionalConversations = new();
    [SerializeField] Inventory playerInventory;

    void Awake()
    {
        if (speakerTargetId == "npc.mina.test")
        {
            MinaCharacter.Ensure(gameObject);
            promptHeight = PlayerDimensions.Height + .2f;
            promptText = "E: Bicara dengan Mina";
        }
        if (playerInventory == null) playerInventory = FindFirstObjectByType<Inventory>();
    }

    void Update()
    {
        if (playerInventory == null) playerInventory = FindFirstObjectByType<Inventory>();
        if (!CanInteract()) return;

        float distance = Vector3.Distance(playerInventory.transform.position, transform.position);
        WorldInteractionPrompt.Request(this, transform, promptText, distance, promptHeight, Interact);
        if (PlayerInteractionTarget.PressPrompt(this, interactKey)) Interact();
    }

    bool CanInteract() => isActiveAndEnabled && playerInventory != null && DialogueService.Instance != null &&
        !DialogueService.Instance.IsOpen && PlayerInteractionTarget.Contains(playerInventory.transform, transform);

    void Interact()
    {
        if (!CanInteract()) return;

        DialogueConversationSO selected = SelectConversation();
        if (selected == null)
        {
            SaveLoadFeedback.Instance?.ShowMessage("Belum ada percakapan yang tersedia.");
            return;
        }

        if (DialogueService.Instance.StartConversation(selected))
            QuestEventHub.Publish(QuestObjectiveType.Talk, speakerTargetId);
    }

    DialogueConversationSO SelectConversation()
    {
        if (conditionalConversations != null)
            foreach (ConditionalConversation entry in conditionalConversations)
                if (entry?.conversation != null && DialogueService.Instance.ConditionsMet(entry.conditions))
                    return entry.conversation;
        return defaultConversation;
    }
}
