using System.Text.RegularExpressions;

namespace AstroNucleaus.Domain.Comparison;

/// <summary>Turns citations into web links: http(s) addresses, DOIs and arXiv identifiers.</summary>
public static partial class ReferenceLinks
{
    /// <summary>
    /// A web link for a URL, "doi:…", a bare DOI or "arXiv:…" given by the user; null if it is none of these.
    /// Only http and https links are returned.
    /// </summary>
    public static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        text = text.Trim();
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
            return uri.Scheme is "http" or "https" ? uri.AbsoluteUri : Find(text);

        return Find(text);
    }

    /// <summary>The first web link found in a citation, preferring an explicit address, then a DOI, then arXiv.</summary>
    public static string? Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        if (UrlRegex().Match(text) is { Success: true } url)
            return url.Value.TrimEnd('.', ',', ';', ')');

        if (DoiRegex().Match(text) is { Success: true } doi)
            return "https://doi.org/" + doi.Groups["doi"].Value.TrimEnd('.', ',', ';', ')');

        if (ArxivRegex().Match(text) is { Success: true } arxiv)
            return "https://arxiv.org/abs/" + arxiv.Groups["id"].Value;

        return null;
    }

    [GeneratedRegex(@"https?://[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"\b(?:doi:\s*)?(?<doi>10\.\d{4,9}/[^\s""<>]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DoiRegex();

    // New style 2107.12037(v2) or old style astro-ph/0609788.
    [GeneratedRegex(@"arXiv:\s*(?<id>\d{4}\.\d{4,5}(?:v\d+)?|[a-z\-]+(?:\.[A-Z]{2})?/\d{7}(?:v\d+)?)", RegexOptions.IgnoreCase)]
    private static partial Regex ArxivRegex();
}
