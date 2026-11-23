using System.Diagnostics.CodeAnalysis;

namespace Gedcom.Vector.Model;

/// <summary>
/// An enumerated GEDCOM payload that keeps the exact text beside the recognised member. A value the library does not
/// recognise stays available in <see cref="Raw"/> with <see cref="Known"/> set to <see langword="null"/>.
/// </summary>
/// <typeparam name="TEnum">One of the model enumerations.</typeparam>
/// <param name="Known">The recognised member, or <see langword="null"/> when the text is not in the tag table.</param>
/// <param name="Raw">The payload text exactly as read, or the canonical 7.0 tag when built with <see cref="FromKnown"/>.</param>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "GedcomEnum is the name fixed by the Gedcom.Vector 2.0 API design: a GEDCOM enumerated payload, not a System.Enum subtype.")]
[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "FromKnown and Parse are the designed factory API; the tag table is chosen by TEnum, so a non generic helper cannot infer it from the arguments.")]
public readonly record struct GedcomEnum<TEnum>(TEnum? Known, string Raw)
    where TEnum : struct, Enum
{
    /// <summary>Gets a value indicating whether the payload was recognised.</summary>
    public bool IsKnown => Known.HasValue;

    /// <summary>
    /// Gets a value indicating whether the payload contains any text that is not in the tag table. For a flags enumeration
    /// every comma separated token is checked. Text starting with an underscore counts as unknown here.
    /// </summary>
    internal bool HasUnknownToken => GedcomEnumTables.Get<TEnum>().HasUnknownToken(Raw);

    /// <summary>Creates a value from a member, with <see cref="Raw"/> set to the canonical 7.0 tag.</summary>
    /// <param name="value">The member. For a flags enumeration a combination joins the tags with a comma and space, in declaration order.</param>
    /// <returns>The value.</returns>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum"/> is not a model enumeration.</exception>
    public static GedcomEnum<TEnum> FromKnown(TEnum value) =>
        new(value, GedcomEnumTables.Get<TEnum>().Format(value));

    /// <summary>Parses a payload, ignoring case. The original text is kept in <see cref="Raw"/>.</summary>
    /// <param name="raw">The payload text.</param>
    /// <returns>The value; <see cref="Known"/> is <see langword="null"/> when nothing is recognised.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="raw"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum"/> is not a model enumeration.</exception>
    public static GedcomEnum<TEnum> Parse(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        return new GedcomEnum<TEnum>(GedcomEnumTables.Get<TEnum>().Parse(raw), raw);
    }

    /// <summary>Returns <see cref="Raw"/>.</summary>
    /// <returns>The payload text.</returns>
    public override string ToString() => Raw;
}
