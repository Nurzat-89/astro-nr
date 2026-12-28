using AstroNucleaus.Domain.IProcess;
using AstroNucleaus.Domain.RProcess;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Tests.IProcess;

public class IProcessPhysicsTests
{
    private const double Avogadro = 6.02214076e23;

    private static readonly Nuclide Fe56 = new(26, 56);

    [Fact]
    public void Duration_ReproducesTheRequestedExposure()
    {
        var p = Parameters(1e14, 2.0);

        // v_T = √(2kT/m_n) = 1.816·10⁸ cm/s at 0.2 GK.
        Assert.Equal(1.816e8, p.ThermalVelocity, 1e5);
        Assert.Equal(2.0, p.NeutronDensity * p.ThermalVelocity * p.DurationSeconds / 1e27, 12);
        Assert.Equal(p.DurationSeconds / 10, (p with { NeutronDensity = 1e15 }).DurationSeconds, 6);
    }

    [Fact]
    public void Seed_IsBurntExponentially()
    {
        const double rate = 1e6; // N_A⟨σv⟩, cm³ mol⁻¹ s⁻¹
        var parameters = Parameters(1e14, 1.0) with { Composition = InitialComposition.Fe56Seed, TimeSteps = 20000 };

        var result = new IProcessCalculator(Data(rate)).Run(parameters);

        var expected = Math.Exp(-parameters.NeutronDensity * rate / Avogadro * parameters.DurationSeconds);
        Assert.InRange(expected, 1e-6, 0.99);
        // Backward Euler is first order: relative error (λt)²/2N ≈ 0.2 % here.
        Assert.Equal(expected, result.Abundances.Single(a => a.Nuclide == Fe56).AtFreezeOut, expected * 3e-3);
    }

    [Theory]
    [InlineData(InitialComposition.Fe56Seed)]
    [InlineData(InitialComposition.Solar)]
    public void Nuclei_AreConserved(InitialComposition composition)
    {
        var result = new IProcessCalculator(Data(3e6)).Run(Parameters(1e15, 3.0) with { Composition = composition });

        var initial = result.FrameAbundances[0].Sum();
        Assert.Equal(1.0, (result.Abundances.Sum(a => a.Decayed) / initial) + result.LostBeyondMaxZ, 6);
        Assert.Equal(result.Abundances.Sum(a => a.Decayed), result.MassChains.Sum(c => c.Decayed), 9);
        Assert.Equal(result.Abundances.Sum(a => a.Decayed), result.Elements.Sum(e => e.Decayed), 9);
        Assert.True(result.NeutronsCapturedPerNucleus > 0);
    }

    [Fact]
    public void HigherNeutronDensity_MovesThePathFurtherFromStability()
    {
        var calculator = new IProcessCalculator(Data(3e6));

        // Same exposure: only the competition between capture and β decay differs.
        var low = calculator.Run(Parameters(1e12, 2.0));
        var high = calculator.Run(Parameters(1e16, 2.0));

        double NeutronExcess(IProcessResult r) =>
            r.Abundances.Sum(a => a.AtFreezeOut * (a.Nuclide.N - a.Nuclide.Z)) / r.Abundances.Sum(a => a.AtFreezeOut * a.Nuclide.A);
        Assert.True(NeutronExcess(high) > NeutronExcess(low), $"{NeutronExcess(high)} vs {NeutronExcess(low)}");
    }

    [Fact]
    public void UnprocessedSolarMix_HasSolarRatios()
    {
        var result = new IProcessCalculator(Data(1e6)).Run(Parameters(1e14, 1e-12) with { DecayYears = 0 });

        Assert.Empty(result.Warnings);
        Assert.Equal(0.0, result.Bracket(56, 57)!.Value, 6);
        Assert.Equal(0.0, result.Bracket(56, 63)!.Value, 6);
        Assert.All(result.Elements.Where(e => e.Initial > 0), e => Assert.Equal(0.0, e.RelativeToBarium!.Value, 6));
    }

    [Fact]
    public void Ratios_AreNullWithoutTheElement()
    {
        var result = new IProcessCalculator(Data(1e6)).Run(Parameters(1e14, 0.1) with { MaxZ = 42 });

        Assert.Null(result.Bracket(56, 57));
        Assert.All(result.Elements, e => Assert.Null(e.RelativeToBarium));
    }

    [Fact]
    public void Frames_CoverIrradiationAndDecay()
    {
        var parameters = Parameters(1e14, 1.0);
        var result = new IProcessCalculator(Data(3e6)).Run(parameters);

        Assert.Equal(result.FrameInfos.Count, result.FrameAbundances.Count);
        Assert.All(result.FrameAbundances, f => Assert.Equal(result.Abundances.Count, f.Length));
        for (var k = 1; k < result.FrameInfos.Count; k++)
            Assert.True(result.FrameInfos[k].TimeSeconds > result.FrameInfos[k - 1].TimeSeconds);

        var end = result.FrameInfos.ToList().FindLastIndex(f => f.IsIrradiation);
        Assert.Equal(parameters.DurationSeconds, result.FrameInfos[end].TimeSeconds, parameters.DurationSeconds * 1e-9);
        for (var i = 0; i < result.Abundances.Count; i++)
        {
            Assert.Equal(result.Abundances[i].AtFreezeOut, result.FrameAbundances[end][i], 12);
            Assert.Equal(result.Abundances[i].Decayed, result.FrameAbundances[^1][i], 12);
        }
    }

    [Fact]
    public void RejectsBadParametersAndMissingSeedRate()
    {
        var calculator = new IProcessCalculator(Data(1e6));

        Assert.Throws<ArgumentException>(() => calculator.Run(Parameters(1e24, 1.0)));
        Assert.Throws<ArgumentException>(() => calculator.Run(Parameters(1e14, 0.0)));
        Assert.Throws<ArgumentException>(() => calculator.Run(Parameters(1e14, 1.0) with { MaxZ = 92 }));

        var empty = new RProcessNuclearData(new Dictionary<Nuclide, double>(), new Dictionary<Nuclide, double>(),
            new Dictionary<Nuclide, ReaclibRate>(), new Dictionary<Nuclide, ReaclibRate>(),
            new Dictionary<Nuclide, IReadOnlyList<BetaDecayChannel>>(), "empty");
        Assert.Throws<InvalidOperationException>(() => new IProcessCalculator(empty).Run(Parameters(1e14, 1.0)));
    }

    private static IProcessParameters Parameters(double neutronDensity, double exposure) => new()
    {
        TemperatureGK = 0.2,
        NeutronDensity = neutronDensity,
        Exposure = exposure,
        TimeSteps = 400,
    };

    /// <summary>
    /// Synthetic data for Fe–Bi: one capture rate for all nuclei; nuclei more neutron-rich than every solar isotope
    /// of their element β⁻-decay, faster with each extra neutron (1 day, 2.4 h, 14 min, ...).
    /// </summary>
    private static RProcessNuclearData Data(double captureRate)
    {
        var rate = new ReaclibRate("test", "test", "test", [Math.Log(captureRate), 0, 0, 0, 0, 0, 0]);
        var solar = SolarComposition.All.GroupBy(i => i.Nuclide.Z)
            .ToDictionary(g => g.Key, g => (Min: g.Min(i => i.Nuclide.A), Max: g.Max(i => i.Nuclide.A)));
        var captures = new Dictionary<Nuclide, ReaclibRate>();
        var decays = new Dictionary<Nuclide, IReadOnlyList<BetaDecayChannel>>();
        for (var z = 26; z <= 83; z++)
        {
            // Tc (43) and Pm (61) have no solar isotopes.
            var (min, max) = solar.TryGetValue(z, out var range) ? range : (solar[z - 1].Min, solar[z - 1].Min + 1);
            for (var a = min; a <= max + 12; a++)
            {
                captures[new Nuclide(z, a)] = rate;
                if (a > max)
                    decays[new Nuclide(z, a)] = [new BetaDecayChannel(new Nuclide(z + 1, a), 0, Math.Log(2) / 86400 * Math.Pow(10, a - max - 1), "b-")];
            }
        }

        return new RProcessNuclearData(new Dictionary<Nuclide, double>(), new Dictionary<Nuclide, double>(), captures,
            new Dictionary<Nuclide, ReaclibRate>(), decays, "synthetic");
    }
}
