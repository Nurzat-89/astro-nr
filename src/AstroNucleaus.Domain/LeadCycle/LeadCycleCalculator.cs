using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.LeadCycle;

/// <summary>Constant irradiation of pure ²⁰⁶Pb at kT = 30 keV.</summary>
public sealed record LeadCycleParameters
{
    /// <summary>Neutron flux φ = n_n·v_T in cm⁻² s⁻¹.</summary>
    public required double Flux { get; init; }

    /// <summary>Exposure at the end of the run in mb⁻¹ (one turn of the cycle takes about 2 mb⁻¹).</summary>
    public double FinalExposure { get; init; } = 30;

    public LeadCycleCrossSections CrossSections { get; init; } = LeadCycleCrossSections.Eaf2010;

    /// <summary>Output times, spaced logarithmically.</summary>
    public int TimePoints { get; init; } = 240;

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!(Flux is >= 1e10 and <= 1e30))
            errors.Add("Neutron flux must be between 1e10 and 1e30 cm⁻² s⁻¹.");
        if (!(FinalExposure is >= 0.01 and <= 1000))
            errors.Add("Final exposure must be between 0.01 and 1000 mb⁻¹.");
        if (!(TimePoints is >= 20 and <= 5000))
            errors.Add("The number of time points must be between 20 and 5000.");
        return errors;
    }
}

/// <summary>
/// Abundances relative to the initial ²⁰⁶Pb. The reference moment is that of the largest ²¹⁰Po abundance.
/// </summary>
/// <param name="Abundances">One row per time; index i ↔ <see cref="Nuclides"/>[i].</param>
/// <param name="Leakage">Fraction that left the network through its truncation, per time.</param>
public sealed record LeadCycleResult(
    LeadCycleParameters Parameters,
    IReadOnlyList<LeadCycleNuclide> Nuclides,
    IReadOnlyList<double> TimesSeconds,
    IReadOnlyList<double[]> Abundances,
    IReadOnlyList<double> Leakage,
    int ReferenceIndex)
{
    public double ReferenceTimeSeconds => TimesSeconds[ReferenceIndex];

    public double Exposure(int k) => TimesSeconds[k] * Parameters.Flux * LeadCycleCalculator.Cm2PerMillibarn;

    public double[] Series(Nuclide nuclide)
    {
        var i = IndexOf(nuclide);
        return Abundances.Select(row => row[i]).ToArray();
    }

    /// <summary>Abundance at the reference moment.</summary>
    public double At(Nuclide nuclide) => Abundances[ReferenceIndex][IndexOf(nuclide)];

    /// <summary>
    /// ²¹⁰Po expected from balance of its production by ²¹⁰Bi and its losses at the reference moment:
    /// λ(²¹⁰Bi)·N(²¹⁰Bi) / (λ(²¹⁰Po) + φσ(²¹⁰Po)).
    /// </summary>
    public double LocalPo210Estimate
    {
        get
        {
            var bi = Nuclides[IndexOf(LeadCycleCalculator.Bi210)];
            var po = Nuclides[IndexOf(LeadCycleCalculator.Po210)];
            var captureRate = Parameters.Flux * po.MacsMillibarn * LeadCycleCalculator.Cm2PerMillibarn;
            return bi.Lambda * bi.BetaFraction / (bi.AlphaFraction + bi.BetaFraction) * At(LeadCycleCalculator.Bi210) / (po.Lambda + captureRate);
        }
    }

    private int IndexOf(Nuclide nuclide)
    {
        for (var i = 0; i < Nuclides.Count; i++)
        {
            if (Nuclides[i].Nuclide == nuclide)
                return i;
        }

        throw new ArgumentException($"{nuclide} is not in the network.", nameof(nuclide));
    }
}

public enum LeadCycleTransitionKind
{
    Capture,
    Beta,
    Alpha,
}

/// <summary>One transition; source and target are indices of the nuclide list, target −1 leaves the network.</summary>
public sealed record LeadCycleTransition(int Source, int Target, LeadCycleTransitionKind Kind, double RatePerSecond);

/// <summary>
/// Pb–Bi–Po cycle beyond the s-process termination: Bateman equations dN/dt = A·N for 60 nuclides with (n,γ),
/// α and β⁻ transitions at constant flux, solved with CRAM-16.
/// </summary>
public static class LeadCycleCalculator
{
    public const double Cm2PerMillibarn = 1e-27;

    public static Nuclide Pb206 { get; } = new(82, 206);
    public static Nuclide Pb209 { get; } = new(82, 209);
    public static Nuclide Bi210 { get; } = new(83, 210);
    public static Nuclide Po210 { get; } = new(84, 210);

    /// <summary>v_T = √(2kT/m_n) at 30 keV in cm/s; n_n = φ/v_T.</summary>
    public static double ThermalVelocity { get; } = Math.Sqrt(2 * LeadCycleData.KTkeV * 1.602176634e-9 / 1.67492750e-24);

    /// <summary>φσ / (φσ + λ): probability that a nucleus captures a neutron before it decays.</summary>
    public static double CaptureProbability(LeadCycleNuclide nuclide, double flux)
    {
        var capture = flux * nuclide.MacsMillibarn * Cm2PerMillibarn;
        return capture / (capture + nuclide.Lambda);
    }

    /// <summary>Flux at which capture and decay are equally likely, λ/σ.</summary>
    public static double CrossoverFlux(LeadCycleNuclide nuclide) => nuclide.Lambda / (nuclide.MacsMillibarn * Cm2PerMillibarn);

    public static LeadCycleResult Run(LeadCycleParameters parameters, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var errors = parameters.Validate();
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(parameters));

        var nuclides = LeadCycleData.Get(parameters.CrossSections);
        var matrix = BuildMatrix(nuclides, parameters.Flux);
        var count = nuclides.Count;
        var y = new double[count + 1]; // the last entry collects the leakage
        y[Enumerable.Range(0, count).First(i => nuclides[i].Nuclide == Pb206)] = 1;

        var end = parameters.FinalExposure / (parameters.Flux * Cm2PerMillibarn);
        const double decades = 5.5;
        var times = new List<double>();
        var rows = new List<double[]>();
        var leakage = new List<double>();
        var previous = 0.0;
        for (var k = 0; k < parameters.TimePoints; k++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var time = end * Math.Pow(10, decades * ((double)k / (parameters.TimePoints - 1) - 1));
            y = Cram16.Apply(matrix, time - previous, y);
            for (var i = 0; i < y.Length; i++)
                y[i] = Math.Max(0, y[i]); // rounding of CRAM, ~1e-16
            previous = time;
            times.Add(time);
            rows.Add(y[..count]);
            leakage.Add(y[count]);
            progress?.Report((k + 1.0) / parameters.TimePoints);
        }

        var po = Enumerable.Range(0, count).First(i => nuclides[i].Nuclide == Po210);
        var reference = Enumerable.Range(0, rows.Count).MaxBy(k => rows[k][po]);
        return new LeadCycleResult(parameters, nuclides, times, rows, leakage, reference);
    }

    /// <summary>The same irradiation at several fluxes (in parallel).</summary>
    public static IReadOnlyList<LeadCycleResult> Scan(
        LeadCycleParameters parameters, IReadOnlyList<double> fluxes, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var results = new LeadCycleResult[fluxes.Count];
        var done = 0;
        Parallel.For(0, fluxes.Count, new ParallelOptions { CancellationToken = cancellationToken }, i =>
        {
            results[i] = Run(parameters with { Flux = fluxes[i] }, null, cancellationToken);
            progress?.Report((double)Interlocked.Increment(ref done) / fluxes.Count);
        });
        return results;
    }

    /// <summary>All transitions of the network with their rates at the given flux.</summary>
    public static IReadOnlyList<LeadCycleTransition> Transitions(IReadOnlyList<LeadCycleNuclide> nuclides, double flux)
    {
        var index = nuclides.Select((n, i) => (n.Nuclide, i)).ToDictionary(p => p.Nuclide, p => p.i);
        var transitions = new List<LeadCycleTransition>();
        for (var i = 0; i < nuclides.Count; i++)
        {
            var n = nuclides[i];
            Add(i, new Nuclide(n.Z, n.A + 1), LeadCycleTransitionKind.Capture, flux * n.MacsMillibarn * Cm2PerMillibarn);
            var total = n.AlphaFraction + n.BetaFraction;
            if (n.Lambda <= 0 || total <= 0)
                continue;
            Add(i, new Nuclide(n.Z - 2, n.A - 4), LeadCycleTransitionKind.Alpha, n.Lambda * n.AlphaFraction / total);
            Add(i, new Nuclide(n.Z + 1, n.A), LeadCycleTransitionKind.Beta, n.Lambda * n.BetaFraction / total);
        }

        return transitions;

        void Add(int source, Nuclide target, LeadCycleTransitionKind kind, double rate)
        {
            if (rate > 0)
                transitions.Add(new LeadCycleTransition(source, index.GetValueOrDefault(target, -1), kind, rate));
        }
    }

    /// <summary>Transition rates in 1/s; every column sums to zero, with the leakage in the last row.</summary>
    internal static double[,] BuildMatrix(IReadOnlyList<LeadCycleNuclide> nuclides, double flux)
    {
        var count = nuclides.Count;
        var matrix = new double[count + 1, count + 1];
        foreach (var t in Transitions(nuclides, flux))
        {
            matrix[t.Source, t.Source] -= t.RatePerSecond;
            matrix[t.Target >= 0 ? t.Target : count, t.Source] += t.RatePerSecond;
        }

        return matrix;
    }
}
