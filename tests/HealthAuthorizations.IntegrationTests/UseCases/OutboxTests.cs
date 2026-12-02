using System.Diagnostics;
using System.Text.Json.Nodes;
using HealthAuthorizations.Application.Authorizations.ChangeStatus;
using HealthAuthorizations.Application.Authorizations.Update;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Infrastructure.Messaging.Outbox;
using HealthAuthorizations.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.IntegrationTests.UseCases;

/// <summary>Every change stores its events in the outbox, in the same transaction.</summary>
public class OutboxTests(SqlServerFixture fixture) : UseCaseTestBase(fixture)
{
    [Fact]
    public async Task Create_StoresAnAuthorizationCreatedMessage()
    {
        var created = await CreateAsync();

        var message = (await OutboxMessagesAsync()).ShouldHaveSingleItem();
        message.RoutingKey.ShouldBe("authorization.created.v1");
        message.CorrelationId.ShouldBe(CorrelationId);
        message.ProcessedAt.ShouldBeNull();

        var payload = JsonNode.Parse(message.Payload)!;
        payload["id"]!.GetValue<Guid>().ShouldBe(message.Id);
        payload["type"]!.GetValue<string>().ShouldBe("authorization.created");
        payload["version"]!.GetValue<int>().ShouldBe(1);
        payload["source"]!.GetValue<string>().ShouldBe("health-authorizations-api");
        payload["correlationId"]!.GetValue<string>().ShouldBe(CorrelationId);
        payload["data"]!["authorizationId"]!.GetValue<long>().ShouldBe(created.Id);
        payload["data"]!["number"]!.GetValue<string>().ShouldBe(created.Number);
        payload["data"]!["totalInsurerAmount"]!.GetValue<decimal>().ShouldBe(created.TotalInsurerAmount);
    }

    [Fact]
    public async Task Create_StoresTheTraceContextOfTheRequest()
    {
        using var request = new Activity("POST /authorizations").SetIdFormat(ActivityIdFormat.W3C).Start();

        await CreateAsync();

        (await OutboxMessagesAsync()).ShouldHaveSingleItem()
            .TraceParent.ShouldNotBeNull().ShouldStartWith($"00-{request.TraceId}-");
    }

    [Fact]
    public async Task UpdateAndStatusChange_StoreOneMessageEach_InOrder()
    {
        var created = await CreateAsync();
        var updated = await SendAsync(new UpdateAuthorizationCommand(
            created.Id,
            created.Version,
            ActiveAffiliateId,
            ClinicProviderId,
            Yesterday,
            "Diagnóstico corregido",
            null,
            [new Application.Authorizations.Common.AuthorizationServiceInput(LaboratoryId, "Hemograma", 300m)]));
        await SendAsync(new ChangeAuthorizationStatusCommand(
            created.Id, updated.Version, AuthorizationStatus.Inactive, "Registrada por error"));

        var messages = await OutboxMessagesAsync();

        messages.Select(m => m.RoutingKey).ShouldBe(
        [
            "authorization.created.v1",
            "authorization.updated.v1",
            "authorization.status-changed.v1",
        ]);
        var statusChanged = JsonNode.Parse(messages[2].Payload)!["data"]!;
        statusChanged["previousStatus"]!.GetValue<string>().ShouldBe("Active");
        statusChanged["newStatus"]!.GetValue<string>().ShouldBe("Inactive");
        statusChanged["reason"]!.GetValue<string>().ShouldBe("Registrada por error");
    }

    [Fact]
    public async Task RejectedOperations_DoNotStoreMessages()
    {
        var created = await CreateAsync();
        await SendAsync(new ChangeAuthorizationStatusCommand(
            created.Id, created.Version, AuthorizationStatus.Inactive, "Primer cambio"));

        // Outdated version: the change is rolled back and so are its events.
        await Should.ThrowAsync<ConcurrencyConflictException>(() => SendAsync(new ChangeAuthorizationStatusCommand(
            created.Id, created.Version, AuthorizationStatus.Active, "Segundo cambio")));
        await Should.ThrowAsync<DomainException>(() => SendAsync(NewCommand(affiliateId: InactiveAffiliateId)));

        (await OutboxMessagesAsync()).Count.ShouldBe(2);
    }

    [Fact]
    public async Task ConcurrentCreatesWithTheSameKey_StoreASingleMessage()
    {
        var command = NewCommand(idempotencyKey: Guid.NewGuid().ToString());

        // The losers fail on the unique index; their outbox rows go away with the rolled back insert.
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(command)));

        (await OutboxMessagesAsync()).ShouldHaveSingleItem().RoutingKey.ShouldBe("authorization.created.v1");
    }

    private async Task<List<OutboxMessage>> OutboxMessagesAsync()
    {
        await using var db = Fixture.CreateDbContext();
        return await db.Set<OutboxMessage>()
            .Where(m => m.CorrelationId == CorrelationId)
            .OrderBy(m => m.OccurredAt)
            .ToListAsync(Ct);
    }
}
