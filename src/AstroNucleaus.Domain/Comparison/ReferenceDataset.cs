using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Domain.Comparison;

/// <summary>What the values of a reference dataset mean.</summary>
public enum AbundanceQuantity
{
    /// <summary>Number abundance relative to the initial ⁵⁶Fe, Y/Y₀(⁵⁶Fe) — the unit of this application.</summary>
    RelativeToFe56,

    /// <summary>Mass fraction X.</summary>
    MassFraction,

    /// <summary>Number abundance in any unit (only its shape is compared, after normalising to one isotope).</summary>
    NumberAbundance,
}

/// <summary>One value of a reference dataset.</summary>
public sealed record ReferencePoint(Nuclide Nuclide, double Value);

/// <summary>
/// Abundances from another study (paper, code, database), to be compared with a calculation.
/// </summary>
/// <param name="Source">Where the data comes from, e.g. the file name or a citation.</param>
public sealed record ReferenceDataset(
    Guid Id,
    string Name,
    string Source,
    AbundanceQuantity Quantity,
    IReadOnlyList<ReferencePoint> Points)
{
    /// <summary>Web page of the study (article, preprint, database entry); null if not given.</summary>
    public string? Url { get; init; }

    /// <summary>
    /// <see cref="Url"/>, or else a link derived from the source text (an http(s) address, a DOI or an arXiv identifier).
    /// </summary>
    public string? FindLink() => ReferenceLinks.Normalize(Url) ?? ReferenceLinks.Find(Source);
}
