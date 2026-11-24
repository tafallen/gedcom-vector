namespace Gedcom.Vector.Model;

/// <summary>A personal name, the <c>NAME</c> structure of an individual (7.0 <c>INDI-NAME</c>, 5.5.1 <c>PERSONAL_NAME_STRUCTURE</c>).</summary>
public sealed class PersonalName : GedcomElement, INoteOwner, ICitationOwner, INamePiecesOwner
{
    private NamePieces? _pieces;

    /// <summary>Gets or sets the full name, the <c>NAME</c> payload (<c>Given /Surname/</c>).</summary>
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets the kind of name (<c>TYPE</c>, 7.0 <c>NAME-TYPE</c>, 5.5.1 <c>NAME_TYPE</c>). A 5.5.1 value outside
    /// the table (the grammar allows user-defined text) keeps its text in <see cref="GedcomEnumValue{TEnum}.Raw"/> with
    /// <see cref="GedcomEnumValue{TEnum}.Known"/> null and raises no diagnostic. In 7.0 other text (not an <c>_</c>
    /// extension value) also keeps its <c>Raw</c> but raises an unknown-value diagnostic.
    /// </summary>
    public GedcomEnumValue<NameType>? Type { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Type"/> (7.0 <c>NAME-TYPE.PHRASE</c>).</summary>
    public string? TypePhrase { get; set; }

    /// <summary>
    /// Gets or sets the parts of the name. Never null: it is created on first use, so a name read with no pieces
    /// allocates none.
    /// </summary>
    public NamePieces Pieces
    {
        get => _pieces ??= new NamePieces();
        set => _pieces = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets the translations and variations of the name: the 7.0 <c>TRAN</c> and the 5.5.1 <c>FONE</c> and <c>ROMN</c>.</summary>
    public List<NameVariant> Translations { get; } = [];

    /// <summary>Gets the notes on the name (<c>NOTE</c> and the 7.0 <c>SNOTE</c>).</summary>
    public List<NoteStructure> Notes { get; } = [];

    /// <summary>Gets the citations of the name (<c>SOUR</c>).</summary>
    public List<SourceCitation> Citations { get; } = [];

    /// <summary>
    /// Gets the given name: the entries of <see cref="NamePieces.Givens"/> joined with a space when any is non-empty,
    /// otherwise the text of <see cref="Value"/> before its first slash (or, when that is empty, the text after the
    /// closing slash, as in <c>/Smith/ John</c>). Trimmed; null when absent or empty.
    /// </summary>
    public string? GivenName => NameParts.Given(_pieces, Value);

    /// <summary>
    /// Gets the surname: the entries of <see cref="NamePieces.Surnames"/> joined with a space when any is non-empty,
    /// otherwise the text of <see cref="Value"/> between its first two slashes (to the end when the second is
    /// missing). Trimmed; null when absent or empty.
    /// </summary>
    public string? Surname => NameParts.Surname(_pieces, Value);
}
