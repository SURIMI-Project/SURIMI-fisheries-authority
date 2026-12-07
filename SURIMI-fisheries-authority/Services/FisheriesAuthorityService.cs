using Grpc.Core;
using Grpc.Surimi;
using SURIMI.Common.gRPC;
using SURIMI.Common.gRPC.Services;
using SURIMI_fisheries_authority.Models;

namespace SURIMI_fisheries_authority.Services
{
    public class FisheriesAuthorityService : Grpc.Surimi.FisheriesAuthorityService.FisheriesAuthorityServiceBase
    {
        private readonly ILogger<FisheriesAuthorityService> m_logger;
        private readonly SimulationScopeManager m_simulationScopeManager;
        private readonly string _version;

        public FisheriesAuthorityService(ILogger<FisheriesAuthorityService> logger, ProtocolVersionService protocolVersionService, SimulationScopeManager simulationScopeManager)
        {
            m_logger = logger;
            m_simulationScopeManager = simulationScopeManager;
            _version = protocolVersionService.LoadVersion();
        }

        /// <summary>
        /// Initializes a simulation with the given scenario name and simulation contract. Creates a new simulation scope for the specified simulation ID and calls the InitialiseSimulationAsync method of the quota calculation service.
        /// </summary>
        public override async Task<InitialiseSimulationResponse> InitialiseSimulation(InitialiseSimulationRequest request, ServerCallContext context)
        {
            GrpcValidation.ArgumentNotNullOrEmpty(request.ScenarioName);

            m_logger.LogInformation("Initializing simulation {SimulationId}, with scenario {ScenarioName}...", request.SimulationId, request.ScenarioName);

            try
            {
                var surimiContract = GetSurimiContract(request.Simulation);
                var quotaCalculationService = m_simulationScopeManager.CreateSimulationScope(request.SimulationId);
                try
                {
                    await quotaCalculationService.InitialiseSimulationAsync(request.SimulationId, request.ScenarioName, surimiContract, context.CancellationToken, request.IsMseRun);
                }
                catch
                {
                    m_simulationScopeManager.RemoveSimulationScope(request.SimulationId);
                    throw;
                }

                return new InitialiseSimulationResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during InitialiseSimulation for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Finalizes a simulation by calling the FinaliseSimulationAsync method of the quota calculation service for the specified simulation ID. Removes the simulation scope after finalization.
        /// </summary>
        public override async Task<FinaliseSimulationResponse> FinaliseSimulation(FinaliseSimulationRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Finalizing simulation {SimulationId}", request.SimulationId);

            try
            {
                var quotaCalculationService = m_simulationScopeManager.GetService(request.SimulationId);
                try
                {
                    await quotaCalculationService.FinaliseSimulationAsync(context.CancellationToken);
                }
                finally
                {
                    m_simulationScopeManager.RemoveSimulationScope(request.SimulationId);
                }
                return new FinaliseSimulationResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during FinaliseSimulation for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Cancels a simulation by calling the CancelSimulationAsync method of the quota calculation service for the specified simulation ID. Removes the simulation scope after cancellation.
        /// </summary>
        public override async Task<CancelSimulationResponse> CancelSimulation(CancelSimulationRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Cancel simulation {SimulationId}", request.SimulationId);

            try
            {
                var quotaCalculationService = m_simulationScopeManager.GetService(request.SimulationId);
                try
                {
                    await quotaCalculationService.CancelSimulationAsync(context.CancellationToken);
                }
                finally
                {
                    m_simulationScopeManager.RemoveSimulationScope(request.SimulationId);
                }
                return new CancelSimulationResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during CancelSimulation for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Updates the biomass data for a simulation by calling the UpdateBiomassAsync method of the quota calculation service for the specified simulation ID. 
        /// </summary>
        public override async Task<UpdateBiomassResponse> UpdateBiomass(UpdateBiomassRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Received UpdateBiomass request for simulation {SimulationId}", request.SimulationId);
            GrpcValidation.ArgumentNotNullOrEmpty(request.SimulationId);

            try
            {
                var biomassTotals = GetBiomassTotals(request.BiomassSummary, context.CancellationToken);
                await m_simulationScopeManager.GetService(request.SimulationId).UpdateBiomassAsync(request.DateTime.ToDateTime(), biomassTotals, context.CancellationToken);
                return new UpdateBiomassResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during UpdateBiomass for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Updates the catch disposition data for a simulation by calling the UpdateCatchDispositionAsync method of the quota calculation service for the specified simulation ID.
        /// </summary>
        public override async Task<UpdateCatchDispositionResponse> UpdateCatchDisposition(UpdateCatchDispositionRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Received UpdateCatchDisposition request for simulation {SimulationId}", request.SimulationId);
            GrpcValidation.ArgumentNotNullOrEmpty(request.SimulationId);

            try
            {
                var catchTotals = GetCatchDispositionTotals(request.CatchDispositionSummary, context.CancellationToken);
                await m_simulationScopeManager.GetService(request.SimulationId).UpdateCatchDispositionAsync(request.StartDateTime.ToDateTime(), request.EndDateTime.ToDateTime(), catchTotals, context.CancellationToken);

                return new UpdateCatchDispositionResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during UpdateCatchDisposition for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Creates regulations for a simulation by calling the CreateRegulationsAsync method of the quota calculation service for the specified simulation ID. 
        /// </summary>
        public override async Task<CreateRegulationsResponse> CreateRegulations(CreateRegulationsRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Received CreateRegulations request for simulation {SimulationId}", request.SimulationId);
            GrpcValidation.ArgumentNotNullOrEmpty(request.SimulationId);

            try
            {
                var regulationDefinitionsSummary = GetRegulationDefinitionsSummary(request.RegulationsSummary);
                await m_simulationScopeManager.GetService(request.SimulationId).CreateRegulationsAsync(regulationDefinitionsSummary, context.CancellationToken);
                return new CreateRegulationsResponse() { SimulationId = request.SimulationId };
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during CreateRegulations for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Calculates and returns the quotas (TAC) for a simulation by calling the GetRegulationsAsync method of the quota calculation service for the specified simulation ID.
        /// </summary>
        public override async Task<GetRegulationsResponse> GetRegulations(GetRegulationsRequest request, ServerCallContext context)
        {
            m_logger.LogInformation("Received GetRegulations request for simulation {SimulationId}", request.SimulationId);
            GrpcValidation.ArgumentNotNullOrEmpty(request.SimulationId);

            try
            {
                var regulationsSummary = await m_simulationScopeManager.GetService(request.SimulationId).GetRegulationsAsync(request.StartDateTime.ToDateTime(), request.EndDateTime.ToDateTime(), context.CancellationToken);

                var response = new GetRegulationsResponse
                {
                    SimulationId = request.SimulationId,
                    StartDateTime = request.StartDateTime,
                    EndDateTime = request.EndDateTime,
                    RegulationsSummary = new RegulationsSummary
                    {
                        TotalAllowableCatches =
                        {
                            regulationsSummary.TotalAllowableCatches.Select(tac => new TotalAllowableCatch
                            {
                                Species = new Species
                                {
                                    SpeciesCode = tac.Species.SpeciesCode,
                                    LifeStage = tac.Species.LifeStage
                                },
                                FleetSegment = new FleetSegment
                                {
                                    GearCode = tac.FleetSegment.GearCode,
                                    CountryCode = tac.FleetSegment.CountryCode
                                },
                                Catch = tac.Catch
                            })
                        }
                    }
                };
                return response;
            }
            catch (Exception ex)
            {
                m_logger.LogError(ex, "Error during GetRegulations for simulation {SimulationId}", request.SimulationId);
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        /// <summary>
        /// Returns the protocol version of the service.
        /// </summary>
        public override Task<GetProtocolVersionResponse> GetProtocolVersion(GetProtocolVersionRequest request, ServerCallContext context)
        {
            return Task.FromResult(new GetProtocolVersionResponse() { ProtocolVersion = _version });
        }

        /// <summary>
        /// Lazily converts protobuf biomass grids to per-grid totals without copying their cells.
        /// </summary>
        /// <param name="biomassSummary">The incoming protobuf biomass summary.</param>
        /// <param name="cancellationToken">A token checked before processing each grid.</param>
        /// <returns>One biomass total per input grid, preserving grid order.</returns>
        private static IEnumerable<BiomassGridTotal> GetBiomassTotals(BiomassSummary biomassSummary, CancellationToken cancellationToken)
        {
            foreach (var grid in biomassSummary.BiomassGrids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new BiomassGridTotal(GetSpecies(grid.Species), grid.BiomassCells.Sum(cell => cell.Biomass));
            }
        }

        /// <summary>
        /// Lazily converts protobuf catch-disposition grids to per-grid removed-biomass totals without copying their cells.
        /// </summary>
        /// <param name="catchDispositionSummary">The incoming protobuf catch-disposition summary.</param>
        /// <param name="cancellationToken">A token checked before processing each grid.</param>
        /// <returns>One removed-biomass total per input grid, preserving grid order.</returns>
        /// <remarks>Each total is gross catch minus live discards; dead discards remain part of the removal.</remarks>
        private static IEnumerable<CatchDispositionGridTotal> GetCatchDispositionTotals(CatchDispositionSummary catchDispositionSummary, CancellationToken cancellationToken)
        {
            foreach (var grid in catchDispositionSummary.DispositionGrids)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Live discards survive; dead discards remain part of the removal.
                var removedBiomass = grid.DispositionCells.Sum(cell => cell.GrossCatch - cell.LiveDiscards);
                yield return new CatchDispositionGridTotal(GetSpecies(grid.Species), removedBiomass);
            }
        }

        /// <summary>
        /// Mapping method from gRPC Surimi RegulationDefinitionsSummary to SURIMI Datamodel RegulationDefinitionsSummary
        /// </summary>
        /// <param name="regulationDefinitionsSummary"></param>
        /// <returns></returns>
        private static SURIMI.Datamodel.RegulationDefinitionsSummary GetRegulationDefinitionsSummary(RegulationDefinitionsSummary? regulationDefinitionsSummary)
        {
            return new SURIMI.Datamodel.RegulationDefinitionsSummary
            {
                TargetFishingMortalities = regulationDefinitionsSummary?.TargetFishingMortalities?
                    .Select(tfm => new SURIMI.Datamodel.TargetFishingMortality
                    {
                        Species = GetSpecies(tfm.Species),
                        BiomassLimit = tfm.BiomassLimit,
                        BiomassBase = tfm.BiomassBase,
                        FMax = tfm.FMax
                    })
                    .ToList() ?? new List<SURIMI.Datamodel.TargetFishingMortality>()    // if no TargetFishingMortalities are provided, return an empty list
            };
        }

        /// <summary>
        /// Mapping method from gRPC Surimi Species to SURIMI Datamodel Species
        /// </summary>
        /// <param name="species"></param>
        /// <returns></returns>
        private static SURIMI.Datamodel.Species GetSpecies(Species species)
        {
            return new SURIMI.Datamodel.Species
            {
                SpeciesCode = species.SpeciesCode,
                LengthClass = species.LengthClass ?? string.Empty,
                Age = species.Age ?? string.Empty,
                LifeStage = species.LifeStage ?? string.Empty
            };
        }

        /// <summary>
        /// Mapping method from gRPC Surimi FleetSegment to SURIMI Datamodel FleetSegment
        /// </summary>
        /// <param name="fleetSegment"></param>
        /// <returns></returns>
        private static SURIMI.Datamodel.FleetSegment GetFleetSegment(FleetSegment fleetSegment)
        {
            return new SURIMI.Datamodel.FleetSegment
            {
                GearCode = fleetSegment.GearCode,
                VesselLengthClass = fleetSegment.VesselLengthClass,
                Scale = fleetSegment.Scale,
                CountryCode = fleetSegment.CountryCode
            };
        }

        /// <summary>
        /// Mapping method from gRPC Surimi Simulation to SURIMI Datamodel SurimiContract
        /// </summary>
        /// <param name="simulation"></param>
        /// <returns></returns>
        private SURIMI.Datamodel.SurimiContract GetSurimiContract(Grpc.Surimi.Simulation simulation)
        {
            return new SURIMI.Datamodel.SurimiContract
            {
                Simulation = new SURIMI.Datamodel.Simulation()
                {
                    CaseStudyName = simulation.CaseStudyName,
                    StartDateTime = simulation.StartDateTime.ToDateTime(),
                    MaximumEndDateTime = simulation.MaximumEndDateTime.ToDateTime(),
                    TimeStep = simulation.TimeStep,
                    Geography = new SURIMI.Datamodel.Geography()
                    {
                        Crs = new SURIMI.Datamodel.CoordinateReferenceSystem()
                        {
                            Authority = simulation.Geography.Crs.Authority,
                            Code = simulation.Geography.Crs.Code,
                            Name = simulation.Geography.Crs.Name
                        },
                        RasterCellOrigin = Enum.Parse<SURIMI.Datamodel.RasterCellOrigin>(simulation.Geography.RasterCellOrigin.ToString()),
                        Xres = simulation.Geography.Xres,
                        Yres = simulation.Geography.Yres,
                        Ncol = simulation.Geography.Ncol,
                        Nrow = simulation.Geography.Nrow,
                        Xmin = simulation.Geography.Xmin,
                        Xmax = simulation.Geography.Xmax,
                        Ymin = simulation.Geography.Ymin,
                        Ymax = simulation.Geography.Ymax
                    }
                },
                Standards = new SURIMI.Datamodel.Standards()
                {
                    CurrencyCode = simulation.Standards.CurrencyCode,
                    CountryCode = simulation.Standards.CountryCode,
                    //CategoryCode = surimiContract.Standards?.CategoryCode ?? string.Empty,        TODO
                    DateAndTime = simulation.Standards.DateAndTime,
                    GearCode = simulation.Standards.GearCode,
                    LifeStage = simulation.Standards.LifeStage,
                    MarketCode = simulation.Standards.MarketCode,
                    SpeciesCode = simulation.Standards.SpeciesCode,
                    Measurements = new SURIMI.Datamodel.Measurement()
                    {
                        System = simulation.Standards.Measurements.System,
                        Units = simulation.Standards.Measurements.Units
                            .Select(u => new SURIMI.Datamodel.UnitType
                            {
                                Quantity = u.Quantity ?? string.Empty,
                                Unit = u.Unit_ ?? string.Empty, // Unit_ because 'unit' may be reserved in proto
                            })
                            .ToList()
                    }
                },
                Items = new SURIMI.Datamodel.Items()
                {
                    Species = simulation.Items.Species
                        .Select(s => new SURIMI.Datamodel.Species
                        {
                            SpeciesCode = s.SpeciesCode,
                            LengthClass = s.LengthClass,
                            Age = s.Age,
                            LifeStage = s.LifeStage
                        })
                        .ToList(),
                    FleetSegments = simulation.Items.FleetSegments
                        .Select(f => new SURIMI.Datamodel.FleetSegment
                        {
                            GearCode = f.GearCode,
                            VesselLengthClass = f.VesselLengthClass,
                            Scale = f.Scale,
                            CountryCode = f.CountryCode,
                        })
                        .ToList(),
                    Currencies = simulation.Items.Currencies
                        .Select(c => new SURIMI.Datamodel.Currency
                        {
                            CurrencyCode = c.CurrencyCode
                        })
                        .ToList(),
                    Markets = simulation.Items.Markets
                        .Select(c => new SURIMI.Datamodel.Market
                        {
                            MarketCode = c.MarketCode,
                        })
                        .ToList(),
                    PriceCategories = simulation.Items.PriceCategories
                        .Select(c => new SURIMI.Datamodel.PriceCategory
                        {
                            CategoryCode = c.CategoryCode,
                        })
                        .ToList(),
                    ClimateScenarios = simulation.Items.ClimateScenarios
                        .Select(c => new SURIMI.Datamodel.ClimateScenario
                        {
                            ClimateScenarioCode = c.ClimateScenarioCode,
                        })
                        .ToList()
                }
            };
        }
    }
}
