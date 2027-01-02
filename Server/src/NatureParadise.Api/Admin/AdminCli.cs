using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Admin;

/// <summary>
/// <c>dotnet NatureParadise.Api.dll create-admin --username NAME --email EMAIL</c>: creates the Owner
/// from the server's terminal. The password is typed (hidden), never passed as an argument.
/// </summary>
public static class AdminCli
{
    public static async Task<int> CreateOwnerAsync(IServiceProvider services, string[] args)
    {
        string? username = Arg(args, "--username"), email = Arg(args, "--email");
        if (username == null || email == null)
        {
            Console.Error.WriteLine("Pakai: create-admin --username NAMA --email EMAIL");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        if (await db.Accounts.AnyAsync(a => a.Role == AccountRole.Owner))
        {
            Console.Error.WriteLine("Sudah ada Pemilik. Admin lain ditambahkan Pemilik dari panel /admin (Tim Pengurus).");
            return 1;
        }
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Jalankan perintah ini di terminal interaktif supaya password bisa diketik.");
            return 2;
        }

        string password = ReadHidden("Password: ");
        if (ReadHidden("Ulangi password: ") != password)
        {
            Console.Error.WriteLine("Password tidak sama.");
            return 1;
        }

        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(new RegisterRequest(username, email, password, ClientKinds.Web), default);
        if (!created.Succeeded)
        {
            Console.Error.WriteLine($"Gagal: {created.Message}");
            foreach (var (field, messages) in created.FieldErrors ?? new Dictionary<string, string[]>())
                Console.Error.WriteLine($"  {field}: {string.Join(" ", messages)}");
            return 1;
        }
        var owner = await db.Accounts.SingleAsync(a => a.Id == created.Value!.Account.Id);
        owner.Role = AccountRole.Owner;
        db.Audit(owner.Id, "owner_created", "account", owner.Id, "lewat perintah create-admin");
        // The new login session is not needed: the Owner signs in at /admin.
        await auth.LogoutEverywhereAsync(owner.Id, default);
        await db.SaveChangesAsync();
        Console.WriteLine($"Pemilik '{owner.Username}' dibuat. Login di /admin lalu atur verifikasi 2 langkah.");
        return 0;
    }

    static string? Arg(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    static string ReadHidden(string prompt)
    {
        Console.Write(prompt);
        var text = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (text.Length > 0) text.Length--; continue; }
            if (!char.IsControl(key.KeyChar)) text.Append(key.KeyChar);
        }
        Console.WriteLine();
        return text.ToString();
    }
}
