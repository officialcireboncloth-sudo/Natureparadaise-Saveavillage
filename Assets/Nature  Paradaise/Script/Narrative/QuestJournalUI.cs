using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presenter journal quest yang membaca QuestService dan tidak menyimpan state gameplay.</summary>
[DisallowMultipleComponent]
public sealed class QuestJournalUI : MonoBehaviour
{
    [SerializeField] GameObject panelRoot;
    [SerializeField] RectTransform questListRoot;
    [SerializeField] Button questButtonPrefab;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text statusText;
    [SerializeField] TMP_Text descriptionText;
    [SerializeField] TMP_Text objectivesText;
    [SerializeField] TMP_Text rewardsText;
    [SerializeField] Button turnInButton;
    [SerializeField] Button closeButton;
    [SerializeField] KeyCode toggleKey = KeyCode.J;
    [SerializeField] bool includeLockedQuests;

    QuestService boundService;
    QuestDefinitionSO selectedQuest;

    void OnEnable()
    {
        Bind();
        Stage();
        if (turnInButton != null) turnInButton.onClick.AddListener(TurnInSelected);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    void Start()
    {
        Bind();
        SetOpen(false);
    }

    void OnDisable()
    {
        if (turnInButton != null) turnInButton.onClick.RemoveListener(TurnInSelected);
        if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        SetModalLock(false);
        Unbind();
    }

    void Update()
    {
        if (boundService == null) Bind();
        bool open = panelRoot != null && panelRoot.activeSelf;
        if (open && (GameplayInput.GetKeyDown(toggleKey) || GameplayInput.GetKeyDown(KeyCode.Escape))) Close();
        else if (!open && GameplayInput.GetKeyDown(toggleKey)) SetOpen(true);
        if (!open) return;
        if (GameplayInput.GetKeyDown(KeyCode.W) || GameplayInput.GetKeyDown(KeyCode.UpArrow)) Step(-1);
        if (GameplayInput.GetKeyDown(KeyCode.S) || GameplayInput.GetKeyDown(KeyCode.DownArrow)) Step(1);
        if (GameplayInput.GetKeyDown(KeyCode.Return) && turnInButton != null && turnInButton.gameObject.activeSelf) TurnInSelected();
    }

    public void SetOpen(bool open)
    {
        if (open && DialogueService.Instance != null && DialogueService.Instance.IsOpen)
        {
            SaveLoadFeedback.Instance?.ShowMessage("Selesaikan percakapan sebelum membuka misi.");
            return;
        }
        if (panelRoot != null) panelRoot.SetActive(open);
        SetModalLock(open);
        if (open) RebuildList();
    }

    void Close() => SetOpen(false);

    readonly List<MenuStage.Line> lines = new();
    readonly List<QuestDefinitionSO> listed = new();
    GameObject stage;
    TMP_Text countText, doHead, getHead;

    // The panel of the scene stays closed; the journal has the look of the other menus.
    void Stage()
    {
        if (stage != null || !Application.isPlaying) return;
        if (panelRoot != null) panelRoot.SetActive(false);
        stage = new GameObject("Quest Journal", typeof(RectTransform)); stage.SetActive(false); stage.transform.SetParent(transform.root == transform ? transform : null, false);
        var safe = MenuStage.Open(stage, 440); var sheet = MenuStage.Sheet("Quests", safe, 1420, 980); panelRoot = stage;
        countText = MenuStage.Title(sheet, "Misi", null, MainMenuIcon.Kind.Book, 30, 46);
        questListRoot = MenuStage.GlassList(sheet, 20, 140, 726, 720);
        var card = MenuStage.Card(sheet, 810, 150, 580, 700);
        titleText = MenuStage.Words(card, "", 32, 36, 30, 508, 48, GameLook.Brown); statusText = MenuStage.Words(card, "", 21, 36, 80, 508, 32, GameLook.Action);
        descriptionText = MenuStage.Words(card, "", 20, 36, 122, 508, 110, GameLook.BrownSoft, TextAlignmentOptions.TopLeft, true);
        doHead = MenuStage.Words(card, "Yang harus dilakukan", 22, 36, 244, 508, 34, GameLook.Action); objectivesText = MenuStage.Words(card, "", 21, 36, 284, 508, 176, GameLook.Brown, TextAlignmentOptions.TopLeft, true);
        getHead = MenuStage.Words(card, "Hadiah", 22, 36, 472, 508, 34, GameLook.Action); rewardsText = MenuStage.Words(card, "", 21, 36, 510, 508, 90, GameLook.Brown, TextAlignmentOptions.TopLeft, true);
        turnInButton = MenuStage.Press(card, "Ambil hadiah", "Enter", 30, 612, 520, 66, true, null);
        MenuStage.Hints(safe, ("W S", "Pilih", null), ("Esc", "Tutup", Close));
        closeButton = null;
    }

    void OnDestroy() { if (stage != null) Destroy(stage); }

    void Step(int by)
    {
        int at = listed.IndexOf(selectedQuest) + by; if (at < 0 || at >= listed.Count) return;
        ShowQuest(listed[at]);
        float top = at * 96f, seen = ((RectTransform)questListRoot.parent).rect.height, y = questListRoot.anchoredPosition.y;
        if (top < y) y = top; else if (top + 96f > y + seen) y = top + 96f - seen;
        questListRoot.anchoredPosition = new Vector2(questListRoot.anchoredPosition.x, y);
    }

    void SetModalLock(bool locked)
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (locked)
        {
            player?.AcquireMovementLock(this);
            TimeManager.Instance?.AcquirePause(this);
            WorldInteractionPrompt.AcquireSuppression(this);
        }
        else
        {
            player?.ReleaseMovementLock(this);
            TimeManager.Instance?.ReleasePause(this);
            WorldInteractionPrompt.ReleaseSuppression(this);
        }
    }

    void Bind()
    {
        QuestService service = QuestService.Instance;
        if (service == boundService) return;
        Unbind();
        boundService = service;
        if (boundService != null) boundService.QuestChanged += HandleQuestChanged;
    }

    void Unbind()
    {
        if (boundService != null) boundService.QuestChanged -= HandleQuestChanged;
        boundService = null;
    }

    void HandleQuestChanged(QuestDefinitionSO quest, QuestStatus status)
    {
        if (panelRoot != null && panelRoot.activeSelf) RebuildList();
        if (selectedQuest == quest) ShowQuest(quest);
    }

    void RebuildList()
    {
        listed.Clear();
        if (boundService != null) foreach (QuestDefinitionSO quest in boundService.Definitions) if (quest != null && (includeLockedQuests || boundService.GetStatus(quest) != QuestStatus.Locked)) listed.Add(quest);
        while (lines.Count < listed.Count) { int n = lines.Count; lines.Add(MenuStage.MakeLine(questListRoot, "Quest " + n, 10, 10 + n * 96, 690, 86, () => { if (n < listed.Count) ShowQuest(listed[n]); })); }
        questListRoot.sizeDelta = new Vector2(questListRoot.sizeDelta.x, 20 + listed.Count * 96);
        int done = 0; foreach (var quest in listed) if (boundService.GetStatus(quest) == QuestStatus.Completed) done++;
        countText.text = listed.Count > 0 ? $"{done} / {listed.Count} selesai" : "";
        if (!listed.Contains(selectedQuest)) selectedQuest = listed.Count > 0 ? listed[0] : null;
        PaintList();
        if (selectedQuest != null) { ShowQuest(selectedQuest); return; }
        titleText.text = "Belum ada misi"; descriptionText.text = "Ngobrol dengan warga, nanti misinya muncul di sini."; statusText.text = objectivesText.text = rewardsText.text = "";
        doHead.gameObject.SetActive(false); getHead.gameObject.SetActive(false); turnInButton.gameObject.SetActive(false);
    }

    void PaintList()
    {
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].rect.gameObject.SetActive(i < listed.Count); if (i >= listed.Count) continue;
            var status = boundService.GetStatus(listed[i]); int have = 0, need = 0;
            foreach (var goal in listed[i].objectives ?? new List<QuestObjectiveDefinition>()) if (goal != null) { int all = Mathf.Max(1, goal.requiredAmount); need += all; have += Mathf.Min(all, boundService.GetProgress(listed[i], goal.objectiveId)); }
            lines[i].title.text = listed[i].title; lines[i].note.text = StatusLabel(status); lines[i].side.text = status == QuestStatus.Active && need > 0 ? $"{have} / {need}" : "";
            lines[i].Paint(listed[i] == selectedQuest, status is QuestStatus.Completed or QuestStatus.Failed or QuestStatus.Locked);
        }
    }

    public void ShowQuest(QuestDefinitionSO quest)
    {
        selectedQuest = quest;
        if (quest == null || boundService == null || titleText == null) return;
        PaintList(); doHead.gameObject.SetActive(true); getHead.gameObject.SetActive(true);
        QuestStatus status = boundService.GetStatus(quest);
        if (titleText != null) titleText.text = quest.title;
        if (statusText != null) statusText.text = StatusLabel(status);
        if (descriptionText != null) descriptionText.text = quest.description;

        StringBuilder objectives = new();
        foreach (QuestObjectiveDefinition objective in quest.objectives ?? new List<QuestObjectiveDefinition>())
        {
            if (objective == null) continue;
            int progress = boundService.GetProgress(quest, objective.objectiveId);
            objectives.AppendLine($"{objective.description}   <color=#C27538>{progress} / {Mathf.Max(1, objective.requiredAmount)}</color>");
        }
        if (objectivesText != null) objectivesText.text = objectives.ToString().TrimEnd();

        StringBuilder rewards = new();
        if (quest.goldReward > 0) rewards.AppendLine($"{quest.goldReward} G");
        foreach (QuestItemReward reward in quest.itemRewards ?? new List<QuestItemReward>())
            if (reward?.item != null) rewards.AppendLine($"{reward.item.itemName} ×{reward.amount}");
        if (rewardsText != null) rewardsText.text = rewards.Length > 0 ? rewards.ToString().TrimEnd() : "Tidak ada hadiah";
        if (turnInButton != null) turnInButton.gameObject.SetActive(status == QuestStatus.ReadyToTurnIn);
    }

    void TurnInSelected()
    {
        if (boundService != null && selectedQuest != null) boundService.TryTurnIn(selectedQuest);
    }

    static string StatusLabel(QuestStatus status) => status switch
    {
        QuestStatus.Locked => "Terkunci",
        QuestStatus.Available => "Tersedia",
        QuestStatus.Active => "Aktif",
        QuestStatus.ReadyToTurnIn => "Siap dilaporkan",
        QuestStatus.Completed => "Selesai",
        QuestStatus.Failed => "Gagal",
        _ => status.ToString()
    };
}
