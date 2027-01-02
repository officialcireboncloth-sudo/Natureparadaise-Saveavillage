using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NatureParadise.Api.Data;

/// <summary>
/// Used only by "dotnet ef migrations add". Migrations target PostgreSQL (the VPS); local SQLite
/// databases are created straight from the model instead. No database is contacted here.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<GameDbContext>
{
    public GameDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GameDbContext>()
            .UseNpgsql("Host=localhost;Database=natureparadise_design")
            .Options);
}
