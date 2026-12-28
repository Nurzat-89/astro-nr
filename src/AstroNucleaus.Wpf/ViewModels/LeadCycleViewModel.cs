using System.Globalization;
using System.IO;
using System.Text;
using AstroNucleaus.Domain.LeadCycle;
using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Wpf.Controls;
using AstroNucleaus.Wpf.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AstroNucleaus.Wpf.ViewModels;

public sealed record LeadCycleSetOption(LeadCycleCrossSections Set, string Name);

/// <summary>Abundances (%) at the ²¹⁰Po maximum for one flux.</summary>
public sealed record LeadCycleFluxRow(
    double Flux, double NeutronDensity, string Time, double Pb206, double Pb207, double Pb208, double Bi209,
    double Bi210, double Po210, double HeavyLead);

/// <summary>Capture–decay competition at one branch point.</summary>
public sealed record LeadCycleBranchRow(string Nuclide, double MacsMillibarn, string HalfLife, double CrossoverFlux, double CapturePercent);

/// <summary>Abundance (%) of one network nuclide at the ²¹⁰Po maximum, with its nuclear data.</summary>
public sealed record LeadCycleNuclideRow(
    Nuclide Nuclide, double Percent, double MacsMillibarn, string MacsSource, string HalfLife, string DecaySource);

/// <summary>
/// Pb–Bi–Po cycle: evolution at one flux, scan over fluxes, branch points and the closed four-nuclide cycle.
/// </summary>
public partial class LeadCycleViewModel : ObservableObject
{
    private static readonly (string Name, Nuclide Nuclide)[] Shown =
    [
        ("²⁰⁶Pb", new(82, 206)), ("²⁰⁷Pb", new(82, 207)), ("²⁰⁸Pb", new(82, 208)), ("²⁰⁹Pb", new(82, 209)),
        ("²⁰⁹Bi", new(83, 209)), ("²¹⁰Bi", new(83, 210)), ("²¹⁰Po", new(84, 210)), ("²¹⁰Pb", new(82, 210)),
    ];

    private static readonly (string Name, Nuclide Nuclide)[] BranchPoints =
        [("²¹⁰Po", new(84, 210)), ("²¹⁰Bi", new(83, 210)), ("²⁰⁹Pb", new(82, 209))];

    private readonly IFileDialogService _fileDialogs;
    private CancellationTokenSource? _cts;

    public LeadCycleViewModel(IFileDialogService fileDialogs)
    {
        _fileDialogs = fileDialogs;
        RefreshBranches();
    }

    public IReadOnlyList<LeadCycleSetOption> SetOptions { get; } =
    [
        new(LeadCycleCrossSections.Eaf2010, "EAF-2010 (²¹⁰Bi: 8.53 mb)"),
        new(LeadCycleCrossSections.QuotedBranchings, "Values quoted in the paper (²¹⁰Bi: 112 mb)"),
    ];

    public IReadOnlyList<ClosedCycleRow> ClosedCycle { get; } = ClosedLeadCycle.Limits();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FluxText))]
    private double _log10Flux = 20;

    [ObservableProperty]
    private double _finalExposure = 30;

    [ObservableProperty]
    private LeadCycleCrossSections _crossSections = LeadCycleCrossSections.Eaf2010;

    [ObservableProperty]
    private bool _logAbundance = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PoloniumText))]
    [NotifyPropertyChangedFor(nameof(EstimateText))]
    [NotifyPropertyChangedFor(nameof(MomentText))]
    [NotifyPropertyChangedFor(nameof(HeavyLeadText))]
    [NotifyPropertyChangedFor(nameof(ConditionsText))]
    [NotifyPropertyChangedFor(nameof(EvolutionSeries))]
    [NotifyPropertyChangedFor(nameof(MomentLogTime))]
    [NotifyPropertyChangedFor(nameof(NuclideRows))]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand))]
    private LeadCycleResult? _result;

    [ObservableProperty]
    private IReadOnlyList<PlotSeries>? _scanSeries;

    [ObservableProperty]
    private IReadOnlyList<LeadCycleFluxRow>? _fluxRows;

    [ObservableProperty]
    private IReadOnlyList<PlotSeries>? _captureSeries;

    [ObservableProperty]
    private IReadOnlyList<LeadCycleBranchRow>? _branchRows;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _status = "Set the flux and run. No data files are needed.";

    [ObservableProperty]
    private bool _hasError;

    /// <summary>Animated chart of nuclides with the flows, for the N–Z path tab.</summary>
    public NuclidePlaybackViewModel Playback { get; } = new();

    partial void OnResultChanged(LeadCycleResult? value) => Playback.Load(value is null ? null : ToPlayback(value));

    private static PlaybackData ToPlayback(LeadCycleResult r)
    {
        var nuclides = r.Nuclides
            .Select(n => new PlaybackNuclide(n.Nuclide, n.HalfLifeSeconds <= 0,
                $"T½ = {HalfLife(n)}\nσ = {n.MacsMillibarn:0.###} mb\ncapture before decay: {100 * LeadCycleCalculator.CaptureProbability(n, r.Parameters.Flux):0.##} %"))
            .ToList();
        var links = LeadCycleCalculator.Transitions(r.Nuclides, r.Parameters.Flux)
            .Where(t => t.Target >= 0)
            .Select(t => new PlaybackLink(t.Source, t.Target, t.Kind switch
            {
                LeadCycleTransitionKind.Capture => NuclideFlowKind.Capture,
                LeadCycleTransitionKind.Beta => NuclideFlowKind.Beta,
                _ => NuclideFlowKind.Alpha,
            }, t.RatePerSecond))
            .ToList();
        var bi210 = r.Series(LeadCycleCalculator.Bi210);
        var po210 = r.Series(LeadCycleCalculator.Po210);

        string Describe(int k, double f)
        {
            double Lerp(double a, double b) => a + (b - a) * f;
            return $"φ = {r.Parameters.Flux:0.0#E+0} cm⁻² s⁻¹ · τ = {Lerp(r.Exposure(k), r.Exposure(k + 1)):0.###} mb⁻¹ · " +
                   $"²¹⁰Bi {Percent(Lerp(bi210[k], bi210[k + 1]))} · ²¹⁰Po {Percent(Lerp(po210[k], po210[k + 1]))}";
        }

        return new PlaybackData(
            "Neutron–proton path of the Pb–Bi–Po cycle",
            "% of initial ²⁰⁶Pb",
            nuclides,
            r.TimesSeconds,
            r.Abundances.Select(row => row.Select(v => 100 * v).ToArray()).ToList(),
            null,
            Describe,
            PlaybackFormatting.Seconds,
            r.ReferenceIndex)
        {
            Links = links,
        };
    }

    public string FluxText => $"φ = {Math.Pow(10, Log10Flux):0.0#E+0} cm⁻² s⁻¹ · n_n = {Math.Pow(10, Log10Flux) / LeadCycleCalculator.ThermalVelocity:0.0#E+0} cm⁻³";

    public string PoloniumText => Result is { } r ? Percent(r.At(LeadCycleCalculator.Po210)) : "–";

    public string EstimateText => Result is { } r ? Percent(r.LocalPo210Estimate) : "–";

    public string MomentText => Result is { } r ? PlaybackFormatting.Seconds(r.ReferenceTimeSeconds) : "–";

    public string HeavyLeadText => Result is { } r ? Percent(HeavyLead(r)) : "–";

    public string ConditionsText => Result is { } r
        ? $"φ = {r.Parameters.Flux:0.0#E+0} cm⁻² s⁻¹, kT = 30 keV, σ: {SetOptions.First(o => o.Set == r.Parameters.CrossSections).Name}. Dashed line: ²¹⁰Po maximum at τ = {r.Exposure(r.ReferenceIndex):0.##} mb⁻¹. " +
          $"Left the network by the end: {Percent(r.Leakage[^1])}."
        : string.Empty;

    public double MomentLogTime => Result is { } r ? Math.Log10(r.ReferenceTimeSeconds) : double.NaN;

    public IReadOnlyList<PlotSeries>? EvolutionSeries => Result is { } r
        ? Shown.Select(s => new PlotSeries(s.Name, r.Series(s.Nuclide).Select((y, k) => (Math.Log10(r.TimesSeconds[k]), 100 * y)).ToList())).ToList()
        : null;

    public IReadOnlyList<LeadCycleNuclideRow>? NuclideRows => Result is { } r
        ? r.Nuclides.Select((n, i) => new LeadCycleNuclideRow(
            n.Nuclide, 100 * r.Abundances[r.ReferenceIndex][i], n.MacsMillibarn, n.MacsSource, HalfLife(n), n.DecaySource)).ToList()
        : null;

    partial void OnStatusChanged(string value) => HasError = value.StartsWith("Error", StringComparison.Ordinal);

    partial void OnLog10FluxChanged(double value) => RefreshBranches();

    partial void OnCrossSectionsChanged(LeadCycleCrossSections value) => RefreshBranches();

    /// <summary>The branch points follow directly from σ and λ and need no run.</summary>
    private void RefreshBranches()
    {
        var data = LeadCycleData.Get(CrossSections);
        var points = BranchPoints.Select(b => (b.Name, Data: data.Single(n => n.Nuclide == b.Nuclide))).ToList();
        CaptureSeries = points
            .Select(p => new PlotSeries(p.Name, Enumerable.Range(0, 181)
                .Select(k => 16 + k * 0.05)
                .Select(x => (x, 100 * LeadCycleCalculator.CaptureProbability(p.Data, Math.Pow(10, x)))).ToList()))
            .ToList();
        BranchRows = points
            .Select(p => new LeadCycleBranchRow(p.Name, p.Data.MacsMillibarn, HalfLife(p.Data), LeadCycleCalculator.CrossoverFlux(p.Data),
                100 * LeadCycleCalculator.CaptureProbability(p.Data, Math.Pow(10, Log10Flux))))
            .ToList();
    }

    private bool CanRun() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        var parameters = new LeadCycleParameters
        {
            Flux = Math.Pow(10, Log10Flux),
            FinalExposure = FinalExposure,
            CrossSections = CrossSections,
        };
        var errors = parameters.Validate();
        if (errors.Count > 0)
        {
            Status = "Error: " + string.Join(" ", errors);
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        IsBusy = true;
        Progress = 0;
        Status = "Solving the network and scanning the flux";
        try
        {
            var progress = new Progress<double>(f => Progress = 100 * f);
            var fluxes = Enumerable.Range(0, 29).Select(i => Math.Pow(10, 14 + 0.5 * i)).ToList();
            var (run, scan) = await Task.Run(
                () => (LeadCycleCalculator.Run(parameters, null, token), LeadCycleCalculator.Scan(parameters, fluxes, progress, token)), token);

            Result = run;
            ScanSeries = Shown
                .Select(s => new PlotSeries(s.Name, scan.Select(r => (Math.Log10(r.Parameters.Flux), 100 * r.At(s.Nuclide))).ToList()))
                .ToList();
            FluxRows = scan.Where((_, i) => i % 4 == 0).Select(ToRow).ToList(); // 10¹⁴, 10¹⁶ … 10²⁸
            Status = $"Done: ²¹⁰Po peaks at {Percent(run.At(LeadCycleCalculator.Po210))} after {PlaybackFormatting.Seconds(run.ReferenceTimeSeconds)}";
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled";
        }
        catch (Exception ex)
        {
            Status = $"Error: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
        }
    }

    private bool CanCancel() => IsBusy;

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel() => _cts?.Cancel();

    private bool CanExport() => Result is not null;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void ExportCsv()
    {
        if (Result is not { } r)
            return;

        var c = CultureInfo.InvariantCulture;
        var path = _fileDialogs.SaveFile("Export Pb–Bi–Po evolution", "CSV files (*.csv)|*.csv",
            string.Create(c, $"lead_cycle_flux{Math.Log10(r.Parameters.Flux):0.##}.csv"));
        if (path is null)
            return;

        var csv = new StringBuilder();
        csv.AppendLine(c, $"# Pb-Bi-Po network: flux = {r.Parameters.Flux:R} cm-2 s-1, kT = 30 keV, cross sections: {r.Parameters.CrossSections}, Po-210 maximum at {r.ReferenceTimeSeconds:R} s");
        csv.AppendLine($"time_s,exposure_per_mb,{string.Join(',', r.Nuclides.Select(n => n.Nuclide))},leakage");
        for (var k = 0; k < r.TimesSeconds.Count; k++)
        {
            csv.AppendLine(string.Join(',', new[] { r.TimesSeconds[k], r.Exposure(k) }
                .Concat(r.Abundances[k]).Append(r.Leakage[k]).Select(v => v.ToString("R", c))));
        }

        try
        {
            File.WriteAllText(path, csv.ToString());
            Status = $"Exported {r.TimesSeconds.Count} times to {Path.GetFileName(path)}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"Error: {ex.Message}";
        }
    }

    private static LeadCycleFluxRow ToRow(LeadCycleResult r) => new(
        r.Parameters.Flux,
        r.Parameters.Flux / LeadCycleCalculator.ThermalVelocity,
        PlaybackFormatting.Seconds(r.ReferenceTimeSeconds),
        100 * r.At(new(82, 206)), 100 * r.At(new(82, 207)), 100 * r.At(new(82, 208)), 100 * r.At(new(83, 209)),
        100 * r.At(new(83, 210)), 100 * r.At(new(84, 210)), 100 * HeavyLead(r));

    /// <summary>²⁰⁹Pb + ²¹⁰Pb + ²¹¹Pb: matter that moved along the lead chain beyond ²⁰⁸Pb.</summary>
    private static double HeavyLead(LeadCycleResult r) => r.At(new(82, 209)) + r.At(new(82, 210)) + r.At(new(82, 211));

    private static string HalfLife(LeadCycleNuclide n) => n.HalfLifeSeconds > 0 ? PlaybackFormatting.Seconds(n.HalfLifeSeconds) : "stable";

    private static string Percent(double fraction) => (100 * fraction).ToString("G3", CultureInfo.CurrentCulture) + " %";
}
