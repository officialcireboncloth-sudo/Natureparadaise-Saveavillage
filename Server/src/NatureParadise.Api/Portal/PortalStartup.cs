using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Portal;

/// <summary>Creates the settings row, the default forum categories and starter pages on an empty database.</summary>
public static class PortalStartup
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

        if (!await db.PortalSettings.AnyAsync()) db.PortalSettings.Add(new PortalSettings());

        if (!await db.ForumCategories.AnyAsync())
            db.ForumCategories.AddRange(
                new ForumCategory { Slug = "pengumuman", Name = "Pengumuman", Description = "Kabar resmi dari pengurus desa.", SortOrder = 0, StaffOnlyThreads = true },
                new ForumCategory { Slug = "umum", Name = "Umum", Description = "Ngobrol santai dengan warga desa lain.", SortOrder = 1 },
                new ForumCategory { Slug = "tips-trik", Name = "Tips & Trik", Description = "Berbagi cara bertani, beternak dan memancing.", SortOrder = 2 },
                new ForumCategory { Slug = "laporan-bug", Name = "Laporan Bug", Description = "Temukan masalah di game? Ceritakan langkah-langkahnya di sini.", SortOrder = 3, IsBugReports = true },
                new ForumCategory { Slug = "saran", Name = "Saran", Description = "Ide untuk membuat desa lebih baik.", SortOrder = 4 },
                new ForumCategory { Slug = "pasar-dagang", Name = "Pasar & Dagang", Description = "Cari pembeli atau penjual untuk Pasar Online.", SortOrder = 5 });

        if (!await db.Articles.AnyAsync())
        {
            int order = 0;
            Article Page(ArticleKind kind, string slug, string title, string summary, string body) => new()
            {
                Kind = kind, Slug = slug, Title = title, Summary = summary, Body = body, SortOrder = order++,
                Published = true, PublishedAtUtc = now, CreatedAtUtc = now, UpdatedAtUtc = now, AuthorId = Guid.Empty,
            };

            db.Articles.AddRange(
                Page(ArticleKind.News, "portal-desa-dibuka", "Portal Desa dibuka!",
                    "Pasar Online, forum dan Buku Ikan kini bisa dibuka dari browser.",
                    "Selamat datang di Portal Desa Nature Paradise!\n\n" +
                    "Di sini kamu bisa:\n\n" +
                    "- belanja hasil panen pemain lain di **Pasar Online**;\n" +
                    "- memantau dompet, Kotak Surat dan Kas Desa;\n" +
                    "- ngobrol dan berbagi tips di **Forum**;\n" +
                    "- melihat koleksi di **Buku Ikan**.\n\n" +
                    "Masuk memakai akun yang sama dengan akun game."),
                Page(ArticleKind.Guide, "hari-pertama", "Hari pertama di desa",
                    "Langkah awal setelah tiba di kebun.",
                    "## Mulai\n\nSetelah membuat akun dan memulai game baru, kamu mendapat modal awal untuk membeli bibit dan perlengkapan.\n\n" +
                    "## Tips\n\n- Perhatikan stamina: istirahat di rumah untuk memulihkannya.\n- Simpan game secara berkala; save tersimpan di server.\n- Buka menu (ESC) untuk melihat misi dan ringkasan kebun."),
                Page(ArticleKind.Guide, "tanam-dan-panen", "Tanam & panen",
                    "Dari bibit sampai hasil panen yang laku dijual.",
                    "## Menanam\n\nBeli bibit di toko, olah tanah lalu tanam dan siram setiap hari.\n\n" +
                    "## Menjual\n\n- **Kotak pengiriman:** taruh barang, dibayar keesokan harinya.\n- **Lapak pasar:** pembeli NPC datang sendiri.\n- **Pasar Online:** jual ke pemain lain. Ada biaya pasang dan pajak yang masuk Kas Desa."),
                Page(ArticleKind.Guide, "cara-memancing", "Cara memancing",
                    "Dasar memancing dan mengisi Buku Ikan.",
                    "## Memancing\n\nPilih tempat (sungai, danau atau laut), lempar kail dan tunggu umpan dimakan. Jaga ikan di dalam area tangkap sampai bar penuh.\n\n" +
                    "## Buku Ikan\n\nSetiap ikan baru masuk ke koleksimu. Beberapa ikan hanya muncul di jam tertentu atau butuh joran yang lebih baik. Lihat **Buku Ikan** di portal untuk petunjuknya."),
                Page(ArticleKind.Feature, "bertani", "Bertani",
                    "Tanam, rawat dan panen berbagai tanaman sepanjang musim.",
                    "Olah ladangmu, tanam bibit sesuai musim dan panen hasil terbaik. Kualitas bintang membuat hasil panen lebih mahal."),
                Page(ArticleKind.Feature, "beternak", "Beternak",
                    "Pelihara hewan dan kumpulkan hasilnya setiap hari.",
                    "Beli hewan di toko ternak, beri makan dan rawat mereka. Hewan yang bahagia memberi hasil yang lebih baik."),
                Page(ArticleKind.Feature, "memancing", "Memancing",
                    "Temukan ikan langka hingga legendaris.",
                    "Setiap perairan punya ikannya sendiri. Lengkapi Buku Ikan dan pecahkan rekor ukuran terbesar."),
                Page(ArticleKind.Feature, "membangun-desa", "Membangun desa",
                    "Bersama warga lain, bangun kembali desa.",
                    "Pajak Pasar Online masuk Kas Desa dan dipakai untuk proyek desa. Semua warga bisa melihat saldo dan pemakaiannya."));
        }

        await db.SaveChangesAsync();
    }
}
