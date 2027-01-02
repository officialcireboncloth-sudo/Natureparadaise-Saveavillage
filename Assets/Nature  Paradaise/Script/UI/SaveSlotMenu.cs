using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum SaveSlotMenuMode { Save, Load, NewGame, Collection }

/// <summary>Shared mouse, keyboard and touch picker for manual saves, loads and new games.</summary>
[DefaultExecutionOrder(-9600)]
public sealed class SaveSlotMenu : MonoBehaviour
{
    public static SaveSlotMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public int SelectedSlot { get; private set; }
    public SaveSlotMenuMode Mode { get; private set; }

    readonly SaveSlotInfo[] slots = new SaveSlotInfo[SaveSlots.AutoSaveSlot];
    readonly MenuStage.Line[] rows = new MenuStage.Line[SaveSlots.AutoSaveSlot];
    readonly bool[] usable = new bool[SaveSlots.AutoSaveSlot];
    bool ReadOnly => Mode == SaveSlotMenuMode.Load || Mode == SaveSlotMenuMode.Collection;
    // Online there is one farm per account (see CloudSaveStore), so only its row is shown.
    int RowCount => SaveStorage.IsCloud ? 1 : ReadOnly ? SaveSlots.AutoSaveSlot : SaveSlots.Count;
    int preferredSlot;
    Action<int> onSelected;
    PlayerController movement;
    TimeManager clock;
    float previousScale;
    GameObject previousSelection;
    TMP_Text notice, confirmLabel;
    Button confirmButton;
    bool released, awaitingOverwrite;
    int lastConfirmFrame = -1;
    const float DoubleClickSeconds = .35f;
    int lastClickedSlot;
    float lastClickTime;

    /// <summary>Opens a paused picker without changing the active slot until the caller completes its action.</summary>
    public static void Show(SaveSlotMenuMode mode, Action<int> selected, int initialSlot = 0)
    {
        if (IsOpen || selected == null) return;
        var menu = new GameObject("Save Slot Menu", typeof(RectTransform)).AddComponent<SaveSlotMenu>();
        Instance = menu;
        menu.Mode = mode; menu.onSelected = selected;
        menu.preferredSlot = initialSlot;
        menu.previousScale = Time.timeScale;
        menu.clock = TimeManager.Instance;
        menu.movement = FindFirstObjectByType<PlayerController>();
        menu.clock?.AcquirePause(menu);
        menu.movement?.AcquireMovementLock(menu);
        WorldInteractionPrompt.AcquireSuppression(menu);
        Time.timeScale = 0;
        GameplayInput.ConsumeCurrentFrame();
        if (EventSystem.current != null)
        {
            menu.previousSelection = EventSystem.current.currentSelectedGameObject;
            EventSystem.current.SetSelectedGameObject(null);
        }
        menu.Build();
    }

    void Update()
    {
        if (released) return;
        // Keyboard navigation is owned here, avoiding duplicate Submit on a pointer-selected button.
        EventSystem.current?.SetSelectedGameObject(null);
        if (GameplayInput.ConsumedThisFrame) return;
#if UNITY_EDITOR
        var focus = UnityEditor.EditorWindow.focusedWindow;
        if (focus == null || focus.GetType().Name != "GameView") return;
#else
        if (!Application.isFocused) return;
#endif
        if (Input.GetKeyDown(KeyCode.Escape)) { Cancel(); return; }
        for (int slot = 1; slot <= SaveSlots.Count; slot++)
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + slot - 1)) ||
                Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + slot - 1))) SelectSlot(slot);
        if (ReadOnly && Input.GetKeyDown(KeyCode.A)) SelectSlot(SaveSlots.AutoSaveSlot);
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.RightArrow)) MoveSelection(1);
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow)) MoveSelection(-1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ConfirmSelection();
    }

    void MoveSelection(int direction)
    {
        int slot = SelectedSlot > 0 ? SelectedSlot : 1;
        for (int i = 0; i < RowCount; i++)
        {
            slot = (slot - 1 + direction + RowCount) % RowCount + 1;
            if (usable[slot - 1]) { SelectSlot(slot); return; }
        }
    }

    /// <summary>Selects an available card; load mode keeps empty or unreadable slots disabled.</summary>
    public void SelectSlot(int slot)
    {
        if (released || slot < 1 || slot > RowCount || !usable[slot - 1]) return;
        lastClickedSlot = 0;
        SelectedSlot = slot; awaitingOverwrite = false;
        RefreshSelection();
    }

    void ClickSlot(int slot)
    {
        if (released || !usable[slot - 1]) return;
        // Use unscaled time: the picker pauses gameplay, including on touch devices.
        bool doubleClick = lastClickedSlot == slot && Time.unscaledTime - lastClickTime <= DoubleClickSeconds;
        if (SelectedSlot != slot || !awaitingOverwrite) SelectSlot(slot);
        if (doubleClick)
        {
            lastClickedSlot = 0;
            ConfirmSelection();
        }
        else
        {
            lastClickedSlot = slot;
            lastClickTime = Time.unscaledTime;
        }
    }

    /// <summary>Confirms a slot, with an extra explicit confirmation before replacing an occupied save.</summary>
    public void ConfirmSelection()
    {
        if (released || SelectedSlot == 0 || !confirmButton.interactable || lastConfirmFrame == Time.frameCount) return;
        lastClickedSlot = 0;
        lastConfirmFrame = Time.frameCount;
        if (!ReadOnly && slots[SelectedSlot - 1].exists && !awaitingOverwrite)
        {
            awaitingOverwrite = true;
            notice.text = $"Simpanan {SelectedSlot} yang lama akan diganti. Yakin?";
            notice.color = GameLook.Gold;
            confirmLabel.text = "Ya, ganti";
            GameplayInput.ConsumeCurrentFrame();
            return;
        }
        int slot = SelectedSlot;
        var callback = onSelected;
        Close();
        callback(slot);
    }

    /// <summary>Cancels overwrite confirmation first, then closes without changing saves or the active slot.</summary>
    public void Cancel()
    {
        lastClickedSlot = 0;
        if (awaitingOverwrite) { awaitingOverwrite = false; RefreshSelection(); GameplayInput.ConsumeCurrentFrame(); }
        else Close();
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
        clock?.ReleasePause(this); movement?.ReleaseMovementLock(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale = previousScale;
        GameplayInput.ConsumeCurrentFrame();
        if (Instance == this) Instance = null;
        EventSystem.current?.SetSelectedGameObject(previousSelection);
    }
    void OnDisable() => Release();
    void OnDestroy() => Release();

    void Build()
    {
        const float W = 980, H = 104, Step = 116;
        var safe = MenuStage.Open(gameObject, 700); var sheet = MenuStage.Sheet("Saves", safe, W + 60, 340 + RowCount * Step);
        string title = Mode switch { SaveSlotMenuMode.Save => "Simpan", SaveSlotMenuMode.Load => "Muat simpanan", SaveSlotMenuMode.Collection => "Buku ikan dari simpanan", _ => "Game baru" };
        var small = MenuStage.Title(sheet, title, Mode == SaveSlotMenuMode.Load ? "jeda_muat" : "jeda_simpan", MainMenuIcon.Kind.Book, 30, 40); small.text = SaveStorage.IsCloud ? "tersimpan online" : "";
        var money = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
        for (int i = 0; i < RowCount; i++)
        {
            int slot = i + 1; var info = slots[i] = SaveSlots.ReadInfo(slot); bool automatic = slot == SaveSlots.AutoSaveSlot; usable[i] = !ReadOnly || info.canLoad;
            var line = rows[i] = MenuStage.MakeLine(sheet, automatic ? "Autosave" : "Slot " + slot, 30, 136 + i * Step, W, H, () => ClickSlot(slot));
            string name = SaveStorage.IsCloud ? "Kebun online" : automatic ? "Simpanan otomatis" : "Simpanan " + slot;
            line.title.text = name + (movement != null && slot == SaveSlots.ActiveSlot ? "   <size=70%>sedang dimainkan</size>" : "");
            line.note.text = !info.exists ? "Kosong" : !info.canLoad ? info.problem : $"{info.CalendarLabel}   ·   {info.location}   ·   {info.savedAt:dd/MM/yyyy HH:mm}";
            line.side.text = info.exists && info.canLoad ? $"{(OnlineWallet.Active ? OnlineWallet.DisplayBalance : info.gold).ToString("N0", money)} G" : "";
        }
        float low = 136 + RowCount * Step + 10;
        notice = MenuStage.Words(sheet, "", 21, 32, low, W, 36, GameLook.Faint);
        MenuStage.GlassPill(sheet, "Kembali", "Esc", 30, low + 52, 240, 66, Cancel);
        confirmButton = MenuStage.Press(sheet, " ", "Enter", 30 + W - 420, low + 52, 420, 66, true, ConfirmSelection); confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>();
        int initial = preferredSlot > 0 ? preferredSlot : SaveSlots.ActiveSlot;
        if (initial < 1 || initial > RowCount) initial = 1;
        if (!usable[initial - 1]) { initial = 0; for (int i = 0; i < RowCount; i++) if (usable[i]) { initial = i + 1; break; } }
        SelectedSlot = initial;
        RefreshSelection();
    }

    void RefreshSelection()
    {
        for (int i = 0; i < RowCount; i++) rows[i].Paint(i + 1 == SelectedSlot, !usable[i]);
        confirmButton.interactable = SelectedSlot > 0;
        confirmLabel.text = SelectedSlot == 0 ? "Belum ada simpanan" : Mode switch { SaveSlotMenuMode.Save => "Simpan di sini", SaveSlotMenuMode.Load => "Muat", SaveSlotMenuMode.Collection => "Lihat", _ => "Mulai di sini" };
        notice.color = GameLook.Faint;
        notice.text = Mode == SaveSlotMenuMode.Collection ? "" : SelectedSlot == 0 ? "Belum ada simpanan yang bisa dimuat." : Mode == SaveSlotMenuMode.Load ? "Yang belum disimpan sekarang akan hilang." : "";
    }
}
