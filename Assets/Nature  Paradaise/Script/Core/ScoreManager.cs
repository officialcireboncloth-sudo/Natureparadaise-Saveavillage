using UnityEngine;

/// <summary>
/// Menyimpan gold/points global dan menyediakan operasi tambah serta belanja yang tervalidasi.
/// Saat online setiap perubahan dicatat ke <see cref="OnlineWallet"/> dengan alasannya, lalu
/// server memeriksa dan menentukan saldo sebenarnya.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    public int points;

    /// <summary>Id of the last online spend, so a failed purchase can be refunded against it.</summary>
    string lastSpendTxId;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // The scene's starting gold is only a placeholder when playing online.
            OnlineWallet.ApplyToGame();
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    /// <summary>Menambahkan gold/points ke saldo global.</summary>
    public void AddPoints(int amount) => AddPoints(amount, null);

    /// <summary>
    /// Menambahkan gold dengan alasan (mis. "sell_shop", "quest_reward"). Item dan jumlah membantu
    /// server mencocokkan harga dengan katalog.
    /// </summary>
    public void AddPoints(int amount, string reason, string itemId = null, int quantity = 0, int quality = 0)
    {
        points += amount;
        OnlineWallet.Record(amount, reason ?? "unspecified_income", itemId, quantity, quality);
        Debug.Log($"[SCORE] +{amount} ({reason}). Total = {points}");
    }

    /// <summary>Mengurangi saldo hanya jika jumlah valid dan mencukupi.</summary>
    public bool TrySpendPoints(int amount) => TrySpendPoints(amount, null);

    public bool TrySpendPoints(int amount, string reason, string itemId = null, int quantity = 0, int quality = 0)
    {
        if (amount <= 0)
            return false;

        if (points < amount)
        {
            Debug.Log($"[SCORE] Gold tidak cukup. Butuh {amount}, punya {points}.");
            return false;
        }

        points -= amount;
        lastSpendTxId = OnlineWallet.Record(-amount, reason ?? "unspecified_spend", itemId, quantity, quality);

        Debug.Log($"[SCORE] -{amount} ({reason}). Total = {points}");

        return true;
    }

    /// <summary>Returns gold for a purchase that could not complete (e.g. bag full) right after TrySpendPoints.</summary>
    public void RefundLastSpend(int amount)
    {
        points += amount;
        OnlineWallet.Record(amount, "refund", refundOf: lastSpendTxId);
        lastSpendTxId = null;
        Debug.Log($"[SCORE] +{amount} (refund). Total = {points}");
    }

    /// <summary>Takes up to <paramref name="amount"/> without going below zero (penalties).</summary>
    public void Deduct(int amount, string reason)
    {
        int taken = Mathf.Min(points, amount);
        if (taken <= 0) return;
        points -= taken;
        OnlineWallet.Record(-taken, reason);
        Debug.Log($"[SCORE] -{taken} ({reason}). Total = {points}");
    }
}
