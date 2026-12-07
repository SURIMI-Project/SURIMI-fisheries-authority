using SURIMI.Datamodel;

namespace SURIMI_fisheries_authority.Models
{
    public readonly record struct BiomassGridTotal(Species Species, double Biomass);

    public readonly record struct CatchDispositionGridTotal(Species Species, double RemovedBiomass);
}
