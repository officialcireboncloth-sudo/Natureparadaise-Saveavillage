using UnityEngine;

[CreateAssetMenu(menuName="Nature Paradise/UI/Fishing Theme")]
public sealed class FishingUITheme : ScriptableObject
{
    [Header("Fishing artwork")]
    public Sprite panel, fishSilhouette, reelIndicator, progressRing, upwardArrow, catchPlaceholder;
    public Sprite bitePanel, button, track, zoneFill, progressFill, tensionFill, strikeBadge;
}
