using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Auth;

/// <summary>Time-based one-time passwords (RFC 6238: SHA-1, 30 seconds, 6 digits), as used by Google Authenticator.</summary>
public static class Totp
{
    public const int StepSeconds = 30;
    const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static long Step(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    public static string NewSecret() => Base32(RandomNumberGenerator.GetBytes(20));

    public static string Code(string base32Secret, long step)
    {
        byte[] counter = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        byte[] hash = HMACSHA1.HashData(FromBase32(base32Secret), counter);
        int offset = hash[^1] & 0x0F;
        int binary = (hash[offset] & 0x7F) << 24 | hash[offset + 1] << 16 | hash[offset + 2] << 8 | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    /// <summary>
    /// Accepts the current step and one either side (clock drift). Returns the matched step, or null.
    /// Steps at or before <paramref name="lastUsedStep"/> are refused so a code cannot be replayed.
    /// </summary>
    public static long? Verify(string base32Secret, string? code, DateTimeOffset now, long lastUsedStep)
    {
        string digits = new((code ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length != 6) return null;
        long current = Step(now);
        for (long step = current - 1; step <= current + 1; step++)
            if (step > lastUsedStep && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(base32Secret, step)), Encoding.ASCII.GetBytes(digits)))
                return step;
        return null;
    }

    public static string Uri(string issuer, string account, string secret) =>
        $"otpauth://totp/{System.Uri.EscapeDataString(issuer)}:{System.Uri.EscapeDataString(account)}?secret={secret}&issuer={System.Uri.EscapeDataString(issuer)}&digits=6&period=30";

    static string Base32(byte[] data)
    {
        var builder = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (byte b in data)
        {
            buffer = buffer << 8 | b;
            bits += 8;
            while (bits >= 5) { builder.Append(Base32Alphabet[buffer >> (bits - 5) & 31]); bits -= 5; }
        }
        if (bits > 0) builder.Append(Base32Alphabet[buffer << (5 - bits) & 31]);
        return builder.ToString();
    }

    static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (char c in text.ToUpperInvariant().TrimEnd('='))
        {
            int value = Base32Alphabet.IndexOf(c);
            if (value < 0) continue;
            buffer = buffer << 5 | value;
            bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8) & 0xFF)); bits -= 8; }
        }
        return bytes.ToArray();
    }
}

public sealed record TwoFactorStatusDto(bool Enabled, bool Required, int RecoveryCodesLeft);
/// <summary><c>QrCodeDataUrl</c> is a PNG of <c>OtpAuthUri</c> to scan with the authenticator app.</summary>
public sealed record TwoFactorSetupDto(string Secret, string OtpAuthUri, string QrCodeDataUrl);
public sealed record TwoFactorCodeRequest(string? Code);
public sealed record TwoFactorDisableRequest(string? Password, string? Code);
public sealed record RecoveryCodesDto(List<string> RecoveryCodes);

/// <summary>Setup and checking of two-step verification for an account.</summary>
public sealed class TwoFactorService(GameDbContext db, IDataProtectionProvider protection, TimeProvider clock)
{
    public const string Issuer = "Nature Paradise";
    const int RecoveryCodeCount = 10;
    readonly IDataProtector protector = protection.CreateProtector("NatureParadise.Totp.v1");

    public async Task<TwoFactorStatusDto> StatusAsync(Account account, CancellationToken ct) =>
        new(account.TwoFactorEnabled, Roles.RequiresTwoFactor(account.Role),
            await db.RecoveryCodes.CountAsync(c => c.AccountId == account.Id && c.UsedAtUtc == null, ct));

    /// <summary>Starts setup with a new secret; nothing changes until a code from the app confirms it.</summary>
    public TwoFactorSetupDto BeginSetup(Account account)
    {
        string secret = Totp.NewSecret();
        account.TotpPendingSecretProtected = protector.Protect(secret);
        string uri = Totp.Uri(Issuer, account.Username, secret);
        // Made on the server so the secret never goes to a third-party QR service.
        using var data = new QRCoder.QRCodeGenerator().CreateQrCode(uri, QRCoder.QRCodeGenerator.ECCLevel.M);
        byte[] png = new QRCoder.PngByteQRCode(data).GetGraphic(6);
        return new TwoFactorSetupDto(secret, uri, "data:image/png;base64," + Convert.ToBase64String(png));
    }

    public async Task<List<string>?> ConfirmSetupAsync(Account account, string? code, CancellationToken ct)
    {
        if (account.TotpPendingSecretProtected == null) return null;
        string secret = protector.Unprotect(account.TotpPendingSecretProtected);
        var step = Totp.Verify(secret, code, clock.GetUtcNow(), 0);
        if (step == null) return null;
        account.TotpSecretProtected = account.TotpPendingSecretProtected;
        account.TotpPendingSecretProtected = null;
        account.TotpLastStep = step.Value;
        account.TwoFactorEnabled = true;
        return await NewRecoveryCodesAsync(account, ct);
    }

    public async Task DisableAsync(Account account, CancellationToken ct)
    {
        account.TwoFactorEnabled = false;
        account.TotpSecretProtected = null;
        account.TotpPendingSecretProtected = null;
        account.TotpLastStep = 0;
        await db.RecoveryCodes.Where(c => c.AccountId == account.Id).ExecuteDeleteAsync(ct);
    }

    /// <summary>Checks an app code or an unused recovery code (which is then used up). Caller saves.</summary>
    public async Task<bool> VerifyAsync(Account account, string? code, CancellationToken ct)
    {
        if (!account.TwoFactorEnabled || account.TotpSecretProtected == null || string.IsNullOrWhiteSpace(code)) return false;
        string secret = protector.Unprotect(account.TotpSecretProtected);
        if (Totp.Verify(secret, code, clock.GetUtcNow(), account.TotpLastStep) is { } step)
        {
            account.TotpLastStep = step;
            return true;
        }

        string hash = HashRecovery(code);
        var recovery = await db.RecoveryCodes.SingleOrDefaultAsync(c => c.AccountId == account.Id && c.CodeHash == hash && c.UsedAtUtc == null, ct);
        if (recovery == null) return false;
        recovery.UsedAtUtc = clock.GetUtcNow().UtcDateTime;
        return true;
    }

    public async Task<List<string>> NewRecoveryCodesAsync(Account account, CancellationToken ct)
    {
        await db.RecoveryCodes.Where(c => c.AccountId == account.Id).ExecuteDeleteAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var codes = new List<string>();
        for (int i = 0; i < RecoveryCodeCount; i++)
        {
            // 8 characters without look-alikes (0/O, 1/I/L), shown as xxxx-xxxx.
            const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
            string raw = new(Enumerable.Range(0, 8).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
            string shown = raw[..4] + "-" + raw[4..];
            codes.Add(shown);
            db.RecoveryCodes.Add(new StaffRecoveryCode { AccountId = account.Id, CodeHash = HashRecovery(shown), CreatedAtUtc = now });
        }
        return codes;
    }

    static string HashRecovery(string code)
    {
        string normalized = new(code.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("np-recovery:" + normalized)));
    }
}
