using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.LeadCycle;

/// <summary>Capture cross sections of the Pb–Bi–Po network.</summary>
public enum LeadCycleCrossSections
{
    /// <summary>EAF-2010 where available; reproduces the abundances tabulated in Galaxies 14, 46 (2026).</summary>
    Eaf2010,

    /// <summary>
    /// As <see cref="Eaf2010"/>, but with the values quoted in the text of Galaxies 14, 46 (2026) for the branching
    /// ratios: ²⁰⁹Pb 3.63 mb, ²¹⁰Bi 112 mb, ²¹⁰Po 8.57 mb.
    /// </summary>
    QuotedBranchings,
}

/// <summary>One nuclide of the network: MACS at kT = 30 keV and decay.</summary>
/// <param name="HalfLifeSeconds">0 for nuclides treated as stable.</param>
public sealed record LeadCycleNuclide(
    int Z, int A, double MacsMillibarn, string MacsSource,
    double HalfLifeSeconds, double AlphaFraction, double BetaFraction, string DecaySource)
{
    public Nuclide Nuclide => new(Z, A);

    /// <summary>Decay constant in 1/s.</summary>
    public double Lambda => HalfLifeSeconds > 0 ? Math.Log(2) / HalfLifeSeconds : 0;
}

/// <summary>
/// The 60 nuclides from ²⁰⁶Pb to the truncation at ²⁰⁶Hg, ²¹⁶Tl, ²¹⁹Pb, ²²⁰Bi, ²²⁰Po, ²²⁰At and ²²⁰Rn.
/// </summary>
/// <remarks>
/// MACS at kT = 30 keV in mb: EAF-2010 (NNDC tables, interpolated between 25.85 and 30.16 keV) where it has the
/// nuclide, otherwise JINA REACLIB rates divided by v_T. Half-lives and branchings: ENDF/B-VIII.0 decay sub-library;
/// NUBASE2020 for nuclides that it lacks or gives only as a limit (values for ²¹⁹Pb and ²²⁰Po are NUBASE estimates).
/// ²⁰⁹Bi (2·10¹⁹ yr) is treated as stable.
/// </remarks>
public static class LeadCycleData
{
    public const double KTkeV = 30;

    private const string Eaf = "EAF-2010";
    private const string Reaclib = "REACLIB";
    private const string EndfDecay = "ENDF/B-VIII.0";
    private const string Nubase = "NUBASE2020";
    private const string Stable = "stable";

    private static readonly LeadCycleNuclide[] Table =
    [
        new(80, 206, 0.3611, Reaclib, 499.2, 0, 1, EndfDecay),
        new(81, 206, 34.38, Reaclib, 252.12, 0, 1, EndfDecay),
        new(81, 207, 2.054, Reaclib, 286.2, 0, 1, EndfDecay),
        new(81, 208, 8.576, Reaclib, 183.18, 0, 1, EndfDecay),
        new(81, 209, 2.63, Reaclib, 132, 0, 1, EndfDecay),
        new(81, 210, 17.21, Reaclib, 78, 0, 1, EndfDecay),
        new(81, 211, 2.902, Reaclib, 81, 0, 1, Nubase),
        new(81, 212, 34.05, Reaclib, 31, 0, 1, Nubase),
        new(81, 213, 4.767, Reaclib, 23.8, 0, 1, Nubase),
        new(81, 214, 90.07, Reaclib, 11, 0, 1, Nubase),
        new(81, 215, 10.14, Reaclib, 9.7, 0, 1, Nubase),
        new(81, 216, 254.4, Reaclib, 5.9, 0, 1, Nubase),
        new(82, 206, 13.59, Eaf, 0, 0, 0, Stable),
        new(82, 207, 8.261, Eaf, 0, 0, 0, Stable),
        new(82, 208, 0.6455, Eaf, 0, 0, 0, Stable),
        new(82, 209, 3.606, Eaf, 11710.8, 0, 1, EndfDecay),
        new(82, 210, 4.424, Eaf, 700579000.0, 1.9e-08, 1, EndfDecay),
        new(82, 211, 4.198, Reaclib, 2166, 0, 1, EndfDecay),
        new(82, 212, 8.722, Eaf, 38304, 0, 1, EndfDecay),
        new(82, 213, 7.799, Reaclib, 612, 0, 1, EndfDecay),
        new(82, 214, 1.189, Reaclib, 1608, 0, 1, EndfDecay),
        new(82, 215, 11.32, Reaclib, 142, 0, 1, Nubase),
        new(82, 216, 1.345, Reaclib, 99.6, 0, 1, Nubase),
        new(82, 217, 11.88, Reaclib, 19.9, 0, 1, Nubase),
        new(82, 218, 1.845, Reaclib, 14.8, 0, 1, Nubase),
        new(82, 219, 7.1, Reaclib, 3, 0, 1, Nubase),
        new(83, 209, 2.963, Eaf, 0, 0, 0, Stable),
        new(83, 210, 8.533, Eaf, 433037, 1.32e-06, 1, EndfDecay),
        new(83, 211, 17.84, Reaclib, 128.4, 0.99724, 0.00276, EndfDecay),
        new(83, 212, 48.1, Reaclib, 3633, 0.3594, 0.6406, EndfDecay),
        new(83, 213, 44.01, Reaclib, 2735.4, 0.022, 0.978, EndfDecay),
        new(83, 214, 80.87, Reaclib, 1194, 0.00021, 0.99979, EndfDecay),
        new(83, 215, 48.36, Reaclib, 462, 0, 1, EndfDecay),
        new(83, 216, 392.2, Reaclib, 135, 0, 1, EndfDecay),
        new(83, 217, 84.51, Reaclib, 98.5, 0, 1, EndfDecay),
        new(83, 218, 516.9, Reaclib, 33, 0, 1, EndfDecay),
        new(83, 219, 114.4, Reaclib, 8.7, 0, 1, Nubase),
        new(83, 220, 623.8, Reaclib, 9.5, 0, 1, Nubase),
        new(84, 210, 8.414, Eaf, 11955700.0, 1, 0, EndfDecay),
        new(84, 211, 67.65, Reaclib, 0.516, 1, 0, EndfDecay),
        new(84, 212, 9.356, Reaclib, 2.99e-07, 1, 0, EndfDecay),
        new(84, 213, 86.86, Reaclib, 4.2e-06, 1, 0, EndfDecay),
        new(84, 214, 14.97, Reaclib, 0.0001643, 1, 0, EndfDecay),
        new(84, 215, 206.3, Reaclib, 0.001781, 1, 2.3e-06, EndfDecay),
        new(84, 216, 19.71, Reaclib, 0.145, 1, 0, EndfDecay),
        new(84, 217, 182.4, Reaclib, 1.53, 0.975, 0.025, Nubase),
        new(84, 218, 10.59, Reaclib, 185.88, 0.9998, 0.0002, EndfDecay),
        new(84, 219, 226.3, Reaclib, 618, 0.282, 0.718, Nubase),
        new(84, 220, 17.19, Reaclib, 10, 0, 1, Nubase),
        new(85, 215, 204.1, Reaclib, 0.0001, 1, 0, EndfDecay),
        new(85, 216, 1552, Reaclib, 0.0003, 1, 0, EndfDecay),
        new(85, 217, 235.1, Reaclib, 0.0323, 0.99993, 7e-05, EndfDecay),
        new(85, 218, 1057, Reaclib, 1.5, 0.999, 0.001, EndfDecay),
        new(85, 219, 353.5, Reaclib, 56, 0.97, 0.03, EndfDecay),
        new(85, 220, 1243, Reaclib, 222.6, 0.08, 0.92, EndfDecay),
        new(86, 216, 58.36, Reaclib, 4.5e-05, 1, 0, EndfDecay),
        new(86, 217, 366.3, Reaclib, 0.00054, 1, 0, EndfDecay),
        new(86, 218, 59.29, Reaclib, 0.035, 1, 0, EndfDecay),
        new(86, 219, 263.5, Reaclib, 3.96, 1, 0, EndfDecay),
        new(86, 220, 67.13, Reaclib, 55.6, 1, 0, EndfDecay),
    ];

    public static IReadOnlyList<LeadCycleNuclide> Get(LeadCycleCrossSections set) => set == LeadCycleCrossSections.Eaf2010
        ? Table
        : Table.Select(n => (n.Z, n.A) switch
        {
            (82, 209) => n with { MacsMillibarn = 3.63, MacsSource = Quoted },
            (83, 210) => n with { MacsMillibarn = 112, MacsSource = Quoted },
            (84, 210) => n with { MacsMillibarn = 8.57, MacsSource = Quoted },
            _ => n,
        }).ToArray();

    private const string Quoted = "Galaxies 14, 46";
}
