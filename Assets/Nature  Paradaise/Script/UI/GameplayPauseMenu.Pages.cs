using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Animals, farm and quests.
public sealed partial class GameplayPauseMenu
{
    int animalFilter, questFilter;
    AnimalGrowthSystem selectedAnimal;
    PersonalAnimal selectedCompanion;
    QuestDefinitionSO selectedQuest;

    void Chips(RectTransform p, (string text, int count)[] chips, int chosen, Action<int> pick)
    {
        float x = 0;
        for (int i = 0; i < chips.Length; i++)
        {
            int index = i;
            MakePill(p, chips[i].text, x, 84, 206, 50, $"{chips[i].text}  {chips[i].count}", null, i == chosen, () => pick(index));
            x += 218;
        }
    }

    /// <summary>List on the left. The chosen line is lit; choosing another one shows it on the right.</summary>
    void List<T>(RectTransform p, IList<T> items, T chosen, Func<T, (Sprite art, string icon, string title, string line)> tell, Action<T> show, string empty) where T : class
    {
        if (items.Count == 0)
        {
            Icon(p, page == QuestPage ? "jeda_misi" : "jeda_hewan", new Color(1f, .93f, .87f, .30f), 650, 300, 200);
            Label(p, empty, 27, 200, 520, 1100, 44, Cream, true, TextAlignmentOptions.Center);
            return;
        }
        const float high = 92;
        var content = List(p, "List", 0, 156, 780, 660, items.Count * (high + 8));
        var detail = Card("Detail", p, 804, 156, 696, 620, 28);
        PauseMenuRow first = null;
        for (int i = 0; i < items.Count; i++)
        {
            T item = items[i]; var (art, icon, title, line) = tell(item);
            var row = Row(content, title, 0, i * (high + 8), 756, high, on =>
            {
                if (!on) return;
                foreach (Transform child in detail) Destroy(child.gameObject);
                detailRoot = detail; show(item);
            }, null);
            row.HoverSelects = false;
            if (art != null) { var image = ConnectStyle.Px("Art", row.transform, 16, 12, 68, 68).gameObject.AddComponent<Image>(); image.sprite = art; image.preserveAspect = true; image.raycastTarget = false; }
            else row.Tint(Icon(row.transform, icon, IconOff, 20, 18, 56), IconOff, IconOn);
            row.Tint(Label(row.transform, title, 25, 104, 12, 620, 36, Cream, true), Cream, Brown);
            row.Tint(Label(row.transform, line, 20, 104, 49, 620, 30, Faint), Faint, BrownSoft);
            if (first == null || ReferenceEquals(item, chosen)) first = row;
        }
        first.Select();
    }

    RectTransform detailRoot;

    void Bar(Transform parent, string name, float value, float full, float y, Color color)
    {
        Label(parent, name, 21, 36, y, 180, 32, null, true);
        var track = ConnectStyle.Px("Track", parent, 220, y + 9, 320, 14);
        ConnectStyle.Fill(track, new Color(.25f, .15f, .07f, .16f), 7);
        float share = full > 0f ? Mathf.Clamp01(value / full) : 0f;
        if (share > .01f) ConnectStyle.Fill(ConnectStyle.Px("Fill", track, 0, 0, Mathf.Max(14f, 320f * share), 14), color, 7);
        Label(parent, $"{value:0}/{full:0}", 19, 556, y, 110, 32, BrownSoft, false, TextAlignmentOptions.MidlineRight);
    }

    static string Species(AnimalType type) => type switch
    {
        AnimalType.Cow => "Sapi", AnimalType.Chicken => "Ayam", AnimalType.Duck => "Bebek", AnimalType.Goat => "Kambing", AnimalType.Sheep => "Domba", AnimalType.Pig => "Babi", _ => "Hewan"
    };
    static bool Poultry(AnimalGrowthSystem a) => a.Type is AnimalType.Chicken or AnimalType.Duck;

    void DetailHead(Sprite art, string icon, string title, string line)
    {
        var frame = ConnectStyle.Px("Frame", detailRoot, 36, 32, 150, 150);
        ConnectStyle.Fill(frame, new Color(.86f, .92f, .79f, 1f), 28);
        if (art != null) { var image = ConnectStyle.Stretch("Art", frame, 10).gameObject.AddComponent<Image>(); image.sprite = art; image.preserveAspect = true; image.raycastTarget = false; }
        else Icon(frame, icon, new Color(.27f, .45f, .20f, 1f), 25, 25, 100);
        var name = Label(detailRoot, title, 32, 212, 44, 450, 84, null, true);
        name.textWrappingMode = TextWrappingModes.Normal;
        Label(detailRoot, line, 22, 212, 130, 450, 34, BrownSoft);
    }

    void Animals()
    {
        var p = PageSheet("Hewan", "jeda_hewan");
        var all = FindObjectsByType<AnimalGrowthSystem>(FindObjectsSortMode.None).Where(a => a.HasBeenBorn).OrderBy(a => a.Type).ThenBy(a => a.AnimalName).ToArray();
        var pets = PersonalAnimal.Active.Where(a => a != null && a.IsTamed).ToArray();
        Chips(p, new[] { ("Semua", all.Length), ("Unggas", all.Count(Poultry)), ("Ternak", all.Count(a => !Poultry(a))), ("Sahabat", pets.Length) }, animalFilter, i => { animalFilter = i; ShowPage(AnimalPage); });
        if (animalFilter == 3)
        {
            List(p, pets, selectedCompanion, a => (null, "jeda_nyaman", a.DisplayName, $"{a.KindLabel} · Kasih sayang {a.HeartPoints}/1000"), a =>
            {
                selectedCompanion = a;
                DetailHead(theme != null ? theme.defaultAnimalIllustration : null, "jeda_nyaman", a.DisplayName, a.KindLabel);
                Bar(detailRoot, "Kasih Sayang", a.HeartPoints, 1000, 220, new Color(.87f, .47f, .42f));
            }, "Belum ada hewan sahabat.");
            return;
        }
        var shown = all.Where(a => animalFilter == 0 || animalFilter == 1 == Poultry(a)).ToArray();
        List(p, shown, selectedAnimal, a => (theme != null ? theme.AnimalSprite(a.Type, false) : null, "jeda_hewan", a.AnimalName, $"{Species(a.Type)} · Level {a.HeartLevel} · {(a.IsSheltered ? "Di kandang" : "Di luar")}"), a =>
        {
            selectedAnimal = a;
            DetailHead(theme != null ? theme.AnimalSprite(a.Type, true) : null, "jeda_hewan", a.AnimalName, $"{Species(a.Type)} {a.GenderLabel.ToLowerInvariant()} · {a.AgeDays} hari");
            Bar(detailRoot, "Kasih Sayang", a.HeartPoints, 1000, 220, new Color(.87f, .47f, .42f));
            Bar(detailRoot, "Kenyang", a.Fullness, 100, 270, new Color(.90f, .66f, .26f));
            Bar(detailRoot, "Bahagia", a.Happiness, 100, 320, new Color(.36f, .58f, .27f, 1f));
            ConnectStyle.Divider(detailRoot, 36, 378, 624);
            Label(detailRoot, "Kesehatan", 21, 36, 396, 180, 34, null, true); Label(detailRoot, a.HealthSummary.Replace("Healthy", "Sehat"), 21, 220, 396, 440, 34, BrownSoft);
            Label(detailRoot, "Tempat", 21, 36, 440, 180, 34, null, true); Label(detailRoot, a.IsSheltered ? "Di dalam kandang" : "Di luar kandang", 21, 220, 440, 440, 34, BrownSoft);
        }, "Belum ada hewan di sini.");
    }

    void Farm()
    {
        var p = PageSheet("Kebun", "jeda_kebun");
        int plants = 0, thirsty = 0, ripe = 0, withered = 0;
        var kinds = new Dictionary<string, (ItemSO item, int count, int ripe)>();
        foreach (var field in FieldArea.ActiveAreas)
            for (int z = 0; field != null && z < field.Rows; z++)
                for (int x = 0; x < field.Columns; x++)
                {
                    if (!field.TryGetSnapshot(x, z, out var tile) || tile.Crop == null) continue;
                    if (tile.CropState == CropLifecycleState.Dead) { withered++; continue; }
                    plants++;
                    if (tile.IsHarvestReady) ripe++; else if (!tile.WateredToday) thirsty++;
                    if (tile.CropState == CropLifecycleState.Withered) withered++;
                    string id = tile.Crop.cropId;
                    kinds.TryGetValue(id, out var was);
                    kinds[id] = (tile.Crop.produceItem, was.count + 1, was.ripe + (tile.IsHarvestReady ? 1 : 0));
                }
        var boxes = new[] { ("Tanaman", plants, new Color(.27f, .45f, .20f, 1f)), ("Perlu disiram", thirsty, new Color(.22f, .49f, .66f)), ("Siap panen", ripe, IconOn), ("Layu atau mati", withered, BrownSoft) };
        for (int i = 0; i < boxes.Length; i++)
        {
            var box = ConnectStyle.Px(boxes[i].Item1, p, i * 380, 96, 360, 130);
            ConnectStyle.Fill(box, Bright, 24);
            Label(box, boxes[i].Item2.ToString("N0"), 46, 26, 14, 290, 62, boxes[i].Item3, true);
            Label(box, boxes[i].Item1, 21, 28, 78, 290, 34, BrownSoft);
        }
        Label(p, $"Musim {SeasonTitle()}", 28, 4, 248, 700, 42, Cream, true);
        if (kinds.Count == 0)
        {
            Icon(p, "jeda_kebun", new Color(1f, .93f, .87f, .30f), 660, 360, 180);
            Label(p, "Belum ada yang ditanam.", 27, 200, 560, 1100, 44, Cream, true, TextAlignmentOptions.Center);
            return;
        }
        var content = List(p, "Crops", 0, 306, 1500, 510, (kinds.Count + 2) / 3 * 116);
        int n = 0;
        foreach (var kind in kinds.Values.OrderByDescending(k => k.count))
        {
            var card = ConnectStyle.Px("Crop", content, n % 3 * 496, n / 3 * 116, 480, 104);
            ConnectStyle.Fill(card, Bright, 22);
            var art = ConnectStyle.Px("Art", card, 18, 14, 76, 76).gameObject.AddComponent<Image>(); art.preserveAspect = true; art.raycastTarget = false;
            ConnectStyle.SetItemArt(art, kind.item);
            Label(card, kind.item != null ? kind.item.itemName : "Tanaman", 23, 112, 18, 320, 34, null, true);
            Label(card, kind.ripe > 0 ? $"{kind.count} ditanam · {kind.ripe} siap panen" : $"{kind.count} ditanam", 19, 112, 54, 320, 30, kind.ripe > 0 ? IconOn : BrownSoft);
            n++;
        }
    }
    static string SeasonTitle() { string s = GameScheduleData.SeasonName(SeasonVisualController.CurrentSeason); return s.StartsWith("Musim ") ? s.Substring(6) : s; }

    void Quests()
    {
        var p = PageSheet("Misi", "jeda_misi");
        var service = QuestService.Instance;
        var all = service != null ? service.Definitions.ToArray() : Array.Empty<QuestDefinitionSO>();
        int Group(QuestDefinitionSO q) => service.GetStatus(q) switch { QuestStatus.Active or QuestStatus.ReadyToTurnIn => 0, QuestStatus.Completed => 1, QuestStatus.Failed => 2, _ => -1 };
        Chips(p, new[] { ("Aktif", all.Count(q => Group(q) == 0)), ("Selesai", all.Count(q => Group(q) == 1)), ("Gagal", all.Count(q => Group(q) == 2)) }, questFilter, i => { questFilter = i; ShowPage(QuestPage); });
        var shown = all.Where(q => Group(q) == questFilter).ToArray();
        string Steps(QuestDefinitionSO q) => q.objectives == null ? "" : string.Join(" · ", q.objectives.Where(o => o != null).Select(o => $"{service.GetProgress(q, o.objectiveId)}/{o.requiredAmount}"));
        List(p, shown, selectedQuest, q => (theme != null ? theme.QuestSprite(q.Id) : null, "jeda_misi", q.title, service.GetStatus(q) == QuestStatus.ReadyToTurnIn ? "Siap diserahkan" : "Kemajuan " + Steps(q)), q =>
        {
            selectedQuest = q;
            DetailHead(theme != null ? theme.QuestSprite(q.Id) : null, "jeda_misi", q.title, $"Hadiah {q.goldReward.ToString("N0", Indonesian)} G");
            Paragraph(detailRoot, q.description, 20, 36, 204, 624, 120);
            float y = 336;
            Label(detailRoot, "Permintaan", 22, 36, y, 400, 34, null, true); y += 38;
            if (q.objectives != null) foreach (var o in q.objectives.Where(o => o != null).Take(3))
            {
                Label(detailRoot, o.description, 20, 36, y, 500, 32, BrownSoft);
                Label(detailRoot, $"{service.GetProgress(q, o.objectiveId)}/{o.requiredAmount}", 20, 550, y, 110, 32, null, true, TextAlignmentOptions.MidlineRight); y += 34;
            }
            if (q.itemRewards != null && q.itemRewards.Any(r => r?.item != null))
                Label(detailRoot, "Hadiah barang: " + string.Join(", ", q.itemRewards.Where(r => r?.item != null).Select(r => $"{r.amount} {r.item.itemName}")), 20, 36, y + 6, 624, 32, BrownSoft);
            if (Group(q) != 0) return;
            Pill follow = null;
            follow = MakePill(detailRoot, "Track", 36, 538, 624, 58, "Lacak misi ini", "jeda_misi", false, () => { FindFirstObjectByType<QuestTrackerUI>()?.Track(q); follow.label.text = "Dilacak"; }); Solid(follow);
        }, questFilter == 0 ? "Belum ada misi. Coba sapa warga desa." : "Belum ada misi di sini.");
    }
}
