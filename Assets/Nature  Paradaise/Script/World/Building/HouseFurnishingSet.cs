using System.Collections.Generic;
using UnityEngine;

/// <summary>Shows the pieces of one set of furniture in a room only when the player has bought it.</summary>
public sealed class HouseFurnishingSet : MonoBehaviour
{
    public string id; public List<GameObject> pieces = new();
    void OnEnable() { HouseFeatureService.FeaturesChanged += Refresh; Refresh(); }
    void OnDisable() => HouseFeatureService.FeaturesChanged -= Refresh;
    public void Refresh()
    {
        if (!Application.isPlaying) return; bool owned = PlayerHouseController.Instance != null && PlayerHouseController.Instance.Owns(id);
        foreach (var piece in pieces) if (piece != null) piece.SetActive(owned);
    }
}
