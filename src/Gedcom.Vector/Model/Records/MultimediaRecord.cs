namespace Gedcom.Vector.Model;

/// <summary>
/// A multimedia object, the <c>OBJE</c> record (7.0 <c>record-OBJE</c>, 5.5.1 <c>MULTIMEDIA_RECORD</c>): its files and
/// citations. Its notes, identifiers and change dates are the <see cref="GedcomRecord"/> members.
/// </summary>
public sealed class MultimediaRecord : GedcomRecord, ICitationOwner
{
    private List<MultimediaFile>? _files;
    private List<SourceCitation>? _citations;

    /// <summary>Gets or sets the access restriction (7.0 <c>RESN</c>); null in 5.5.1, whose multimedia record has none.</summary>
    public GedcomEnumValue<Restriction>? Restriction { get; set; }

    /// <summary>Gets the object's files (<c>FILE</c>, 7.0 <c>FILE</c>, 5.5.1 <c>MULTIMEDIA_FILE_REFN</c>), in file order. The list is created on first access.</summary>
    public List<MultimediaFile> Files => _files ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaFile>? FilesOrNull => _files;

    /// <summary>
    /// Gets the sources the object cites (<c>SOUR</c>, 7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>). The list is created
    /// on first access.
    /// </summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;

    /// <summary>Returns a record with other files that shares everything else with this one.</summary>
    internal MultimediaRecord WithFiles(List<MultimediaFile> files)
    {
        var copy = (MultimediaRecord)MemberwiseClone();
        copy._files = files;
        return copy;
    }
}
