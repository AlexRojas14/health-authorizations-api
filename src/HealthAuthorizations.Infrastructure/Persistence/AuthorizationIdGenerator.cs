using HealthAuthorizations.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Infrastructure.Persistence;

/// <summary>
/// Takes the next value of the <c>AuthorizationIds</c> SQL Server sequence.
/// Sequences are safe under concurrency and do not lock the table; gaps after a
/// rollback are acceptable because the number is an identifier, not a counter.
/// </summary>
internal sealed class AuthorizationIdGenerator(ApplicationDbContext dbContext) : IAuthorizationIdGenerator
{
    // ToListAsync instead of SingleAsync: composing the query would wrap it in a
    // subquery, and SQL Server does not allow NEXT VALUE FOR inside subqueries.
    public async Task<long> NextIdAsync(CancellationToken cancellationToken = default)
    {
        var values = await dbContext.Database
            .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [dbo].[{ApplicationDbContext.AuthorizationIdSequence}] AS [Value]")
            .ToListAsync(cancellationToken);

        return values.Single();
    }
}
