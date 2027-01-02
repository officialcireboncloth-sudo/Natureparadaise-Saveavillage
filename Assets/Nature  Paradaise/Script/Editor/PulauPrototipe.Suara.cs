using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-ukur" in Temp/WaterPreview: sets the audio buffer to "good latency" and measures how much silence each tool sound starts with
// (the game leaves that out). Report: ukur.txt.
internal static partial class PulauPrototipe
{
    [InitializeOnLoadMethod]
    static void WatchSound() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-ukur"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return; File.Delete(request); var log = new StringBuilder();
        try
        {
            var s = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset").First()); log.AppendLine("penyangga sebelum " + s.FindProperty("m_RequestedDSPBufferSize").intValue);
            s.FindProperty("m_RequestedDSPBufferSize").intValue = 512; s.FindProperty("m_DSPBufferSize").intValue = 512; s.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); log.AppendLine("penyangga sesudah " + s.FindProperty("m_RequestedDSPBufferSize").intValue);
            var catalog = AssetDatabase.LoadAssetAtPath<FarmActionEffectsCatalog>(Root + "/Resources/Effects/FarmActionEffects.asset");
            foreach (var x in catalog.sounds.Where(x => x?.clip != null)) { x.clip.LoadAudioData(); var (lead, blow) = FarmActionEffects.TimesOf(x.clip); log.AppendLine($"{x.effect,-14} {x.clip.name,-26} dilewati {lead * 1000f:0} ms, keras pada {blow * 1000f:0} ms, {x.clip.loadType}"); }
        }
        catch (System.Exception e) { log.AppendLine("GAGAL " + e); }
        try { log.AppendLine(MeasureTrees()); } catch (System.Exception e) { log.AppendLine("GAGAL " + e); }
        File.WriteAllText(Path.Combine(Folder, "ukur.txt"), log + "DONE\n");
    };
}
