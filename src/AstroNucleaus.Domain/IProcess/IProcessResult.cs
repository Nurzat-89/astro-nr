using AstroNucleaus.Domain.RProcess;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.IProcess;

/// <summary>Abundance of one element after the decay, normalised to the initial ⁵⁶Fe (Y / Y₀(⁵⁶Fe)).</summary>
/// <param name="RelativeToBarium">[X/Ba] = log₁₀(Y_X/Y_Ba) − log₁₀(Y_X/Y_Ba)☉; null without barium.</param>
public sealed record IProcessElement(int Z, string Symbol, double Initial, double Decayed, double? RelativeToBarium);

/// <summary>
/// Result of an i-process run. Abundances are normalised to the initial ⁵⁶Fe.
/// </summary>
/// <param name="NeutronsCapturedPerNucleus">Mean number of neutrons captured per initial heavy nucleus.</param>
/// <param name="LostBeyondMaxZ">Fraction of the initial heavy nuclei that decayed beyond the last element.</param>
/// <param name="Path">Most abundant isotope of each populated element at the end of the irradiation.</param>
public sealed record IProcessResult(
    IProcessParameters Parameters,
    double KTkeV,
    int NetworkSize,
    double NeutronsCapturedPerNucleus,
    double MeanAAtEnd,
    double MeanADecayed,
    double LostBeyondMaxZ,
    IReadOnlyList<RProcessAbundance> Abundances,
    IReadOnlyList<MassChainAbundance> MassChains,
    IReadOnlyList<IProcessElement> Elements,
    IReadOnlyList<Nuclide> Path,
    IReadOnlyList<string> Warnings,
    string DataDescription)
{
    /// <summary>Recorded moments of the irradiation and the decay phase.</summary>
    public IReadOnlyList<RProcessFrameInfo> FrameInfos { get; init; } = [];

    /// <summary>Y/Y₀(⁵⁶Fe) at each frame; index i ↔ <see cref="Abundances"/>[i].</summary>
    public IReadOnlyList<double[]> FrameAbundances { get; init; } = [];

    /// <summary>
    /// Most abundant nuclide with N = 82 at the end of the irradiation. The s-process passes the magic number at
    /// ¹³⁸Ba; the i-process piles up further from stability, typically at ¹³⁵I (which decays to ¹³⁵Ba).
    /// </summary>
    public Nuclide? N82Bottleneck => Abundances
        .Where(a => a.Nuclide.N == 82 && a.AtFreezeOut > 0)
        .MaxBy(a => a.AtFreezeOut)?.Nuclide;

    /// <summary>[X/Y] of two elements after the decay, relative to solar; null if one of them is absent.</summary>
    public double? Bracket(int zX, int zY)
    {
        var x = Elements.FirstOrDefault(e => e.Z == zX)?.Decayed ?? 0;
        var y = Elements.FirstOrDefault(e => e.Z == zY)?.Decayed ?? 0;
        return Bracket(zX, x, zY, y);
    }

    internal static double? Bracket(int zX, double x, int zY, double y)
    {
        var solarX = SolarNumber(zX);
        var solarY = SolarNumber(zY);
        return x > 0 && y > 0 && solarX > 0 && solarY > 0
            ? Math.Log10(x / y) - Math.Log10(solarX / solarY)
            : null;
    }

    /// <summary>Solar number abundance Σ X/A of an element (0 if it is not in the table).</summary>
    private static double SolarNumber(int z) =>
        SolarComposition.All.Where(i => i.Nuclide.Z == z).Sum(i => i.MassFraction / i.Nuclide.A);
}
