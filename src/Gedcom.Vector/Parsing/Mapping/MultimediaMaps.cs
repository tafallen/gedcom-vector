using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The map of the <c>OBJE</c> record. Its <c>FILE</c> reuses <see cref="NoteCitationMediaMaps.FileMap"/>, which also
/// reads the file of a 5.5.1 embedded link.
/// </summary>
internal static class MultimediaMaps
{
    /// <summary>The children of <c>OBJE</c>: the 7.0 <c>RESN</c>, the files, citations, then the shared record rules. A <c>FORM</c> or <c>TITL</c> beside the one file is read as the file's (<see cref="MisplacedMedia"/>).</summary>
    internal static readonly StructureMap<MultimediaRecord> MultimediaMap = new StructureMap<MultimediaRecord>("record-OBJE")
        .Add("RESN", "RESN", GedcomVersions.V70, static (multimedia, child, scope) =>
        {
            if (scope.Context.Leaf(child, multimedia, scope))
            {
                multimedia.Restriction = scope.Context.Enum<Restriction>(child);
            }
        }, single: true,
        write: static (multimedia, scope) => scope.Enum(multimedia.Restriction))
        .Add("FILE", "FILE", GedcomVersions.Both, static (multimedia, child, scope) =>
            multimedia.Files.Add(scope.Context.Element(child, scope, new MultimediaFile { Path = child.Value }, NoteCitationMediaMaps.FileMap)),
            write: static (multimedia, scope) => scope.Elements(multimedia.FilesOrNull, multimedia, nameof(multimedia.Files), NoteCitationMediaMaps.FileMap, static file => file.Path))
        .AddCitations()
        .AddRecordRules("record-OBJE")
        .MoveMisplaced(MisplacedMedia.FindInRecord, static (multimedia, record, misplaced, context) =>
            MisplacedMedia.MapInto(multimedia.Files[0], record, misplaced, context));
}
