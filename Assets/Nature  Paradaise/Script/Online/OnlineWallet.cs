using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Gold lives on the server. Every ScoreManager change is recorded here with its reason and sent
/// in batches; the server checks it against the catalog and answers with the true balance. The
/// game shows <see cref="DisplayBalance"/> = server balance + changes not yet confirmed.
/// </summary>
public static class OnlineWallet
{
    [Serializable] sealed class TxDto { public string clientTxId, reason, itemId, refClientTxId; public long amount; public int quantity, quality; }
    [Serializable] sealed class BatchDto { public List<TxDto> transactions = new(); }
    [Serializable] sealed class ResultDto { public string clientTxId, code, message; public bool accepted; }
    [Serializable] sealed class WalletResponseDto { public long balance; public ResultDto[] results; }
    [Serializable] sealed class BalanceDto { public long balance, treasury; }

    const int BatchSize = 50;
    static readonly List<TxDto> queue = new();
    static readonly List<TxDto> inFlight = new();
    static bool pumping;
    /// <summary>Counts confirmed batches so an older balance poll never overwrites a newer batch result.</summary>
    static int appliedBatches;

    public static long ServerBalance { get; private set; }
    public static long Treasury { get; private set; }
    public static bool HasBalance { get; private set; }
    public static bool Active => SaveStorage.IsCloud && OnlineSession.IsSignedIn && HasBalance;
    public static bool HasPending => queue.Count > 0 || inFlight.Count > 0;
    public static long DisplayBalance => ServerBalance + queue.Sum(t => t.amount) + inFlight.Sum(t => t.amount);

    /// <summary>Raised after the displayed balance was corrected from the server.</summary>
    public static event Action<long> BalanceChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain()
    {
        queue.Clear(); inFlight.Clear(); pumping = false; HasBalance = false;
        ServerBalance = Treasury = 0; BalanceChanged = null;
    }

    public static void Reset()
    {
        queue.Clear(); inFlight.Clear(); HasBalance = false; ServerBalance = Treasury = 0;
    }

    /// <summary>Queues one change. Returns its id (used to refund a purchase), or null when offline.</summary>
    public static string Record(long amount, string reason, string itemId = null, int quantity = 0, int quality = 0, string refundOf = null)
    {
        if (!Active || amount == 0) return null;
        var tx = new TxDto
        {
            clientTxId = Guid.NewGuid().ToString("N"), amount = amount, reason = reason,
            itemId = itemId ?? "", quantity = Mathf.Max(0, quantity), quality = quality, refClientTxId = refundOf ?? "",
        };
        queue.Add(tx);
        Pump();
        return tx.clientTxId;
    }

    /// <summary>Reads the balance (and Kas Desa) from the server; called after login and periodically.</summary>
    public static async Task<ApiResponse> Refresh()
    {
        int batchesBefore = appliedBatches;
        var response = await OnlineSession.Send("GET", "/api/wallet");
        if (!response.Ok) return response;
        var dto = response.Read<BalanceDto>();
        Treasury = dto.treasury;
        if (batchesBefore == appliedBatches)
        {
            ServerBalance = dto.balance;
            HasBalance = true;
            ApplyToGame();
        }
        return response;
    }

    /// <summary>Adopts a balance the server returned from another call (market purchase, listing fee, new game).</summary>
    public static void AcceptServerBalance(long balance)
    {
        appliedBatches++;
        ServerBalance = balance;
        HasBalance = true;
        ApplyToGame();
    }

    public static void ApplyToGame()
    {
        if (!Active) return;
        if (ScoreManager.Instance != null) ScoreManager.Instance.points = (int)Math.Clamp(DisplayBalance, 0, int.MaxValue);
        BalanceChanged?.Invoke(DisplayBalance);
    }

    static async void Pump()
    {
        if (pumping) return;
        pumping = true;
        int failures = 0;
        try
        {
            while (queue.Count > 0 && Active)
            {
                int take = Mathf.Min(BatchSize, queue.Count);
                inFlight.AddRange(queue.GetRange(0, take));
                queue.RemoveRange(0, take);

                var batch = new BatchDto { transactions = new List<TxDto>(inFlight) };
                var response = await OnlineSession.Send("POST", "/api/wallet/transactions", batch);

                if (response.Ok)
                {
                    failures = 0;
                    var result = response.Read<WalletResponseDto>();
                    foreach (var rejected in result.results.Where(r => !r.accepted))
                    {
                        Debug.LogWarning($"[WALLET] Transaksi ditolak server ({rejected.code}): {rejected.message}");
                        SaveLoadFeedback.Instance?.ShowMessage("Transaksi ditolak server: " + rejected.message);
                    }
                    inFlight.Clear();
                    AcceptServerBalance(result.balance);
                    continue;
                }

                if (response.Retryable && OnlineSession.IsSignedIn)
                {
                    // Keep the order: unsent changes go back to the front of the queue.
                    queue.InsertRange(0, inFlight);
                    inFlight.Clear();
                    failures++;
                    await Task.Delay(Mathf.Min(30, 2 << Mathf.Min(failures, 4)) * 1000);
                    continue;
                }

                Debug.LogError($"[WALLET] Kiriman transaksi ditolak: {response.ErrorCode} {response.Message}");
                inFlight.Clear();
                if (OnlineSession.IsSignedIn) await Refresh();
            }
        }
        finally
        {
            pumping = false;
        }
    }
}
