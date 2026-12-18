using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>The <see cref="GedcomImportOptions.ValueChecks"/> option: when the value checks of dates, times and ages run.</summary>
public class ValueChecksOptionTests
{
    private const string Text =
        "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n"
        + "0 @I1@ INDI\n1 BIRT\n2 DATE not a date\n1 FOO x\n0 TRLR\n";

    private static GedcomDocument Read(GedcomValueChecks checks)
    {
        var adapter = new GedcomImportAdapter(
            NullLogger<GedcomImportAdapter>.Instance,
            Options.Create(new GedcomImportOptions { ValueChecks = checks }));
        return adapter.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Text)));
    }

    private static bool IsValueCode(GedcomDiagnosticCode code) =>
        code is >= GedcomDiagnosticCode.UnparsedDate and <= GedcomDiagnosticCode.DateNotSortable;

    [Fact]
    public void FullReportsUnparsedDate()
    {
        var document = Read(GedcomValueChecks.Full);

        var diagnostic = Assert.Single(document.Diagnostics, d => IsValueCode(d.Code));
        Assert.Equal(GedcomDiagnosticCode.UnparsedDate, diagnostic.Code);
        Assert.Equal(8, diagnostic.Line);
        Assert.Equal("@I1@", diagnostic.RecordXref);
        Assert.Equal("INDI.BIRT.DATE", diagnostic.TagPath);
    }

    [Fact]
    public void NoneReportsNoValueDiagnostic()
    {
        var document = Read(GedcomValueChecks.None);

        Assert.DoesNotContain(document.Diagnostics, d => IsValueCode(d.Code));
        var date = document.Individuals[0].Events[0].Detail.Date!;
        Assert.Equal("not a date", date.Raw);
        Assert.Equal(GedcomDateKind.Unparsed, date.Kind);
    }

    [Fact]
    public void NoneLeavesDatesUnparsed()
    {
        var document = Read(GedcomValueChecks.None);

        Assert.Null(document.Individuals[0].Events[0].Detail.Date!.CachedParse);
    }

    [Fact]
    public void NoneKeepsOtherDiagnostics()
    {
        var document = Read(GedcomValueChecks.None);

        Assert.Contains(document.Diagnostics, d => d.Code == GedcomDiagnosticCode.UnmodelledStandardTag);
    }

    [Fact]
    public void DefaultIsOnAccess()
    {
        Assert.Equal(GedcomValueChecks.OnAccess, new GedcomImportOptions().ValueChecks);
        Assert.Equal(GedcomValueChecks.OnAccess, new GedcomReadOptions().ValueChecks);
    }
}
