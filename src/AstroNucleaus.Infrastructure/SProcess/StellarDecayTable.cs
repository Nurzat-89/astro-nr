using System.Globalization;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Infrastructure.SProcess;

/// <summary>
/// Stellar β-decay / electron-capture rates of Takahashi &amp; Yokoi 1987 (ADNDT 36, 375), generated with NETGEN
/// and shipped with the application as an embedded table.
/// </summary>
internal static class StellarDecayTable
{
    private const string ResourceName = "AstroNucleaus.StellarBetaDecay.TY87.csv";

    /// <summary>Temperature grid of the table, T8 = 0.5 … 5.0.</summary>
    private static readonly double[] T8 = [0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0];

    public const string Description = "stellar β-decay rates: Takahashi & Yokoi 1987 (via NETGEN) for 39 branch points";

    private static readonly Lazy<IReadOnlyList<StellarDecayChannel>> Embedded = new(() =>
    {
        using var stream = typeof(StellarDecayTable).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource {ResourceName}.");
        using var reader = new StreamReader(stream);
        return Parse(reader);
    });

    public static IReadOnlyList<StellarDecayChannel> Load() => Embedded.Value;

    /// <summary>
    /// Reads lines "Z, A, daughter Z, daughter A, n_e, rate at T8 = 0.5 … 5.0"; n_e "*" means no density dependence.
    /// </summary>
    internal static IReadOnlyList<StellarDecayChannel> Parse(TextReader reader)
    {
        var rows = new List<(Nuclide Parent, Nuclide Daughter, double? Ne, double[] Rates)>();
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            var cells = line.Split(',', StringSplitOptions.TrimEntries);
            if (cells.Length != 5 + T8.Length)
                throw new FormatException($"Expected {5 + T8.Length} columns: {line}");

            var parent = new Nuclide(int.Parse(cells[0], CultureInfo.InvariantCulture), int.Parse(cells[1], CultureInfo.InvariantCulture));
            var daughter = new Nuclide(int.Parse(cells[2], CultureInfo.InvariantCulture), int.Parse(cells[3], CultureInfo.InvariantCulture));
            double? ne = cells[4] == "*" ? null : double.Parse(cells[4], CultureInfo.InvariantCulture);
            var rates = cells[5..].Select(c => double.Parse(c, CultureInfo.InvariantCulture)).ToArray();
            rows.Add((parent, daughter, ne, rates));
        }

        return rows
            .GroupBy(r => (r.Parent, r.Daughter))
            .Select(g =>
            {
                var ordered = g.OrderBy(r => r.Ne ?? 0).ToList();
                var densities = ordered.Count == 1 && ordered[0].Ne is null ? [] : ordered.Select(r => r.Ne ?? 0).ToArray();
                return new StellarDecayChannel(g.Key.Parent, g.Key.Daughter, T8, densities, ordered.Select(r => (IReadOnlyList<double>)r.Rates).ToList());
            })
            .ToList();
    }
}
