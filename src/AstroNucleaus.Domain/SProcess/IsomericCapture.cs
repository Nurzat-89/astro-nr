namespace AstroNucleaus.Domain.SProcess;

/// <summary>
/// Neutron capture on <paramref name="Target"/> that populates a short-lived isomer of (Z, A+1) with probability
/// <paramref name="IsomerFraction"/>; the rest goes to the ground state.
/// </summary>
/// <remarks>
/// The isomer is assumed to decay much faster than it captures neutrons, so its decay branches (β⁻, EC, or IT to
/// the ground state, which has ΔZ = 0) are applied at once: a capture on the target splits directly into the
/// ground state and the isomer's daughters. Example: ⁸⁴Kr(n,γ)⁸⁵Kr^m (T½ = 4.5 h) → ⁸⁵Rb, bypassing the
/// 10.7-yr branch point ⁸⁵Kr.
/// </remarks>
/// <param name="IsomerDecay">Decay of the isomer (half-life and branches).</param>
/// <param name="Source">Reference for the isomeric fraction.</param>
public sealed record IsomericCapture(Nuclide Target, double IsomerFraction, RadioactiveDecay IsomerDecay, string Source)
{
    /// <summary>The isomer is handled as decaying instantly only if it lives less than this (1 day).</summary>
    public const double MaxIsomerHalfLifeSeconds = 86400;

    /// <summary>Products of one capture on the target, with their probabilities (summing to 1).</summary>
    public IReadOnlyList<(Nuclide Product, double Fraction)> Products()
    {
        var ground = Target with { A = Target.A + 1 };
        var branches = IsomerDecay.Branches.Where(b => b.Fraction > 0 && !b.IsFission).ToList();
        var total = branches.Sum(b => b.Fraction);
        if (total <= 0 || IsomerFraction <= 0)
            return [(ground, 1.0)];

        var products = new Dictionary<Nuclide, double> { [ground] = 1 - IsomerFraction };
        foreach (var branch in branches)
        {
            var daughter = new Nuclide(ground.Z + branch.DeltaZ, ground.A + branch.DeltaA);
            products[daughter] = products.GetValueOrDefault(daughter) + IsomerFraction * branch.Fraction / total;
        }

        return products.Select(p => (p.Key, p.Value)).ToList();
    }
}
