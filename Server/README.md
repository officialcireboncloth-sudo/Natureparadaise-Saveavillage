# Nature Paradise — Backend Server

API online untuk game dan website: akun (dipakai bersama oleh game dan web), cloud save, dompet gold di server, harga dari data sheet, pasar online antar pemain dengan pajak, Kas Desa, panel admin, dan **Portal Desa** (forum, Kabar Desa, Panduan, Buku Ikan, Download, Kenali Game).

- **Stack:** ASP.NET Core 9 (C#), EF Core, PostgreSQL di VPS, SQLite untuk uji coba lokal.
- **Lokasi:** folder `Server/` di luar `Assets/`, jadi Unity tidak ikut mengimpornya.
- **Website** (pemain + admin) ada di `src/NatureParadise.Api/wwwroot` dan dilayani oleh server yang sama: buka alamat server di browser.

## Menjalankan lokal

Butuh .NET SDK 9. Database SQLite (`natureparadise.dev.db`) dibuat otomatis saat server pertama kali jalan. Katalog harga diimpor otomatis dari `Assets/Nature  Paradaise/Data/Balance/*.csv` saat database masih kosong.

> **Penting:** semua perintah di bawah memakai alamat folder relatif, jadi harus dijalankan dari **folder proyek game**, bukan dari `C:\Users\USER` atau folder lain. Kalau tidak, akan muncul error `Project file does not exist`.

Pindah ke folder proyek dulu:

```powershell
cd "C:\Users\USER\Documents\Unreal Projects\After class\Natureparadaise-Saveavillage"
```

Lalu jalankan server:

```powershell
dotnet run --project Server/src/NatureParadise.Api --launch-profile http
```

Kalau berhasil, muncul `Now listening on: http://localhost:5080`. Buka http://localhost:5080 di browser untuk website, atau http://localhost:5080/api/health untuk cek server (`{"status":"ok",...}`). Tekan `Ctrl+C` untuk menghentikan server.

Menjalankan tes:

```powershell
dotnet test Server/NatureParadise.Server.sln
```

Menghapus semua data lokal: hentikan server, lalu hapus file `Server/src/NatureParadise.Api/natureparadise.dev.db`.

> **Database lokal (SQLite)** dibuat langsung dari model, tanpa migrasi. **Kalau struktur tabel berubah, hapus file `.db` lokal** supaya dibuat ulang. Database VPS (PostgreSQL) memakai migrasi, jadi datanya aman saat update.

### Admin pertama (Pemilik)

Tidak ada pengaturan admin di file konfigurasi. Saat database belum punya admin, server mencetak **kode setup** di console:

```
BELUM ADA ADMIN. Buka /admin/setup di browser dan masukkan kode: XXXX-XXXX
```

Buka `http://localhost:5080/admin/setup`, masukkan kode itu, lalu buat akun **Pemilik**. Kode berlaku 30 menit, sekali pakai, dan diganti baru setelah 5 kali salah. Setelah Pemilik ada, halaman setup tertutup.

Alternatif dari terminal server (password diketik tersembunyi, tidak masuk riwayat perintah):

```powershell
dotnet run --project Server/src/NatureParadise.Api -- create-admin --username nama --email email@contoh.com
```

Di VPS: `docker compose exec api dotnet NatureParadise.Api.dll create-admin --username nama --email email@contoh.com`, atau baca kode dari `docker compose logs api`.

### Tingkatan dan keamanan pengurus

| Peran | Bisa | Verifikasi 2 langkah |
|---|---|---|
| **Pemilik** | Semua, termasuk menambah/menurunkan Admin dan reset 2 langkah pengurus. Tidak bisa diturunkan atau diblokir. | Wajib |
| **Admin** | Ekonomi, pemain, rilis, pengaturan; menaikkan pemain jadi Moderator. | Wajib |
| **Moderator** | Forum, Kabar Desa, Panduan, galeri. | Opsional |

- Kekuatan pengurus hanya aktif di **website**. Login dari game selalu sebagai pemain.
- Pemilik/Admin yang belum memasang verifikasi 2 langkah (Google Authenticator dan sejenisnya) diperlakukan sebagai pemain sampai memasangnya. Ada 10 kode cadangan sekali pakai.
- Sesi pengurus berakhir setelah **30 menit tidak aktif**, dan paling lama 12 jam.
- **Konfirmasi ulang password (+ kode)** dibutuhkan untuk: ubah peran, ubah gold pemain, belanja Kas Desa, impor CSV, hapus rilis, reset 2 langkah. Konfirmasi berlaku 5 menit (header `X-Reauth-Token`).
- Peran dan blokir dicek ke database di setiap permintaan pengurus, jadi pengurus yang diturunkan langsung kehilangan akses.
- **Log Audit:** semua tindakan pengurus tercatat (siapa, kapan, IP, nilai sebelum/sesudah), termasuk login pengurus yang gagal. Tidak ada endpoint untuk mengubah atau menghapusnya.
- Rahasia 2 langkah dienkripsi (ASP.NET Data Protection); kuncinya disimpan di database, jadi tetap berlaku setelah container dibangun ulang.

## Ekonomi

- **Satu akun = satu kebun online.** Gold disimpan di server per akun, jadi save lama tidak boleh dimuat ulang (itu celah menggandakan barang). Online hanya ada satu slot ("Kebun Online"); manual save dan autosave menulis ke kebun yang sama.
- **Game baru** (`POST /api/farm/reset`): gold kembali ke modal awal (10.000 G), kebun dihapus, barang di pasar ditarik, kotak surat dikosongkan. Hanya sekali per 24 jam.
- **Harga** diambil dari CSV data sheet (`Items.csv`, `Settings/Shops.csv`, `Schedules/CafeMenu.csv`). Admin bisa mengubah harga dari website atau mengimpor ulang CSV. Build game memakai harga dari server; di Editor perbedaan hanya dicatat di Console.
- **Setiap perubahan gold** dikirim game dengan alasan (`shop_buy`, `sell_shop`, `shipping`, `quest_reward`, `building`, …), item dan jumlahnya, dengan id unik supaya tidak terhitung dua kali. Server menolak:
  - belanja kalau gold tidak cukup atau harga di bawah harga katalog;
  - penjualan di atas harga katalog tertinggi (bintang tertinggi);
  - pemasukan lain di atas batas per transaksi (default 100.000 G);
  - refund yang tidak cocok dengan pembelian;
  - `debug_grant` dari non-admin.

  Transaksi yang ditolak dicatat, mencurigakan diberi tanda untuk admin, dan saldo di game dikoreksi ke saldo server.

## Pasar Online dan Kas Desa

- **Pasang barang** hanya dari game. Server mengambil barang langsung dari save kebun di server (escrow), jadi barang tidak bisa dijual sambil tetap disimpan.
- **Harga per item:** 50–300% dari harga acuan katalog.
- **Biaya pasang:** 1% (minimal 1 G).
- **Pajak penjualan:** 5%, dipotong dari hasil penjual.
- **Ke mana uangnya:** biaya pasang dan pajak masuk **Kas Desa**.
- **Batas:** masa tayang 48 jam, maksimal 10 barang aktif per pemain.
- **Beli** bisa dari game atau website. Barang masuk **Kotak Surat** dan diambil di game (menu Pasar Online → Kotak Surat).
- **Barang tidak laku:** yang dibatalkan atau kedaluwarsa kembali lewat Kotak Surat.
- Semua angka di atas bisa diubah admin di website (Pengaturan Ekonomi).
- Kas Desa terlihat publik; admin bisa membelanjakannya untuk proyek desa (wajib diberi catatan).

## Portal Desa

- **Peran:** Player, Moderator, Admin, Pemilik (lihat "Tingkatan dan keamanan pengurus"). Kalau peran diubah, semua sesi orang itu langsung keluar.
- **Forum:** kategori awal Pengumuman (hanya pengurus yang bisa membuat thread), Umum, Tips & Trik, Laporan Bug (dengan status baru/dicek/diperbaiki/ditolak), Saran, Pasar & Dagang.
  - Postingan bisa disunting 15 menit, dihapus, disukai dan dilaporkan.
  - Isi ditulis dengan Markdown sederhana dan ditampilkan sebagai teks, bukan HTML.
- **Anti-spam forum:**
  - akun baru baru bisa menulis setelah 24 jam, atau setelah pernah main (punya save kebun);
  - jeda 60 detik antar thread dan 15 detik antar balasan;
  - akun yang di-ban tidak bisa menulis;
  - moderator bisa membisukan pemain di forum tanpa ban game.

  Semua angka ini diatur di Pengaturan Portal.
- **Moderasi:** sematkan, kunci, sembunyikan, pindah kategori, tangani laporan. Setiap tindakan pengurus tercatat di Log Moderasi.
- **Kabar Desa, Panduan, Kenali Game:** artikel yang ditulis pengurus dari panel, bisa disimpan sebagai draft. Gambar sampul dan galeri diunggah ke server (PNG/JPG/WebP, maksimal 2 MB, dicek dari isi filenya).
- **Buku Ikan:** data ikan diimpor dari `Fish.csv` bersama katalog harga. Koleksi pemain dibaca dari save kebun yang sudah ada di server, jadi game tidak perlu diubah. Ada juga rekor ikan terbesar.
- **Download dan cek versi:** admin mencatat rilis (link https, misalnya itch.io atau Google Drive, karena file game sebaiknya tidak di-host di VPS).
  - Di Pengaturan Portal ada **versi minimum**. Game yang lebih lama diminta update di layar login dan tidak bisa main online.
  - Versi game diambil dari Unity, `Player Settings → Version` (sekarang 1.0.2).

Data awal (kategori forum, contoh berita, panduan dan halaman Kenali Game) dibuat otomatis saat database masih kosong. Isinya bisa diubah dari panel pengurus.

## Endpoint

Semua error memakai format problem details dengan field `code` (untuk logika client) dan `detail` (pesan berbahasa Indonesia untuk pemain). ✔ = butuh `Authorization: Bearer <accessToken>`. **Game** = hanya token dari game (`client:"game"`); web mendapat `403 game_client_required`.

| Method | Path | Login | Fungsi |
|---|---|---|---|
| GET | `/api/health` | – | Cek server hidup |
| POST | `/api/auth/register` | – | `{username, email, password, client}` lalu mendapat token |
| POST | `/api/auth/login` | – | `{login, password, client}`; `login` = username atau email |
| POST | `/api/auth/refresh` | – | `{refreshToken}` lalu mendapat token baru (refresh token lama tidak berlaku lagi) |
| POST | `/api/auth/logout` | – | `{refreshToken}` dicabut |
| POST | `/api/auth/logout-all` | ✔ | Keluar dari semua perangkat |
| GET | `/api/account/me` | ✔ | Data akun |
| GET | `/api/saves`, `/api/saves/{slot}` | ✔ | Daftar / isi save |
| PUT, DELETE | `/api/saves/{slot}` | ✔ | `{expectedVersion, data}` / hapus |
| GET | `/api/catalog` | – | Katalog harga (versi, harga beli/jual/bintang, rentang harga pasar) |
| GET | `/api/economy/settings` | – | Pajak, biaya, rentang harga, masa tayang |
| GET | `/api/treasury` | – | Saldo dan riwayat Kas Desa |
| GET | `/api/wallet`, `/api/wallet/history` | ✔ | Saldo (+ Kas Desa) / riwayat |
| POST | `/api/wallet/transactions` | Game | `{transactions:[{clientTxId, amount, reason, itemId, quantity, quality, refClientTxId}]}` |
| GET | `/api/market/listings?q=&category=&itemId=&sort=&page=` | – | Cari barang (`price_asc`, `price_desc`, `newest`) |
| GET | `/api/market/prices` | – | Harga pasar per item (termurah, terakhir, rata-rata 7 hari) |
| GET | `/api/market/listings/mine`, `/api/market/trades/mine` | ✔ | Barang saya / riwayat jual-beli |
| POST | `/api/market/listings` | Game | `{itemId, quality, quantity, unitPrice}`; mengambil barang dari save kebun |
| POST | `/api/market/listings/{id}/buy` | ✔ | `{quantity}` |
| POST | `/api/market/listings/{id}/cancel` | ✔ | Sisa barang ke Kotak Surat |
| GET | `/api/mailbox` | ✔ | Kotak Surat |
| POST | `/api/mailbox/{id}/claim` | Game | Ambil barang (game memasukkannya ke tas) |
| POST | `/api/farm/reset` | Game | Game baru |
| GET | `/api/portal/stats`, `/api/gallery`, `/api/articles?kind=news\|guide\|feature`, `/api/articles/{slug}` | – | Beranda, galeri, artikel |
| GET | `/api/forum/categories`, `/api/forum/categories/{slug}/threads`, `/api/forum/threads/{id}`, `/api/forum/recent` | – | Baca forum |
| POST, PUT, DELETE | `/api/forum/categories/{slug}/threads`, `/api/forum/threads/{id}/posts`, `/api/forum/posts/{id}` (+ `/like`, `/report`) | ✔ | Tulis forum |
| GET | `/api/profiles/{username}` | – | Profil publik (tanpa email) |
| GET | `/api/fish`, `/api/fish/records`, `/api/fish/mine` | –/✔ | Buku Ikan |
| GET | `/api/releases`, `/api/releases/latest`, `/api/game/version-check?version=` | – | Download dan cek versi |
| * | `/api/staff/...` | Moderator/Admin | `articles`, `media`, `gallery`, `forum/threads/{id}`, `forum/posts/{id}/hide`, `forum/reports`, `forum/mute/{accountId}`, `moderation-log` |
| * | `/api/auth/login/2fa`, `/api/auth/reauth`, `/api/account/2fa/...`, `/api/admin-setup` | lihat keamanan pengurus | login 2 langkah, konfirmasi ulang, pasang/lepas 2 langkah, setup Pemilik |
| * | `/api/admin/...` | Admin/Pemilik | `dashboard`, `team`, `audit`, `audit/actions`, `accounts/{id}/reset-2fa` (Pemilik),  `releases`, `portal-settings`, `accounts/{id}/role`, `forum/categories`, `stats`, `settings`, `catalog`, `catalog/import`, `accounts`, `accounts/{id}/ban`, `accounts/{id}/adjust`, `flags`, `flags/{id}/resolve`, `ledger`, `treasury/spend` |

## Aturan keamanan

- Password di-hash dengan PBKDF2 (ASP.NET Identity). Refresh token hanya disimpan dalam bentuk hash SHA-256.
- Access token berlaku 15 menit, refresh token 30 hari. Refresh token diganti setiap kali dipakai. Kalau token lama dipakai lagi, semua sesi akun dicabut (`refresh_token_reused`).
- 5 kali salah password: akun dikunci 15 menit. Endpoint `/api/auth` dibatasi 20 request per menit per IP.
- Login game di perangkat kedua mengeluarkan perangkat pertama (`session_replaced`). Login web tidak terpengaruh.
- Save memakai `expectedVersion`. Perangkat yang memuat save lama tidak bisa menimpa progres yang lebih baru (`409 save_version_conflict`). Ukuran save maksimal 2 MB.
- Akun yang di-ban admin langsung keluar dari semua sesi dan tidak bisa login.

**Batas yang masih ada:** isi tas dan kebun masih dihitung oleh game, server hanya menyimpan dan memeriksa gold. Client yang dimodifikasi masih bisa mengarang barang. Untuk barang yang dijual ke toko, server membatasi dengan harga katalog dan menandai pemasukan harian yang tidak wajar untuk admin. Perlindungan penuh butuh inventaris yang dihitung server (pekerjaan besar, bisa jadi fase berikutnya).

## Menghubungkan game

Game wajib online. Main menu menampilkan layar login/daftar, lalu mengunduh kebun, saldo dan katalog harga dari server sebelum menu bisa dipakai.

- **Alamat server** dicari berurutan dari: argumen `-server=https://alamat-server` saat game dijalankan, lalu PlayerPrefs `NatureParadise.ServerUrl`, lalu `http://localhost:5080`.
- **`http://` hanya diizinkan di Editor dan development build.** Build rilis wajib `https://`.
- **Cara kerja save:** save ditulis ke memori lalu dikirim ke server di latar belakang. Kalau koneksi putus, game terus mencoba lagi dan menampilkan "Koneksi terputus — mencoba menyimpan lagi…". Saat game ditutup, game menunggu sampai 8 detik supaya save dan transaksi gold terakhir sempat terkirim.
- **Gold:** saldo di HUD = saldo server + transaksi yang belum terkirim. Saldo diperbarui dari server tiap 30 detik (mis. ada yang membeli barangmu di pasar).
- **Pasar Online:** tombol "Pasar Online" di kanan atas (di bawah tombol Menu) membuka tab Beli, Jual, Barang Saya dan Kotak Surat. Waktu game berhenti selama menu terbuka.
- **Konflik save:** kalau server menolak save karena ada progres lebih baru (`409`), pemain dikembalikan ke layar login.
- **Di Editor:**
  - Tombol "Main offline (khusus Editor)" memakai file save lokal dan gold lokal seperti dulu.
  - Scene gameplay yang dijalankan langsung (tanpa lewat main menu) juga offline.
  - Build tidak punya mode offline.

Kode Unity-nya ada di `Assets/Nature  Paradaise/Script/Online/`, `Script/Core/SaveStorage.cs`, `Script/Core/ScoreManager.cs`, `Script/UI/LoginScreen.cs` dan `Script/UI/MarketplaceUI.cs`.

## Deploy ke VPS (Contabo)

Yang dibutuhkan: VPS Ubuntu, domain yang DNS A-record-nya mengarah ke IP VPS, port 80 dan 443 terbuka.

1. Pasang Docker: `curl -fsSL https://get.docker.com | sh`
2. Salin repository ke VPS (git clone), lalu masuk ke folder `Server`.
3. `cp .env.example .env`, lalu isi `DOMAIN`, `POSTGRES_PASSWORD`, `JWT_SIGNING_KEY` (minimal 32 karakter acak) dan `ADMIN_USERNAME`.
4. `docker compose up -d --build`

Yang terjadi:

- **Caddy** otomatis mengambil sertifikat HTTPS untuk domainmu.
- **Database:** PostgreSQL menyimpan data di volume `db-data`.
- **Katalog harga:** CSV disalin ke image saat build. Setelah mengubah data sheet, jalankan `docker compose up -d --build` lalu tekan "Impor ulang dari CSV" di panel admin.

Game build rilis dijalankan dengan `-server=https://domainmu` (atau atur `OnlineConfig` default ke domainmu sebelum build).

Server menolak start kalau kunci JWT kosong, terlalu pendek, atau masih memakai kunci development.

**Backup database:**

```bash
docker compose exec db pg_dump -U natureparadise natureparadise > backup.sql
```

Jadwalkan perintah ini dengan cron.

**Migrasi database:** server di VPS menjalankan migrasi otomatis saat start. Kalau model data berubah, buat migrasi baru dari folder `Server`:

```powershell
dotnet tool restore
```

```powershell
dotnet ef migrations add NamaPerubahan --project src/NatureParadise.Api --output-dir Data/Migrations
```

Lalu deploy ulang.
