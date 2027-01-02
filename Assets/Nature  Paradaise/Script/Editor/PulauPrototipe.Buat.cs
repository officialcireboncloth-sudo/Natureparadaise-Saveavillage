using System.Collections;
using System.Linq;
using UnityEngine;

// "hanya-menu" holding the word "buat": opens the character screen, goes through every step and takes a picture of each (buat_*.png).
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Make_()
        {
            for (int i = 0; i < 60 && (LoadingScreen.IsVisible || Me == null); i++) yield return .5f; yield return 1f; CharacterLook got = null;
            void Photo(string name) => ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder, "buat_" + name + ".png"));
            CharacterCreator.Show(l => got = l); yield return 1f; var s = CharacterCreator.Instance; if (!Check("layar terbuka", s != null)) yield break;
            for (int i = 0; i < CharacterCreator.Steps.Length; i++) for (int k = 0; k < CharacterCreator.PartsOf(i); k++) { if (i == 4 && k == 3) s.Look.bag = 2; s.Go(i, k); if (i == 4 && k == 3) { s.Move(0); { var w = GameObject.Find("Character Stage")?.GetComponentInChildren<CharacterOutfit>()?[CharacterSlot.Bag]; Check("tas di badan cowok", w != null && w.enabled && w.sharedMesh != null && w.sharedMesh.vertexCount > 100); } } yield return 1f; Photo($"{i + 1}{k + 1}_{CharacterCreator.Steps[i]}"); yield return .3f; Check($"langkah {CharacterCreator.Steps[i]} {k + 1}", s.Step == i && s.Part == k); }
            s.Go(1); foreach (var (name, w, h) in new[] { ("gendut", 1f, 0f), ("kurus", -1f, 0f), ("tinggi", 0f, 1f), ("pendek", .4f, -1f) }) { s.Look.weight = w; s.Look.height = h; s.Move(0); yield return .5f; Photo("badan_" + name); yield return .25f; } s.Look.weight = s.Look.height = 0;
            foreach (bool girl in new[] { false, true }) { var all = CharacterCreator.Parts(girl).parts.Where(p => p.slot != CharacterSlot.Body).Select(p => p.picture).Concat(new[] { "Botak", "Telanjang", "Orang", "Kepala0", "Kepala1", "Kepala2", "Kepala3", "Kepala4", "Kepala5", "Kepala6", "Kepala7", "TanpaTas" }).Where(p => CharacterCreator.Icon(girl, p) == null).ToArray(); Check("semua pilihan bergambar " + (girl ? "cewek" : "cowok"), all.Length == 0, string.Join(",", all)); }
            s.Go(0); s.Look.playerName = ""; s.Next(); Check("nama wajib diisi", s.Step == 0); s.Look.playerName = "Uji"; s.Look.farmName = ""; s.Next(); Check("nama kebun wajib diisi", s.Step == 0); s.Look.farmName = "Kebun Uji"; s.Next(); Check("lanjut ke tubuh", s.Step == 1); s.Next(); Check("lanjut ke bentuk", s.Step == 1 && s.Part == 1); s.Back(); s.Back(); Check("kembali ke profil", s.Step == 0);
            s.Shuffle(); yield return .4f; Photo("acak"); yield return .3f; s.Go(0); if (CharacterCreator.Parts(true) != null) { s.Become(!s.Look.female); yield return .5f; s.Become(true); yield return 1f; Photo("cewek"); yield return .3f; Check("perempuan terpilih", s.Look.female); foreach (var (at, k) in new[] { (0, 0), (1, 1), (2, 0), (2, 1), (3, 0), (3, 1), (3, 2), (4, 0), (4, 1), (4, 2), (4, 3) }) { if (at == 4 && k == 3) s.Look.bag = 1; s.Go(at, k); if (at == 4 && k == 3) { s.Move(0); { var w = GameObject.Find("Character Stage")?.GetComponentInChildren<CharacterOutfit>()?[CharacterSlot.Bag]; Check("tas di badan cewek", w != null && w.enabled && w.sharedMesh != null && w.sharedMesh.vertexCount > 100); } } yield return 1f; Photo($"cewek_{at + 1}{k + 1}"); yield return .3f; } Check("baju tidak tercampur", CharacterCreator.Parts(true).parts.Where(p => p.slot is CharacterSlot.Top or CharacterSlot.Bottom).All(p => CharacterCreator.Parts(false).parts.All(q => q.shape != p.shape))); }
            s.Go(4, 3); s.Next(); yield return .3f; Check("selesai", got != null && got.made && got.playerName == "Uji" && !CharacterCreator.IsOpen); var back = JsonUtility.FromJson<CharacterLook>(JsonUtility.ToJson(got)); Check("bisa disimpan", back.farmName == "Kebun Uji" && Mathf.Approximately(back.weight, got.weight) && back.hairColor == got.hairColor);
            Check("panggung dibersihkan", GameObject.Find("Character Stage") == null && GameObject.Find("Character Camera") == null && GameObject.Find("Character Light") == null); PlayerLook.Set(got); yield return .5f; Photo("dipakai"); yield return .4f; Check("dipakai pemain", Me.GetComponentInChildren<CharacterOutfit>() is { } o && o[CharacterSlot.Bag].enabled); PlayerLook.Set(null);
        }
    }
}
