namespace Gedcom.Vector.Model;

/// <summary>
/// The parts of a personal name (7.0 and 5.5.1 <c>PERSONAL_NAME_PIECES</c>): a plain grouping of the repeatable name
/// piece tags, with no <see cref="GedcomElement.SourceOrder"/> or extensions of its own (extensions go to the owning
/// <see cref="PersonalName"/> or <see cref="NameVariant"/>). Every occurrence of a tag is one entry; a payload such as
/// <c>John, James</c> is not split at the comma.
/// </summary>
public sealed class NamePieces
{
    /// <summary>Gets the name prefixes (<c>NPFX</c>, 7.0 <c>NPFX</c>), such as <c>Dr</c>.</summary>
    public List<string> Prefixes { get; } = [];

    /// <summary>Gets the given names (<c>GIVN</c>, 7.0 <c>GIVN</c>).</summary>
    public List<string> Givens { get; } = [];

    /// <summary>Gets the nicknames (<c>NICK</c>, 7.0 <c>NICK</c>).</summary>
    public List<string> Nicknames { get; } = [];

    /// <summary>Gets the surname prefixes (<c>SPFX</c>, 7.0 <c>SPFX</c>), such as <c>de la</c>.</summary>
    public List<string> SurnamePrefixes { get; } = [];

    /// <summary>Gets the surnames (<c>SURN</c>, 7.0 <c>SURN</c>).</summary>
    public List<string> Surnames { get; } = [];

    /// <summary>Gets the name suffixes (<c>NSFX</c>, 7.0 <c>NSFX</c>), such as <c>Jr</c>.</summary>
    public List<string> Suffixes { get; } = [];
}
