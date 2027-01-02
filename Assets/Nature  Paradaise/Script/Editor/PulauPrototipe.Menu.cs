using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// "request-pohon" with the file "hanya-menu": opens the pause menu, goes through every page and setting, and takes pictures (menu_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Menu_()
        {
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; bool saves = SaveManager.Instance != null; Say($"di {scene}, sistem simpan {(saves ? "ada" : "tidak ada")}");
            var menu = Object.FindFirstObjectByType<GameplayPauseMenu>(); if (!Check("menu ada", menu != null)) yield break;
            object Call(string name, params object[] with) => typeof(GameplayPauseMenu).GetMethod(name, Any).Invoke(menu, with);
            T Get<T>(string name) => (T)typeof(GameplayPauseMenu).GetField(name, Any).GetValue(menu);
            void Set(string name, object value) => typeof(GameplayPauseMenu).GetField(name, Any).SetValue(menu, value);
            void Photo(string name) => ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder, (SaveManager.Instance != null ? "peta_menu_" : "menu_") + name + ".png"));
            PauseMenuRow[] Rows() => Get<RectTransform>("sheet").GetComponentsInChildren<PauseMenuRow>();
            void Tap(MoveDirection way) { var s = EventSystem.current; ExecuteEvents.Execute(s.currentSelectedGameObject, new AxisEventData(s) { moveDir = way }, ExecuteEvents.moveHandler); }
            string Chosen() => EventSystem.current.currentSelectedGameObject != null ? EventSystem.current.currentSelectedGameObject.name : "-";
            string kept = JsonUtility.ToJson(GameplayUISettings.Current); float[] volumes = { GameAudio.MasterVolume, GameAudio.MusicVolume, GameAudio.AmbientVolume, GameAudio.MainVolume, GameAudio.StepVolume }; bool away = GameAudio.QuietAway; int rate = PlayerPrefs.GetInt(MenuSettingRow.Prefix + "display.fps", -99);
            string[] icons = { "lanjut", "simpan", "muat", "hewan", "kebun", "misi", "atur", "rumah", "keluar", "permainan", "tampilan", "suara", "kontrol", "nyaman", "ulang" };
            var lost = icons.Where(i => ConnectStyle.Sprite("jeda_" + i) == null).ToArray(); Check("15 ikon terpasang", lost.Length == 0, string.Join(", ", lost));

            // The player may be at the keys meanwhile: what they really press is noted, and kept away from the menu.
            int real = 0; var moving = new System.Collections.Generic.HashSet<string>(); EditorApplication.CallbackFunction watch = () => { foreach (string axis in new[] { "Horizontal", "Vertical" }) if (Mathf.Abs(Input.GetAxisRaw(axis)) > .3f) { real++; moving.Add(axis); } }; EditorApplication.update += watch;
            var keys = EventSystem.current != null ? EventSystem.current.GetComponent<BaseInputModule>() : null; if (keys != null) keys.enabled = false;
            Call("Toggle"); Get<Canvas>("canvas").GetComponent<GraphicRaycaster>().enabled = false; yield return .8f; Check("menu terbuka dan waktu berhenti", GameplayPauseMenu.IsOpen && Time.timeScale == 0f); Photo("papan"); yield return .6f;
            Check("8 tombol", Rows().Length == 8, string.Join(", ", Rows().Select(r => r.name))); Check("mulai di Lanjutkan", Chosen() == "Lanjutkan", Chosen());
            foreach (var (way, want) in new[] { (MoveDirection.Right, "Simpan"), (MoveDirection.Down, "Muat"), (MoveDirection.Down, "Hewan"), (MoveDirection.Left, "Kebun"), (MoveDirection.Left, "Misi"), (MoveDirection.Up, "Pengaturan"), (MoveDirection.Up, "Keluar"), (MoveDirection.Right, "Lanjutkan"), (MoveDirection.Right, "Simpan") }) { Tap(way); yield return .12f; Check($"   panah {way}", Chosen() == want, Chosen()); } yield return .4f; Photo("roda"); yield return .5f;
            foreach (var (row, index) in Rows().Select((r, i) => (r, i)).ToArray()) { var box = (RectTransform)row.transform; var c = new Vector3[4]; box.GetWorldCorners(c); if (c[0].y < 0 || c[1].y > Screen.height || c[0].x < 0) Check("tombol di dalam layar", false, row.name); }

            Rows()[1].onClick.Invoke(); yield return .8f; Check("Simpan membuka pilihan slot", SaveSlotMenu.IsOpen == saves); Photo("simpan"); yield return .5f; SaveSlotMenu.Instance?.Close(); yield return .4f;
            Check("batal kembali ke menu", GameplayPauseMenu.IsOpen && Time.timeScale == 0f && !SaveSlotMenu.IsOpen);
            Rows()[2].onClick.Invoke(); yield return .6f; Check("Muat membuka pilihan slot", SaveSlotMenu.IsOpen == saves); SaveSlotMenu.Instance?.Close(); yield return .4f;

            // Something to show: animals, plants and a quest, for this run only.
            var roster = AnimalRosterCatalog.Load(); int born = 0;
            foreach (var type in new[] { AnimalType.Chicken, AnimalType.Cow, AnimalType.Sheep })
            {
                var entry = roster != null ? roster.DefaultFor(type) : null; if (entry?.animalPrefab == null) continue;
                var one = Object.Instantiate(entry.animalPrefab, Me.transform.position + new Vector3(3f + born, 0f, 2f), Quaternion.identity).GetComponentInChildren<AnimalGrowthSystem>(); if (one == null) continue;
                try { one.InitializePurchasedYoung(TimeManager.Instance.day); } catch (System.Exception e) { Say("   hewan contoh: " + e.Message); } born++;
            }
            int sown = 0; var seeds = Resources.LoadAll<CropDataSO>("").Concat(AssetDatabase.FindAssets("t:CropDataSO").Select(g => AssetDatabase.LoadAssetAtPath<CropDataSO>(AssetDatabase.GUIDToAssetPath(g)))).Distinct().Take(5).ToArray();
            foreach (var field in FieldArea.ActiveAreas.ToArray()) for (int z = 0; z < field.Rows && sown < 24; z++) for (int x = 0; x < field.Columns && sown < 24; x++) if (field.TryHoe(x, z) && seeds.Any(s => field.TryPlant(x, z, s))) { sown++; if (sown % 2 == 0) field.TryWater(x, z); }
            int started = QuestService.Instance != null ? QuestService.Instance.Definitions.Count(q => QuestService.Instance.StartQuest(q)) : 0; Say($"contoh: hewan {born}, tanaman {sown}, misi baru {started}");
            foreach (var (index, name) in new[] { (3, "hewan"), (4, "kebun"), (5, "misi") })
            { Rows()[index].onClick.Invoke(); yield return .7f; Photo(name); yield return .5f; Check("halaman " + name, Get<int>("page") == index - 2); Call("GoBack"); yield return .3f; Check("   kembali ke tombolnya", Get<int>("page") == 0 && Get<int>("homeRow") == index, Chosen()); }
            foreach (int f in new[] { 1, 2 }) { Set("questFilter", f); Call("ShowPage", 3); yield return .2f; } Set("questFilter", 0); foreach (int f in new[] { 1, 2, 3 }) { Set("animalFilter", f); Call("ShowPage", 1); yield return .2f; } Set("animalFilter", 0);

            string[] tabs = { "permainan", "tampilan", "suara", "kontrol", "kenyamanan" }; int lines = 0;
            for (int t = 0; t < 5; t++)
            {
                Set("settingsTab", t); Call("ShowPage", 4); yield return .6f; Photo("atur_" + tabs[t]); yield return .5f;
                // Every line must change something the game reads, and change back. The window itself is left alone.
                foreach (string line in Rows().Select(r => r.name).ToArray())
                {
                    if (line is "Mode Layar" or "Resolusi") continue;
                    string State() => JsonUtility.ToJson(GameplayUISettings.Current) + GameAudio.MasterVolume + GameAudio.MusicVolume + GameAudio.AmbientVolume + GameAudio.MainVolume + GameAudio.StepVolume + GameAudio.QuietAway + Application.targetFrameRate;
                    PauseMenuRow Now() => Rows().First(r => r.name == line); string before = State(); Now().Select(); Tap(MoveDirection.Left); yield return .15f; string less = State(); Now().Select(); Tap(MoveDirection.Right); yield return .15f; string more = State();
                    lines++; if (!Check("   " + line, less != before || more != before)) Say($"      {before}");
                }
            }
            Check("semua pengaturan dicoba", lines >= 13, lines + " baris");
            GameAudio.SetSteps(.3f); Check("volume langkah tersimpan", Mathf.Approximately(GameAudio.StepVolume, .3f));
            Call("ShowPage", 0); Call("Leave"); yield return .6f; Photo("tanya"); yield return .5f; Check("bertanya sebelum keluar", Get<RectTransform>("sheet").name == "Leave"); Call("GoBack"); yield return .3f; Check("batal kembali", Get<int>("page") == 0);

            // As it was for the player.
            JsonUtility.FromJsonOverwrite(kept, GameplayUISettings.Current); GameplayUISettings.Current.Apply(); GameAudio.SetMaster(volumes[0]); GameAudio.SetMusic(volumes[1]); GameAudio.SetAmbient(volumes[2]); GameAudio.SetMain(volumes[3]); GameAudio.SetSteps(volumes[4]); GameAudio.QuietAway = away;
            if (rate == -99) PlayerPrefs.DeleteKey(MenuSettingRow.Prefix + "display.fps"); else PlayerPrefs.SetInt(MenuSettingRow.Prefix + "display.fps", rate); Application.targetFrameRate = -1; MenuSettingRow.ApplySaved(); PlayerPrefs.Save();
            EditorApplication.update -= watch; if (keys != null) keys.enabled = true; Say($"tombol gerak asli selama tes: {real} kali {string.Join(", ", moving)}"); Get<Canvas>("canvas").GetComponent<GraphicRaycaster>().enabled = true; menu.Close(); yield return .4f; Check("menu tertutup dan waktu jalan lagi", !GameplayPauseMenu.IsOpen && Time.timeScale > 0f);
            Vector3 was = Me.transform.position; for (var e = Walk(was + Vector3.back * 2f, "setelah menu"); e.MoveNext();) yield return e.Current; Check("pemain bisa jalan lagi", (Me.transform.position - was).magnitude > .5f);
        }
    }
}
