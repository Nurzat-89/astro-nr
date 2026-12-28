using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Infrastructure.SProcess;

namespace AstroNucleaus.Infrastructure.Tests.SProcess;

public sealed class KadonisTableParserTests
{
    // Lines in the format of the KADoNiS "Download all recommended MACS" table (tab-separated, mb).
    private const string Table =
        "Z\tA\tIsomer\tSym\t5\t10\t15\t20\t25\t30\t40\t50\t60\t80\t100(keV)\terror at 30keV; cross sections and error in mb\n" +
        "34\t82\t\tSe\t2.5000e+1\t1.8000e+1\t1.4000e+1\t1.2000e+1\t1.0000e+1\t9.0000e+0\t8.0000e+0\t7.0000e+0\t6.0000e+0\t5.0000e+0\t5.0000e+0\t8.0000e+0\t\n" +
        "48\t115\tg\tCd\t7.0800e+2\t4.9900e+2\t4.0800e+2\t3.5400e+2\t3.1700e+2\t2.9000e+2\t2.5200e+2\t2.2600e+2\t2.0600e+2\t1.7600e+2\t1.5500e+2\t6.2000e+1\t\n" +
        "48\t115\tm\tCd\t-\t-\t-\t-\t-\t6.0100e+2\t-\t-\t-\t-\t-\t2.0000e+2\t\n" +
        "2\t3\t\tHe\t-\t-\t-\t-\t-\t7.6000e-3\t-\t-\t-\t-\t-\t6.0000e-4\t\n" +
        "73\t180\tm\tTa\t0.0000e+0\t2.6950e+3\t2.1430e+3\t1.8240e+3\t1.6130e+3\t1.4650e+3\t1.2690e+3\t1.1450e+3\t1.0580e+3\t9.4200e+2\t8.6300e+2\t1.0000e+2\t\n";

    [Fact]
    public void Parse_ReadsMacsInBarnsOnTheKTGrid()
    {
        var macs = KadonisTableParser.Parse(new StringReader(Table));

        var se82 = macs[new Nuclide(34, 82)];
        Assert.Equal(0.009, se82.Evaluate(30), 12);
        Assert.Equal(0.025, se82.Evaluate(5), 12);
        Assert.Equal(11, se82.KTkeV.Count);
    }

    [Fact]
    public void Parse_UsesGroundStatesAndSkipsIsomersAndMissingValues()
    {
        var macs = KadonisTableParser.Parse(new StringReader(Table));

        Assert.Equal(0.290, macs[new Nuclide(48, 115)].Evaluate(30), 12); // "g" row, not the isomer
        Assert.Equal([30.0], macs[new Nuclide(2, 3)].KTkeV);              // only the 30 keV value is given
        Assert.DoesNotContain(new Nuclide(73, 180), macs.Keys);            // isomer only
    }

    [Fact]
    public void Parse_RejectsATableWithoutData()
    {
        Assert.Throws<FormatException>(() => KadonisTableParser.Parse(new StringReader("<html>Not found</html>")));
    }
}
