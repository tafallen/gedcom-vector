namespace Gedcom.Vector.Model;

/// <summary>
/// A place (<c>PLAC</c>, 7.0 <c>PLAC</c>, 5.5.1 <c>PLACE_STRUCTURE</c>): a name made of jurisdictions separated by commas,
/// with the format that names them, translations, map coordinates, external identifiers and notes. The lists are created
/// on first access.
/// </summary>
public sealed class Place : GedcomElement, INoteOwner
{
    private string? _name;
    private IReadOnlyList<string>? _jurisdictions;
    private List<PlaceVariant>? _translations;
    private List<Identifier>? _externalIds;
    private List<NoteStructure>? _notes;

    /// <summary>
    /// Gets or sets the place name, the payload of the <c>PLAC</c> line: jurisdictions from the smallest to the largest,
    /// separated by commas (<c>Paris, Texas, USA</c>). Setting it discards the cached <see cref="Jurisdictions"/>.
    /// </summary>
    public string? Name
    {
        get => _name;
        set
        {
            _name = value;
            _jurisdictions = null;
        }
    }

    /// <summary>
    /// Gets the jurisdictions of <see cref="Name"/>, split at each comma with the surrounding white space trimmed, from
    /// the smallest to the largest. An empty jurisdiction (<c>, , Texas</c>, which keeps the positions the <see cref="Form"/>
    /// names) stays as an empty string; the list is empty when there is no name. Computed on the first access and cached
    /// until <see cref="Name"/> changes. The list is read-only: it wraps the cached array, which callers cannot reach.
    /// </summary>
    public IReadOnlyList<string> Jurisdictions => _jurisdictions ??= SplitJurisdictions(_name);

    /// <summary>Gets or sets the names of the jurisdictions in order (<c>FORM</c>, 7.0 <c>PLAC-FORM</c>, 5.5.1 <c>PLACE_HIERARCHY</c>), for example <c>City, County, State, Country</c>.</summary>
    public string? Form { get; set; }

    /// <summary>Gets or sets the language of the place name (7.0 <c>LANG</c>); null in 5.5.1.</summary>
    public string? Language { get; set; }

    /// <summary>Gets the translations of the name: the 7.0 <c>TRAN</c> (<see cref="NameVariantKind.Translation"/>) and the 5.5.1 <c>FONE</c> and <c>ROMN</c> (<see cref="NameVariantKind.Phonetic"/> and <see cref="NameVariantKind.Romanised"/>), in file order.</summary>
    public List<PlaceVariant> Translations => _translations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<PlaceVariant>? TranslationsOrNull => _translations;

    /// <summary>Gets or sets the map coordinates (<c>MAP</c>, 7.0 <c>MAP</c>, 5.5.1 <c>PLACE_LATITUDE</c> and <c>PLACE_LONGITUDE</c>).</summary>
    public PlaceCoordinates? Coordinates { get; set; }

    /// <summary>Gets the identifiers of the place in other systems (7.0 <c>EXID</c>), in file order; empty in 5.5.1.</summary>
    public List<Identifier> ExternalIds => _externalIds ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<Identifier>? ExternalIdsOrNull => _externalIds;

    /// <summary>Gets the notes on the place (<c>NOTE</c> and the 7.0 <c>SNOTE</c>).</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    private static System.Collections.ObjectModel.ReadOnlyCollection<string> SplitJurisdictions(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return Array.AsReadOnly<string>([]);
        }

        var parts = name.Split(',');
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = parts[i].Trim();
        }

        return Array.AsReadOnly(parts);
    }

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;
}
