using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Kotak Surat screen: the letters on the left, the opened one on the cream card with its present below it.
/// Opening a letter marks it read.
/// </summary>
[DefaultExecutionOrder(-9500)]
public sealed class MailboxUI : MonoBehaviour
{
    public static MailboxUI Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public Mailbox Source { get; private set; }

    Inventory inventory;
    PlayerController movement;
    TimeManager clock;
    float previousScale;
    bool released, dirty = true;
    string selectedUid;
    string message = "";

    const float Top = 140f, ListW = 560f, CardX = 30f + ListW + 76f, CardW = 820f, CardH = 740f;
    readonly List<MenuStage.Line> lines = new();
    RectTransform listContent, gifts, present;
    ScrollRect bodyScroll;
    TMP_Text countLabel, from, subject, body, feedback, giftWord;
    Button claimButton;
    string shownUid;

    public static bool Show(Mailbox source, Inventory bag)
    {
        if (IsOpen || StorageChestUI.IsOpen || ShippingBinUI.IsOpen || BedRestMenu.IsOpen || AnimalCarePanel.IsOpen
            || WorldInteractionPrompt.IsSuppressed) return false;
        var ui = new GameObject("Kotak Surat UI", typeof(RectTransform)).AddComponent<MailboxUI>();
        Instance = ui;
        ui.Source = source;
        ui.inventory = bag;
        ui.movement = bag != null ? bag.GetComponent<PlayerController>() : null;
        ui.clock = TimeManager.Instance;
        ui.previousScale = Time.timeScale;
        Time.timeScale = 0f;
        ui.movement?.AcquireMovementLock(ui);
        ui.clock?.AcquirePause(ui);
        WorldInteractionPrompt.AcquireSuppression(ui);
        GameplayInput.ConsumeCurrentFrame();
        MailService.Changed += ui.MarkDirty;
        // Open on the newest unread letter, or the newest letter.
        var first = MailService.Inbox.LastOrDefault(e => !e.Read) ?? MailService.Inbox.LastOrDefault();
        ui.selectedUid = first?.Uid;
        ui.Build();
        if (first != null) MailService.MarkRead(first);
        return true;
    }

    void MarkDirty() => dirty = true;

    void Update()
    {
        if (released) return;
        if (GameplayInput.ConsumedThisFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) { Close(); return; }
        int delta = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? 1
            : Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? -1 : 0;
        if (delta != 0) Step(delta);
        if (Input.GetKeyDown(KeyCode.R)) Tidy();
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Claim();
    }

    void LateUpdate()
    {
        if (!released && dirty) { dirty = false; Refresh(); }
    }

    public void Close()
    {
        Release();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void Release()
    {
        if (released) return;
        released = true;
        MailService.Changed -= MarkDirty;
        movement?.ReleaseMovementLock(this);
        clock?.ReleasePause(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale = previousScale;
        GameplayInput.ConsumeCurrentFrame();
        if (Instance == this) Instance = null;
        if (Source != null) Source.HandleClosed();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void OnDisable() => Release();
    void OnDestroy() => Release();

    // ---------- Actions ----------

    MailEntry Selected => MailService.Inbox.FirstOrDefault(e => e.Uid == selectedUid);

    void Open(MailEntry entry)
    {
        if (entry == null) return;
        selectedUid = entry.Uid;
        message = "";
        MailService.MarkRead(entry);
        dirty = true;
    }

    /// <summary>Newest letters are on top, so "up" moves to a newer one.</summary>
    void Step(int newer)
    {
        var inbox = MailService.Inbox;
        if (inbox.Count == 0) return;
        int index = inbox.ToList().FindIndex(e => e.Uid == selectedUid);
        index = Mathf.Clamp(index < 0 ? inbox.Count - 1 : index + newer, 0, inbox.Count - 1);
        Open(inbox[index]);
    }

    void Claim()
    {
        var entry = Selected;
        if (entry == null || !entry.RewardWaiting) return;
        MailService.TryClaim(entry, inventory, out message);
        dirty = true;
        GameplayInput.ConsumeCurrentFrame();
    }

    void Tidy()
    {
        int removed = MailService.ClearRead();
        message = removed > 0 ? $"{removed} surat lama dirapikan." : "Tidak ada surat lama untuk dirapikan.";
        if (Selected == null) selectedUid = MailService.Inbox.LastOrDefault()?.Uid;
        dirty = true;
    }

    // ---------- Building ----------

    void Build()
    {
        var safe = MenuStage.Open(gameObject, 460);
        var sheet = MenuStage.Sheet("Mail", safe, CardX + CardW + 30, 1000);
        countLabel = MenuStage.Title(sheet, "Kotak surat", null, MainMenuIcon.Kind.Chat, 30, 40);
        listContent = MenuStage.GlassList(sheet, 20, Top - 10, ListW + 36, CardH + 20);

        var card = MenuStage.Card(sheet, CardX, Top, CardW, CardH);
        subject = MenuStage.Words(card, "", 34, 40, 32, CardW - 80, 52, GameLook.Brown);
        from = MenuStage.Words(card, "", 20, 40, 86, CardW - 80, 34, GameLook.Action);
        var page = MenuStage.CardList(card, 40, 140, CardW - 70, 420); bodyScroll = page.GetComponentInParent<ScrollRect>();
        body = MenuStage.Words(page, "", 23, 0, 0, CardW - 110, 420, GameLook.Brown, TextAlignmentOptions.TopLeft, true);
        body.enableAutoSizing = false; body.fontSize = 23; body.lineSpacing = 14; body.overflowMode = TextOverflowModes.Overflow;
        present = ConnectStyle.Px("Present", card, 30, CardH - 150, CardW - 60, 120); ConnectStyle.Fill(present, new Color(.25f, .15f, .07f, .07f), 26);
        gifts = ConnectStyle.Px("Gifts", present, 20, 12, 420, 96);
        giftWord = MenuStage.Words(present, "Sudah diambil", 22, CardW - 60 - 300, 0, 276, 120, GameLook.BrownSoft, TextAlignmentOptions.Center);
        claimButton = MenuStage.Press(present, "Ambil hadiah", "Enter", CardW - 60 - 300, 27, 276, 66, true, Claim);
        feedback = MenuStage.Words(sheet, "", 22, 30, Top + CardH + 22, CardX + CardW - 30, 36, GameLook.Orange);
        MenuStage.Hints(safe, ("W S", "Pilih", null), ("R", "Rapikan surat lama", Tidy), ("Esc", "Tutup", Close));
    }

    // ---------- Refresh ----------

    void Refresh()
    {
        var inbox = MailService.Inbox;
        if (Selected == null) selectedUid = inbox.LastOrDefault()?.Uid;
        countLabel.text = MailService.UnreadCount > 0 ? $"{MailService.UnreadCount} belum dibaca" : inbox.Count > 0 ? $"{inbox.Count} surat" : "";
        while (lines.Count < inbox.Count)
        {
            int n = lines.Count;
            lines.Add(MenuStage.MakeLine(listContent, "Letter " + n, 10, 10 + n * 100, ListW, 90, () => { var all = MailService.Inbox; if (n < all.Count) Open(all[all.Count - 1 - n]); }));
        }
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].rect.gameObject.SetActive(i < inbox.Count); if (i >= inbox.Count) continue;
            // Newest first.
            var entry = inbox[inbox.Count - 1 - i];
            lines[i].title.text = entry.Subject; lines[i].note.text = $"{entry.Sender}   ·   hari {entry.Day}";
            lines[i].side.text = !entry.Read ? "Baru" : entry.RewardWaiting ? "Ada hadiah" : "";
            lines[i].Paint(entry.Uid == selectedUid);
        }
        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, 20 + inbox.Count * 100);
        ShowLetter(Selected);
        feedback.text = message;
    }

    void ShowLetter(MailEntry entry)
    {
        bool has = entry != null;
        subject.text = has ? entry.Subject : "Belum ada surat";
        from.text = has ? $"Dari {entry.Sender}   ·   hari {entry.Day}" : "";
        body.text = !has ? "Surat dari warga datang setiap pagi." : string.IsNullOrWhiteSpace(entry.SignOff) ? $"{entry.Body}\n\n{entry.Sender}" : $"{entry.Body}\n\n{entry.SignOff}\n{entry.Sender}";
        bool gift = has && entry.HasReward;
        float page = gift ? 420 : 560, tall = body.GetPreferredValues(body.text, CardW - 110, 0).y + 12;
        var window = (RectTransform)bodyScroll.transform; window.sizeDelta = new Vector2(window.sizeDelta.x, page);
        body.rectTransform.sizeDelta = new Vector2(CardW - 110, tall); bodyScroll.content.sizeDelta = new Vector2(bodyScroll.content.sizeDelta.x, tall);
        if (shownUid != entry?.Uid) { shownUid = entry?.Uid; bodyScroll.content.anchoredPosition = new Vector2(bodyScroll.content.anchoredPosition.x, 0); }

        present.gameObject.SetActive(gift);
        if (!gift) return;
        foreach (Transform child in gifts) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        float x = 0;
        foreach (var reward in entry.Items.Take(4))
        {
            MenuStage.Show(MenuStage.Picture(gifts, x, 4, 70), MenuStage.Art(reward.item));
            MenuStage.Words(gifts, "×" + reward.amount, 20, x, 70, 70, 26, GameLook.Brown, TextAlignmentOptions.Center); x += 88;
        }
        if (entry.Gold > 0) MenuStage.Words(gifts, TunasUI.Gold(entry.Gold), 26, x + 6, 0, 420 - x, 96, GameLook.Action);
        claimButton.gameObject.SetActive(entry.RewardWaiting); giftWord.gameObject.SetActive(!entry.RewardWaiting);
    }
}
