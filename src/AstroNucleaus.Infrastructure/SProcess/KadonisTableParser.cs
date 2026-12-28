using System.Globalization;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Infrastructure.SProcess;

/// <summary>
/// Reads the KADoNiS table of recommended Maxwellian-averaged cross sections ("Download all recommended MACS").
/// </summary>
/// <remarks>
/// Tab-separated lines: Z, A, isomer flag ("", "g" ground state, "m" isomer), element symbol, MACS in mb at
/// kT = 5, 10, 15, 20, 25, 30, 40, 50, 60, 80, 100 keV, and the uncertainty at 30 keV. Missing values are "-".
/// Isomeric targets are skipped (the network has ground states only); values of 0 are skipped.
/// </remarks>
internal static class KadonisTableParser
{
    private static readonly double[] KT = [5, 10, 15, 20, 25, 30, 40, 50, 60, 80, 100];

    public static Dictionary<Nuclide, MaxwellianCrossSection> Parse(TextReader reader)
    {
        var result = new Dictionary<Nuclide, MaxwellianCrossSection>();
        while (reader.ReadLine() is { } line)
        {
            var cells = line.Split('\t');
            if (cells.Length < 4 + KT.Length
                || !int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var z)
                || !int.TryParse(cells[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var a))
            {
                continue; // header or malformed line
            }

            if (cells[2].Trim().Equals("m", StringComparison.OrdinalIgnoreCase))
                continue;

            var points = new List<(double, double)>();
            for (var i = 0; i < KT.Length; i++)
            {
                if (double.TryParse(cells[4 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out var mb) && mb > 0)
                    points.Add((KT[i], mb / 1000.0));
            }

            if (points.Count > 0)
                result[new Nuclide(z, a)] = new MaxwellianCrossSection(points);
        }

        if (result.Count == 0)
            throw new FormatException("The KADoNiS table contains no cross sections.");
        return result;
    }
}
