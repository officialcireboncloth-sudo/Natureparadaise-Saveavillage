using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Everyone who is here on a visit, under the player's own bars: portrait, name, health and energy.</summary>
public sealed partial class HUDManager
{
    const float FriendsFrom = 104f, FriendStep = 45f, FriendBar = 104f;

    sealed class FriendRow
    {
        public CoopAvatar who;
        public RectTransform root, health, energy;
        public GameObject bars;
        public float shownHealth = 1f, shownEnergy = 1f;
    }

    readonly List<FriendRow> friendRows = new();
    RectTransform effectGrid;
    float effectGridTop = float.NaN;

    void UpdateFriends()
    {
        if (runtimeHudRoot == null) return;
        for (int i = friendRows.Count - 1; i >= 0; i--)
        {
            bool here = false;
            foreach (var peer in CoopSession.Peers) here |= peer.body != null && peer.body == friendRows[i].who;
            if (here) continue;
            Destroy(friendRows[i].root.gameObject);
            friendRows.RemoveAt(i);
        }
        if (CoopSession.Peers.Count > friendRows.Count)
            foreach (var peer in CoopSession.Peers)
                if (peer.body != null && !friendRows.Exists(r => r.who == peer.body)) friendRows.Add(MakeFriendRow(peer));

        float from = FriendsFrom + (hungerRoot != null && hungerRoot.gameObject.activeSelf ? 38f : 0f);
        for (int i = 0; i < friendRows.Count; i++)
        {
            FriendRow row = friendRows[i];
            row.root.anchoredPosition = new Vector2(0f, -(from + i * FriendStep) * HudUnit);
            bool told = row.who.Health >= 0f;
            if (row.bars.activeSelf != told) row.bars.SetActive(told);
            if (!told) continue;
            row.shownHealth = Mathf.MoveTowards(row.shownHealth, row.who.Health, Time.unscaledDeltaTime * 2f);
            row.shownEnergy = Mathf.MoveTowards(row.shownEnergy, row.who.Energy, Time.unscaledDeltaTime * 2f);
            SetProgress(row.health, row.shownHealth);
            SetProgress(row.energy, row.shownEnergy);
        }
        // Food and weather effects make room.
        if (effectGrid == null) return;
        float top = -136f - friendRows.Count * FriendStep * HudUnit;
        if (Mathf.Approximately(top, effectGridTop)) return;
        effectGridTop = top;
        effectGrid.anchoredPosition = new Vector2(effectGrid.anchoredPosition.x, top);
    }

    FriendRow MakeFriendRow(CoopSession.Peer peer)
    {
        var row = new FriendRow { who = peer.body };
        row.root = CreateRect("Teman " + peer.name, runtimeHudRoot);
        row.root.anchorMin = row.root.anchorMax = row.root.pivot = new Vector2(0f, 1f);
        row.root.sizeDelta = new Vector2(300f, FriendStep) * HudUnit;

        const float face = 30f;
        RectTransform portrait = CreateRect("Foto", row.root);
        portrait.anchorMin = portrait.anchorMax = new Vector2(0f, 1f);
        portrait.pivot = new Vector2(.5f, .5f);
        portrait.anchoredPosition = new Vector2(43.7f, -18f) * HudUnit;
        portrait.sizeDelta = new Vector2(face, face) * HudUnit;
        ConnectStyle.Avatar(portrait, peer.avatar, peer.name, 0f, 0f, face * HudUnit);
        foreach (var part in portrait.GetComponentsInChildren<UnityEngine.UI.Graphic>()) part.raycastTarget = false;

        TMP_Text label = GameplayHUDStyle.Text("Nama", row.root, peer.name, 16f, Vector2.zero, Vector2.zero);
        PlaceLine(label, row.root, 14.5f, 14.5f, false, 200f);
        label.rectTransform.anchoredPosition += new Vector2(66.8f * HudUnit, 0f);

        RectTransform bars = CreateRect("Bar", row.root);
        bars.anchorMin = Vector2.zero; bars.anchorMax = Vector2.one;
        bars.offsetMin = bars.offsetMax = Vector2.zero;
        row.bars = bars.gameObject;
        row.health = FriendTrack(bars, "Darah", 23.4f, 6.4f, healthBarColor, healthFillSprite);
        row.energy = FriendTrack(bars, "Energi", 32.4f, 5f, staminaBarColor, staminaFillSprite);
        return row;
    }

    RectTransform FriendTrack(RectTransform parent, string name, float y, float height, Color colour, Sprite sprite)
    {
        RectTransform track = CreateRect(name, parent);
        track.anchorMin = track.anchorMax = new Vector2(0f, 1f);
        track.pivot = new Vector2(0f, .5f);
        track.anchoredPosition = new Vector2(66.8f, -y) * HudUnit;
        track.sizeDelta = new Vector2(FriendBar, height) * HudUnit;
        AddSolidImage(track, barBackgroundColor, progressBackgroundSprite);
        RectTransform fill = GameplayHUDStyle.Rect("Fill", track, Vector2.zero, Vector2.one);
        AddSolidImage(fill, colour, sprite);
        return fill;
    }
}
