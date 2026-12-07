using FluentAssertions;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Surimi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SURIMI.Common.gRPC.Services;
using SURIMI_fisheries_authority.Models;
using SURIMI_fisheries_authority.Services;
using FisheriesAuthorityService = SURIMI_fisheries_authority.Services.FisheriesAuthorityService;

namespace SURIMI_fisheries_authority.Tests
{
    public class FisheriesAuthorityServiceTests
    {
        private const string SimulationId = "test-simulation";

        private sealed class TestServerCallContext(CancellationToken cancellationToken = default) : ServerCallContext
        {
            protected override string MethodCore => "test-method";
            protected override string HostCore => "test-host";
            protected override string PeerCore => "test-peer";
            protected override DateTime DeadlineCore => DateTime.MaxValue;
            protected override Metadata RequestHeadersCore => new();
            protected override CancellationToken CancellationTokenCore => cancellationToken;
            protected override Metadata ResponseTrailersCore => new();
            protected override Status StatusCore { get; set; }
            protected override WriteOptions? WriteOptionsCore { get; set; }
            protected override AuthContext AuthContextCore => new(null, new Dictionary<string, List<AuthProperty>>());
            protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) => throw new NotImplementedException();
            protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
        }

        private static (FisheriesAuthorityService Service, Mock<IQuotaCalculationService> QuotaCalculationService) CreateServiceWithMocks()
        {
            var quotaCalculationService = new Mock<IQuotaCalculationService>();

            var serviceProvider = new Mock<IServiceProvider>();
            serviceProvider
                .Setup(sp => sp.GetService(typeof(IQuotaCalculationService)))
                .Returns(quotaCalculationService.Object);

            var serviceScope = new Mock<IServiceScope>();
            serviceScope.Setup(s => s.ServiceProvider).Returns(serviceProvider.Object);

            var serviceScopeFactory = new Mock<IServiceScopeFactory>();
            serviceScopeFactory.Setup(f => f.CreateScope()).Returns(serviceScope.Object);

            var simulationScopeManager = new SimulationScopeManager(serviceScopeFactory.Object);
            simulationScopeManager.CreateSimulationScope(SimulationId);

            var service = new FisheriesAuthorityService(
                NullLogger<FisheriesAuthorityService>.Instance,
                new ProtocolVersionService(),
                simulationScopeManager);

            return (service, quotaCalculationService);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(100_000)]
        public void UpdateCatchDisposition_ReducesGridsWithoutAllocatingPerCell(int cellCount)
        {
            // Arrange
            var (service, quotaCalculationService) = CreateServiceWithMocks();
            using var cancellation = new CancellationTokenSource();
            var context = new TestServerCallContext(cancellation.Token);
            var start = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var end = start.AddMonths(1);
            var grid = new DispositionGrid
            {
                Species = new Species { SpeciesCode = "PIL", LifeStage = "adult" },
                FleetSegment = new FleetSegment { GearCode = "ART", CountryCode = "ESP" }
            };
            for (var i = 0; i < cellCount; i++)
            {
                grid.DispositionCells.Add(new DispositionCell { GrossCatch = 10, LiveDiscards = 3, DeadDiscards = 2 });
            }
            var precisionGrid = new DispositionGrid { Species = grid.Species.Clone(), FleetSegment = grid.FleetSegment.Clone() };
            precisionGrid.DispositionCells.Add(new DispositionCell { GrossCatch = 1e16, LiveDiscards = 1e16 });
            precisionGrid.DispositionCells.Add(new DispositionCell { GrossCatch = 1 });
            var request = new UpdateCatchDispositionRequest
            {
                SimulationId = SimulationId,
                StartDateTime = Timestamp.FromDateTime(start),
                EndDateTime = Timestamp.FromDateTime(end),
                CatchDispositionSummary = new CatchDispositionSummary
                {
                    DispositionGrids = { grid, new DispositionGrid { Species = grid.Species.Clone() }, precisionGrid }
                }
            };
            CatchDispositionGridTotal[] totals = [];
            quotaCalculationService
                .Setup(qcs => qcs.UpdateCatchDispositionAsync(start, end, It.IsAny<IEnumerable<CatchDispositionGridTotal>>(), cancellation.Token))
                .Callback<DateTime, DateTime, IEnumerable<CatchDispositionGridTotal>, CancellationToken>((_, _, values, _) => totals = values.ToArray())
                .Returns(Task.CompletedTask);
            service.UpdateCatchDisposition(request, context).GetAwaiter().GetResult();

            // Act
            var before = GC.GetAllocatedBytesForCurrentThread();
            var response = service.UpdateCatchDisposition(request, context).GetAwaiter().GetResult();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            // Assert
            response.SimulationId.Should().Be(SimulationId);
            totals.Select(total => total.RemovedBiomass).Should().Equal(7.0 * cellCount, 0.0, 1.0);
            totals.Should().OnlyContain(total => total.Species.SpeciesCode == "PIL" && total.Species.LifeStage == "adult");
            allocated.Should().BeLessThan(64 * 1024, "conversion must not allocate a second cell graph");
            quotaCalculationService.Verify(qcs => qcs.UpdateCatchDispositionAsync(start, end, It.IsAny<IEnumerable<CatchDispositionGridTotal>>(), cancellation.Token), Times.Exactly(2));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(100_000)]
        public void UpdateBiomass_ReducesGridsWithoutAllocatingPerCell(int cellCount)
        {
            // Arrange
            var (service, quotaCalculationService) = CreateServiceWithMocks();
            using var cancellation = new CancellationTokenSource();
            var context = new TestServerCallContext(cancellation.Token);
            var date = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var grid = new BiomassGrid { Species = new Species { SpeciesCode = "PIL", LifeStage = "adult" } };
            for (var i = 0; i < cellCount; i++)
            {
                grid.BiomassCells.Add(new BiomassCell { Biomass = 1.25 });
            }
            var duplicate = new BiomassGrid { Species = grid.Species.Clone() };
            duplicate.BiomassCells.Add(new BiomassCell { Biomass = 7 });
            var request = new UpdateBiomassRequest
            {
                SimulationId = SimulationId,
                DateTime = Timestamp.FromDateTime(date),
                BiomassSummary = new BiomassSummary
                {
                    BiomassGrids = { grid, new BiomassGrid { Species = grid.Species.Clone() }, duplicate }
                }
            };
            BiomassGridTotal[] totals = [];
            quotaCalculationService
                .Setup(qcs => qcs.UpdateBiomassAsync(date, It.IsAny<IEnumerable<BiomassGridTotal>>(), cancellation.Token))
                .Callback<DateTime, IEnumerable<BiomassGridTotal>, CancellationToken>((_, values, _) => totals = values.ToArray())
                .Returns(Task.CompletedTask);
            service.UpdateBiomass(request, context).GetAwaiter().GetResult();

            // Act
            var before = GC.GetAllocatedBytesForCurrentThread();
            var response = service.UpdateBiomass(request, context).GetAwaiter().GetResult();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            // Assert
            response.SimulationId.Should().Be(SimulationId);
            totals.Select(total => total.Biomass).Should().Equal(1.25 * cellCount, 0.0, 7.0);
            totals.Should().OnlyContain(total => total.Species.SpeciesCode == "PIL" && total.Species.LifeStage == "adult");
            allocated.Should().BeLessThan(64 * 1024, "conversion must not allocate a second cell graph");
            quotaCalculationService.Verify(qcs => qcs.UpdateBiomassAsync(date, It.IsAny<IEnumerable<BiomassGridTotal>>(), cancellation.Token), Times.Exactly(2));
        }

        [Fact]
        public async Task CreateRegulations_CreatesEmptyTargetFishingMortalitiesWhenRegulationsSummaryIsNull()
        {
            // Arrange
            var (service, quotaCalculationService) = CreateServiceWithMocks();
            SURIMI.Datamodel.RegulationDefinitionsSummary? capturedSummary = null;
            quotaCalculationService
                .Setup(qcs => qcs.CreateRegulationsAsync(It.IsAny<SURIMI.Datamodel.RegulationDefinitionsSummary>(), It.IsAny<CancellationToken>()))
                .Callback<SURIMI.Datamodel.RegulationDefinitionsSummary, CancellationToken>((summary, _) => capturedSummary = summary)
                .Returns(Task.CompletedTask);
            var request = new CreateRegulationsRequest { SimulationId = SimulationId };

            // Act
            var response = await service.CreateRegulations(request, new TestServerCallContext());

            // Assert
            response.SimulationId.Should().Be(SimulationId);
            capturedSummary.Should().NotBeNull();
            capturedSummary!.TargetFishingMortalities.Should().NotBeNull();
            capturedSummary.TargetFishingMortalities.Should().BeEmpty();
        }
    }
}
