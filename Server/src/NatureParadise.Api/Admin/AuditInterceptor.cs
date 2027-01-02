using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Admin;

/// <summary>Stamps new audit entries with the request's client IP and the current time.</summary>
public sealed class AuditInterceptor(IHttpContextAccessor http, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Stamp(eventData.Context);
        return ValueTask.FromResult(result);
    }

    void Stamp(DbContext? context)
    {
        if (context == null) return;
        // RemoteIpAddress is already the real client after UseForwardedHeaders behind the proxy.
        string? ip = http.HttpContext?.Connection.RemoteIpAddress?.ToString();
        foreach (var entry in context.ChangeTracker.Entries<AuditLog>().Where(e => e.State == EntityState.Added))
        {
            entry.Entity.IpAddress ??= ip;
            if (entry.Entity.CreatedAtUtc == default) entry.Entity.CreatedAtUtc = clock.GetUtcNow().UtcDateTime;
        }
    }
}
