using System.Collections.Generic;
using UnityEngine;

/// <summary>Furniture that is sold apart from the house itself: a larger house comes with bare rooms, and each set is bought once
/// and then stands in every later level as well. Bed, chest, save book, radio and calendar belong to the house.</summary>
public static class HouseFurnishing
{
    public sealed class Set
    {
        public readonly string id, name, about; public readonly int price, houseLevel;
        public Set(string id, string name, int price, int houseLevel, string about) { this.id = id; this.name = name; this.price = price; this.houseLevel = houseLevel; this.about = about; }
    }

    public static readonly IReadOnlyList<Set> All = new List<Set>
    {
        new("rug", "Karpet & Tanaman", 100, 1, "Karpet anyam dan tanaman pot. Rumah jadi terasa hangat."),
        new("dining", "Meja Makan", 150, 1, "Meja kayu dan tempat duduk. Ikut membesar di rumah yang lebih luas."),
        new("fridge", "Kulkas", 400, 2, "Menyimpan makanan dan bahan masak."),
        new("sofa", "Ruang Santai", 500, 3, "Sofa dengan bantal dan meja kecil di depan TV."),
        new("kitchen", "Dapur Lengkap", 900, 3, "Kompor, wastafel, dan meja dapur. Dipakai untuk memasak."),
        new("aquarium", "Akuarium", 600, 3, "Memajang ikan hasil pancinganmu."),
        new("study", "Ruang Perapian", 1200, 4, "Perapian batu, rak buku, dan kursi baca."),
    };

    public static Set Find(string id) { foreach (var set in All) if (set.id == id) return set; return null; }

    /// <summary>Why the set cannot be bought now; null when it can.</summary>
    public static string Obstacle(Set set)
    {
        var house = PlayerHouseController.Instance; if (house == null) return "Rumah belum tersedia"; if (set == null) return "Barang tidak ditemukan"; if (house.Owns(set.id)) return "Sudah dimiliki";
        if (!ProgressionRequirementSettings.MeetsHouseLevel(house.CurrentLevel, set.houseLevel)) return $"Butuh rumah level {set.houseLevel}"; int money = ScoreManager.Instance != null ? ScoreManager.Instance.points : 0; return money < set.price ? $"Uang kurang {set.price - money:N0} G" : null;
    }

    public static bool TryBuy(string id, out string reason)
    {
        var set = Find(id); reason = Obstacle(set); if (reason != null) return false; if (!ScoreManager.Instance.TrySpendPoints(set.price, "furniture")) { reason = "Pembayaran gagal"; return false; }
        PlayerHouseController.Instance.AddFurnishing(id); SaveManager.Instance?.SaveGame(); return true;
    }
}
