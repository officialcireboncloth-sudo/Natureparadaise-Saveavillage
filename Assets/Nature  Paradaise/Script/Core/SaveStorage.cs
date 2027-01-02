using System;
using System.IO;
using UnityEngine;

/// <summary>Where save JSON lives. SaveManager and SaveSlots only talk to this interface.</summary>
public interface ISaveStore
{
    bool Exists(int slot);
    bool TryRead(int slot, out string json, out DateTime savedAtUtc, out string problem);
    /// <summary>Returns false with a player-facing problem when the save could not be accepted.</summary>
    bool Write(int slot, string json, out string problem);
    void Delete(int slot);
    /// <summary>Human-readable location for logs.</summary>
    string Describe(int slot);
}

/// <summary>
/// Chooses the active store. The game is online-only, so builds use the cloud store; without a
/// login they cannot read or write anything. The Editor falls back to local files so scenes can
/// still be played directly without the server.
/// </summary>
public static class SaveStorage
{
    public static ISaveStore Current
    {
        get
        {
            if (CloudSaveStore.Active != null) return CloudSaveStore.Active;
#if UNITY_EDITOR
            return LocalFileSaveStore.Instance;
#else
            return UnavailableSaveStore.Instance;
#endif
        }
    }

    public static bool IsCloud => CloudSaveStore.Active != null;
}

/// <summary>Original behaviour: JSON files in persistentDataPath with an atomic replace and a .bak copy.</summary>
public sealed class LocalFileSaveStore : ISaveStore
{
    public static readonly LocalFileSaveStore Instance = new();

    public bool Exists(int slot) => File.Exists(SaveSlots.GetPath(slot));

    public bool TryRead(int slot, out string json, out DateTime savedAtUtc, out string problem)
    {
        json = null; savedAtUtc = default; problem = null;
        string path = SaveSlots.GetPath(slot);
        try
        {
            if (!File.Exists(path)) { problem = "Belum ada save."; return false; }
            json = File.ReadAllText(path);
            savedAtUtc = File.GetLastWriteTimeUtc(path);
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            problem = "File save tidak bisa dibaca: " + error.Message;
            return false;
        }
    }

    public bool Write(int slot, string json, out string problem)
    {
        problem = null;
        string path = SaveSlots.GetPath(slot);
        try
        {
            string pending = path + ".tmp";
            File.WriteAllText(pending, json);
            if (File.Exists(path)) File.Replace(pending, path, path + ".bak");
            else File.Move(pending, path);
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
        {
            Debug.LogError($"[SAVE] Gagal menulis save; file sebelumnya dipertahankan. {error.Message}");
            problem = "Gagal menyimpan. Save sebelumnya tetap dipertahankan.";
            return false;
        }
    }

    public void Delete(int slot)
    {
        string path = SaveSlots.GetPath(slot);
        foreach (string suffix in new[] { "", ".bak", ".tmp" })
            if (File.Exists(path + suffix)) File.Delete(path + suffix);
    }

    public string Describe(int slot) => SaveSlots.GetPath(slot);
}

/// <summary>Used in builds before login: nothing can be read and nothing is written to disk.</summary>
public sealed class UnavailableSaveStore : ISaveStore
{
    public static readonly UnavailableSaveStore Instance = new();
    const string Problem = "Tidak terhubung ke server. Login terlebih dahulu.";

    public bool Exists(int slot) => false;

    public bool TryRead(int slot, out string json, out DateTime savedAtUtc, out string problem)
    { json = null; savedAtUtc = default; problem = Problem; return false; }

    public bool Write(int slot, string json, out string problem) { problem = Problem; return false; }
    public void Delete(int slot) { }
    public string Describe(int slot) => "(tidak ada penyimpanan)";
}
