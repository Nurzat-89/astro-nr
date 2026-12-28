namespace AstroNucleaus.Domain.SProcess;

/// <summary>
/// Temperature- and density-dependent decay rate of one channel (β⁻, β⁺/EC) in a stellar plasma,
/// tabulated on a T8 grid for one or more electron densities (Takahashi &amp; Yokoi 1987).
/// </summary>
public sealed class StellarDecayChannel
{
    private readonly double[] _t8;
    private readonly double[] _logNe;
    private readonly double[][] _logRate; // [density][temperature], log10 of the rate in 1/s

    /// <param name="electronDensities">n_e (cm⁻³) of each row of <paramref name="rates"/>; empty if the rate does not depend on density (one row).</param>
    /// <param name="rates">Rates in 1/s, one row per electron density, one column per <paramref name="t8"/> point.</param>
    public StellarDecayChannel(Nuclide parent, Nuclide daughter, IReadOnlyList<double> t8, IReadOnlyList<double> electronDensities, IReadOnlyList<IReadOnlyList<double>> rates)
    {
        if (t8.Count < 2 || t8.Zip(t8.Skip(1)).Any(p => p.Second <= p.First))
            throw new ArgumentException("The temperature grid needs at least two increasing points.", nameof(t8));
        if (rates.Count != Math.Max(1, electronDensities.Count) || rates.Any(r => r.Count != t8.Count))
            throw new ArgumentException("The rate table does not match the grid.", nameof(rates));

        Parent = parent;
        Daughter = daughter;
        _t8 = [.. t8];
        _logNe = [.. electronDensities.Select(Math.Log10)];
        _logRate = [.. rates.Select(row => row.Select(r => Math.Log10(Math.Max(r, 1e-300))).ToArray())];
    }

    public Nuclide Parent { get; }

    public Nuclide Daughter { get; }

    /// <summary>
    /// Rate in 1/s at <paramref name="t8"/> (10⁸ K) and electron density <paramref name="electronDensity"/> (cm⁻³),
    /// interpolated linearly in T8 and log n_e, and logarithmically in the rate; clamped to the table.
    /// </summary>
    public double Rate(double t8, double electronDensity)
    {
        if (_logNe.Length == 0)
            return Math.Pow(10, Interpolate(_t8, _logRate[0], t8));

        var x = Math.Log10(Math.Max(electronDensity, 1));
        var column = _logRate.Select(row => Interpolate(_t8, row, t8)).ToArray();
        return Math.Pow(10, Interpolate(_logNe, column, x));
    }

    private static double Interpolate(double[] xs, double[] ys, double x)
    {
        if (xs.Length == 1 || x <= xs[0])
            return ys[0];
        if (x >= xs[^1])
            return ys[^1];

        var i = 1;
        while (xs[i] < x)
            i++;
        var f = (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
        return ys[i - 1] + f * (ys[i] - ys[i - 1]);
    }
}
