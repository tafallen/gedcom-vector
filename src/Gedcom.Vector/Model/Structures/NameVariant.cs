namespace Gedcom.Vector.Model;

/// <summary>
/// A variant of a personal name: the 5.5.1 phonetic (<c>FONE</c>) or romanised (<c>ROMN</c>) variation, or the 7.0
/// translation (<c>TRAN</c>, 7.0 <c>NAME-TRAN</c>).
/// </summary>
public sealed class NameVariant : GedcomElement, INoteOwner, ICitationOwner, INamePiecesOwner
{
    private NamePieces? _pieces;
    private List<NoteStructure>? _notes;
    private List<SourceCitation>? _citations;

    /// <summary>Gets or sets which structure the variant was read from.</summary>
    public NameVariantKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the method of the 5.5.1 phonetic or romanised variation (<c>TYPE</c>, 5.5.1 <c>g551-FONE-TYPE</c> or
    /// <c>g551-ROMN-TYPE</c>), such as <c>kana</c> or <c>pinyin</c>; null for a 7.0 translation.
    /// </summary>
    public string? Method { get; set; }

    /// <summary>Gets or sets the language of the 7.0 translation (<c>LANG</c>, 7.0 <c>LANG</c>); null for a 5.5.1 variation.</summary>
    public string? Language { get; set; }

    /// <summary>Gets or sets the variant name, the payload of its <c>FONE</c>, <c>ROMN</c> or <c>TRAN</c> line (<c>Given /Surname/</c>).</summary>
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets the parts of the variant name. Never null: it is created on first use, so a variant read with no
    /// pieces allocates none.
    /// </summary>
    public NamePieces Pieces
    {
        get => _pieces ??= new NamePieces();
        set => _pieces = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    NamePieces? INamePiecesOwner.PiecesOrNull => _pieces;

    /// <summary>Gets the notes on a 5.5.1 variation (<c>NOTE</c>); a 7.0 translation has none. The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>Gets the citations of a 5.5.1 variation (<c>SOUR</c>); a 7.0 translation has none. The list is created on first access.</summary>
    public List<SourceCitation> Citations => _citations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceCitation>? CitationsOrNull => _citations;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;

    List<SourceCitation>? ICitationOwner.CitationsOrNull => CitationsOrNull;
}
