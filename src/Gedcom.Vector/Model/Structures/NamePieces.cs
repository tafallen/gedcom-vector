namespace Gedcom.Vector.Model;

/// <summary>
/// The parts of a personal name (7.0 and 5.5.1 <c>PERSONAL_NAME_PIECES</c>): a plain grouping of the repeatable name
/// piece tags, with no <see cref="GedcomElement.SourceOrder"/> or extensions of its own (extensions go to the owning
/// <see cref="PersonalName"/> or <see cref="NameVariant"/>). Every occurrence of a tag is one entry; a payload such as
/// <c>John, James</c> is not split at the comma. Each list is created on first access.
/// </summary>
public sealed class NamePieces
{
    private List<string>? _prefixes;
    private List<string>? _givens;
    private List<string>? _nicknames;
    private List<string>? _surnamePrefixes;
    private List<string>? _surnames;
    private List<string>? _suffixes;

    /// <summary>Gets the name prefixes (<c>NPFX</c>, 7.0 <c>NPFX</c>), such as <c>Dr</c>. The list is created on first access.</summary>
    public List<string> Prefixes => _prefixes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? PrefixesOrNull => _prefixes;

    /// <summary>Gets the given names (<c>GIVN</c>, 7.0 <c>GIVN</c>). The list is created on first access.</summary>
    public List<string> Givens => _givens ??= [];

    /// <summary>Gets the nicknames (<c>NICK</c>, 7.0 <c>NICK</c>). The list is created on first access.</summary>
    public List<string> Nicknames => _nicknames ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? NicknamesOrNull => _nicknames;

    /// <summary>Gets the surname prefixes (<c>SPFX</c>, 7.0 <c>SPFX</c>), such as <c>de la</c>. The list is created on first access.</summary>
    public List<string> SurnamePrefixes => _surnamePrefixes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? SurnamePrefixesOrNull => _surnamePrefixes;

    /// <summary>Gets the surnames (<c>SURN</c>, 7.0 <c>SURN</c>). The list is created on first access.</summary>
    public List<string> Surnames => _surnames ??= [];

    /// <summary>Gets the name suffixes (<c>NSFX</c>, 7.0 <c>NSFX</c>), such as <c>Jr</c>. The list is created on first access.</summary>
    public List<string> Suffixes => _suffixes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? SuffixesOrNull => _suffixes;

    /// <summary>Gets the given names, or null when none was ever added, without creating the list.</summary>
    internal List<string>? GivensOrNull => _givens;

    /// <summary>Gets the surnames, or null when none was ever added, without creating the list.</summary>
    internal List<string>? SurnamesOrNull => _surnames;
}
