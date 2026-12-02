using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.IntegrationTests.Persistence;

public class PersistenceTests(SqlServerFixture fixture)
{
    private const int ActiveAffiliateId = 1;
    private const int ClinicProviderId = 5;
    private const int ConsultationId = 1;
    private const int LaboratoryId = 4;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_SeedTheCatalogs()
    {
        await using var db = fixture.CreateDbContext();

        (await db.ServiceTypes.CountAsync(Ct)).ShouldBe(6);
        (await db.Affiliates.CountAsync(Ct)).ShouldBe(20);
        (await db.Providers.CountAsync(Ct)).ShouldBe(10);

        var clinic = await db.ProviderTypes.Include(p => p.AllowedServices).SingleAsync(p => p.Code == "CLI", Ct);
        clinic.AllowedServices.Count.ShouldBe(5);

        var policy = await db.CostSharingPolicies.SingleAsync(Ct);
        policy.InsurerPercentage.Value.ShouldBe(70m);
        policy.ServiceTypeId.ShouldBeNull();
    }

    [Fact]
    public async Task IdGenerator_ReturnsIncreasingValuesFromTheSequence()
    {
        await using var db = fixture.CreateDbContext();
        var generator = new AuthorizationIdGenerator(db);

        var first = await generator.NextIdAsync(Ct);
        var second = await generator.NextIdAsync(Ct);

        second.ShouldBeGreaterThan(first);
    }

    [Fact]
    public async Task Authorization_RoundTripsWithDetailsAmountsAndAudit()
    {
        long id;
        await using (var db = fixture.CreateDbContext())
        {
            var authorization = await NewAuthorizationAsync(db, servicesAmount: 333.33m);
            id = authorization.Id;
            db.Authorizations.Add(authorization);
            await db.SaveChangesAsync(Ct);
        }

        await using var readDb = fixture.CreateDbContext();
        var stored = await readDb.Authorizations.Include(a => a.Details).SingleAsync(a => a.Id == id, Ct);

        stored.Number.ShouldEndWith(id.ToString("D8", System.Globalization.CultureInfo.InvariantCulture));
        stored.PolicyholderId.ShouldBe(1);
        stored.IntermediaryId.ShouldBe(1);
        stored.Details.Count.ShouldBe(2);
        stored.TotalClaimedAmount.Value.ShouldBe(666.66m);
        stored.TotalInsurerAmount.Value.ShouldBe(466.66m);
        stored.TotalAffiliateAmount.Value.ShouldBe(200m);
        stored.CreatedBy.ShouldBe(SqlServerFixture.TestUser);
        stored.CreatedAt.ShouldNotBe(default);
        stored.ModifiedAt.ShouldBeNull();
        readDb.GetConcurrencyToken(stored).Length.ShouldBe(8);
    }

    [Fact]
    public async Task Update_ReplacesDetailsAndRecordsModification()
    {
        var id = await InsertAuthorizationAsync();

        await using (var db = fixture.CreateDbContext())
        {
            var authorization = await LoadForUpdateAsync(db, id);
            var data = await DataAsync(db, [new RequestedService(LaboratoryId, "Hemograma", 50m)]);
            authorization.Update(data, await ResolverAsync(db), DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(Ct);
        }

        await using var readDb = fixture.CreateDbContext();
        var stored = await readDb.Authorizations.Include(a => a.Details).SingleAsync(a => a.Id == id, Ct);
        stored.Details.ShouldHaveSingleItem().ServiceTypeId.ShouldBe(LaboratoryId);
        stored.TotalClaimedAmount.Value.ShouldBe(50m);
        stored.ModifiedBy.ShouldBe(SqlServerFixture.TestUser);
        (await readDb.Set<AuthorizationDetail>().CountAsync(d => d.AuthorizationId == id, Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task ConcurrentUpdates_SecondSaveIsRejected()
    {
        var id = await InsertAuthorizationAsync();
        await using var first = fixture.CreateDbContext();
        await using var second = fixture.CreateDbContext();
        var copyA = await LoadForUpdateAsync(first, id);
        var copyB = await LoadForUpdateAsync(second, id);

        copyA.ChangeStatus(AuthorizationStatus.Inactive, "Duplicada", DateTimeOffset.UtcNow);
        await first.SaveChangesAsync(Ct);

        var data = await DataAsync(second, [new RequestedService(ConsultationId, "Consulta", 10m)]);
        copyB.Update(data, await ResolverAsync(second), DateTimeOffset.UtcNow);

        await Should.ThrowAsync<ConcurrencyConflictException>(() => second.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task ChangeStatus_IsPersistedAndTheRecordIsKept()
    {
        var id = await InsertAuthorizationAsync();

        await using (var db = fixture.CreateDbContext())
        {
            var authorization = await db.Authorizations.SingleAsync(a => a.Id == id, Ct);
            authorization.ChangeStatus(AuthorizationStatus.Inactive, "Registrada por error", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(Ct);
        }

        await using var readDb = fixture.CreateDbContext();
        var stored = await readDb.Authorizations.Include(a => a.Details).SingleAsync(a => a.Id == id, Ct);
        stored.Status.ShouldBe(AuthorizationStatus.Inactive);
        stored.DeactivationReason.ShouldBe("Registrada por error");
        stored.Details.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task DuplicateIdempotencyKey_IsRejectedByTheDatabase()
    {
        var key = Guid.NewGuid().ToString();
        await using (var db = fixture.CreateDbContext())
        {
            db.Authorizations.Add(await NewAuthorizationAsync(db, idempotencyKey: key));
            await db.SaveChangesAsync(Ct);
        }

        await using var duplicateDb = fixture.CreateDbContext();
        duplicateDb.Authorizations.Add(await NewAuthorizationAsync(duplicateDb, idempotencyKey: key));

        var ex = await Should.ThrowAsync<UniqueConstraintViolationException>(() => duplicateDb.SaveChangesAsync(Ct));
        ex.InnerException.ShouldBeOfType<DbUpdateException>().InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(2601);
    }

    [Theory]
    [InlineData("UPDATE AuthorizationDetails SET AffiliateAmount = AffiliateAmount + 1 WHERE AuthorizationId = {0}")]
    [InlineData("UPDATE AuthorizationDetails SET ClaimedAmount = -1, InsurerAmount = 0, AffiliateAmount = -1 WHERE AuthorizationId = {0}")]
    [InlineData("UPDATE Authorizations SET TotalInsurerAmount = TotalInsurerAmount + 1 WHERE Id = {0}")]
    [InlineData("UPDATE Authorizations SET Status = 2 WHERE Id = {0}")]
    [InlineData("UPDATE Authorizations SET AffiliateId = 999 WHERE Id = {0}")]
    public async Task Database_RejectsInconsistentDataEvenOutsideTheApi(string sql)
    {
        var id = await InsertAuthorizationAsync();
        await using var db = fixture.CreateDbContext();

        var ex = await Should.ThrowAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, sql, id), Ct));

        ex.Number.ShouldBe(547); // CHECK or FOREIGN KEY constraint violation
    }

    private static async Task<AuthorizationData> DataAsync(ApplicationDbContext db, IReadOnlyCollection<RequestedService> services)
    {
        var affiliate = await db.Affiliates.Include(a => a.Policyholder).SingleAsync(a => a.Id == ActiveAffiliateId, Ct);
        var provider = await db.Providers.Include(p => p.ProviderType!).ThenInclude(t => t.AllowedServices)
            .SingleAsync(p => p.Id == ClinicProviderId, Ct);

        return new AuthorizationData(affiliate, provider, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), "Control", null, services);
    }

    private static async Task<ICostSharingPolicyResolver> ResolverAsync(ApplicationDbContext db) =>
        new CostSharingPolicyResolver(await db.CostSharingPolicies.ToListAsync(Ct));

    private static async Task<Authorization> NewAuthorizationAsync(
        ApplicationDbContext db,
        decimal servicesAmount = 1000m,
        string? idempotencyKey = null)
    {
        var id = await new AuthorizationIdGenerator(db).NextIdAsync(Ct);
        var data = await DataAsync(db,
        [
            new RequestedService(ConsultationId, "Consulta", servicesAmount),
            new RequestedService(LaboratoryId, "Laboratorio", servicesAmount),
        ]);

        return Authorization.Create(id, data, await ResolverAsync(db), DateTimeOffset.UtcNow, idempotencyKey);
    }

    private static Task<Authorization> LoadForUpdateAsync(ApplicationDbContext db, long id) =>
        db.Authorizations.Include(a => a.Details).SingleAsync(a => a.Id == id, Ct);

    private async Task<long> InsertAuthorizationAsync()
    {
        await using var db = fixture.CreateDbContext();
        var authorization = await NewAuthorizationAsync(db);
        db.Authorizations.Add(authorization);
        await db.SaveChangesAsync(Ct);
        return authorization.Id;
    }
}
