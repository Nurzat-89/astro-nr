using System.Diagnostics;
using System.Windows.Media;
using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Wpf.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AstroNucleaus.Wpf.ViewModels;

public sealed record QuantityOption(AbundanceQuantity Quantity, string Name);

/// <summary>One imported dataset from another study, as shown in the lists and on the plot.</summary>
public partial class ReferenceDatasetViewModel : ObservableObject
{
    private static readonly Color[] Colors =
    [
        Color.FromRgb(0x11, 0x18, 0x27), Color.FromRgb(0xB4, 0x53, 0x09), Color.FromRgb(0x0E, 0x74, 0x90),
        Color.FromRgb(0x9D, 0x17, 0x4D), Color.FromRgb(0x4D, 0x7C, 0x0F), Color.FromRgb(0x6B, 0x72, 0x80),
    ];

    private readonly Func<ReferenceDataset, Task> _save;
    private ReferenceDataset _dataset;

    public ReferenceDatasetViewModel(ReferenceDataset dataset, int index, Func<ReferenceDataset, Task> save)
    {
        _dataset = dataset;
        _save = save;
        _name = dataset.Name;
        _quantity = dataset.Quantity;
        _linkText = dataset.Url ?? string.Empty;
        Color = Colors[index % Colors.Length];
        Shape = (ReferenceShape)(index % Enum.GetValues<ReferenceShape>().Length);
        Brush = new SolidColorBrush(Color);
        Brush.Freeze();
    }

    public static IReadOnlyList<QuantityOption> QuantityOptions { get; } =
    [
        new(AbundanceQuantity.RelativeToFe56, "Y/Y₀(⁵⁶Fe)"),
        new(AbundanceQuantity.MassFraction, "Mass fraction X"),
        new(AbundanceQuantity.NumberAbundance, "Number abundance (any unit)"),
    ];

    public ReferenceDataset Dataset => _dataset;

    public Guid Id => _dataset.Id;

    public Color Color { get; }

    public SolidColorBrush Brush { get; }

    public ReferenceShape Shape { get; }

    public string ShapeGlyph => Shape switch
    {
        ReferenceShape.Square => "■",
        ReferenceShape.Triangle => "▲",
        ReferenceShape.Cross => "✕",
        ReferenceShape.Circle => "○",
        ReferenceShape.Plus => "+",
        ReferenceShape.TriangleDown => "▼",
        ReferenceShape.Star => "✳",
        _ => "◆",
    };

    public string Info => $"{_dataset.Points.Count} isotopes · {_dataset.Source}";

    /// <summary>Web page of the study: the given URL, or a DOI / arXiv link found in the source.</summary>
    public string? Link => _dataset.FindLink();

    public bool HasLink => Link is not null;

    /// <summary>Editable link text; empty uses the link found in the source.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Link))]
    [NotifyPropertyChangedFor(nameof(HasLink))]
    [NotifyCanExecuteChangedFor(nameof(OpenLinkCommand))]
    private string _linkText = string.Empty;

    partial void OnLinkTextChanged(string value)
    {
        var url = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (url != _dataset.Url)
            _ = SaveAsync(_dataset with { Url = url });
    }

    [RelayCommand(CanExecute = nameof(HasLink))]
    private void OpenLink()
    {
        // Only http(s) links reach here (ReferenceLinks), so the shell opens them in the browser.
        if (Link is { } link)
            Process.Start(new ProcessStartInfo(link) { UseShellExecute = true });
    }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private AbundanceQuantity _quantity;

    [ObservableProperty]
    private bool _isVisible = true;

    partial void OnNameChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            _ = SaveAsync(_dataset with { Name = value.Trim() });
    }

    partial void OnQuantityChanged(AbundanceQuantity value) => _ = SaveAsync(_dataset with { Quantity = value });

    private async Task SaveAsync(ReferenceDataset updated)
    {
        _dataset = updated;
        await _save(updated);
    }
}
