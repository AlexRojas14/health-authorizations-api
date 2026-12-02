using HealthAuthorizations.Application.IntegrationEvents;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.UnitTests.Application;

public class IntegrationEventMapperTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Created_MapsToVersion1Contract()
    {
        var domainEvent = new AuthorizationCreated(7, "AUT-2026-00000007", 1, 5, 3, 100m, 70m, 30m, Now);

        var envelope = IntegrationEventMapper.Map(domainEvent, "corr-1").ShouldNotBeNull();

        envelope.Id.ShouldBe(domainEvent.EventId);
        envelope.Type.ShouldBe("authorization.created");
        envelope.Version.ShouldBe(1);
        envelope.RoutingKey.ShouldBe("authorization.created.v1");
        envelope.OccurredAt.ShouldBe(Now);
        envelope.Source.ShouldBe(IntegrationEventEnvelope.SourceName);
        envelope.CorrelationId.ShouldBe("corr-1");
        envelope.Data.ShouldBe(new AuthorizationCreatedV1(7, "AUT-2026-00000007", 1, 5, 3, 100m, 70m, 30m));
    }

    [Fact]
    public void Updated_MapsToVersion1Contract()
    {
        var envelope = IntegrationEventMapper.Map(
            new AuthorizationUpdated(7, "AUT-2026-00000007", 200m, 140m, 60m, Now), null).ShouldNotBeNull();

        envelope.RoutingKey.ShouldBe("authorization.updated.v1");
        envelope.CorrelationId.ShouldBeNull();
        envelope.Data.ShouldBe(new AuthorizationUpdatedV1(7, "AUT-2026-00000007", 200m, 140m, 60m));
    }

    [Fact]
    public void StatusChanged_ExposesStatusesAsText()
    {
        var envelope = IntegrationEventMapper.Map(
            new AuthorizationStatusChanged(
                7, "AUT-2026-00000007", AuthorizationStatus.Active, AuthorizationStatus.Inactive, "Error", Now),
            null).ShouldNotBeNull();

        envelope.RoutingKey.ShouldBe("authorization.status-changed.v1");
        envelope.Data.ShouldBe(new AuthorizationStatusChangedV1(7, "AUT-2026-00000007", "Active", "Inactive", "Error"));
    }

    [Fact]
    public void EventsWithoutAPublicContract_AreNotPublished() =>
        IntegrationEventMapper.Map(new InternalEvent(Now), null).ShouldBeNull();

    private sealed record InternalEvent(DateTimeOffset OccurredAt) : DomainEvent(OccurredAt);
}
