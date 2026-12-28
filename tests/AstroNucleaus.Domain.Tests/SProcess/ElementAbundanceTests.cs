using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Tests.SProcess;

public sealed class ElementAbundanceTests
{
    [Fact]
    public void FromNuclides_SumsIsotopesPerElement()
    {
        NuclideAbundance A(int z, int a, double x0, double x, double y) => new(new Nuclide(z, a), x0, x, x, y, y, double.PositiveInfinity, 0.1);

        var elements = ElementAbundance.FromNuclides(
        [
            A(26, 56, 1.0e-3, 0.6e-3, 0.6), A(26, 58, 4e-6, 1e-4, 0.1), A(28, 60, 2e-5, 3e-4, 0.3), A(29, 63, 0, 0, 0),
        ]);

        Assert.Equal([26, 28], elements.Select(e => e.Z));
        var fe = elements[0];
        Assert.Equal("Fe", fe.Symbol);
        Assert.Equal(2, fe.Isotopes);
        Assert.Equal(1.004e-3, fe.InitialMassFraction, 15);
        Assert.Equal(0.7e-3, fe.DecayedMassFraction, 15);
        Assert.Equal(0.7, fe.DecayedRelativeToInitialFe56, 12);
        Assert.Equal(0.7e-3 / 1.004e-3, fe.ProductionFactor, 12);
    }

    [Fact]
    public void Sum_KeepsOnlyElementsWithAllMainIsotopesWhenAsked()
    {
        // Kr: all solar isotopes above 1 % of the element (80, 82, 83, 84, 86) given; Sr: 88 missing.
        (Nuclide, double)[] points =
        [
            (new(36, 80), 1), (new(36, 82), 2), (new(36, 83), 3), (new(36, 84), 4), (new(36, 86), 5),
            (new(38, 86), 1), (new(38, 87), 1),
        ];

        Assert.Equal([(36, 15.0), (38, 2.0)], ElementAbundance.Sum(points, requireComplete: false));
        Assert.Equal([(36, 15.0)], ElementAbundance.Sum(points, requireComplete: true));
    }

    [Fact]
    public void Sum_CountsZeroValuesAsGivenButContributingNothing()
    {
        // Solar s part of Kr: 78Kr is p-only (0), the others carry their s parts.
        (Nuclide, double)[] points =
        [
            (new(36, 78), 0), (new(36, 80), 1), (new(36, 82), 2), (new(36, 83), 3), (new(36, 84), 4), (new(36, 86), 5),
            (new(54, 124), 0), (new(54, 126), 0),
        ];

        Assert.Equal([(36, 15.0)], ElementAbundance.Sum(points, requireComplete: true)); // Xe only zeros: left out
    }
}
