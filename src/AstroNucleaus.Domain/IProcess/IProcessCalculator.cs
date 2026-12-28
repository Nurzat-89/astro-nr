using AstroNucleaus.Domain.RProcess;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.IProcess;

/// <summary>
/// One-zone i-process (intermediate neutron capture, Cowan &amp; Rose 1977) at constant temperature and neutron density.
/// </summary>
/// <remarks>
/// <para>At n_n ≈ 10¹³–10¹⁵ cm⁻³ neutron captures compete with β decays of minutes to days, so the path runs a few
/// mass units off stability. The run uses the same REACLIB network as the r-process
/// (<see cref="IsotopeChainNetwork"/>): (n,γ), β⁻ decay with delayed neutrons, and (γ,n), which is negligible at
/// these temperatures. Neutrons are irradiated until the exposure τ = n_n·v_T·t is reached; then the neutron
/// reactions stop and the products β⁻-decay for the decay time.</para>
/// <para>Heavy nuclei start as ⁵⁶Fe alone or as the solar isotopic mix (<see cref="SolarComposition"/>);
/// abundances are normalised to the initial ⁵⁶Fe, which makes them independent of the metallicity.</para>
/// <para>Not modelled: the neutron source itself (proton ingestion and ¹³C(α,n)), a changing n_n, mixing and
/// dilution, light-element poisons, β⁺/EC and α decay, isomers, and stellar enhancement of β decays.</para>
/// </remarks>
public sealed class IProcessCalculator
{
    private const double KeVPerKelvin = 8.617333262e-8;
    private const int DecaySteps = 400;
    private const double FirstDecayStepSeconds = 1e-3;
    private const double Present = 1e-30;
    private const int Barium = 56;

    private static readonly Nuclide Fe56 = new(26, 56);

    private readonly RProcessNuclearData _data;

    public IProcessCalculator(RProcessNuclearData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public IProcessResult Run(IProcessParameters parameters, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var errors = parameters.Validate();
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(parameters));
        if (!_data.NeutronCapture.ContainsKey(Fe56))
            throw new InvalidOperationException($"The REACLIB data has no (n,γ) rate for the seed {Fe56}.");

        var duration = parameters.DurationSeconds;
        var network = new IsotopeChainNetwork(_data, new RProcessParameters
        {
            TemperatureGK = parameters.TemperatureGK,
            NeutronDensity = parameters.NeutronDensity,
            DurationSeconds = duration,
            Seed = Fe56,
            MaxZ = parameters.MaxZ,
        });

        var warnings = new List<string>();
        var y = InitialAbundances(network, parameters, warnings);
        var initial = (double[])y.Clone();
        var initialSum = initial.Sum();

        var frames = new List<double[]>();
        var frameInfos = new List<RProcessFrameInfo>();
        RecordFrame(0, irradiation: true);

        var lost = 0.0;
        var dt = duration / parameters.TimeSteps;
        var recordEvery = Math.Max(1, parameters.TimeSteps / 200);
        for (var step = 1; step <= parameters.TimeSteps; step++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lost += network.Step(y, dt, irradiate: true);
            if (step % recordEvery == 0 || step == parameters.TimeSteps)
                RecordFrame(step * dt, irradiation: true);
            if (step % Math.Max(1, parameters.TimeSteps / 100) == 0)
                progress?.Report(0.9 * step / parameters.TimeSteps);
        }

        var atEnd = (double[])y.Clone();

        // The neutron source is off: β decays continue on a logarithmic time grid.
        var decaySeconds = parameters.DecayYears * RProcessCalculator.SecondsPerYear;
        if (decaySeconds > 0)
        {
            var previous = 0.0;
            var ratio = Math.Pow(Math.Max(decaySeconds / FirstDecayStepSeconds, 1.0), 1.0 / DecaySteps);
            var time = FirstDecayStepSeconds;
            for (var step = 1; step <= DecaySteps; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                time = step == DecaySteps ? decaySeconds : Math.Min(time * ratio, decaySeconds);
                lost += network.Step(y, time - previous, irradiate: false);
                previous = time;
                if (step % 4 == 0)
                    RecordFrame(duration + time, irradiation: false);
            }
        }

        progress?.Report(1.0);

        // Keep every nucleus that is ever present, also those the path only passes through.
        var kept = Enumerable.Range(0, network.Count).Where(i => frames.Any(f => f[i] >= Present)).ToArray();
        var abundances = kept
            .Select(i => new RProcessAbundance(
                network.Species[i],
                atEnd[i],
                y[i],
                network.BetaRate(i) > 0 ? Math.Log(2) / network.BetaRate(i) : double.PositiveInfinity,
                _data.NeutronSeparationEnergy(network.Species[i])))
            .ToList();

        var chains = abundances
            .GroupBy(a => a.Nuclide.A)
            .Select(g => new MassChainAbundance(g.Key, g.Sum(a => a.AtFreezeOut), g.Sum(a => a.Decayed)))
            .OrderBy(c => c.A)
            .ToList();

        var path = abundances
            .GroupBy(a => a.Nuclide.Z)
            .Where(g => g.Sum(a => a.AtFreezeOut) > 1e-8)
            .Select(g => g.MaxBy(a => a.AtFreezeOut)!.Nuclide)
            .OrderBy(n => n.Z)
            .ToList();

        var lostFraction = lost / initialSum;
        if (lostFraction > 0.01)
            warnings.Add($"{lostFraction:P1} of the nuclei decayed beyond Z = {parameters.MaxZ} and are not followed further.");

        var meanAtEnd = MeanA(atEnd);
        return new IProcessResult(
            parameters,
            KeVPerKelvin * parameters.TemperatureGK * 1e9,
            network.Count,
            meanAtEnd - MeanA(initial),
            meanAtEnd,
            MeanA(y),
            lostFraction,
            abundances,
            chains,
            Elements(),
            path,
            warnings,
            _data.Description)
        {
            FrameInfos = frameInfos,
            FrameAbundances = frames.Select(f => kept.Select(i => f[i]).ToArray()).ToList(),
        };

        void RecordFrame(double timeSeconds, bool irradiation)
        {
            frames.Add((double[])y.Clone());
            frameInfos.Add(new RProcessFrameInfo(timeSeconds, irradiation, Mean(y, n => n.Z), MeanA(y)));
        }

        double MeanA(double[] values) => Mean(values, n => n.A);

        double Mean(double[] values, Func<Nuclide, double> property)
        {
            double sum = 0, weighted = 0;
            for (var i = 0; i < values.Length; i++)
            {
                sum += values[i];
                weighted += values[i] * property(network.Species[i]);
            }

            return sum > 0 ? weighted / sum : 0;
        }

        List<IProcessElement> Elements()
        {
            var sums = Enumerable.Range(0, network.Count)
                .GroupBy(i => network.Species[i].Z)
                .Select(g => (Z: g.Key, First: g.First(), Initial: g.Sum(i => initial[i]), Decayed: g.Sum(i => y[i])))
                .ToList();
            var barium = sums.FirstOrDefault(e => e.Z == Barium).Decayed;
            return sums
                .Where(e => e.Decayed >= Present)
                .Select(e => new IProcessElement(
                    e.Z, network.Species[e.First].Symbol, e.Initial, e.Decayed,
                    IProcessResult.Bracket(e.Z, e.Decayed, Barium, barium)))
                .ToList();
        }
    }

    /// <summary>Number abundances relative to ⁵⁶Fe.</summary>
    private static double[] InitialAbundances(IsotopeChainNetwork network, IProcessParameters parameters, List<string> warnings)
    {
        var y = new double[network.Count];
        if (parameters.Composition == InitialComposition.Fe56Seed)
        {
            y[network.IndexOf(Fe56)] = 1.0;
            return y;
        }

        var missing = new List<Nuclide>();
        foreach (var (nuclide, massFraction) in SolarComposition.ScaledToFe56(Fe56.A, parameters.MaxZ))
        {
            var index = network.IndexOf(nuclide);
            if (index >= 0)
                y[index] = massFraction / nuclide.A;
            else
                missing.Add(nuclide);
        }

        if (missing.Count > 0)
            warnings.Add($"Not in the REACLIB data and left out of the initial composition: {string.Join(", ", missing)}.");
        return y;
    }
}
