using SURIMI.Datamodel;
using SURIMI_fisheries_authority.Models;

namespace SURIMI_fisheries_authority.Services
{
    public interface IQuotaCalculationService
    {
        Task InitialiseSimulationAsync(string simulationId, string scenarioName, SurimiContract surimiContract, CancellationToken cancellationToken, bool isMseRun);
        Task FinaliseSimulationAsync(CancellationToken cancellationToken);
        Task CancelSimulationAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Updates each species' biomass from totals that have already been summed across the cells in a grid.
        /// </summary>
        /// <param name="dateTime">The date associated with the biomass update.</param>
        /// <param name="biomassTotals">One biomass total per grid, including its species and life stage. If multiple grids map to the same group, the last total sets its biomass.</param>
        /// <param name="cancellationToken">A token used to cancel processing between grid totals.</param>
        /// <returns>A task that represents the update operation.</returns>
        /// <exception cref="InvalidOperationException">The simulation has not been initialised.</exception>
        Task UpdateBiomassAsync(DateTime dateTime, IEnumerable<BiomassGridTotal> biomassTotals, CancellationToken cancellationToken);

        /// <summary>
        /// Updates catch-removal and fishing-mortality data from per-grid removed-biomass totals.
        /// </summary>
        /// <param name="startDateTime">The start date of the catch reporting period.</param>
        /// <param name="endDateTime">The end date of the catch reporting period.</param>
        /// <param name="catchTotals">One removed-biomass total per grid, including its species and life stage. Totals represent gross catch minus live discards; dead discards remain part of the removal.</param>
        /// <param name="cancellationToken">A token used to cancel processing between grid totals.</param>
        /// <returns>A task that represents the update operation.</returns>
        /// <exception cref="InvalidOperationException">The simulation has not been initialised.</exception>
        Task UpdateCatchDispositionAsync(DateTime startDateTime, DateTime endDateTime, IEnumerable<CatchDispositionGridTotal> catchTotals, CancellationToken cancellationToken);

        Task CreateRegulationsAsync(RegulationDefinitionsSummary regulationDefinitionsSummary, CancellationToken cancellationToken);
        Task<RegulationsSummary> GetRegulationsAsync(DateTime startDateTime, DateTime endDateTime, CancellationToken cancellationToken);
    }
}
