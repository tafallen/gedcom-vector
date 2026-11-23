namespace Gedcom.Vector.Model;

/// <summary>
/// An enumerated GEDCOM payload that keeps the exact text beside the recognised member. A value the library does not
/// recognise stays available in <see cref="Raw"/> with <see cref="Known"/> set to <see langword="null"/>.
/// Create values with <see cref="GedcomEnumValue.FromKnown{TEnum}(TEnum)"/> or <see cref="GedcomEnumValue.Parse{TEnum}(string)"/>.
/// </summary>
/// <remarks>
/// <para><c>default</c> is not a valid value: its <see cref="Raw"/> is <see langword="null"/>. Use the factories.</para>
/// <para>
/// Equality compares <see cref="Known"/> and <see cref="Raw"/> ordinally, so <c>Parse("m")</c> and <c>FromKnown(Sex.Male)</c>
/// are not equal. Compare <see cref="Known"/> to compare meaning.
/// </para>
/// <para>
/// <c>Parse("")</c> for <see cref="Restriction"/> has <see cref="Known"/> null (nothing recognised), while
/// <c>FromKnown(Restriction.None)</c> has <see cref="Known"/> <see cref="Restriction.None"/> and an empty <see cref="Raw"/>.
/// </para>
/// </remarks>
/// <typeparam name="TEnum">One of the model enumerations.</typeparam>
/// <param name="Known">The recognised member, or <see langword="null"/> when the text is not in the tag table.</param>
/// <param name="Raw">The payload text exactly as read, or the canonical 7.0 tag when built with <see cref="GedcomEnumValue.FromKnown{TEnum}(TEnum)"/>.</param>
public readonly record struct GedcomEnumValue<TEnum>(TEnum? Known, string Raw)
    where TEnum : struct, Enum
{
    /// <summary>Gets the recognised member, or <see langword="null"/> when the text is not in the tag table.</summary>
    public TEnum? Known { get; init; } = Known;

    /// <summary>Gets the payload text. Construction with <see langword="null"/> throws <see cref="ArgumentNullException"/>.</summary>
    public string Raw
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = Raw ?? throw new ArgumentNullException(nameof(Raw));

    /// <summary>Gets a value indicating whether the payload was recognised.</summary>
    public bool IsKnown => Known.HasValue;

    /// <summary>
    /// Gets a value indicating whether the payload contains any text that is not in the tag table. For a flags enumeration
    /// every comma separated token is checked. Text starting with an underscore counts as unknown here.
    /// </summary>
    internal bool HasUnknownToken => GedcomEnumTables.Get<TEnum>().HasUnknownToken(Raw);

    /// <summary>
    /// Gets a value indicating whether the payload contains unrecognised text that is not an extension value: like
    /// <see cref="HasUnknownToken"/>, but a token starting with an underscore is skipped (each token on its own for a
    /// flags enumeration). This is the check behind the mapper's unknown-value warning.
    /// </summary>
    internal bool HasUnknownStandardToken => GedcomEnumTables.Get<TEnum>().HasUnknownStandardToken(Raw);

    /// <summary>Returns <see cref="Raw"/>.</summary>
    /// <returns>The payload text.</returns>
    public override string ToString() => Raw ?? string.Empty;
}

/// <summary>Factories for <see cref="GedcomEnumValue{TEnum}"/>.</summary>
public static class GedcomEnumValue
{
    /// <summary>Creates a value from a member, with <see cref="GedcomEnumValue{TEnum}.Raw"/> set to the canonical 7.0 tag.</summary>
    /// <typeparam name="TEnum">A model enumeration.</typeparam>
    /// <param name="value">The member. For a flags enumeration a combination joins the tags with a comma and space, in declaration order.</param>
    /// <returns>The value.</returns>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum"/> is not a model enumeration.</exception>
    public static GedcomEnumValue<TEnum> FromKnown<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        new(value, GedcomEnumTables.Get<TEnum>().Format(value));

    /// <summary>Parses a payload, ignoring case. The original text is kept in <see cref="GedcomEnumValue{TEnum}.Raw"/>.</summary>
    /// <typeparam name="TEnum">A model enumeration.</typeparam>
    /// <param name="raw">The payload text.</param>
    /// <returns>The value; <see cref="GedcomEnumValue{TEnum}.Known"/> is <see langword="null"/> when nothing is recognised.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="raw"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum"/> is not a model enumeration.</exception>
    public static GedcomEnumValue<TEnum> Parse<TEnum>(string raw)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(raw);
        return new GedcomEnumValue<TEnum>(GedcomEnumTables.Get<TEnum>().Parse(raw), raw);
    }
}
