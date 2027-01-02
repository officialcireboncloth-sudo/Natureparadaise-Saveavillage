using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Saves;

public sealed record SaveSummary(int Slot, int Version, int SizeBytes, string Sha256, DateTime UpdatedAtUtc);
public sealed record SaveDocument(int Slot, int Version, DateTime UpdatedAtUtc, string Data);

/// <summary>
/// <c>ExpectedVersion</c> is the version the client loaded (0 for an empty slot). A mismatch returns
/// 409 so an older device can never overwrite newer progress.
/// </summary>
public sealed record SaveWriteRequest(int ExpectedVersion, string? Data);

public static class SaveEndpoints
{
    public static IEndpointRouteBuilder MapSaveEndpoints(this IEndpointRouteBuilder app)
    {
        var saves = app.MapGroup("/api/saves").RequireAuthorization().WithTags("Saves");

        saves.MapGet("/", async (ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
        {
            var accountId = user.AccountId();
            var list = await db.CloudSaves.AsNoTracking()
                .Where(s => s.AccountId == accountId)
                .OrderBy(s => s.Slot)
                .Select(s => new SaveSummary(s.Slot, s.Version, s.SizeBytes, s.Sha256, s.UpdatedAtUtc))
                .ToListAsync(ct);
            return Results.Ok(list);
        });

        saves.MapGet("/{slot:int}", async (int slot, ClaimsPrincipal user, GameDbContext db, IOptions<SaveOptions> options, CancellationToken ct) =>
        {
            if (!IsValidSlot(slot, options.Value)) return InvalidSlot(options.Value);
            var accountId = user.AccountId();
            var save = await db.CloudSaves.AsNoTracking().SingleOrDefaultAsync(s => s.AccountId == accountId && s.Slot == slot, ct);
            return save == null
                ? ApiErrors.Problem(404, "save_not_found", "Slot ini belum punya save.")
                : Results.Ok(new SaveDocument(save.Slot, save.Version, save.UpdatedAtUtc, save.Data));
        });

        saves.MapPut("/{slot:int}", async (int slot, SaveWriteRequest request, ClaimsPrincipal user, GameDbContext db,
            IOptions<SaveOptions> options, TimeProvider clock, CancellationToken ct) =>
        {
            var o = options.Value;
            if (!IsValidSlot(slot, o)) return InvalidSlot(o);
            if (string.IsNullOrEmpty(request.Data))
                return ApiErrors.Problem(400, "save_empty", "Data save kosong.");

            byte[] bytes = Encoding.UTF8.GetBytes(request.Data);
            if (bytes.Length > o.MaxSaveBytes)
                return ApiErrors.Problem(413, "save_too_large", "Ukuran save melebihi batas.",
                    new Dictionary<string, object?> { ["maxBytes"] = o.MaxSaveBytes });
            if (!IsJsonObject(request.Data))
                return ApiErrors.Problem(400, "save_invalid_json", "Data save bukan JSON yang valid.");

            var accountId = user.AccountId();
            var now = clock.GetUtcNow().UtcDateTime;
            string sha = Convert.ToHexString(SHA256.HashData(bytes));
            int newVersion = request.ExpectedVersion + 1;

            if (request.ExpectedVersion == 0)
            {
                db.CloudSaves.Add(new CloudSave
                {
                    AccountId = accountId, Slot = slot, Data = request.Data, Version = 1,
                    SizeBytes = bytes.Length, Sha256 = sha, UpdatedAtUtc = now,
                });
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateException) { return await ConflictAsync(db, accountId, slot, ct); }
            }
            else
            {
                // Conditional update: succeeds only if nobody saved since this client loaded the slot.
                int updated = await db.CloudSaves
                    .Where(s => s.AccountId == accountId && s.Slot == slot && s.Version == request.ExpectedVersion)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Data, request.Data)
                        .SetProperty(x => x.Version, newVersion)
                        .SetProperty(x => x.SizeBytes, bytes.Length)
                        .SetProperty(x => x.Sha256, sha)
                        .SetProperty(x => x.UpdatedAtUtc, now), ct);
                if (updated == 0) return await ConflictAsync(db, accountId, slot, ct);
            }

            return Results.Ok(new SaveSummary(slot, newVersion, bytes.Length, sha, now));
        });

        saves.MapDelete("/{slot:int}", async (int slot, int expectedVersion, ClaimsPrincipal user, GameDbContext db,
            IOptions<SaveOptions> options, CancellationToken ct) =>
        {
            if (!IsValidSlot(slot, options.Value)) return InvalidSlot(options.Value);
            var accountId = user.AccountId();
            int deleted = await db.CloudSaves
                .Where(s => s.AccountId == accountId && s.Slot == slot && s.Version == expectedVersion)
                .ExecuteDeleteAsync(ct);
            return deleted == 0 ? await ConflictAsync(db, accountId, slot, ct) : Results.NoContent();
        });

        return app;
    }

    static bool IsValidSlot(int slot, SaveOptions o) => slot >= 1 && slot <= o.AutoSaveSlot;

    static IResult InvalidSlot(SaveOptions o) =>
        ApiErrors.Problem(400, "save_invalid_slot", $"Slot harus 1-{o.AutoSaveSlot} (slot {o.AutoSaveSlot} = autosave).");

    static async Task<IResult> ConflictAsync(GameDbContext db, Guid accountId, int slot, CancellationToken ct)
    {
        int? current = await db.CloudSaves.AsNoTracking()
            .Where(s => s.AccountId == accountId && s.Slot == slot)
            .Select(s => (int?)s.Version)
            .SingleOrDefaultAsync(ct);
        return ApiErrors.Problem(409, "save_version_conflict",
            "Save di server lebih baru dari yang dimuat perangkat ini. Muat ulang save terlebih dahulu.",
            new Dictionary<string, object?> { ["currentVersion"] = current ?? 0 });
    }

    static bool IsJsonObject(string data)
    {
        try
        {
            using var doc = JsonDocument.Parse(data);
            return doc.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
