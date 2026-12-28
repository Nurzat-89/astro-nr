using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.LeadCycle;

/// <summary>One nuclide of the closed cycle with two sets of cross sections.</summary>
/// <param name="ClassicalLimit">Limiting fraction with the classical set.</param>
/// <param name="UpdatedLimit">Limiting fraction with the updated set.</param>
public sealed record ClosedCycleRow(
    Nuclide Nuclide, double ClassicalMillibarn, double UpdatedMillibarn, double ClassicalLimit, double UpdatedLimit)
{
    public double Ratio => UpdatedLimit / ClassicalLimit;
}

/// <summary>
/// Reduced four-nuclide cycle ²⁰⁶Pb → ²⁰⁷Pb → ²⁰⁸Pb → ²⁰⁹Bi → ²⁰⁶Pb in which every capture on ²⁰⁹Bi returns to ²⁰⁶Pb.
/// In the limit σN is the same for all members, so Nᵢ/ΣN = (1/σᵢ)/Σ(1/σ).
/// </summary>
public static class ClosedLeadCycle
{
    /// <summary>Classical set and ENDF/B-VII.1 at kT = 30 keV, in mb.</summary>
    private static readonly (Nuclide Nuclide, double Classical, double Updated)[] Sigma =
    [
        (new(82, 206), 9.6, 13.605),
        (new(82, 207), 8.7, 8.268),
        (new(82, 208), 0.50, 0.657),
        (new(83, 209), 12.1, 3.349),
    ];

    public static IReadOnlyList<ClosedCycleRow> Limits()
    {
        var classical = Sigma.Sum(s => 1 / s.Classical);
        var updated = Sigma.Sum(s => 1 / s.Updated);
        return Sigma
            .Select(s => new ClosedCycleRow(s.Nuclide, s.Classical, s.Updated, 1 / s.Classical / classical, 1 / s.Updated / updated))
            .ToList();
    }
}
