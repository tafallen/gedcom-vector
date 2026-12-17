using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The value checks a read under <see cref="GedcomValueChecks.OnAccess"/> queued, with the read's diagnostics. The
/// document runs <see cref="Apply"/> once, when its diagnostics are first read.
/// </summary>
/// <param name="readBag">The read's diagnostics, without the queued checks' ones.</param>
/// <param name="pending">The queued checks, in mapping order, so their positions never decrease.</param>
internal sealed class DeferredValueChecks(DiagnosticBag readBag, ChunkedList<PendingValueCheck> pending)
{
    /// <summary>
    /// Runs the queued checks and merges their diagnostics into the read's at the positions they were queued at,
    /// applying the cap again, so the list equals the one a read under <see cref="GedcomValueChecks.Full"/> gives:
    /// same items, same order, same truncation count. The checks run in queue order; equal date texts share one parse.
    /// </summary>
    /// <returns>The diagnostics of the document.</returns>
    public List<GedcomDiagnostic> Apply()
    {
        var bag = new DiagnosticBag(readBag.Max) { AlwaysKeep = readBag.AlwaysKeep };
        var dates = new DateParseCache();
        var read = readBag.Items;
        var readCount = readBag.Position;
        var p = 0;
        for (var i = 0; i <= readCount; i++)
        {
            for (; p < pending.Count && pending.ItemAt(p).Position == i; p++)
            {
                ref readonly var check = ref pending.ItemAt(p);
                if (Code(check, dates) is { } code)
                {
                    bag.Add(code, check.Line, check.RecordXref, check.Path, check.Tag);
                }
            }

            if (i < readCount)
            {
                bag.AddExisting(read[i]);
            }
        }

        bag.AddSuppressed(readBag.SuppressedCount);
        return [.. bag.Items];
    }

    // The code a check raises, as MapContext reports it under Full.
    private static GedcomDiagnosticCode? Code(in PendingValueCheck check, DateParseCache dates)
    {
        switch (check.Value)
        {
            case GedcomDate date:
                dates.Parse(date);
                return ValueChecks.DateCode(date, check.TypeId, check.Version);
            case GedcomTime time:
                return ValueChecks.TimeCode(time, check.Version);
            case GedcomAge age:
                return ValueChecks.AgeCode(age, check.Version);
            default:
                throw new InvalidOperationException("A queued value check holds neither a date, a time nor an age.");
        }
    }
}
