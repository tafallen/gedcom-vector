using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// A date, time or age check queued while mapping under <see cref="GedcomValueChecks.OnAccess"/>, run by
/// <see cref="DeferredValueChecks"/> when the document's diagnostics are first read.
/// </summary>
/// <param name="Value">The <see cref="GedcomDate"/>, <see cref="GedcomTime"/> or <see cref="GedcomAge"/> as mapped.</param>
/// <param name="TypeId">The structure type id of a date, for its position rule; empty for a time or an age.</param>
/// <param name="Version">The version of the file, which decides what is valid.</param>
/// <param name="Line">The source line of the structure that holds the value.</param>
/// <param name="RecordXref">The enclosing record's xref, already filtered for diagnostics (null when unsafe or absent).</param>
/// <param name="Path">
/// The diagnostic tag path ending in the structure's tag, from the shared path table; null when the diagnostics were
/// already full when the check was queued.
/// </param>
/// <param name="Tag">The structure's tag, already filtered for diagnostics (null when unsafe).</param>
/// <param name="Position">
/// The <see cref="Diagnostics.DiagnosticBag.Position"/> of the read's diagnostics when the check was queued: where its
/// diagnostic would have gone had the check run then.
/// </param>
internal readonly record struct PendingValueCheck(object Value, string TypeId, GedcomSpecVersion Version, int? Line, string? RecordXref, string? Path, string? Tag, int Position);
