using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using AstroNucleaus.Application.IProcess;
using AstroNucleaus.Application.SProcess;
using AstroNucleaus.Domain.IProcess;
using AstroNucleaus.Domain.RProcess;
using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Wpf.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AstroNucleaus.Wpf.ViewModels;

/// <summary>
/// Inputs, run and results of the one-zone i-process; the REACLIB file is shared with the r-process page.
/// </summary>
public partial class IProcessViewModel : ObservableObject
{
    private const double KeVPerGK = 86.17333262;

    private readonly IProcessService _service;
    private readonly IFileDialogService _fileDialogs;
    private CancellationTokenSource? _cts;

    public IProcessViewModel(IProcessService service, IFileDialogService fileDialogs)
    {
        _service = service;
        _fileDialogs = fileDialogs;
        RefreshStatus();
    }

    public IReadOnlyList<int> MaxZOptions { get; } = [42, 50, 56, 64, 72, 83];

    public IReadOnlyList<CompositionOption> CompositionOptions { get; } =
    [
        new(InitialComposition.Solar, "Solar mix (Fe–Bi, scaled to ⁵⁶Fe)"),
        new(InitialComposition.Fe56Seed, "⁵⁶Fe seed only"),
    ];

    public ObservableCollection<RProcessAbundance> TableRows { get; } = [];

    public ObservableCollection<string> Warnings { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KTText))]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    private double _temperatureGK = 0.2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeutronDensityText))]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    private double _log10NeutronDensity = 14;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    private double _exposure = 2;

    [ObservableProperty]
    private InitialComposition _composition = InitialComposition.Solar;

    [ObservableProperty]
    private int _maxZ = 83;

    [ObservableProperty]
    private double _decayYears = 1e10;

    [ObservableProperty]
    private bool _significantOnly = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    private bool _hasReaclib;

    [ObservableProperty]
    private string _reaclibText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyPropertyChangedFor(nameof(NeutronsCapturedText))]
    [NotifyPropertyChangedFor(nameof(MeanAText))]
    [NotifyPropertyChangedFor(nameof(BottleneckText))]
    [NotifyPropertyChangedFor(nameof(BariumRatiosText))]
    [NotifyPropertyChangedFor(nameof(ConditionsText))]
    [NotifyPropertyChangedFor(nameof(DataText))]
    [NotifyPropertyChangedFor(nameof(Abundances))]
    [NotifyPropertyChangedFor(nameof(Chains))]
    [NotifyPropertyChangedFor(nameof(Elements))]
    [NotifyCanExecuteChangedFor(nameof(ExportCsvCommand))]
    private IProcessResult? _result;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportReaclibCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadReaclibCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private bool _isProgressIndeterminate;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    public bool HasResult => Result is not null;

    public IReadOnlyList<RProcessAbundance>? Abundances => Result?.Abundances;

    /// <summary>Animated chart of nuclides for the Path tab: irradiation, then decay.</summary>
    public NuclidePlaybackViewModel Playback { get; } = new();

    partial void OnResultChanged(IProcessResult? value) => Playback.Load(value is null ? null : ToPlayback(value));

    private static PlaybackData ToPlayback(IProcessResult r)
    {
        var nuclides = r.Abundances
            .Select(a => new PlaybackNuclide(
                a.Nuclide,
                double.IsPositiveInfinity(a.BetaHalfLifeSeconds),
                (double.IsPositiveInfinity(a.BetaHalfLifeSeconds) ? "no β decay" : $"T½(β) = {PlaybackFormatting.Seconds(a.BetaHalfLifeSeconds)}")
                + "\n" + (a.NeutronSeparationMeV is { } sn ? $"S_n = {sn:0.000} MeV" : "S_n: no mass")))
            .ToList();

        var frames = r.FrameInfos;
        string Describe(int k, double f)
        {
            var i0 = frames[k];
            var i1 = frames[k + 1];
            var phase = i1.IsIrradiation
                ? $"Neutron irradiation (n_n = {r.Parameters.NeutronDensity:0.0E+0} cm⁻³, T = {r.Parameters.TemperatureGK:0.##} GK)"
                : "β decay after the irradiation";
            return $"{phase} · ⟨Z⟩ = {i0.MeanZ + (i1.MeanZ - i0.MeanZ) * f:0.0} · ⟨A⟩ = {i0.MeanA + (i1.MeanA - i0.MeanA) * f:0.0}";
        }

        var end = Math.Max(0, frames.ToList().FindLastIndex(fi => fi.IsIrradiation));
        return new PlaybackData(
            "Abundances on the chart of nuclides: irradiation, then decay",
            "Y/Y₀(⁵⁶Fe)",
            nuclides,
            frames.Select(fi => fi.TimeSeconds).ToList(),
            r.FrameAbundances,
            null,
            Describe,
            PlaybackFormatting.Seconds,
            end)
        {
            PhaseBoundary = end,
            PhasesName = "Irradiation | decay",
            DefaultPace = PlaybackPace.Phases,
        };
    }

    public IReadOnlyList<MassChainAbundance>? Chains => Result?.MassChains;

    public string KTText => $"kT = {TemperatureGK * KeVPerGK:0} keV";

    public string NeutronDensityText => $"n_n = {Math.Pow(10, Log10NeutronDensity):0.0E+0} cm⁻³";

    public string DurationText => Log10NeutronDensity > 0 && TemperatureGK > 0
        ? $"Irradiation time: {PlaybackFormatting.Seconds(CurrentParameters().DurationSeconds)}"
        : string.Empty;

    public IReadOnlyList<IProcessElement>? Elements => Result?.Elements;

    public string NeutronsCapturedText => Result is { } r ? $"{r.NeutronsCapturedPerNucleus:0.0}" : "–";

    public string MeanAText => Result is { } r ? $"{r.MeanADecayed:0.0}" : "–";

    public string BottleneckText => Result?.N82Bottleneck?.ToString() ?? "–";

    /// <summary>[Ba/La] and [Ba/Eu], the usual indicators that separate i-, s- and r-process patterns.</summary>
    public string BariumRatiosText => Result is { } r ? $"{Dex(r.Bracket(56, 57))} · {Dex(r.Bracket(56, 63))}" : "–";

    private static string Dex(double? value) => value is { } v ? v.ToString("+0.00;-0.00;0.00", CultureInfo.CurrentCulture) : "–";

    public string ConditionsText => Result is { } r
        ? $"T = {r.Parameters.TemperatureGK:0.##} GK (kT = {r.KTkeV:0} keV) · n_n = {r.Parameters.NeutronDensity:0.0E+0} cm⁻³ · " +
          $"τ = {r.Parameters.Exposure:0.##} mb⁻¹ in {PlaybackFormatting.Seconds(r.Parameters.DurationSeconds)}, " +
          $"then {r.Parameters.DecayYears:0.##E+0} yr of decay · {r.NetworkSize} nuclides"
        : string.Empty;

    public string DataText => Result?.DataDescription ?? string.Empty;

    partial void OnStatusChanged(string value) => HasError = value.StartsWith("Error", StringComparison.Ordinal);

    partial void OnSignificantOnlyChanged(bool value) => RebuildTable();

    /// <summary>Re-reads whether a REACLIB file is present (it can also be loaded on the r-process page).</summary>
    public void RefreshStatus()
    {
        var status = _service.GetStatus();
        HasReaclib = status.HasReaclib;
        ReaclibText = status.ReaclibFile is { } file
            ? $"{file}{(status.ReaclibImported is { } when ? $", imported {when:g}" : string.Empty)}"
            : "No REACLIB file yet — download it or load your own.";
        if (!IsBusy && (string.IsNullOrEmpty(Status) || Status.StartsWith("Load a REACLIB", StringComparison.Ordinal)))
            Status = HasReaclib ? "Set T, n_n and exposure, then run." : "Load a REACLIB file to start.";
    }

    private bool CanImport() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task DownloadReaclibAsync()
    {
        await RunBusyAsync("Downloading REACLIB…", async ct =>
        {
            var progress = new Progress<SProcessProgress>(p =>
            {
                Status = p.Stage;
                IsProgressIndeterminate = p.Fraction is null;
                Progress = (p.Fraction ?? 0) * 100;
            });
            await _service.DownloadReaclibAsync(progress, ct);
            RefreshStatus();
            Status = "REACLIB downloaded and checked. Set T, n_n and exposure, then run.";
        });
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportReaclibAsync()
    {
        var path = _fileDialogs.OpenFile("Open REACLIB file", "REACLIB files (*.*)|*.*");
        if (path is null)
            return;

        await RunBusyAsync("Checking the REACLIB file…", async ct =>
        {
            await _service.ImportReaclibAsync(path, ct);
            RefreshStatus();
            Status = $"REACLIB file {Path.GetFileName(path)} imported.";
        });
    }

    private IProcessParameters CurrentParameters() => new()
    {
        TemperatureGK = TemperatureGK,
        NeutronDensity = Math.Pow(10, Log10NeutronDensity),
        Exposure = Exposure,
        Composition = Composition,
        MaxZ = MaxZ,
        DecayYears = DecayYears,
    };

    private bool CanRun() => !IsBusy && HasReaclib;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        var parameters = CurrentParameters();
        var errors = parameters.Validate();
        if (errors.Count > 0)
        {
            Status = "Error: " + string.Join(" ", errors);
            return;
        }

        await RunBusyAsync("Starting…", async ct =>
        {
            var stopwatch = Stopwatch.StartNew();
            var progress = new Progress<SProcessProgress>(p =>
            {
                Status = p.Stage;
                IsProgressIndeterminate = p.Fraction is null;
                Progress = (p.Fraction ?? 0) * 100;
            });

            Result = await _service.RunAsync(parameters, progress, ct);
            RebuildTable();
            Warnings.Clear();
            foreach (var warning in Result.Warnings)
                Warnings.Add(warning);
            Status = $"Done in {stopwatch.Elapsed.TotalSeconds:0.0} s: {Result.NeutronsCapturedPerNucleus:0.0} neutrons per nucleus, " +
                     $"⟨A⟩ = {Result.MeanADecayed:0.0} after decay";
        });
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
        var path = _fileDialogs.SaveFile("Export i-process abundances", "CSV files (*.csv)|*.csv",
            string.Create(c, $"iprocess_T{r.Parameters.TemperatureGK:0.##}_nn{Math.Log10(r.Parameters.NeutronDensity):0.##}_tau{r.Parameters.Exposure:0.##}.csv"));
        if (path is null)
            return;

        var csv = new StringBuilder();
        csv.AppendLine(c, $"# i-process network: T = {r.Parameters.TemperatureGK} GK, n_n = {r.Parameters.NeutronDensity:R} cm-3, exposure = {r.Parameters.Exposure} mb-1, duration = {r.Parameters.DurationSeconds:R} s, initial heavy nuclei: {r.Parameters.Composition}, decay = {r.Parameters.DecayYears} yr");
        csv.AppendLine("Z,N,A,nuclide,Y_end,Y_decayed,beta_half_life_s,Sn_MeV");
        foreach (var a in r.Abundances)
        {
            csv.AppendLine(c,
                $"{a.Nuclide.Z},{a.Nuclide.N},{a.Nuclide.A},{a.Nuclide},{a.AtFreezeOut:R},{a.Decayed:R}," +
                $"{(double.IsPositiveInfinity(a.BetaHalfLifeSeconds) ? "stable" : a.BetaHalfLifeSeconds.ToString("R", c))},{a.NeutronSeparationMeV?.ToString("R", c)}");
        }

        try
        {
            File.WriteAllText(path, csv.ToString());
            Status = $"Exported {r.Abundances.Count} nuclides to {Path.GetFileName(path)}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"Error: {ex.Message}";
        }
    }

    private async Task RunBusyAsync(string startStatus, Func<CancellationToken, Task> action)
    {
        _cts = new CancellationTokenSource();
        IsBusy = true;
        IsProgressIndeterminate = true;
        Progress = 0;
        Status = startStatus;
        try
        {
            await action(_cts.Token);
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
            IsProgressIndeterminate = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void RebuildTable()
    {
        TableRows.Clear();
        if (Result is null)
            return;

        foreach (var a in Result.Abundances
                     .Where(a => !SignificantOnly || a.AtFreezeOut > 1e-6 || a.Decayed > 1e-6)
                     .OrderBy(a => a.Nuclide.Z).ThenBy(a => a.Nuclide.A))
        {
            TableRows.Add(a);
        }
    }
}
