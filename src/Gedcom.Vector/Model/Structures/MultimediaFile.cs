namespace Gedcom.Vector.Model;

/// <summary>
/// A multimedia file, the <c>FILE</c> structure (7.0 <c>FILE</c>, 5.5.1 <c>MULTIMEDIA_FILE_REFN</c>), of a multimedia
/// record or of a 5.5.1 embedded link.
/// </summary>
public sealed class MultimediaFile : GedcomElement
{
    private List<MultimediaFileTranslation>? _translations;

    /// <summary>Gets or sets the file's path or URL, the <c>FILE</c> payload.</summary>
    public string? Path { get; set; }

    /// <summary>Gets or sets the file's format (<c>FORM</c>, 7.0 <c>FORM</c>, 5.5.1 <c>MULTIMEDIA_FORMAT</c>).</summary>
    public string? Format { get; set; }

    /// <summary>
    /// Gets or sets the medium of the source the file shows: 7.0 <c>FORM.MEDI</c> (structure <c>MEDI</c>), and the
    /// 5.5.1 <c>FORM.MEDI</c> or <c>FORM.TYPE</c> (<c>SOURCE_MEDIA_TYPE</c>, structure <c>g551-FORM-TYPE</c>).
    /// </summary>
    public GedcomEnumValue<Medium>? Medium { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Medium"/> (7.0 <c>MEDI.PHRASE</c>).</summary>
    public string? MediumPhrase { get; set; }

    /// <summary>Gets or sets the file's title (<c>TITL</c>, 7.0 <c>TITL</c>, 5.5.1 <c>DESCRIPTIVE_TITLE</c>).</summary>
    public string? Title { get; set; }

    /// <summary>Gets the other formats of the file (7.0 <c>TRAN</c>, structure <c>FILE-TRAN</c>). The list is created on first access.</summary>
    public List<MultimediaFileTranslation> Translations => _translations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaFileTranslation>? TranslationsOrNull => _translations;

    /// <summary>Returns a file with another path and other translations that shares everything else with this one.</summary>
    internal MultimediaFile With(string? path, List<MultimediaFileTranslation>? translations)
    {
        var copy = (MultimediaFile)MemberwiseClone();
        copy.Path = path;
        copy._translations = translations;
        return copy;
    }
}
