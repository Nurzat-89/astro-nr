using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Comparison;

/// <summary>The scale on which a calculation and reference data are compared.</summary>
public enum ComparisonScale
{
    /// <summary>Y/Y₀(⁵⁶Fe); references must be given in the same unit.</summary>
    RelativeToFe56,

    /// <summary>Mass fraction X; references must be mass fractions.</summary>
    MassFraction,

    /// <summary>
    /// Number abundance divided by that of one isotope (Y_i / Y_ref). Works with any reference unit, because
    /// mass fractions are first turned into number abundances (X/A); compares the shape of the distributions.
    /// </summary>
    NormalizedToNuclide,
}

/// <summary>One isotope present in both the calculation and the reference.</summary>
/// <param name="Ratio">Calculation / reference.</param>
/// <param name="Dex">log₁₀(Ratio).</param>
public sealed record ComparisonRow(Nuclide Nuclide, double Model, double Reference, double Ratio, double Dex);

/// <summary>Agreement between a calculation and one reference dataset.</summary>
/// <param name="MeanAbsoluteDex">Mean of |log₁₀(model/reference)|.</param>
/// <param name="RmsDex">Root mean square of log₁₀(model/reference).</param>
/// <param name="Incompatible">Why the dataset cannot be shown on this scale, or null.</param>
public sealed record ComparisonResult(
    IReadOnlyList<ComparisonRow> Rows,
    double MeanAbsoluteDex,
    double RmsDex,
    ComparisonRow? LargestDeviation,
    string? Incompatible)
{
    public int Matched => Rows.Count;
}

/// <summary>
/// Puts a calculation and reference data on one scale and compares them isotope by isotope.
/// </summary>
public static class AbundanceComparison
{
    /// <summary>
    /// Model values on the given scale.
    /// <paramref name="numberAbundance"/> is Y/Y₀(⁵⁶Fe) and <paramref name="massFraction"/> is X of each nuclide.
    /// </summary>
    public static IReadOnlyList<(Nuclide Nuclide, double Value)> ModelSeries(
        IEnumerable<(Nuclide Nuclide, double NumberAbundance, double MassFraction)> model,
        ComparisonScale scale,
        Nuclide? normalizeTo = null)
    {
        var items = model.ToList();
        switch (scale)
        {
            case ComparisonScale.RelativeToFe56:
                return items.Select(m => (m.Nuclide, m.NumberAbundance)).ToList();
            case ComparisonScale.MassFraction:
                return items.Select(m => (m.Nuclide, m.MassFraction)).ToList();
            default:
                if (normalizeTo is not { } reference)
                    return [];
                var denominator = items.FirstOrDefault(m => m.Nuclide == reference).NumberAbundance;
                return denominator > 0
                    ? items.Select(m => (m.Nuclide, m.NumberAbundance / denominator)).ToList()
                    : [];
        }
    }

    /// <summary>Reference values on the given scale, or an explanation why they cannot be shown on it.</summary>
    public static (IReadOnlyList<(Nuclide Nuclide, double Value)> Points, string? Incompatible) ReferenceSeries(
        ReferenceDataset dataset,
        ComparisonScale scale,
        Nuclide? normalizeTo = null)
    {
        // Zeros are kept: they mark an isotope as given (e.g. the r-process part of an s-only isotope), which matters for
        // element sums; plots and statistics skip them because they need positive values.
        var points = dataset.Points.Where(p => p.Value >= 0 && double.IsFinite(p.Value)).ToList();
        switch (scale)
        {
            case ComparisonScale.RelativeToFe56:
                return dataset.Quantity == AbundanceQuantity.RelativeToFe56
                    ? (points.Select(p => (p.Nuclide, p.Value)).ToList(), null)
                    : ([], $"{dataset.Name} is not given as Y/Y₀(⁵⁶Fe); normalise to an isotope to compare it.");

            case ComparisonScale.MassFraction:
                return dataset.Quantity == AbundanceQuantity.MassFraction
                    ? (points.Select(p => (p.Nuclide, p.Value)).ToList(), null)
                    : ([], $"{dataset.Name} is not given as mass fractions; normalise to an isotope to compare it.");

            default:
                if (normalizeTo is not { } reference)
                    return ([], "Choose the isotope to normalise to.");

                // Number abundance up to a constant: X/A for mass fractions, the value itself otherwise.
                double Number(ReferencePoint p) =>
                    dataset.Quantity == AbundanceQuantity.MassFraction ? p.Value / p.Nuclide.A : p.Value;

                var denominatorPoint = points.FirstOrDefault(p => p.Nuclide == reference && p.Value > 0);
                if (denominatorPoint is null)
                    return ([], $"{dataset.Name} has no value for {reference}; choose another isotope to normalise to.");

                var denominator = Number(denominatorPoint);
                return (points.Select(p => (p.Nuclide, Number(p) / denominator)).ToList(), null);
        }
    }

    /// <summary>Compares model and reference values of the isotopes present (and positive) in both.</summary>
    public static ComparisonResult Compare(
        IReadOnlyList<(Nuclide Nuclide, double Value)> model,
        IReadOnlyList<(Nuclide Nuclide, double Value)> reference,
        string? incompatible = null)
    {
        if (incompatible is not null)
            return new ComparisonResult([], double.NaN, double.NaN, null, incompatible);

        var modelByNuclide = model.Where(m => m.Value > 0).GroupBy(m => m.Nuclide).ToDictionary(g => g.Key, g => g.First().Value);
        var rows = reference
            .Where(r => r.Value > 0 && modelByNuclide.ContainsKey(r.Nuclide))
            .Select(r =>
            {
                var m = modelByNuclide[r.Nuclide];
                var ratio = m / r.Value;
                return new ComparisonRow(r.Nuclide, m, r.Value, ratio, Math.Log10(ratio));
            })
            .OrderBy(r => r.Nuclide)
            .ToList();

        if (rows.Count == 0)
            return new ComparisonResult(rows, double.NaN, double.NaN, null, null);

        return new ComparisonResult(
            rows,
            rows.Average(r => Math.Abs(r.Dex)),
            Math.Sqrt(rows.Average(r => r.Dex * r.Dex)),
            rows.MaxBy(r => Math.Abs(r.Dex)),
            null);
    }
}
