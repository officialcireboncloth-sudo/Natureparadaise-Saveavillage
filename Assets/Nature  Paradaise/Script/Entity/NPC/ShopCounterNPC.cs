using UnityEngine;

[DisallowMultipleComponent]
public sealed class ShopCounterNPC : MonoBehaviour
{
    [SerializeField] string serviceLabel;
    [Tooltip("Titik di lantai di sisi pelanggan.")]
    [SerializeField] Transform customerPosition;
    [SerializeField, Min(.5f)] float interactionRadius = 1.15f;
    [SerializeField] ShopFront shop;
    [SerializeField] CafeUI cafe;
    [SerializeField] UpgradeShopFront upgradeShop;
    [SerializeField] bool useWorldLumberStore;
    [SerializeField] DialogueConversationSO conversation;

    PlayerController player;
    UpgradeShopFront worldLumberStore;

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (!CanServe()) return;

        string prompt = "E: " + serviceLabel.Replace("Layanan klinik", "berobat di klinik").Replace("Upgrade alat", "meningkatkan alat");
        float distance = PlayerInteractionTarget.SurfaceDistance(player.transform, customerPosition);
        WorldInteractionPrompt.Request(this, transform, prompt, distance, PlayerDimensions.Height + .2f, Interact);
        if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E))
            Interact();
    }

    bool CanServe()
    {
        var transition = SceneTransitionManager.Instance;
        if (transition != null && (transition.IsTransitioning ||
            (transition.IsInsideInterior && transition.CurrentInteriorSceneName != gameObject.scene.name)))
            return false;

        return isActiveAndEnabled && player != null && !GameplayPauseMenu.BlocksGameplayInput &&
            !ShopFront.IsAnyOpen && UpgradeShopFront.Active == null && DataDrivenModal.Active == null &&
            !MarketStand.IsAnyOpen && !(DialogueService.Instance?.IsOpen ?? false) &&
            PlayerInteractionTarget.ContainsPickup(player.transform, customerPosition, interactionRadius);
    }

    void Interact()
    {
        if (!CanServe()) return;

        if (shop != null) shop.Open();
        else if (cafe != null) cafe.Open();
        else if (upgradeShop != null) upgradeShop.Open();
        else if (useWorldLumberStore)
        {
            // Reuse the world owner so construction jobs keep their original departure point and save ID.
            if (worldLumberStore == null)
            {
                foreach (var front in FindObjectsByType<UpgradeShopFront>(FindObjectsSortMode.None))
                {
                    if (front.kind != UpgradeShopKind.Lumber || front.gameObject.scene != player.gameObject.scene)
                        continue;
                    worldLumberStore = front;
                    break;
                }
            }

            if (worldLumberStore != null) worldLumberStore.Open();
            else SaveLoadFeedback.Instance?.ShowMessage("Layanan pembangunan belum tersedia.");
        }
        else if (conversation != null)
            DialogueService.Instance?.StartConversation(conversation);
    }
}
