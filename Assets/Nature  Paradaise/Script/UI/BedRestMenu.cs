using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Bed choices own their pause locks; choosing sleep releases them before the lifecycle starts.</summary>
[DefaultExecutionOrder(-9500)]
public sealed class BedRestMenu : MonoBehaviour
{
    public static BedRestMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    PlayerLifeCycle player;
    PlayerController movement;
    TimeManager clock;
    Transform sleepPose, wakeStandPoint;
    float previousTimeScale;
    bool released;
    int selection;
    readonly MenuStage.Line[] lines = new MenuStage.Line[4];
    readonly bool[] usable = new bool[4];
    GameObject previousSelection;

    public static void Show(PlayerLifeCycle player, Transform sleepPose = null, Transform wakeStandPoint = null)
    {
        if (player == null || player.IsBusy || IsOpen || GameplayPauseMenu.BlocksGameplayInput ||
            WorldInteractionPrompt.IsSuppressed || AnimalController.CurrentCareAction != null) return;
        var menu = new GameObject("Bed Rest Menu", typeof(RectTransform)).AddComponent<BedRestMenu>();
        Instance = menu;
        menu.player = player;
        menu.sleepPose = sleepPose;
        menu.wakeStandPoint = wakeStandPoint;
        menu.movement = player.GetComponent<PlayerController>();
        menu.clock = TimeManager.Instance;
        menu.previousTimeScale = Time.timeScale;
        menu.movement?.AcquireMovementLock(menu);
        menu.clock?.AcquirePause(menu);
        WorldInteractionPrompt.AcquireSuppression(menu);
        Time.timeScale = 0f;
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
        if (player == null || player.IsBusy) { Close(); return; }
        if (GameplayInput.ConsumedThisFrame) return;
#if UNITY_EDITOR
        var focused = UnityEditor.EditorWindow.focusedWindow;
        if (focused == null || focused.GetType().Name != "GameView") return;
#else
        if (!Application.isFocused) return;
#endif
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) MoveSelection(1);
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) MoveSelection(-1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Choose(selection);
    }

    void MoveSelection(int direction)
    {
        do { selection = (selection + direction + lines.Length) % lines.Length; }
        while (!usable[selection]);
        RefreshSelection();
        GameplayInput.ConsumeCurrentFrame();
    }

    void RefreshSelection()
    {
        for (int i = 0; i < lines.Length; i++) lines[i].Paint(i == selection, !usable[i]);
    }

    public void Choose(int choice)
    {
        if (released || choice < 0 || choice >= lines.Length || !usable[choice]) return;
        var target = player;
        var pose = sleepPose;
        var stand = wakeStandPoint;
        Close();
        switch (choice)
        {
            case 0: target.SleepWithoutSave(pose, stand); break;
            case 1:
                SaveSlotMenu.Show(SaveSlotMenuMode.Save, slot =>
                {
                    if (target != null) target.SleepAndSaveToSlot(slot, pose, stand);
                });
                break;
            case 2: SaveManager.Instance?.RequestLoad(); break;
        }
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
        movement?.ReleaseMovementLock(this);
        clock?.ReleasePause(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale = previousTimeScale;
        GameplayInput.ConsumeCurrentFrame();
        if (Instance == this) Instance = null;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(previousSelection);
    }
    void OnDisable() => Release();
    void OnDestroy() => Release();

    void Build()
    {
        var theme = GameLook.Theme(Resources.Load<BedRestTheme>("UI/BedRestTheme"));
        var safe = MenuStage.Open(gameObject, 400); var sheet = MenuStage.Sheet("Rest", safe, 700, 640);
        MenuStage.Words(sheet, "Istirahat", 48, 0, 30, 700, 68, Color.white, TextAlignmentOptions.Center);
        MenuStage.Words(sheet, "Hari ini sudah cukup?", 23, 0, 98, 700, 36, GameLook.Faint, TextAlignmentOptions.Center);
        bool saved = SaveManager.SaveExists();
        string[] names = { "Tidur", "Tidur dan simpan", "Muat simpanan", "Nanti saja" };
        string[] notes = { "Langsung ke besok pagi", "Pilih tempat simpan dulu", saved ? "Kembali ke simpanan lama" : "Belum ada simpanan", "Kembali bermain" };
        Sprite[] icons = { theme != null ? theme.sleepIcon : null, theme != null ? theme.sleepAndSaveIcon : null, theme != null ? theme.loadIcon : null, theme != null ? theme.backIcon : null };
        for (int i = 0; i < lines.Length; i++)
        {
            int choice = i; usable[i] = i != 2 || saved && SaveManager.Instance != null;
            lines[i] = MenuStage.MakeLine(sheet, names[i], 50, 170 + i * 108, 600, 96, () => Choose(choice), icons[i] != null);
            lines[i].title.text = names[i]; lines[i].note.text = notes[i]; if (icons[i] != null) MenuStage.Show(lines[i].picture, icons[i]);
            lines[i].rect.gameObject.AddComponent<MenuHover>().Over = () => { if (!usable[choice] || selection == choice) return; selection = choice; RefreshSelection(); };
        }
        MenuStage.Hints(safe, ("W S", "Pilih", null), ("Enter", "Setuju", () => Choose(selection)), ("Esc", "Kembali", Close));
        RefreshSelection();
    }
}
