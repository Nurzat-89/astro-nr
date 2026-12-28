using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using AstroNucleaus.Application.Comparison;
using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Wpf.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AstroNucleaus.Wpf.ViewModels;

public sealed record ScaleOption(ComparisonScale Scale, string Name);

public sealed record CompositionOption(InitialComposition Composition, string Name);

public sealed record MacsOption(MacsLibrary Library, string Name);

/// <summary>Comparison of the s-process result with data from other studies.</summary>
public partial class SProcessViewModel
{
    private readonly IReferenceDataStore _referenceStore;

    public ObservableCollection<ReferenceDatasetViewModel> References { get; } = [];

    public IReadOnlyList<ScaleOption> ScaleOptions { get; } =
    [
        new(ComparisonScale.RelativeToFe56, "Y/Y₀(⁵⁶Fe)"),
        new(ComparisonScale.MassFraction, "Mass fraction X"),
        new(ComparisonScale.NormalizedToNuclide, "Normalised to an isotope"),
    ];

    public IReadOnlyList<QuantityOption> QuantityOptions => ReferenceDatasetViewModel.QuantityOptions;

    /// <summary>Stable nuclides of the current result, to normalise to.</summary>
    [ObservableProperty]
    private IReadOnlyList<Nuclide> _normalizationOptions = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNormalized))]
    private ComparisonScale _selectedScale = ComparisonScale.RelativeToFe56;

    [ObservableProperty]
    private Nuclide? _normalizeTo;

    [ObservableProperty]
    private IReadOnlyList<AbundancePoint>? _plotPoints;

    [ObservableProperty]
    private IReadOnlyList<ReferenceSeries>? _plotReferences;

    /// <summary>Show this calculation on the Abundances plot (references can be shown alone).</summary>
    [ObservableProperty]
    private bool _showModel = true;

    /// <summary>Connect isotopes of the same element on the Abundances plot.</summary>
    [ObservableProperty]
    private bool _showLines = true;

    /// <summary>Abundances plot: one point per element (sum over isotopes) against Z.</summary>
    [ObservableProperty]
    private bool _plotByElement;

    partial void OnPlotByElementChanged(bool value) => RefreshComparison();

    [ObservableProperty]
    private string _plotYAxisTitle = "Y / Y₀(⁵⁶Fe)";

    [ObservableProperty]
    private string _plotNotes = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveReferenceCommand))]
    private ReferenceDatasetViewModel? _selectedReference;

    [ObservableProperty]
    private IReadOnlyList<ComparisonRow> _comparisonRows = [];

    [ObservableProperty]
    private string _matchedText = "–";

    [ObservableProperty]
    private string _meanDexText = "–";

    [ObservableProperty]
    private string _rmsDexText = "–";

    [ObservableProperty]
    private string _largestText = "–";

    [ObservableProperty]
    private string _comparisonMessage = "Add reference data, run a calculation, and select a dataset to compare.";

    public bool IsNormalized => SelectedScale == ComparisonScale.NormalizedToNuclide;

    partial void OnSelectedScaleChanged(ComparisonScale value) => RefreshComparison();

    partial void OnNormalizeToChanged(Nuclide? value) => RefreshComparison();

    partial void OnShowDecayedChanged(bool value) => RefreshComparison();

    partial void OnSelectedReferenceChanged(ReferenceDatasetViewModel? value) => RefreshComparison();

    private async Task LoadReferencesAsync()
    {
        try
        {
            foreach (var dataset in await _referenceStore.LoadAllAsync())
                AddReferenceViewModel(dataset);
            SelectedReference ??= References.FirstOrDefault();
            RefreshComparison();
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            ComparisonMessage = $"Could not read the saved reference data: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AddReferenceAsync()
    {
        var path = _fileDialogs.OpenFile(
            "Add abundances from another study (Z, A, value  or  Ge-70 value)",
            "Data files (*.csv;*.txt;*.dat;*.tsv)|*.csv;*.txt;*.dat;*.tsv|All files (*.*)|*.*");
        if (path is null)
            return;

        try
        {
            var dataset = await _referenceStore.ImportAsync(path);
            var vm = AddReferenceViewModel(dataset);
            SelectedReference = vm;
            Status = $"Added {dataset.Name}: {dataset.Points.Count} isotopes. Check its quantity on the Compare tab.";
            RefreshComparison();
        }
        catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
        {
            Status = $"Error: {Path.GetFileName(path)}: {ex.Message}";
        }
    }

    private bool CanRemoveReference(ReferenceDatasetViewModel? vm) => (vm ?? SelectedReference) is not null;

    [RelayCommand(CanExecute = nameof(CanRemoveReference))]
    private async Task RemoveReferenceAsync(ReferenceDatasetViewModel? vm)
    {
        vm ??= SelectedReference;
        if (vm is null)
            return;

        await _referenceStore.RemoveAsync(vm.Id);
        vm.PropertyChanged -= OnReferencePropertyChanged;
        References.Remove(vm);
        OnPropertyChanged(nameof(AllReferencesVisible));
        if (SelectedReference == vm)
            SelectedReference = References.FirstOrDefault();
        RefreshComparison();
    }

    private ReferenceDatasetViewModel AddReferenceViewModel(ReferenceDataset dataset)
    {
        var vm = new ReferenceDatasetViewModel(dataset, References.Count, d => _referenceStore.UpdateAsync(d));
        vm.PropertyChanged += OnReferencePropertyChanged;
        References.Add(vm);
        OnPropertyChanged(nameof(AllReferencesVisible));
        return vm;
    }

    private bool _changingAllVisibility;

    /// <summary>
    /// Shows or hides all reference datasets on the plot: true when all are shown, false when none, null when some.
    /// </summary>
    public bool? AllReferencesVisible
    {
        get => References.Count == 0 || References.All(r => !r.IsVisible) ? false
            : References.All(r => r.IsVisible) ? true
            : null;
        set
        {
            if (value is not { } visible)
                return;

            _changingAllVisibility = true;
            try
            {
                foreach (var reference in References)
                    reference.IsVisible = visible;
            }
            finally
            {
                _changingAllVisibility = false;
            }

            OnPropertyChanged();
            RefreshComparison();
        }
    }

    private void OnReferencePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReferenceDatasetViewModel.IsVisible) && !_changingAllVisibility)
            OnPropertyChanged(nameof(AllReferencesVisible));

        if (!_changingAllVisibility
            && e.PropertyName is nameof(ReferenceDatasetViewModel.IsVisible) or nameof(ReferenceDatasetViewModel.Quantity)
                or nameof(ReferenceDatasetViewModel.Name))
        {
            RefreshComparison();
        }
    }

    /// <summary>Rebuilds the plot series and the comparison table for the current scale.</summary>
    private void RefreshComparison()
    {
        var result = Result;
        var decayed = ShowDecayed;
        var cutoff = SProcessCalculator.DecayCutoffYears * StellarCoreModel.SecondsPerYear;

        // Model values (decayed: stable or long-lived nuclides only).
        var modelAbundances = result?.Abundances
            .Where(a => !decayed || a.IsStable || a.HalfLifeSeconds > cutoff)
            .ToList() ?? [];
        var modelInput = modelAbundances.Select(a => (
            a.Nuclide,
            decayed ? a.DecayedRelativeToInitialFe56 : a.RelativeToInitialFe56,
            decayed ? a.DecayedMassFraction : a.FinalMassFraction));

        var stable = modelAbundances.Where(a => a.IsStable && (decayed ? a.DecayedRelativeToInitialFe56 : a.RelativeToInitialFe56) > 0)
            .Select(a => a.Nuclide).OrderBy(n => n).ToList();
        if (!stable.SequenceEqual(NormalizationOptions))
            NormalizationOptions = stable;
        if (NormalizeTo is null || !stable.Contains(NormalizeTo.Value))
        {
            var preferred = new Nuclide(26, 56);
            NormalizeTo = stable.Contains(preferred) ? preferred : stable.FirstOrDefault();
            if (NormalizeTo is null && stable.Count > 0)
                return; // OnNormalizeToChanged refreshes
        }

        var normalizeTo = SelectedScale == ComparisonScale.NormalizedToNuclide ? NormalizeTo : null;
        var model = AbundanceComparison.ModelSeries(modelInput, SelectedScale, normalizeTo);
        var details = modelAbundances.ToDictionary(
            a => a.Nuclide,
            a => HalfLifeDetails(a) + $"\nMACS = {a.CaptureBarns * 1000:0.###} mb");
        var stableSet = modelAbundances.Where(a => a.IsStable).Select(a => a.Nuclide).ToHashSet();

        if (result is null)
        {
            PlotPoints = null;
        }
        else if (PlotByElement)
        {
            // One point per element (key: Z with A = 0): the sum over its isotopes on the chosen scale.
            var isotopes = model.GroupBy(m => m.Nuclide.Z).ToDictionary(g => g.Key, g => g.Count(m => m.Value > 0));
            PlotPoints = ElementAbundance.Sum(model, requireComplete: false)
                .Select(e => new AbundancePoint(new Nuclide(e.Z, 0), e.Value, true, $"sum over {isotopes[e.Z]} isotopes"))
                .ToList();
        }
        else
        {
            PlotPoints = model.Select(m => new AbundancePoint(m.Nuclide, m.Value, stableSet.Contains(m.Nuclide), details.GetValueOrDefault(m.Nuclide, string.Empty))).ToList();
        }
        PlotYAxisTitle = SelectedScale switch
        {
            ComparisonScale.MassFraction => decayed ? "Mass fraction X, decayed" : "Mass fraction X, end of He burning",
            ComparisonScale.NormalizedToNuclide => $"Y / Y({normalizeTo})" + (decayed ? ", decayed" : string.Empty),
            _ => decayed ? "Y / Y₀(⁵⁶Fe), decayed" : "Y / Y₀(⁵⁶Fe), end of He burning",
        };

        // Reference series on the same scale.
        var series = new List<ReferenceSeries>();
        var notes = new List<string>();
        var hidden = new List<(string Name, string Reason)>();
        foreach (var reference in References.Where(r => r.IsVisible))
        {
            var dataset = reference.Dataset with { Name = reference.Name, Quantity = reference.Quantity };
            var (points, incompatible) = AbundanceComparison.ReferenceSeries(dataset, SelectedScale, normalizeTo);
            if (incompatible is not null)
            {
                hidden.Add((reference.Name, incompatible));
            }
            else if (PlotByElement)
            {
                // Only elements whose main isotopes are all listed; a partial sum would be too small.
                var elements = ElementAbundance.Sum(points, requireComplete: true);
                var skipped = points.Select(p => p.Nuclide.Z).Distinct().Count() - elements.Count;
                if (skipped > 0)
                    notes.Add($"{reference.Name}: {skipped} element(s) not shown — not all their isotopes are given.");
                series.Add(new ReferenceSeries(reference.Name, reference.Color, reference.Shape,
                    elements.Select(e => (new Nuclide(e.Z, 0), e.Value)).ToList()));
            }
            else
            {
                series.Add(new ReferenceSeries(reference.Name, reference.Color, reference.Shape, points));
            }
        }

        // One line when several datasets cannot be shown on this scale, instead of one sentence each.
        if (hidden.Count > 2)
        {
            notes.Insert(0, $"{hidden.Count} reference datasets are not shown: they are not given in this unit. " +
                            "Switch the scale to “Mass fraction X” or “Normalised to an isotope” to show them.");
        }
        else
        {
            notes.InsertRange(0, hidden.Select(h => h.Reason));
        }

        PlotReferences = series;
        PlotNotes = string.Join("  ", notes);

        // Table for the selected dataset.
        if (SelectedReference is not { } selected)
        {
            ComparisonRows = [];
            MatchedText = MeanDexText = RmsDexText = LargestText = "–";
            ComparisonMessage = References.Count == 0
                ? "Add reference data (a CSV or text file from a paper, code or database) to compare it with this calculation."
                : "Select a dataset.";
            return;
        }

        var selectedDataset = selected.Dataset with { Name = selected.Name, Quantity = selected.Quantity };
        var (referencePoints, problem) = AbundanceComparison.ReferenceSeries(selectedDataset, SelectedScale, normalizeTo);
        var comparison = AbundanceComparison.Compare(model, referencePoints, problem);

        ComparisonRows = comparison.Rows;
        MatchedText = comparison.Matched.ToString(System.Globalization.CultureInfo.CurrentCulture);
        MeanDexText = double.IsNaN(comparison.MeanAbsoluteDex) ? "–" : $"{comparison.MeanAbsoluteDex:0.00} dex";
        RmsDexText = double.IsNaN(comparison.RmsDex) ? "–" : $"{comparison.RmsDex:0.00} dex";
        LargestText = comparison.LargestDeviation is { } worst ? $"{worst.Nuclide}: {worst.Dex:+0.00;-0.00} dex" : "–";
        ComparisonMessage = comparison.Incompatible
            ?? (result is null ? "Run a calculation to compare."
                : comparison.Matched == 0 ? "No isotope is present in both the calculation and this dataset."
                : $"This work / {selected.Name} on the scale “{ScaleOptions.First(o => o.Scale == SelectedScale).Name}”" +
                  (decayed ? " (decayed)." : " (end of He burning)."));
    }
}
