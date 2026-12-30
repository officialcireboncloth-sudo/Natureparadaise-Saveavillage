using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Turns the recorded sounds in Downloads into game clips. "request-suara" in Temp/WaterPreview, one job per line:
//   cek|<file>                                       length, first sound, loudness and separate sounds of a file
//   potong|<file>|<target .wav>|<start>|<seconds>    a mono clip: silence cut off, even loudness, soft end
// Report: suara.txt (DONE at the end). The source files are only read.
[InitializeOnLoad]
internal static class SoundWorkshop
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static readonly Queue<string> jobs = new();
    static readonly List<(string job, UnityWebRequest request)> loading = new();
    static StringBuilder log;

    static SoundWorkshop() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-suara");
        if (log == null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
            foreach (string line in File.ReadAllLines(request)) if (line.Contains("|")) jobs.Enqueue(line.Trim());
            File.Delete(request);
            log = new StringBuilder();
        }
        while (loading.Count < 8 && jobs.Count > 0)
        {
            string job = jobs.Dequeue();
            var web = UnityWebRequestMultimedia.GetAudioClip(new Uri(job.Split('|')[1]).AbsoluteUri, job.Split('|')[1].EndsWith(".wav") ? AudioType.WAV : AudioType.MPEG);
            web.SendWebRequest();
            loading.Add((job, web));
        }
        for (int i = loading.Count - 1; i >= 0; i--)
        {
            var (job, web) = loading[i];
            if (!web.isDone) continue;
            loading.RemoveAt(i);
            try
            {
                if (web.result != UnityWebRequest.Result.Success) log.AppendLine($"GAGAL {job}: {web.error}");
                else Work(job.Split('|'), DownloadHandlerAudioClip.GetContent(web));
            }
            catch (Exception e) { log.AppendLine($"GAGAL {job}: {e.Message}"); }
            web.Dispose();
        }
        if (loading.Count > 0 || jobs.Count > 0) return;
        File.WriteAllText(Path.Combine(Folder, "suara.txt"), log + "DONE\n");
        log = null;
        AssetDatabase.Refresh();
    }

    static void Work(string[] job, AudioClip clip)
    {
        int channels = clip.channels, rate = clip.frequency;
        var raw = new float[clip.samples * channels];
        clip.GetData(raw, 0);
        var mono = new float[clip.samples];
        for (int i = 0; i < mono.Length; i++) for (int c = 0; c < channels; c++) mono[i] += raw[i * channels + c] / channels;
        UnityEngine.Object.DestroyImmediate(clip);
        // Loudness in steps of 20 ms.
        int step = rate / 50;
        var level = new float[mono.Length / step];
        float top = 0f;
        for (int k = 0; k < level.Length; k++)
        {
            float sum = 0f;
            for (int i = 0; i < step; i++) sum += mono[k * step + i] * mono[k * step + i];
            level[k] = Mathf.Sqrt(sum / step);
            top = Mathf.Max(top, level[k]);
        }
        if (job[0] == "cek")
        {
            var parts = new List<string>();
            int from = -1, quiet = 0;
            for (int k = 0; k <= level.Length; k++)
            {
                bool loud = k < level.Length && level[k] > top * .09f;
                if (loud) { if (from < 0) from = k; quiet = 0; continue; }
                if (from >= 0 && (++quiet > 8 || k == level.Length)) { parts.Add($"{from * .02f:0.0}-{(k - quiet) * .02f:0.0}"); from = -1; quiet = 0; }
            }
            log.AppendLine($"{Path.GetFileName(Path.GetDirectoryName(job[1]))}/{Path.GetFileNameWithoutExtension(job[1])}: {mono.Length / (float)rate:0.0} s, puncak {top:0.000}, awal/akhir {level[0]:0.000}/{level[^2]:0.000}, bunyi {parts.Count}: {string.Join(" ", parts.GetRange(0, Mathf.Min(9, parts.Count)))}");
            return;
        }
        float start = float.Parse(job[3], CultureInfo.InvariantCulture), seconds = float.Parse(job[4], CultureInfo.InvariantCulture);
        int a = Mathf.Clamp((int)(start / .02f), 0, level.Length - 1), end = Mathf.Min(level.Length - 1, a + (int)(seconds / .02f));
        while (a < end && level[a] < top * .06f) a++;
        end = Mathf.Min(level.Length - 1, a + (int)(seconds / .02f));
        while (end > a && level[end] < top * .015f) end--;
        int first = Mathf.Max(0, a * step - rate / 200), length = Mathf.Min(mono.Length - first, (end - a + 1) * step);
        var cut = new float[length];
        float peak = 0.0001f, loudest = 0f, sumAll = 0f;
        for (int i = 0; i < length; i++) { cut[i] = mono[first + i]; peak = Mathf.Max(peak, Mathf.Abs(cut[i])); }
        for (int k = a; k <= end; k++) { loudest = Mathf.Max(loudest, level[k]); sumAll++; }
        float gain = Mathf.Min(.92f / peak, .26f / Mathf.Max(.001f, loudest));
        int fadeIn = rate / 300, fadeOut = Mathf.Min(length / 3, rate / 6);
        for (int i = 0; i < length; i++) cut[i] *= gain * Mathf.Clamp01(i / (float)fadeIn) * Mathf.Clamp01((length - 1 - i) / (float)fadeOut);
        string target = Path.Combine(Application.dataPath, "Nature  Paradaise", job[2]);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        using var w = new BinaryWriter(File.Create(target));
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(length * 2);
        foreach (float s in cut) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767f));
        log.AppendLine($"{job[2]}: {length / (float)rate:0.00} s, penguat {gain:0.0}");
    }
}
