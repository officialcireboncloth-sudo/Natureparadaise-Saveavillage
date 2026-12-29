using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Kotak Surat screen: envelopes stacked on a wooden board on the left, the opened letter on ruled paper on
/// the right, and a gift tag tied under the letter when it carries a reward. Opening a letter marks it read.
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

    RectTransform listContent, letter, giftTag;
    TMP_Text countLabel, from, dayLabel, subject, body, signOff, giftText, feedback, emptyLabel;
    RectTransform giftIcons;
    Button claimButton;
    GameObject claimedStamp;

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
        TunasUI.Canvas(gameObject, 460, out var safe);

        var sign = TunasUI.Board("Sign", safe, .035f, .885f, .30f, .975f, 1);
        TunasUI.Label(sign, "KOTAK SURAT", 36, .06f, .08f, .94f, .92f, TunasUI.Paper, true, TextAlignmentOptions.Center).characterSpacing = 5;

        var board = TunasUI.Board("Envelope Board", safe, .035f, .12f, .37f, .87f, 8);
        TunasUI.Label(board, "Surat masuk", 26, .05f, .905f, .6f, .985f, TunasUI.Paper, true);
        countLabel = TunasUI.Label(board, "", 19, .55f, .905f, .95f, .985f, new Color(1f, .9f, .72f), false, TextAlignmentOptions.MidlineRight);
        var listArea = TunasUI.Rect("Envelopes", board, .04f, .03f, .96f, .895f);
        var scroll = listArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = TunasUI.Rect("Viewport", listArea, 0, 0, 1, 1);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        listContent = TunasUI.Rect("Content", viewport, 0, 1, 1, 1);
        listContent.pivot = new Vector2(0, 1);
        scroll.viewport = viewport;
        scroll.content = listContent;

        TunasUI.Button(safe, "Rapikan surat lama", .035f, .03f, .225f, .095f, Tidy, TunasUI.Tone.Wood, 19);
        TunasUI.Button(safe, "Tutup  (Esc)", .235f, .03f, .37f, .095f, Close, TunasUI.Tone.Paper, 19);

        // ---- The open letter ----
        letter = TunasUI.PaperSheet("Letter", safe, .405f, .16f, .965f, .955f, .8f, 0);
        var corner = TunasUI.Rect("Stamp Corner", letter, .83f, .83f, .95f, .965f);
        TunasUI.Ring(corner, TunasUI.TealLight, TunasUI.PaperShade, 3f, 4f, 0f);
        TunasUI.Label(corner, "POS\nDESA", 16, .05f, .05f, .95f, .95f, TunasUI.Teal, true, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        from = TunasUI.Label(letter, "", 20, .07f, .9f, .8f, .955f, TunasUI.InkSoft, true);
        dayLabel = TunasUI.Label(letter, "", 18, .07f, .855f, .8f, .9f, TunasUI.InkSoft);
        subject = TunasUI.Label(letter, "", 36, .07f, .765f, .93f, .85f, TunasUI.Ink, true);
        body = TunasUI.Label(letter, "", 23, .07f, .2f, .93f, .755f, TunasUI.Ink, true, TextAlignmentOptions.TopLeft);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.overflowMode = TextOverflowModes.Page;
        body.lineSpacing = 12f;
        signOff = TunasUI.Label(letter, "", 22, .45f, .05f, .93f, .19f, TunasUI.Ink, true, TextAlignmentOptions.BottomRight);
        signOff.fontStyle = FontStyles.Italic;
        emptyLabel = TunasUI.Label(letter, "Kotak surat masih kosong.\nSurat dari warga datang setiap pagi.", 26, .1f, .35f, .9f, .65f,
            TunasUI.InkSoft, true, TextAlignmentOptions.Center);

        // ---- Gift tag tied under the letter ----
        giftTag = TunasUI.PaperSheet("Gift Tag", safe, .43f, .025f, .80f, .15f, -1.6f);
        var string1 = TunasUI.Rect("String", safe, .615f, .145f, .618f, .175f);
        TunasUI.Fill(string1, TunasUI.Walnut, 0f);
        TunasUI.Label(giftTag, "Hadiah", 18, .04f, .62f, .3f, .95f, TunasUI.InkSoft, true);
        giftIcons = TunasUI.Rect("Gift Icons", giftTag, .04f, .08f, .62f, .64f);
        giftText = TunasUI.Label(giftTag, "", 18, .3f, .62f, .97f, .95f, TunasUI.Ink, false, TextAlignmentOptions.MidlineRight);
        claimButton = TunasUI.Button(giftTag, "Ambil hadiah", .64f, .12f, .97f, .6f, Claim, TunasUI.Tone.Brass, 19);
        claimedStamp = TunasUI.Stamp(giftTag, "SUDAH", "DIAMBIL", .8f, .38f, 92f, -10f, TunasUI.Teal).gameObject;
        feedback = TunasUI.Label(safe, "", 19, .81f, .03f, .965f, .15f, new Color(1f, .93f, .8f), false, TextAlignmentOptions.MidlineLeft);
        feedback.textWrappingMode = TextWrappingModes.Normal;

        Canvas.ForceUpdateCanvases();
    }

    // ---------- Refresh ----------

    static Color Seal(MailStationery stationery) => stationery switch
    {
        MailStationery.Pribadi => TunasUI.StampRed,
        MailStationery.Toko => TunasUI.Brass,
        MailStationery.Hadiah => TunasUI.Sage,
        _ => TunasUI.TealLight,
    };

    void Refresh()
    {
        var inbox = MailService.Inbox;
        if (Selected == null) selectedUid = inbox.LastOrDefault()?.Uid;
        countLabel.text = MailService.UnreadCount > 0 ? $"{MailService.UnreadCount} belum dibaca" : $"{inbox.Count} surat";
        BuildEnvelopes();
        ShowLetter(Selected);
        feedback.text = message;
    }

    void BuildEnvelopes()
    {
        foreach (Transform child in listContent) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        var inbox = MailService.Inbox;
        const float height = 104f, gap = 12f;
        listContent.sizeDelta = new Vector2(0, inbox.Count * (height + gap));
        int row = 0;
        // Newest first.
        for (int i = inbox.Count - 1; i >= 0; i--, row++)
        {
            var entry = inbox[i];
            bool chosen = entry.Uid == selectedUid;
            var card = TunasUI.Rect("Envelope", listContent, 0, 1, 1, 1);
            card.pivot = new Vector2(.5f, 1);
            card.sizeDelta = new Vector2(-14, height);
            card.anchoredPosition = new Vector2(0, -row * (height + gap) - 4);
            // Envelopes sit a little crooked, alternating, like a real pile.
            card.localRotation = Quaternion.Euler(0, 0, row % 2 == 0 ? -.7f : .6f);
            if (chosen)
            {
                var glow = TunasUI.Rect("Selected", card, 0, 0, 1, 1);
                glow.offsetMin = new Vector2(-5, -5); glow.offsetMax = new Vector2(5, 5);
                TunasUI.Fill(glow, TunasUI.Brass, 12f);
            }
            var paper = TunasUI.Rect("Paper", card, 0, 0, 1, 1);
            var face = TunasUI.Fill(paper, entry.Read ? TunasUI.PaperShade : TunasUI.Paper, 8f);
            face.raycastTarget = true;
            // The envelope flap: two faint diagonal folds meeting at the seal.
            Fold(paper, -18f);
            Fold(paper, 18f);
            var seal = TunasUI.Rect("Seal", paper, .045f, .5f, .045f, .5f);
            seal.sizeDelta = new Vector2(44, 44);
            seal.anchoredPosition = new Vector2(26, 0);
            TunasUI.Fill(seal, Seal(entry.Stationery), 22f);
            TunasUI.Label(seal, string.IsNullOrEmpty(entry.Sender) ? "?" : entry.Sender.Substring(0, 1).ToUpperInvariant(), 22, 0, 0, 1, 1,
                TunasUI.Paper, true, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;

            TunasUI.Label(paper, entry.Sender, 21, .2f, .52f, .74f, .92f, TunasUI.Ink, true).fontStyle = entry.Read ? FontStyles.Normal : FontStyles.Bold;
            TunasUI.Label(paper, entry.Subject, 18, .2f, .1f, .96f, .5f, TunasUI.InkSoft);
            TunasUI.Label(paper, "Hari " + entry.Day, 15, .74f, .55f, .96f, .92f, TunasUI.InkSoft, false, TextAlignmentOptions.MidlineRight);
            if (!entry.Read) Ribbon(paper, "BARU", TunasUI.StampRed);
            else if (entry.RewardWaiting) Ribbon(paper, "HADIAH", new Color(.62f, .43f, .1f));

            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var captured = entry;
            button.onClick.AddListener(() => Open(captured));
        }
    }

    static void Fold(RectTransform paper, float angle)
    {
        var fold = TunasUI.Rect("Fold", paper, .5f, .98f, .5f, .98f);
        fold.sizeDelta = new Vector2(paper.rect.width > 0 ? paper.rect.width * .55f : 230f, 1.4f);
        fold.pivot = new Vector2(angle < 0 ? 1f : 0f, .5f);
        fold.localRotation = Quaternion.Euler(0, 0, angle);
        TunasUI.Fill(fold, TunasUI.PaperLine, 0f);
    }

    static void Ribbon(RectTransform paper, string text, Color color)
    {
        var ribbon = TunasUI.Rect("Ribbon", paper, .8f, .02f, 1.01f, .42f);
        TunasUI.Fill(ribbon, color, 4f);
        TunasUI.Label(ribbon, text, 13, .05f, 0, .95f, 1, TunasUI.Paper, true, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
    }

    void ShowLetter(MailEntry entry)
    {
        bool has = entry != null;
        emptyLabel.gameObject.SetActive(!has);
        from.text = has ? "Dari: " + entry.Sender : "";
        dayLabel.text = has ? $"Diterima hari ke-{entry.Day}" : "";
        subject.text = has ? entry.Subject : "";
        body.text = has ? entry.Body : "";
        signOff.text = has ? $"{entry.SignOff}\n<b>{entry.Sender}</b>".Trim() : "";

        giftTag.gameObject.SetActive(has && entry.HasReward);
        if (!has || !entry.HasReward) return;
        foreach (Transform child in giftIcons) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        int shown = 0;
        foreach (var reward in entry.Items.Take(5))
        {
            float x = shown * .2f;
            var slot = TunasUI.Rect("Gift", giftIcons, x, 0, x + .18f, 1);
            TunasUI.Icon(slot, reward.item.icon, .05f, .2f, .95f, 1f);
            TunasUI.Label(slot, "×" + reward.amount, 14, 0, 0, 1, .3f, TunasUI.Ink, true, TextAlignmentOptions.Bottom);
            shown++;
        }
        var names = entry.Items.Select(r => $"{r.item.itemName} ×{r.amount}").ToList();
        if (entry.Gold > 0) names.Add(TunasUI.Gold(entry.Gold));
        giftText.text = string.Join(", ", names);
        claimButton.gameObject.SetActive(entry.RewardWaiting);
        claimedStamp.SetActive(!entry.RewardWaiting);
    }
}
