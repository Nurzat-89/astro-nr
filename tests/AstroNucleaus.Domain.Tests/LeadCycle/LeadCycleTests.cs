using AstroNucleaus.Domain.LeadCycle;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Tests.LeadCycle;

/// <summary>Reference values: N. Kenzhebayev et al., Galaxies 14, 46 (2026) and the dissertation (chapters 3 and 4).</summary>
public class LeadCycleTests
{
    private static LeadCycleNuclide Get(int z, int a, LeadCycleCrossSections set = LeadCycleCrossSections.Eaf2010) =>
        LeadCycleData.Get(set).Single(n => n.Z == z && n.A == a);

    [Fact]
    public void Cram_MatchesAnalyticDecayChain()
    {
        // 1 → 2 → 3 with λ₁ = 1, λ₂ = 50 over t = 3.
        var matrix = new double[,] { { -1, 0, 0 }, { 1, -50, 0 }, { 0, 50, 0 } };
        var y = Cram16.Apply(matrix, 3, [1, 0, 0]);

        var second = (Math.Exp(-3) - Math.Exp(-150)) / 49;
        Assert.Equal(Math.Exp(-3), y[0], 1e-13);
        Assert.Equal(second, y[1], 1e-13);
        Assert.Equal(1 - Math.Exp(-3) - second, y[2], 1e-13);
    }

    [Fact]
    public void ClosedCycle_ReproducesThePublishedLimits()
    {
        var rows = ClosedLeadCycle.Limits();

        double[] classical = [4.526, 4.994, 86.89, 3.591];
        double[] updated = [3.648, 6.003, 75.53, 14.82];
        for (var i = 0; i < rows.Count; i++)
        {
            Assert.Equal(classical[i], 100 * rows[i].ClassicalLimit, 0.005);
            Assert.Equal(updated[i], 100 * rows[i].UpdatedLimit, 0.02);
        }
    }

    [Theory]
    [InlineData(1e20, 1.93, 3.45, 0.15)]
    [InlineData(1e22, 3.42, 0.065, 0.0000278)]
    public void Network_ReproducesThePublishedAbundances(double flux, double bi210, double po210, double pb206)
    {
        var result = LeadCycleCalculator.Run(new LeadCycleParameters { Flux = flux });

        // Within 4 %: the TALYS cross sections of the published network are replaced by REACLIB here.
        Assert.Equal(bi210, 100 * result.At(LeadCycleCalculator.Bi210), 0.04 * bi210);
        Assert.Equal(po210, 100 * result.At(LeadCycleCalculator.Po210), 0.04 * po210);
        Assert.Equal(pb206, 100 * result.At(LeadCycleCalculator.Pb206), 0.04 * pb206);
        Assert.Equal(result.At(LeadCycleCalculator.Po210), result.LocalPo210Estimate, 0.02 * result.LocalPo210Estimate);
    }

    [Fact]
    public void QuotedCrossSections_ReproduceThePublishedBranchings()
    {
        double Capture(int z, int a, double flux) =>
            100 * LeadCycleCalculator.CaptureProbability(Get(z, a, LeadCycleCrossSections.QuotedBranchings), flux);

        Assert.Equal(93.66, Capture(84, 210, 1e20), 0.05);
        Assert.Equal(87.50, Capture(83, 210, 1e20), 0.05);
        Assert.Equal(0.61, Capture(82, 209, 1e20), 0.01);
        Assert.Equal(37.89, Capture(82, 209, 1e22), 0.2); // σ is quoted with three digits
    }

    [Theory]
    [InlineData(1e14)]
    [InlineData(1e20)]
    [InlineData(1e28)]
    public void Nuclei_AreConserved(double flux)
    {
        var result = LeadCycleCalculator.Run(new LeadCycleParameters { Flux = flux, TimePoints = 100 });

        for (var k = 0; k < result.TimesSeconds.Count; k++)
            Assert.Equal(1.0, result.Abundances[k].Sum() + result.Leakage[k], 1e-10);
    }

    [Fact]
    public void LowFlux_ReachesTheLocalEquilibrium()
    {
        var result = LeadCycleCalculator.Run(new LeadCycleParameters { Flux = 1e14 });

        // σN is equal along the cycle.
        var flow = Get(82, 206).MacsMillibarn * result.At(LeadCycleCalculator.Pb206);
        foreach (var (z, a) in new[] { (82, 207), (82, 208), (83, 209) })
            Assert.Equal(flow, Get(z, a).MacsMillibarn * result.At(new Nuclide(z, a)), 0.01 * flow);
    }

    [Fact]
    public void Matrix_ColumnsSumToZero()
    {
        var nuclides = LeadCycleData.Get(LeadCycleCrossSections.Eaf2010);
        Assert.Equal(60, nuclides.Count);

        var matrix = LeadCycleCalculator.BuildMatrix(nuclides, 1e20);
        for (var c = 0; c < matrix.GetLength(1); c++)
        {
            var sum = 0.0;
            for (var r = 0; r < matrix.GetLength(0); r++)
                sum += matrix[r, c];
            Assert.Equal(0.0, sum, 1e-9 * Math.Abs(matrix[c, c]) + 1e-300);
        }
    }

    [Fact]
    public void Transitions_CloseTheCycle()
    {
        var nuclides = LeadCycleData.Get(LeadCycleCrossSections.Eaf2010);
        var transitions = LeadCycleCalculator.Transitions(nuclides, 1e16);

        bool Has(Nuclide from, Nuclide to, LeadCycleTransitionKind kind) => transitions.Any(t =>
            t.Target >= 0 && nuclides[t.Source].Nuclide == from && nuclides[t.Target].Nuclide == to && t.Kind == kind);
        Assert.True(Has(new(82, 208), new(82, 209), LeadCycleTransitionKind.Capture));
        Assert.True(Has(new(82, 209), new(83, 209), LeadCycleTransitionKind.Beta));
        Assert.True(Has(new(83, 210), new(84, 210), LeadCycleTransitionKind.Beta));
        Assert.True(Has(new(84, 210), new(82, 206), LeadCycleTransitionKind.Alpha));
        Assert.True(Has(new(84, 211), new(82, 207), LeadCycleTransitionKind.Alpha));
    }
}
