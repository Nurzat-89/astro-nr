using System.Globalization;
using System.Text.RegularExpressions;
using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Domain.Endf;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Infrastructure.Comparison;

/// <summary>
/// Reads abundance tables from other studies. Accepted lines (separated by blanks, tabs, commas or semicolons):
/// <code>
/// # name: Pignatari et al. 2010, 25 Msun
/// # quantity: mass fraction | Y/Y0(Fe56) | number
/// # source: ApJ 710, 1557
/// 32, 70, 1.2e-7        (Z, A, value)
/// Ge-70  1.2e-7         (or Ge70, ge-70, 70Ge)
/// </code>
/// Header lines and lines without a nuclide and a number are skipped.
/// </summary>
internal static partial class ReferenceDataParser
{
    public static ReferenceDataset Parse(TextReader reader, string defaultName, string source)
    {
        var name = defaultName;
        var quantity = AbundanceQuantity.NumberAbundance;
        string? url = null;
        var values = new Dictionary<Nuclide, double>();

        while (reader.ReadLine() is { } line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;

            if (trimmed.StartsWith('#'))
            {
                var meta = MetaRegex().Match(trimmed);
                if (meta.Success)
                {
                    var value = meta.Groups["value"].Value.Trim();
                    switch (meta.Groups["key"].Value.ToLowerInvariant())
                    {
                        case "name" when value.Length > 0: name = value; break;
                        case "source" when value.Length > 0: source = value; break;
                        case "quantity": quantity = ParseQuantity(value) ?? quantity; break;
                        case "url" or "link" or "doi" when value.Length > 0: url = ReferenceLinks.Normalize(value) ?? url; break;
                    }
                }

                continue;
            }

            if (TryParseLine(trimmed, out var nuclide, out var number))
                values[nuclide] = number;
        }

        if (values.Count == 0)
            throw new FormatException("No 'Z, A, value' or 'Ge-70 value' lines were found.");

        return new ReferenceDataset(
            Guid.NewGuid(),
            name,
            source,
            quantity,
            values.OrderBy(p => p.Key).Select(p => new ReferencePoint(p.Key, p.Value)).ToList())
        {
            Url = url,
        };
    }

    internal static AbundanceQuantity? ParseQuantity(string text)
    {
        var t = text.ToLowerInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
        if (t.Contains("fe56") || t.Contains("fe-56") || t.Contains("y/y0") || t.Contains("relative"))
            return AbundanceQuantity.RelativeToFe56;
        if (t.Contains("mass") || t is "x")
            return AbundanceQuantity.MassFraction;
        if (t.Contains("number") || t.Contains("abundance") || t.Contains("any"))
            return AbundanceQuantity.NumberAbundance;
        return null;
    }

    internal static bool TryParseLine(string line, out Nuclide nuclide, out double value)
    {
        nuclide = default;
        value = 0;
        var tokens = line.Split([' ', '\t', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
            return false;

        // Z, A, value
        if (tokens.Length >= 3
            && int.TryParse(tokens[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var z)
            && int.TryParse(tokens[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var a)
            && TryNumber(tokens[2], out value))
        {
            if (z < 1 || a < z || a > 400)
                return false;
            nuclide = new Nuclide(z, a);
            return true;
        }

        // Nuclide name, then the first number after it
        if (TryParseNuclide(tokens[0], out nuclide))
        {
            foreach (var token in tokens.Skip(1))
            {
                if (TryNumber(token, out value))
                    return true;
            }
        }

        return false;
    }

    /// <summary>"Ge-70", "Ge70", "ge-70", "70Ge", "70-Ge".</summary>
    internal static bool TryParseNuclide(string text, out Nuclide nuclide)
    {
        nuclide = default;
        var match = NuclideRegex().Match(text);
        if (!match.Success)
            return false;

        var symbol = match.Groups["s1"].Success ? match.Groups["s1"].Value : match.Groups["s2"].Value;
        var mass = match.Groups["a1"].Success ? match.Groups["a1"].Value : match.Groups["a2"].Value;
        if (ChemicalElements.GetAtomicNumber(symbol) is not { } z || z == 0)
            return false;

        var a = int.Parse(mass, CultureInfo.InvariantCulture);
        if (a < z)
            return false;
        nuclide = new Nuclide(z, a);
        return true;
    }

    private static bool TryNumber(string token, out double value) =>
        double.TryParse(token.Replace('D', 'E').Replace('d', 'e'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value);

    [GeneratedRegex(@"^#\s*(?<key>name|quantity|source|url|link|doi)\s*[:=]\s*(?<value>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex MetaRegex();

    [GeneratedRegex(@"^(?:(?<s1>[A-Za-z]{1,2})-?(?<a1>\d{1,3})|(?<a2>\d{1,3})-?(?<s2>[A-Za-z]{1,2}))$")]
    private static partial Regex NuclideRegex();
}
