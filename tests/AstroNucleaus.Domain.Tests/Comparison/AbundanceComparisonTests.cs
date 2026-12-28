using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Tests.Comparison;

public class AbundanceComparisonTests
{
    private static readonly Nuclide Fe56 = new(26, 56);
    private static readonly Nuclide Cu63 = new(29, 63);
    private static readonly Nuclide Ge70 = new(32, 70);

    // Model: Y/Y0(56Fe) and X (X = Y * A * c with c = 1e-5).
    private static readonly (Nuclide, double, double)[] Model =
    [
        (Fe56, 0.2, 0.2 * 56e-5),
        (Cu63, 0.05, 0.05 * 63e-5),
        (Ge70, 0.001, 0.001 * 70e-5),
    ];

    [Fact]
    public void SameUnit_IsComparedDirectly()
    {
        var reference = Dataset(AbundanceQuantity.RelativeToFe56, (Fe56, 0.2), (Cu63, 0.1), (Ge70, 0.001));

        var model = AbundanceComparison.ModelSeries(Model, ComparisonScale.RelativeToFe56);
        var (points, incompatible) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.RelativeToFe56);
        var result = AbundanceComparison.Compare(model, points, incompatible);

        Assert.Null(result.Incompatible);
        Assert.Equal(3, result.Matched);
        var cu = result.Rows.Single(r => r.Nuclide == Cu63);
        Assert.Equal(0.5, cu.Ratio, 12);
        Assert.Equal(Math.Log10(0.5), cu.Dex, 12);
        Assert.Equal(Math.Abs(Math.Log10(0.5)) / 3, result.MeanAbsoluteDex, 12);
        Assert.Equal(Math.Sqrt(Math.Log10(0.5) * Math.Log10(0.5) / 3), result.RmsDex, 12);
        Assert.Equal(Cu63, result.LargestDeviation!.Nuclide);
    }

    [Fact]
    public void ZeroReferenceValues_AreKeptButNotComparedNorUsedForNormalisation()
    {
        var reference = Dataset(AbundanceQuantity.RelativeToFe56, (Fe56, 0.2), (Cu63, 0), (Ge70, 0.001));

        var (points, _) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.RelativeToFe56);
        var result = AbundanceComparison.Compare(AbundanceComparison.ModelSeries(Model, ComparisonScale.RelativeToFe56), points, null);
        var (_, problem) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.NormalizedToNuclide, Cu63);

        Assert.Equal(3, points.Count);
        Assert.Equal(2, result.Matched);
        Assert.Contains("no value for Cu-63", problem);
    }

    [Fact]
    public void DifferentUnit_IsRejectedWithoutNormalisation()
    {
        var reference = Dataset(AbundanceQuantity.MassFraction, (Fe56, 1e-3));

        var (points, incompatible) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.RelativeToFe56);

        Assert.Empty(points);
        Assert.Contains("normalise", incompatible);
    }

    [Fact]
    public void NormalisedToAnIsotope_MassFractionsMatchNumberAbundancesOfTheSameShape()
    {
        // The reference is exactly the model, but as mass fractions with another scale factor.
        var reference = Dataset(AbundanceQuantity.MassFraction,
            (Fe56, 0.2 * 56 * 7.0), (Cu63, 0.05 * 63 * 7.0), (Ge70, 0.001 * 70 * 7.0));

        var model = AbundanceComparison.ModelSeries(Model, ComparisonScale.NormalizedToNuclide, Fe56);
        var (points, incompatible) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.NormalizedToNuclide, Fe56);
        var result = AbundanceComparison.Compare(model, points, incompatible);

        Assert.Equal(3, result.Matched);
        Assert.All(result.Rows, r => Assert.Equal(1.0, r.Ratio, 12));
        Assert.Equal(0.0, result.RmsDex, 12);
        Assert.Equal(1.0, model.Single(m => m.Nuclide == Fe56).Value, 12);
    }

    [Fact]
    public void Normalisation_NeedsTheIsotopeInTheReference()
    {
        var reference = Dataset(AbundanceQuantity.NumberAbundance, (Cu63, 5), (Ge70, 1));

        var (points, incompatible) = AbundanceComparison.ReferenceSeries(reference, ComparisonScale.NormalizedToNuclide, Fe56);

        Assert.Empty(points);
        Assert.Contains("Fe-56", incompatible);
    }

    [Fact]
    public void Compare_IgnoresIsotopesMissingOrZeroInEitherSet()
    {
        var model = new List<(Nuclide, double)> { (Fe56, 1), (Cu63, 0) };
        var reference = new List<(Nuclide, double)> { (Fe56, 2), (Cu63, 1), (Ge70, 1) };

        var result = AbundanceComparison.Compare(model, reference);

        Assert.Equal(Fe56, Assert.Single(result.Rows).Nuclide);
    }

    private static ReferenceDataset Dataset(AbundanceQuantity quantity, params (Nuclide Nuclide, double Value)[] points) =>
        new(Guid.NewGuid(), "Test", "test", quantity, points.Select(p => new ReferencePoint(p.Nuclide, p.Value)).ToList());
}
