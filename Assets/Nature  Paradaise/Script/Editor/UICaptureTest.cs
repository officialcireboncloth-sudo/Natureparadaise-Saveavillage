using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// "request-cekui" in Temp/WaterPreview: plays and screenshots the main screens through the game view:
// ui_1_hud, ui_2_tas, ui_3_jeda, ui_4_peta, ui_5_peti (shipping bin), ui_6_surat (kotak surat). Log in cekui.txt.
[InitializeOnLoad]
internal static class UICaptureTest
{
    const string Key = "UICaptureTest.Start", HomeKey = "UICaptureTest.Home";
    const string ModeKey = "UICaptureTest.Mode";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int step;
    static int depositedSlot = -1;
    static double next;
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static UICaptureTest() => EditorApplication.update += Update;

    static void Update()
    {
        Directory.CreateDirectory(Folder);
        string request = Path.Combine(Folder, "request-cekui");
        string pasar = Path.Combine(Folder, "request-cekpasar");
        string loadingReq = Path.Combine(Folder, "request-cekloading");
        string loginReq = Path.Combine(Folder, "request-ceklogin");
        if (!EditorApplication.isPlaying)
        {
            bool full = File.Exists(request), market = File.Exists(pasar), loadingShot = File.Exists(loadingReq), loginShot = File.Exists(loginReq);
            if ((full || market || loadingShot || loginShot) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                if (full) File.Delete(request); else if (market) File.Delete(pasar); else if (loadingShot) File.Delete(loadingReq); else File.Delete(loginReq);
                SessionState.SetString(ModeKey, full ? "ui" : market ? "pasar" : loadingShot ? "loading" : "login");
                File.WriteAllText(Path.Combine(Folder, "cekui.txt"), "");
                SessionState.SetBool(HomeKey, DevHomeSpawn.Enabled);
                SessionState.SetBool(HomeKey + ".Wild", DevWildSpawn.Enabled);
                DevHomeSpawn.Enabled = false;
                DevWildSpawn.Enabled = false;
                SessionState.SetFloat(Key, 0f);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DevHomeSpawn.Enabled = SessionState.GetBool(HomeKey, true);
                DevWildSpawn.Enabled = SessionState.GetBool(HomeKey + ".Wild", true);
                SessionState.EraseFloat(Key);
            }
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); step = 0; next = 7; return; }
        double t = EditorApplication.timeSinceStartup - start;
        if (t < next) return;
        try { string mode = SessionState.GetString(ModeKey, "ui"); if (mode == "pasar") StepMarket(); else if (mode == "loading") StepLoading(); else if (mode == "login") StepLogin(); else Step(); }
        catch (System.Exception e) { Log("ERROR langkah " + step + ": " + e.Message); }
        step++;
        next = t + 1.4;
    }

    static void Step()
    {
        var inventory = Object.FindFirstObjectByType<InventoryUI>();
        var pause = Object.FindFirstObjectByType<GameplayPauseMenu>();
        var map = Object.FindFirstObjectByType<WorldMapUI>();
        switch (step)
        {
            case 0: Shot("ui_1_hud"); break;
            case 1: inventory?.ToggleInventory(); break;
            case 2: Shot("ui_2_tas"); break;
            case 3: inventory?.ToggleInventory(); pause?.GetType().GetMethod("Toggle", Any)?.Invoke(pause, null); break;
            case 4: Shot("ui_3_jeda"); break;
            case 5: pause?.GetType().GetMethod("Toggle", Any)?.Invoke(pause, null); map?.SetOpen(true); break;
            case 6: Shot("ui_4_peta"); break;
            case 7: map?.SetOpen(false); break;
            case 8:
                var bin = Object.FindFirstObjectByType<ShippingBin>();
                if (bin != null)
                {
                    // One sellable item goes in so the note shows a line; it is taken out again before closing.
                    var bag = bin.PlayerInventory;
                    for (int i = 0; bag != null && i < bag.Capacity && depositedSlot < 0; i++)
                    {
                        var s = bag.GetSlot(i);
                        if (s != null && s.item != null && s.item.CanSellAtMarket && bin.TryDeposit(i, 1)) depositedSlot = i;
                    }
                    bin.OpenPanel();
                }
                else Log("tidak ada shipping bin");
                break;
            case 9: Shot("ui_5_peti"); Log("bin terbuka: " + ShippingBinUI.IsOpen); break;
            case 10:
                var openBin = Object.FindFirstObjectByType<ShippingBin>();
                if (openBin != null && depositedSlot >= 0 && openBin.Listings.Count > 0) openBin.TryWithdraw(openBin.Listings.Count - 1, 1);
                depositedSlot = -1;
                ShippingBinUI.Instance?.Close();
                var mailbox = Object.FindFirstObjectByType<Mailbox>();
                if (mailbox != null) { MailService.DeliverDue(); MailboxUI.Show(mailbox, Object.FindFirstObjectByType<Inventory>()); }
                else Log("tidak ada kotak surat");
                break;
            case 11: Shot("ui_6_surat"); Log("surat: " + MailService.Inbox.Count); break;
            case 12: MailboxUI.Instance?.Close(); break;
            default:
                Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    // "request-cekpasar": the Nature Connect dock and the Pasar Online panel on sample listings.
    static void StepMarket()
    {
        switch (step)
        {
            case 0: ConnectDock.EditorPreview(); MarketplaceUI.EditorPreview(0, -1); break;
            case 1: Shot("ui_pasar_jelajahi"); break;
            case 2: MarketplaceUI.EditorPreview(0, 4); break;
            case 3: Shot("ui_pasar_pilih"); break;
            case 4: MarketplaceUI.EditorPreview(3, -1); break;
            case 5: Shot("ui_pasar_barangsaya"); break;
            case 6: MarketplaceUI.CloseActive(); break;
            case 7: Shot("ui_pasar_dock"); break;
            case 8: ConnectSocialUI.EditorPreview(ConnectDock.Page.Profil, false); break;
            case 9: Shot("ui_sosial_profil"); break;
            case 10: ConnectSocialUI.EditorPreview(ConnectDock.Page.Profil, true); break;
            case 11: Shot("ui_sosial_profil_edit"); break;
            case 12: ConnectSocialUI.EditorPreview(ConnectDock.Page.Teman, false); break;
            case 13: Shot("ui_sosial_teman"); break;
            case 14: ConnectSocialUI.EditorPreview(ConnectDock.Page.Chat, false); break;
            case 15: Shot("ui_sosial_chat"); break;
            case 16: ConnectSocialUI.EditorPreview(ConnectDock.Page.Chat, true); break;
            case 17: Shot("ui_sosial_chat_isi"); break;
            default:
                Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    // "request-cekloading": the loading cover at the start, part way and while finishing.
    static readonly object LoadingOwner = new();
    // "request-ceklogin": the main-menu login card (login, register, waiting for Google) and the account pill.
    static void StepLogin()
    {
        var login = Object.FindFirstObjectByType<LoginScreen>();
        switch (step)
        {
            case 0: Shot("ui_login_awal"); break;
            case 1: login?.EditorPreview(0); break;
            case 2: Shot("ui_login_masuk"); break;
            case 3: login?.EditorPreview(1); break;
            case 4: Shot("ui_login_daftar"); break;
            case 5: login?.EditorPreview(2); break;
            case 6: Shot("ui_login_google"); break;
            default:
                Log(login == null ? "tidak ada LoginScreen" : "DONE");
                if (login == null) Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    static void StepLoading()
    {
        switch (step)
        {
            case 0: LoadingScreen.Show(LoadingOwner); break;
            case 1: Shot("ui_loading_awal"); break;
            case 2: LoadingScreen.Report(.62f); break;
            case 3: Shot("ui_loading_tengah"); break;
            case 4: LoadingScreen.Hide(LoadingOwner); break;
            case 5: Shot("ui_loading_sesudah"); break;
            default:
                Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
        Log(name);
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekui.txt"), line + "\n");
}
