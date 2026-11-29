using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The map of the shared note record: the 7.0 <c>SNOTE</c> (<c>record-SNOTE</c>) and the 5.5.1 <c>NOTE</c>
/// (<c>g551-record-NOTE</c>), whose payload is the text. The 7.0 <c>MIME</c>, <c>LANG</c> and <c>TRAN</c> reuse the
/// note-translation rules of <see cref="NoteCitationMediaMaps"/>.
/// </summary>
internal static class SharedNoteMaps
{
    /// <summary>The children of a shared note record: the 7.0 <c>MIME</c>, <c>LANG</c> and <c>TRAN</c>, citations, then the shared record rules.</summary>
    internal static readonly StructureMap<SharedNoteRecord> SharedNoteMap = new StructureMap<SharedNoteRecord>("record-SNOTE", "g551-record-NOTE")
        .Add("MIME", "MIME", GedcomVersions.V70, static (note, child, scope) =>
        {
            if (scope.Context.Leaf(child, note, scope))
            {
                note.MimeType = child.Value ?? "";
            }
        }, single: true, under: ["record-SNOTE"])
        .Add("LANG", "LANG", GedcomVersions.V70, static (note, child, scope) =>
        {
            if (scope.Context.Leaf(child, note, scope))
            {
                note.Language = child.Value ?? "";
            }
        }, single: true, under: ["record-SNOTE"])
        .Add("TRAN", "NOTE-TRAN", GedcomVersions.V70, static (note, child, scope) =>
            note.Translations.Add(scope.Context.Element(child, scope, new NoteTranslation { Text = child.Value }, NoteCitationMediaMaps.NoteTranslationMap)),
            under: ["record-SNOTE"])
        .AddCitations(GedcomVersions.V70, ["record-SNOTE"])
        .AddCitations(GedcomVersions.V551, ["g551-record-NOTE"])
        .AddRecordRules("record-SNOTE")
        .AddRecordRules("g551-record-NOTE");
}
