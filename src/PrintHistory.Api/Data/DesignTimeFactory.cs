using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PrintHistory.Api.Data;

/// <summary>
/// Lets `dotnet ef migrations add` build the model without a running database.
/// Commands that do connect (database update, bundles) take the real connection string
/// from ConnectionStrings__PrintHistory or --connection.
/// </summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<PrintHistoryDbContext>
{
    public PrintHistoryDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__PrintHistory")
            ?? "Server=design-time-only;Database=PrintHistory";
        return new PrintHistoryDbContext(
            new DbContextOptionsBuilder<PrintHistoryDbContext>().UseSqlServer(connection).Options);
    }
}
