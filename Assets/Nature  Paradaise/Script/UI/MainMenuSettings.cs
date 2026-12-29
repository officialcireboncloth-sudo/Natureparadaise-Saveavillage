using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The main-menu Settings screen: five tabs (Permainan, Tampilan, Audio, Kontrol, Aksesibilitas) of
/// <see cref="MenuSettingRow"/> lines, and Kembali / Atur Ulang / Terapkan at the bottom. Built into MainMenu.prefab by
/// Nature Paradise > UI > Main Menu > Bake Settings; <see cref="MainMenuController"/> calls <see cref="Begin"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class MainMenuSettings : MonoBehaviour
{
    [SerializeField] Button[] tabs;
    [SerializeField] GameObject[] pages;
    [SerializeField] Button applyButton;
    [SerializeField] TMP_Text applyLabel;
    [SerializeField] Button defaultsButton;
    [SerializeField] GameObject escapeKey;
    [SerializeField] Material shadowMaterial;
    [SerializeField] Material plainMaterial;
    [SerializeField] Color ink = new(.17f, .21f, .16f, 1f);
    [SerializeField] Color textLight = new(1f, .99f, .95f, 1f);
    [SerializeField] Color pill = new(.80f, .87f, .64f, 1f);

    MenuSettingRow[] rows = new MenuSettingRow[0];
    int page;
    bool begun;
    float savedUntil;

    public void Begin()
    {
        if (begun) return;
        begun = true;
        MenuSettingRow.ApplySaved();
        rows = GetComponentsInChildren<MenuSettingRow>(true);
        foreach (MenuSettingRow row in rows) row.Begin();
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            if (tabs[i] != null) tabs[i].onClick.AddListener(() => ShowPage(index));
        }
        applyButton?.onClick.AddListener(Apply);
        defaultsButton?.onClick.AddListener(RestoreDefaults);
        // Phones have no Esc key: "Kembali" alone is enough.
        if (escapeKey != null) escapeKey.SetActive(!Application.isMobilePlatform);
        ShowPage(0);
    }

    void OnEnable()
    {
        if (!begun) return;
        foreach (MenuSettingRow row in rows) row.Load();
        ShowPage(page);
    }

    void ShowPage(int index)
    {
        page = Mathf.Clamp(index, 0, Mathf.Max(0, pages.Length - 1));
        for (int i = 0; i < pages.Length; i++)
            if (pages[i] != null) pages[i].SetActive(i == page);
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            bool active = i == page;
            Transform pillImage = tabs[i].transform.Find("Pill");
            if (pillImage != null && pillImage.TryGetComponent(out Graphic graphic)) graphic.color = active ? pill : new Color(pill.r, pill.g, pill.b, 0f);
            TMP_Text label = tabs[i].GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.color = active ? ink : textLight;
                Material material = active ? plainMaterial : shadowMaterial;
                if (material != null) label.fontSharedMaterial = material;
            }
        }
        if (isActiveAndEnabled && tabs.Length > page && tabs[page] != null)
            EventSystem.current?.SetSelectedGameObject(tabs[page].gameObject);
    }

    void Update()
    {
        // Q / E (or the shoulder buttons) flip through the tabs.
        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4)) ShowPage((page + pages.Length - 1) % Mathf.Max(1, pages.Length));
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5)) ShowPage((page + 1) % Mathf.Max(1, pages.Length));
        if (savedUntil > 0f && Time.unscaledTime > savedUntil)
        {
            savedUntil = 0f;
            if (applyLabel != null) applyLabel.text = "Terapkan";
        }
    }

    void Apply()
    {
        PlayerPrefs.Save();
        if (applyLabel != null) applyLabel.text = "Tersimpan";
        savedUntil = Time.unscaledTime + 1.6f;
    }

    // Only the tab on screen, so resetting the sound does not also change the screen mode.
    void RestoreDefaults()
    {
        if (page >= pages.Length || pages[page] == null) return;
        foreach (MenuSettingRow row in pages[page].GetComponentsInChildren<MenuSettingRow>(true)) row.Restore();
    }
}
