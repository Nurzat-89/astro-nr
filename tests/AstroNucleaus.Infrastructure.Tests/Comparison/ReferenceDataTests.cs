using AstroNucleaus.Domain.Comparison;
using AstroNucleaus.Domain.SProcess;
using AstroNucleaus.Infrastructure.Comparison;
using AstroNucleaus.Infrastructure.Endf;
using Microsoft.Extensions.Options;

namespace AstroNucleaus.Infrastructure.Tests.Comparison;

public sealed class ReferenceDataTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"astronucleaus-ref-{Guid.NewGuid():N}");

    public ReferenceDataTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Parser_ReadsMetadataAndBothLineFormats()
    {
        var dataset = ReferenceDataParser.Parse(new StringReader("""
            # name: Pignatari 2010, 25 Msun
            # quantity: mass fraction
            # source: ApJ 710, 1557
            Z, A, X
            26, 56, 2.1e-4
            Ge-70  1.2e-7
            70Se;3.0E-8
            kr82	4.5e-9  0.2
            note: this line is ignored
            """), "file", "file.csv");

        Assert.Equal("Pignatari 2010, 25 Msun", dataset.Name);
        Assert.Equal("ApJ 710, 1557", dataset.Source);
        Assert.Equal(AbundanceQuantity.MassFraction, dataset.Quantity);
        Assert.Equal(
            [new Nuclide(26, 56), new Nuclide(32, 70), new Nuclide(34, 70), new Nuclide(36, 82)], // ordered by A, then Z
            dataset.Points.Select(p => p.Nuclide));
        Assert.Equal(1.2e-7, dataset.Points.Single(p => p.Nuclide == new Nuclide(32, 70)).Value);
        Assert.Equal(4.5e-9, dataset.Points.Single(p => p.Nuclide == new Nuclide(36, 82)).Value);
    }

    [Theory]
    [InlineData("Y/Y0(Fe56)", AbundanceQuantity.RelativeToFe56)]
    [InlineData("relative to Fe-56", AbundanceQuantity.RelativeToFe56)]
    [InlineData("mass fraction", AbundanceQuantity.MassFraction)]
    [InlineData("X", AbundanceQuantity.MassFraction)]
    [InlineData("number abundance", AbundanceQuantity.NumberAbundance)]
    public void Parser_RecognisesQuantities(string text, AbundanceQuantity expected)
    {
        Assert.Equal(expected, ReferenceDataParser.ParseQuantity(text));
    }

    [Theory]
    [InlineData("# url: https://doi.org/10.1086/509753", "https://doi.org/10.1086/509753")]
    [InlineData("# doi: 10.1086/509753", "https://doi.org/10.1086/509753")]
    [InlineData("# link = arXiv:astro-ph/0609788", "https://arxiv.org/abs/astro-ph/0609788")]
    [InlineData("# url: file:///C:/x.exe", null)]
    public void Parser_ReadsTheLinkOfThePaper(string line, string? expected)
    {
        var dataset = ReferenceDataParser.Parse(new StringReader(line + "\nFe-56 1"), "x", "x");

        Assert.Equal(expected, dataset.Url);
    }

    [Fact]
    public void Parser_RejectsFilesWithoutData()
    {
        Assert.Throws<FormatException>(() => ReferenceDataParser.Parse(new StringReader("# only a comment\nhello world"), "x", "x"));
    }

    [Fact]
    public async Task Store_ImportsUpdatesAndRemovesAcrossInstances()
    {
        var file = Path.Combine(_folder, "paper.csv");
        await File.WriteAllTextAsync(file, "Fe-56 1\nGe-70 0.001\n");
        var options = Options.Create(new EndfOptions { CacheDirectory = _folder });

        var store = new JsonReferenceDataStore(options);
        var imported = await store.ImportAsync(file);
        Assert.Equal("paper", imported.Name);
        Assert.Equal(AbundanceQuantity.NumberAbundance, imported.Quantity);

        await store.UpdateAsync(imported with { Name = "Renamed", Quantity = AbundanceQuantity.RelativeToFe56, Url = "https://doi.org/10.1086/509753" });

        var reloaded = await new JsonReferenceDataStore(options).LoadAllAsync();
        var dataset = Assert.Single(reloaded);
        Assert.Equal("Renamed", dataset.Name);
        Assert.Equal("https://doi.org/10.1086/509753", dataset.Url);
        Assert.Equal(AbundanceQuantity.RelativeToFe56, dataset.Quantity);
        Assert.Equal(2, dataset.Points.Count);

        await store.RemoveAsync(dataset.Id);
        Assert.Empty(await new JsonReferenceDataStore(options).LoadAllAsync());
    }
}
