using UnityEngine;

[DisallowMultipleComponent]
/// <summary>Connects the fishing HUD and collection shortcut to the fishing system.</summary>
public sealed class FishingMinigameUI : MonoBehaviour
{
    FishingSystem fishing;
    PlayerController movement;
    FishingOverlayUI overlay;

    public bool MobileReelHeld => overlay != null && overlay.ReelHeld;
    public bool MobileCounterHeld => overlay != null && overlay.CounterHeld;

    public void Bind(FishingSystem owner)
    {
        fishing = owner;
        movement = GetComponent<PlayerController>();
        overlay = GetComponent<FishingOverlayUI>();
        if (overlay == null) overlay = gameObject.AddComponent<FishingOverlayUI>();
        overlay.Bind(owner);
    }

    void Update()
    {
        if (fishing != null && fishing.State == FishingState.Idle && GameplayInput.GetKeyDown(KeyCode.O))
            FishCollectionBook.ToggleCurrent(movement);
    }
}
