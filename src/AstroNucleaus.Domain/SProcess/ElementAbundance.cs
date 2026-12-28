namespace AstroNucleaus.Domain.SProcess;

/// <summary>Abundance of one element: the sum over its isotopes in a calculation.</summary>
/// <param name="DecayedRelativeToInitialFe56">Σ Y/Y₀(⁵⁶Fe) after the decay of short-lived nuclei.</param>
public sealed record ElementAbundance(
    int Z,
    string Symbol,
    int Isotopes,
    double InitialMassFraction,
    double FinalMassFraction,
    double DecayedMassFraction,
    double DecayedRelativeToInitialFe56)
{
    /// <summary>Decayed over initial mass fraction; infinite for elements not present initially.</summary>
    public double ProductionFactor => InitialMassFraction > 0 ? DecayedMassFraction / InitialMassFraction : double.PositiveInfinity;

    /// <summary>Sums the isotopes of each element (only nuclides with a non-zero abundance count as isotopes).</summary>
    public static IReadOnlyList<ElementAbundance> FromNuclides(IEnumerable<NuclideAbundance> abundances) =>
        abundances
            .GroupBy(a => a.Nuclide.Z)
            .OrderBy(g => g.Key)
            .Select(g => new ElementAbundance(
                g.Key,
                g.First().Nuclide.Symbol,
                g.Count(a => a.InitialMassFraction > 0 || a.FinalMassFraction > 0 || a.DecayedMassFraction > 0),
                g.Sum(a => a.InitialMassFraction),
                g.Sum(a => a.FinalMassFraction),
                g.Sum(a => a.DecayedMassFraction),
                g.Sum(a => a.DecayedRelativeToInitialFe56)))
            .Where(e => e.Isotopes > 0)
            .ToList();

    /// <summary>
    /// Sums values on any scale that is linear in the abundance (Y, X, or either normalised to one nuclide) per element.
    /// </summary>
    /// <param name="requireComplete">
    /// Keep an element only if every isotope carrying at least 1 % of its solar mass is present: a dataset that lists
    /// only some isotopes would otherwise give a too-small element abundance.
    /// </param>
    public static IReadOnlyList<(int Z, double Value)> Sum(IEnumerable<(Nuclide Nuclide, double Value)> points, bool requireComplete)
    {
        // A value of 0 counts as "isotope given, contributes nothing" (e.g. the s part of an r-only isotope).
        var byZ = points.Where(p => p.Value >= 0 && double.IsFinite(p.Value)).GroupBy(p => p.Nuclide.Z);
        var result = new List<(int, double)>();
        foreach (var element in byZ.OrderBy(g => g.Key))
        {
            if (requireComplete)
            {
                var present = element.Select(p => p.Nuclide.A).ToHashSet();
                var solar = SolarComposition.All.Where(s => s.Nuclide.Z == element.Key).ToList();
                var total = solar.Sum(s => s.MassFraction);
                if (solar.Any(s => s.MassFraction >= 0.01 * total && !present.Contains(s.Nuclide.A)))
                    continue;
            }

            var sum = element.Sum(p => p.Value);
            if (sum > 0)
                result.Add((element.Key, sum));
        }

        return result;
    }
}
