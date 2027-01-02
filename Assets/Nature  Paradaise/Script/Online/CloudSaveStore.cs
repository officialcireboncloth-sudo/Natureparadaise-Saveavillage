using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Saves kept on the server. Online there is exactly one farm per account, stored in server slot 1:
/// gold is account-wide on the server, so loading an older copy of the farm (another slot or the
/// separate autosave) would let a player sell items twice. Every save, manual or automatic, therefore
/// writes the farm, and only the farm can be loaded.
/// The farm is downloaded once after login, so the synchronous SaveManager code reads from memory.
/// Writes update memory immediately and upload in the background, keeping only the newest one.
/// </summary>
public sealed class CloudSaveStore : ISaveStore
{
    public enum UploadState { Idle, Uploading, Retrying }

    sealed class Slot
    {
        public string json;          // null = empty slot (locally)
        public int serverVersion;    // 0 = nothing on the server
        public DateTime savedAtUtc;
    }

    sealed class PendingOp
    {
        public bool delete;
        public string json;
    }

    public const int FarmSlot = 1;
    public static CloudSaveStore Active { get; private set; }
    /// <summary>Raised on the main thread whenever <see cref="State"/> changes.</summary>
    public static event Action<UploadState> StateChanged;

    readonly Dictionary<int, Slot> slots = new();
    readonly Dictionary<int, PendingOp> pending = new();
    readonly int generation;
    bool pumping;
    int holds;
    UploadState state;

    CloudSaveStore(int generation) => this.generation = generation;

    public UploadState State
    {
        get => state;
        private set { if (state == value) return; state = value; StateChanged?.Invoke(value); }
    }

    public bool HasPendingUploads => pending.Count > 0 || pumping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain() { Active = null; StateChanged = null; }

    public static void Deactivate()
    {
        Active = null;
        StateChanged?.Invoke(UploadState.Idle);
    }

    /// <summary>Downloads every slot of the signed-in account and makes the result the active store.</summary>
    public static async Task<ApiResponse> Download()
    {
        int generation = OnlineSession.Generation;
        var listResponse = await OnlineSession.Send("GET", "/api/saves");
        if (!listResponse.Ok) return listResponse;

        var store = new CloudSaveStore(generation);
        var summaries = JsonUtility.FromJson<SaveSummaryList>("{\"items\":" + listResponse.body + "}").items ?? Array.Empty<SaveSummaryDto>();
        foreach (var summary in summaries.Where(s => s.slot == FarmSlot))
        {
            var docResponse = await OnlineSession.Send("GET", $"/api/saves/{summary.slot}");
            if (!docResponse.Ok) return docResponse;
            var doc = docResponse.Read<SaveDocumentDto>();
            store.slots[doc.slot] = new Slot
            {
                json = doc.data,
                serverVersion = doc.version,
                savedAtUtc = OnlineSession.ParseUtc(doc.updatedAtUtc, DateTime.UtcNow),
            };
        }

        if (generation != OnlineSession.Generation) return ApiResponse.Failed("Sesi sudah berganti.");
        Active = store;
        Debug.Log($"[ONLINE] Kebun {(store.Exists(FarmSlot) ? "diunduh" : "masih kosong")} untuk {OnlineSession.Account?.username}.");
        return listResponse;
    }

    // ---------- ISaveStore ----------

    /// <summary>Only the farm slot exists online; the separate autosave slot is folded into it.</summary>
    public bool Exists(int slot) => slot == FarmSlot && slots.TryGetValue(FarmSlot, out var s) && s.json != null;

    public bool TryRead(int slot, out string json, out DateTime savedAtUtc, out string problem)
    {
        json = null; savedAtUtc = default; problem = null;
        if (!slots.TryGetValue(FarmSlot, out var s) || s.json == null) { problem = "Belum ada save."; return false; }
        json = s.json; savedAtUtc = s.savedAtUtc;
        return true;
    }

    public bool Write(int slot, string json, out string problem)
    {
        problem = null;
        if (!OnlineSession.IsSignedIn) { problem = "Tidak terhubung ke server. Login terlebih dahulu."; return false; }
        var s = SlotFor(FarmSlot);
        s.json = json;
        s.savedAtUtc = DateTime.UtcNow;
        pending[FarmSlot] = new PendingOp { json = json };
        Pump();
        return true;
    }

    /// <summary>A new game normally resets the farm on the server first (<see cref="ResetFarm"/>); this is the fallback.</summary>
    public void Delete(int slot)
    {
        var s = SlotFor(FarmSlot);
        s.json = null;
        if (s.serverVersion > 0) pending[FarmSlot] = new PendingOp { delete = true };
        else pending.Remove(FarmSlot);
        Pump();
    }

    public string Describe(int slot) => $"{OnlineConfig.BaseUrl}/api/saves/{FarmSlot} (v{SlotFor(FarmSlot).serverVersion})";

    // ---------- Server-side changes to the farm (market escrow, new game) ----------

    public int FarmVersion => SlotFor(FarmSlot).serverVersion;

    /// <summary>Waits until every queued save reached the server (or the timeout passed).</summary>
    public async Task<bool> Flush(float timeoutSeconds = 15f)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSeconds;
        while (HasPendingUploads && Time.realtimeSinceStartup < deadline && IsCurrent) await Task.Yield();
        return !HasPendingUploads;
    }

    /// <summary>Pauses uploads while the server edits the farm, so no upload races the edit.</summary>
    public void Hold() => holds++;

    public void Release()
    {
        holds = Mathf.Max(0, holds - 1);
        if (holds == 0) Pump();
    }

    /// <summary>
    /// The server changed the farm itself (items taken for a market listing). Pending uploads were
    /// built before that change, so they are dropped; the caller applies the same change to the live
    /// game and saves again.
    /// </summary>
    public void AdoptServerVersion(int version)
    {
        pending.Remove(FarmSlot);
        SlotFor(FarmSlot).serverVersion = version;
    }

    /// <summary>New game: the server wipes the farm, its listings and mail, and resets the wallet.</summary>
    public async Task<ApiResponse> ResetFarm()
    {
        // Let queued uploads finish first; holding before flushing would stall them.
        await Flush(5f);
        Hold();
        try
        {
            var response = await OnlineSession.Send("POST", "/api/farm/reset");
            if (!response.Ok) return response;
            pending.Clear();
            slots.Clear();
            OnlineWallet.AcceptServerBalance(response.Read<FarmResetDto>().balance);
            return response;
        }
        finally
        {
            Release();
        }
    }

    [Serializable] sealed class FarmResetDto { public long balance; }

    Slot SlotFor(int slot)
    {
        if (!slots.TryGetValue(slot, out var s)) slots[slot] = s = new Slot();
        return s;
    }

    // ---------- Upload queue ----------

    bool IsCurrent => Active == this && generation == OnlineSession.Generation && Application.isPlaying;

    async void Pump()
    {
        if (pumping) return;
        pumping = true;
        int failures = 0;
        try
        {
            while (pending.Count > 0 && IsCurrent && holds == 0)
            {
                int slot = pending.Keys.Min();
                var op = pending[slot];
                State = failures == 0 ? UploadState.Uploading : UploadState.Retrying;

                var response = await SendOp(slot, op);
                if (!IsCurrent) return;

                if (response.Ok)
                {
                    failures = 0;
                    // A newer write for this slot may have been queued while this one was in flight.
                    if (pending.TryGetValue(slot, out var latest) && latest == op) pending.Remove(slot);
                    continue;
                }

                if (response.status == 409)
                {
                    // Another device saved after this one loaded. Its progress is newer, so this
                    // device must not overwrite it: stop and send the player back to the login screen.
                    pending.Clear();
                    OnlineSession.EndSession("Save di server lebih baru dari permainan ini (mungkin dari perangkat lain). Silakan login dan muat ulang.");
                    return;
                }

                if (response.Retryable)
                {
                    failures++;
                    State = UploadState.Retrying;
                    await Task.Delay(Mathf.Min(30, 2 << Mathf.Min(failures, 4)) * 1000);
                    continue;
                }

                // Rejected for good (too large, invalid, session ended): drop it so the queue keeps moving.
                Debug.LogError($"[ONLINE] Save slot {slot} ditolak server: {response.ErrorCode} {response.Message}");
                SaveLoadFeedback.Instance?.ShowMessage("Save ditolak server: " + response.Message);
                if (pending.TryGetValue(slot, out var rejected) && rejected == op) pending.Remove(slot);
            }
        }
        finally
        {
            pumping = false;
            if (Active == this) State = UploadState.Idle;
        }
    }

    async Task<ApiResponse> SendOp(int slot, PendingOp op)
    {
        var s = SlotFor(slot);
        if (op.delete)
        {
            var deleted = await OnlineSession.Send("DELETE", $"/api/saves/{slot}?expectedVersion={s.serverVersion}");
            // Already gone on the server counts as done.
            if (deleted.Ok || deleted.status == 409 && deleted.Problem?.currentVersion == 0)
            {
                s.serverVersion = 0;
                return new ApiResponse { status = 204 };
            }
            return deleted;
        }

        var response = await OnlineSession.Send("PUT", $"/api/saves/{slot}", new SaveWriteBody { expectedVersion = s.serverVersion, data = op.json });
        if (response.Ok) s.serverVersion = response.Read<SaveSummaryDto>().version;
        return response;
    }
}
