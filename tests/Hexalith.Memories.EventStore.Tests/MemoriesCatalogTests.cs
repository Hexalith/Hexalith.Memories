using Shouldly;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.Memories.Contracts.V1;
using Hexalith.Memories.EventStore.Routing;
using Hexalith.Memories.EventStore.Domain.Commands;
using Hexalith.Memories.EventStoreExtensions;

namespace Hexalith.Memories.EventStore.Tests;

public class MemoriesCatalogTests
{
#if HEXALITH_DEVELOPMENT_CATALOG_SOURCE
    [Fact]
    public void ExistingEightCommandsRemainInternalWithTheirActualClrIdentities()
    {
        MemoriesCatalogDeclarations.Commands.Count.ShouldBe(8);
        MemoriesCatalogDeclarations.Operations.Count.ShouldBe(8);
        foreach (var operation in MemoriesCatalogDeclarations.Operations)
        {
            operation.Ingress.ShouldBe("internal");
            operation.Digest.ShouldBe(RouteCatalogCodec.ComputeOperationContractDigest(operation));
        }
        MemoriesCatalogDeclarations.Routes.All(r => r.Kind == "command").ShouldBeTrue();
    }
#endif

    [Fact]
    public void DeclarationInventoryKeepsAllEightCommandTypesAndUniqueProcessRoutes()
    {
        Type[] expectedTypes = [typeof(RegisterTenantCommand), typeof(UpdateTenantLifecycleStatusCommand), typeof(AmendTenantGrantCommand),
            typeof(CreateCaseCommand), typeof(DeleteCaseCommand), typeof(RequestAnnotationCommand), typeof(DeleteMemoryUnitCommand),
            typeof(AcceptMemoryUnitIngestionCommand)];
        MemoriesCatalogDeclarations.Commands.Count.ShouldBe(8);
        MemoriesCatalogDeclarations.Routes.Count.ShouldBe(8);
        MemoriesCatalogDeclarations.Routes.Select(route => route.RouteId).Distinct(StringComparer.Ordinal).Count().ShouldBe(8);
        MemoriesCatalogDeclarations.Commands.Select(command => command.Route.Execution!.HandlerType)
            .ShouldBe(expectedTypes.Select(type => type.FullName));
        foreach (var route in MemoriesCatalogDeclarations.Routes)
        {
            route.Kind.ShouldBe("command");
            MemoriesCatalogDeclarations.ReceiverMethods[route.RouteId].ShouldBe("process");
            route.Execution.ShouldNotBeNull().Aliases.ShouldContain(route.MessageType!);
        }
    }

    [Fact]
    public void AdapterEnrollmentRequiresCanonicalHashingFromTheSelectedEventStore()
    {
#if HEXALITH_DEVELOPMENT_CATALOG_SOURCE
        var adapters = MemoriesCatalogAdapters.Create();
        adapters.Count.ShouldBe(8);
        adapters.Select(adapter => adapter.Declaration.Route.Execution!.HandlerType).ShouldBe(
            MemoriesCatalogDeclarations.Commands.Select(command => command.Route.Execution!.HandlerType));

        var ingestAdapter = adapters.Single(
            adapter => adapter.Declaration.Route.Execution!.HandlerType == typeof(AcceptMemoryUnitIngestionCommand).FullName);
        AcceptMemoryUnitIngestionCommand baseCommand = new(
            "tenant-a",
            "case-1",
            "mu-1",
            "ingest-file",
            "tok-1",
            "file:///doc.txt",
            SourceType.File,
            "text/plain",
            "user-1",
            new string('a', 64),
            12,
            "cause-1",
            "corr-1",
            new string('e', 64));
        byte[] payload1 = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(baseCommand, System.Text.Json.JsonSerializerOptions.Web);
        byte[] payload2 = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(baseCommand with { }, System.Text.Json.JsonSerializerOptions.Web);
        byte[] changedMetadataPayload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            baseCommand with { MetadataSha256 = new string('f', 64) },
            System.Text.Json.JsonSerializerOptions.Web);

        var intent1 = ingestAdapter.CreateIntent(new Hexalith.EventStore.DomainService.IdempotencyIntentCommand(
            AcceptMemoryUnitIngestionCommand.CommandType,
            "tenant-a",
            AcceptMemoryUnitIngestionCommand.Domain,
            "mu-1",
            payload1,
            null));
        var intent2 = ingestAdapter.CreateIntent(new Hexalith.EventStore.DomainService.IdempotencyIntentCommand(
            AcceptMemoryUnitIngestionCommand.CommandType,
            "tenant-a",
            AcceptMemoryUnitIngestionCommand.Domain,
            "mu-1",
            payload2,
            null));
        var intentChanged = ingestAdapter.CreateIntent(new Hexalith.EventStore.DomainService.IdempotencyIntentCommand(
            AcceptMemoryUnitIngestionCommand.CommandType,
            "tenant-a",
            AcceptMemoryUnitIngestionCommand.Domain,
            "mu-1",
            changedMetadataPayload,
            null));

        intent1.SemanticPayload.ShouldBe(intent2.SemanticPayload);
        intent1.SemanticPayload.ShouldNotBe(intentChanged.SemanticPayload);
#else
        Should.Throw<NotSupportedException>(() => MemoriesCatalogAdapters.Create())
            .Message.ShouldContain("canonical payload hashing");
#endif
    }
}
