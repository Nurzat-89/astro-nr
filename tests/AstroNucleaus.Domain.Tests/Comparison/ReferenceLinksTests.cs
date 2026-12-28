using AstroNucleaus.Domain.Comparison;

namespace AstroNucleaus.Domain.Tests.Comparison;

public sealed class ReferenceLinksTests
{
    [Theory]
    [InlineData("The, El Eid & Meyer 2007, ApJ 655, 1058 (arXiv:astro-ph/0609788), Table 4", "https://arxiv.org/abs/astro-ph/0609788")]
    [InlineData("Presolar grains, arXiv:2107.12037v2", "https://arxiv.org/abs/2107.12037v2")]
    [InlineData("ApJ 655, 1058, doi:10.1086/509753.", "https://doi.org/10.1086/509753")]
    [InlineData("see https://www.astro.ulb.ac.be/Netgen/ for details", "https://www.astro.ulb.ac.be/Netgen/")]
    [InlineData("ApJ 710, 1557", null)]
    [InlineData("", null)]
    public void Find_TurnsCitationsIntoLinks(string text, string? expected)
    {
        Assert.Equal(expected, ReferenceLinks.Find(text));
    }

    [Theory]
    [InlineData("https://doi.org/10.1086/509753", "https://doi.org/10.1086/509753")]
    [InlineData("10.1086/509753", "https://doi.org/10.1086/509753")]
    [InlineData("arXiv:astro-ph/0609788", "https://arxiv.org/abs/astro-ph/0609788")]
    [InlineData("file:///C:/Windows/System32/calc.exe", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("   ", null)]
    public void Normalize_AcceptsOnlyWebLinks(string text, string? expected)
    {
        Assert.Equal(expected, ReferenceLinks.Normalize(text));
    }

    [Fact]
    public void Dataset_PrefersItsUrlOverTheSource()
    {
        var dataset = new ReferenceDataset(Guid.NewGuid(), "x", "arXiv:astro-ph/0609788", AbundanceQuantity.MassFraction, []);

        Assert.Equal("https://arxiv.org/abs/astro-ph/0609788", dataset.FindLink());
        Assert.Equal("https://doi.org/10.1086/509753", (dataset with { Url = "doi:10.1086/509753" }).FindLink());
    }
}
