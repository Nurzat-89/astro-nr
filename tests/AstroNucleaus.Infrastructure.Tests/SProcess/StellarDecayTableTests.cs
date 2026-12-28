using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Infrastructure.SProcess;

namespace AstroNucleaus.Infrastructure.Tests.SProcess;

public sealed class StellarDecayTableTests
{
    [Fact]
    public void EmbeddedTable_HasTheBranchPointsOfTheWeakSProcess()
    {
        var channels = StellarDecayTable.Load();

        Assert.Equal(39, channels.Select(c => c.Parent).Distinct().Count());
        // ⁶⁴Cu and ⁸⁰Br decay both ways; both channels are present.
        Assert.Equal(2, channels.Count(c => c.Parent == new Nuclide(29, 64)));
        Assert.Equal(2, channels.Count(c => c.Parent == new Nuclide(35, 80)));
    }

    [Theory]
    // ⁷⁹Se at T8 = 3, n_e = 3·10²⁶ cm⁻³: T½ ≈ 1.7 yr instead of 3·10⁵ yr in the laboratory.
    [InlineData(34, 79, 35, 79, 3.0, 3e26, 1.27e-8)]
    // ⁸⁵Kr (10.7 yr) is nearly temperature independent up to T8 = 3.
    [InlineData(36, 85, 37, 85, 3.0, 3e26, 2.10e-9)]
    // ⁶³Ni: 100 yr in the laboratory, ~12 yr at T8 = 3.
    [InlineData(28, 63, 29, 63, 3.0, 3e26, 1.77e-9)]
    public void EmbeddedTable_MatchesTakahashiYokoiOnTheGrid(int z, int a, int dz, int da, double t8, double ne, double expected)
    {
        var channel = StellarDecayTable.Load().Single(c => c.Parent == new Nuclide(z, a) && c.Daughter == new Nuclide(dz, da));

        Assert.Equal(expected, channel.Rate(t8, ne), expected * 1e-3);
    }

    [Fact]
    public void Parse_ReadsDensityIndependentRowsAndRejectsWrongColumnCount()
    {
        var channels = StellarDecayTable.Parse(new StringReader("""
            # comment
            36,85,37,85,*,1,1,1,1,1,1,1,1,1,2
            """));
        Assert.Equal(2.0, Assert.Single(channels).Rate(5.0, 1e26), 12);

        Assert.Throws<FormatException>(() => StellarDecayTable.Parse(new StringReader("36,85,37,85,*,1,2")));
    }
}
