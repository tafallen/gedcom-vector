using System.Text;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests;

public class ParallelReadOptionTests
{
    [Fact]
    public void MaxDegreeOfParallelismDefaultsToZero()
    {
        Assert.Equal(0, new GedcomImportOptions().MaxDegreeOfParallelism);
        Assert.Equal(0, new GedcomReadOptions().MaxDegreeOfParallelism);
        Assert.Equal(GedcomRecordSplitter.DefaultThresholdBytes, new GedcomReadOptions().ParallelThresholdBytes);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    public void MaxDegreeOfParallelismNegativeFailsValidation(int value, bool valid)
    {
        var services = new ServiceCollection();
        services.AddGedcomImport(o => o.MaxDegreeOfParallelism = value);
        using var provider = services.BuildServiceProvider();

        if (valid)
        {
            Assert.NotNull(provider.GetRequiredService<IGedcomImportAdapter>());
        }
        else
        {
            var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IGedcomImportAdapter>());
            Assert.Contains("GedcomImport:MaxDegreeOfParallelism must be zero or a positive number.", exception.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AdapterPassesMaxDegreeOfParallelism()
    {
        var options = Options.Create(new GedcomImportOptions { MaxDegreeOfParallelism = 3 });
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options);

        Assert.Equal(3, adapter.ReadOptions.MaxDegreeOfParallelism);
    }

    [Fact]
    public async Task ParseParallelAsyncReadsEachFileSingleThreaded()
    {
        var options = Options.Create(new GedcomImportOptions { MaxDegreeOfParallelism = 4 });
        var adapter = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options);

        Assert.Equal(1, adapter.PerFileReadOptions.MaxDegreeOfParallelism);
        Assert.Equal(adapter.ReadOptions.MaxDiagnostics, adapter.PerFileReadOptions.MaxDiagnostics);
        Assert.Equal(adapter.ReadOptions.ValueChecks, adapter.PerFileReadOptions.ValueChecks);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("0 HEAD\n0 TRLR\n"));
        var documents = await adapter.ParseParallelAsync([stream]);
        Assert.Single(documents);
    }
}
