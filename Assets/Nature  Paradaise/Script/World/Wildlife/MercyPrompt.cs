using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The choice beside a wild animal that has no strength left (<see cref="Quarry.Weak"/>): hold E to nurse it, it then
/// becomes a companion (<see cref="PersonalAnimal.Nurse"/>), or hold X to end it. Both can be held with a finger. When
/// nothing is chosen in time the animal gets up and runs.
/// </summary>
[DefaultExecutionOrder(-400)]
public sealed class MercyPrompt : MonoBehaviour
{
    const float Reach = 3.2f, NurseSeconds = .8f, EndSeconds = .45f, Size = 74f, Apart = 112f;
    static readonly Color Good = new(.45f, .74f, .33f, 1f), Harm = new(.88f, .34f, .27f, 1f);

    /// <summary>Test helpers: as if the key were held.</summary>
    public static bool DebugNurse, DebugEnd;
    public static bool Visible { get; private set; }

    sealed class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool held;
        public void OnPointerDown(PointerEventData e) => held = true;
        public void OnPointerUp(PointerEventData e) => held = false;
        public void OnPointerExit(PointerEventData e) => held = false;
        void OnDisable() => held = false;
    }

    RectTransform sheet, card, left, right;
    Image nurseRing, endRing;
    CanvasGroup group;
    TMP_Text nurseCost;
    Hold nurse, end;
    PlayerController player;
    Inventory bag;
    Quarry animal;
    Camera view;
    float nursing, ending, opacity, nextLook, nextWord;
    bool usedUp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Visible = DebugNurse = DebugEnd = false;
        var go = new GameObject("Pilihan Hewan Lemah");
        DontDestroyOnLoad(go);
        go.AddComponent<MercyPrompt>();
    }

    void Update()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
            bag = player.GetComponent<Inventory>();
        }
        Quarry found = GameplayInput.BlocksMovement || WorldInteractionPrompt.IsSuppressed || player.IsMovementLocked || Time.timeScale <= 0f ? null : Nearest();
        if (found != animal && found != null) { animal = found; nursing = ending = 0f; Ask(); }
        Visible = found != null;
        opacity = Mathf.MoveTowards(opacity, Visible ? 1f : 0f, Time.unscaledDeltaTime / .14f);
        if (card == null) return;
        if (group.gameObject.activeSelf != opacity > 0f) group.gameObject.SetActive(opacity > 0f);
        group.alpha = opacity;
        if (!Visible) { if (opacity <= 0f) animal = null; nursing = ending = 0f; return; }

        // These keys belong to the card while it is there, not to a door or a pet behind it.
        bool e = Input.GetKey(KeyCode.E), x = Input.GetKey(KeyCode.X);
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.X)) GameplayInput.ConsumeCurrentFrame();
        bool toNurse = e || nurse.held || DebugNurse, toEnd = !toNurse && (x || end.held || DebugEnd);
        if (!toNurse && !toEnd) usedUp = false;
        float dt = Time.deltaTime;
        nursing = toNurse && !usedUp ? nursing + dt / NurseSeconds : Mathf.MoveTowards(nursing, 0f, dt * 4f);
        ending = toEnd && !usedUp ? ending + dt / EndSeconds : Mathf.MoveTowards(ending, 0f, dt * 4f);
        nurseRing.fillAmount = Mathf.Clamp01(nursing);
        endRing.fillAmount = Mathf.Clamp01(ending);
        left.localScale = Vector3.one * (1f + .06f * Mathf.Clamp01(nursing * 4f));
        right.localScale = Vector3.one * (1f + .06f * Mathf.Clamp01(ending * 4f));
        if (nursing >= 1f)
        {
            usedUp = true;
            nursing = 0f;
            PersonalAnimal.Nurse(animal, player, out string message);
            if (message != null) GameplayInfoPanel.Notify(message, 4f);
        }
        else if (ending >= 1f)
        {
            usedUp = true;
            ending = 0f;
            Vector3 at = animal.Centre, way = at - player.transform.position;
            way.y = 0f;
            animal.Hit(99999f, player.transform.position, at, false);
            HuntSounds.Play(HuntSounds.Kind.Stab, at, .6f);
            HuntSounds.Play(HuntSounds.Kind.Down, at, .5f);
            HuntEffects.Impact(at, way.normalized, .5f, false, true);
        }
        else if (Time.unscaledTime >= nextWord) Refresh();
    }

    Quarry Nearest()
    {
        Quarry best = null;
        float least = float.MaxValue;
        Vector3 at = player.transform.position;
        foreach (Quarry q in Quarry.All)
        {
            // Only the owner nurses what lives here.
            if (!q.Weak || q.Remote || q.Root == null) continue;
            Vector3 to = q.Root.position - at;
            if (Mathf.Abs(to.y) > 2.5f) continue;
            to.y = 0f;
            // One lying in the water can be reached from the bank.
            float reach = Reach + q.Radius * .6f + (FishingWaterSurface.TrySample(q.Root.position, out _, out _) ? 2.5f : 0f), distance = to.magnitude - (q == animal ? .4f : 0f);
            if (distance < reach && distance < least) { least = distance; best = q; }
        }
        return best;
    }

    void LateUpdate()
    {
        if (card == null || opacity <= 0f || animal == null || animal.Root == null) return;
        if (view == null) view = Camera.main;
        if (view == null) return;
        // One on each side of the animal, under its bar.
        Vector3 screen = view.WorldToScreenPoint(animal.Centre);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet, screen, null, out Vector2 local);
        Vector2 half = sheet.rect.size * .5f;
        local.x = Mathf.Clamp(local.x, -half.x + Apart + 90f, half.x - Apart - 90f);
        local.y = Mathf.Clamp(local.y - 6f, -half.y + 200f, half.y - 110f);
        card.anchoredPosition = local;
        card.localScale = Vector3.one * Mathf.Lerp(.94f, 1f, opacity);
    }

    void Ask()
    {
        if (card == null) Build();
        Refresh();
    }

    void Refresh()
    {
        nextWord = Time.unscaledTime + .3f;
        bool full = PersonalAnimal.WildCount >= PersonalAnimal.MostWild;
        ItemSO item = PersonalAnimal.NursingItem(bag, animal, out int count);
        nurseCost.text = full ? $"penuh {PersonalAnimal.MostWild}/{PersonalAnimal.MostWild}" : item != null ? $"{item.itemName} ×{count}" : $"butuh makanan ×{PersonalAnimal.NursingCost(animal.Level)}";
        nurseCost.color = full || item == null ? new Color(1f, .8f, .72f) : Color.white;
    }

    void Build()
    {
        var canvas = ConnectStyle.Canvas(transform, "Kartu", 225);
        sheet = (RectTransform)canvas.transform;
        card = new GameObject("Kartu", typeof(RectTransform)).GetComponent<RectTransform>();
        card.SetParent(sheet, false);
        card.sizeDelta = Vector2.zero;
        group = card.gameObject.AddComponent<CanvasGroup>();
        nurse = Round("Rawat", -Apart, "E", PetIcons.Nurse, MainMenuIcon.Kind.Heart, Good, out left, out nurseRing);
        end = Round("Habisi", Apart, "X", PetIcons.End, MainMenuIcon.Kind.Close, Harm, out right, out endRing);
        nurseCost = Word(left, "", 13f, -Size * .5f - 38f);
    }

    // A picture on a paper disc, a ring that runs round it while it is held, its name and key underneath.
    Hold Round(string name, float x, string key, string picture, MainMenuIcon.Kind sign, Color colour, out RectTransform rect, out Image ring)
    {
        rect = Piece(name, card, Size);
        rect.anchoredPosition = new Vector2(x, 0f);
        Face(Piece("Bayang", rect, Size + 8f), HuntArt.Disc, new Color(.08f, .06f, .04f, .28f)).rectTransform.anchoredPosition = new Vector2(0f, -3f);
        Image disc = Face(Piece("Dasar", rect, Size), HuntArt.Disc, ConnectStyle.Paper);
        disc.raycastTarget = true;
        Sprite painted = PetIcons.Get(picture);
        if (painted != null) Face(Piece("Gambar", rect, Size * .74f), painted, Color.white).preserveAspect = true;
        else
        {
            RectTransform drawn = Piece("Gambar", rect, Size * .46f);
            drawn.gameObject.AddComponent<CanvasRenderer>();
            var icon = drawn.gameObject.AddComponent<MainMenuIcon>();
            icon.kind = sign; icon.color = colour; icon.raycastTarget = false;
        }
        ring = Face(Piece("Putaran", rect, Size + 12f), HuntArt.Hoop, colour);
        ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = (int)Image.Origin360.Top; ring.fillAmount = 0f;
        Word(rect, PhoneView.Active ? name : $"<color=#FFE08A>{key}</color> {name}", 18f, -Size * .5f - 17f);
        return disc.gameObject.AddComponent<Hold>();
    }

    static RectTransform Piece(string name, Transform parent, float size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(size, size);
        return rect;
    }

    static Image Face(RectTransform rect, Sprite sprite, Color colour)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.color = colour; image.raycastTarget = false;
        return image;
    }

    static TMP_Text Word(RectTransform parent, string value, float size, float y)
    {
        var text = Piece("Teks", parent, 0f).gameObject.AddComponent<TextMeshProUGUI>();
        HeadBar.Outline(text);
        text.rectTransform.sizeDelta = new Vector2(220f, 28f);
        text.rectTransform.anchoredPosition = new Vector2(0f, y);
        text.text = value; text.fontSize = size; text.fontStyle = FontStyles.Bold; text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;
        return text;
    }
}
