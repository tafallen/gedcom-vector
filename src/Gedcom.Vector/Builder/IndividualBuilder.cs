using Gedcom.Vector.Model;

namespace Gedcom.Vector.Builder;

/// <summary>Sets the details of an individual added with <see cref="GedcomBuilder.AddIndividual"/>.</summary>
/// <remarks>An event with neither a date nor a place is built as one that occurred (<c>Y</c>).</remarks>
public sealed class IndividualBuilder
{
    private readonly GedcomBuilder _root;
    private readonly string _xref;
    private readonly string? _givenName;
    private readonly string? _surname;
    private readonly List<(IndividualEventKind Kind, EventValues Values)> _events = [];
    private GedcomEnumValue<Sex>? _sex;
    private EventValues? _birth;
    private EventValues? _death;

    internal IndividualBuilder(GedcomBuilder root, string xref, string? givenName, string? surname, Sex? sex)
    {
        _root = root;
        _xref = xref;
        _givenName = givenName;
        _surname = surname;
        _sex = sex is { } value ? GedcomEnumValue.FromKnown(value) : null;
    }

    /// <summary>
    /// Sets the birth. Called again, it updates the same event: the date is replaced, and a null place keeps the earlier one.
    /// A birth added with <see cref="WithEvent"/> is a separate event and is not changed.
    /// </summary>
    /// <param name="date">The date in GEDCOM form, such as <c>1 JAN 1900</c>, or null for none.</param>
    /// <param name="place">The place, or null.</param>
    /// <returns>This builder.</returns>
    public IndividualBuilder WithBirth(string? date, string? place = null)
    {
        (_birth ??= AddEvent(IndividualEventKind.Birth)).Set(date, place);
        return this;
    }

    /// <summary>
    /// Sets the death. Called again, it updates the same event: the date is replaced, and a null place keeps the earlier one.
    /// A death added with <see cref="WithEvent"/> is a separate event and is not changed.
    /// </summary>
    /// <param name="date">The date in GEDCOM form, such as <c>1 JAN 1980</c>, or null for none.</param>
    /// <param name="place">The place, or null.</param>
    /// <returns>This builder.</returns>
    public IndividualBuilder WithDeath(string? date, string? place = null)
    {
        (_death ??= AddEvent(IndividualEventKind.Death)).Set(date, place);
        return this;
    }

    /// <summary>Sets the sex, replacing an earlier one.</summary>
    /// <param name="sex">The sex.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sex"/> is not a defined value.</exception>
    public IndividualBuilder WithSex(Sex sex)
    {
        _sex = GedcomEnumValue.FromKnown(sex);
        return this;
    }

    /// <summary>
    /// Adds an event. Every call adds a new one, in call order, also for a birth or death beside the one that
    /// <see cref="WithBirth"/> or <see cref="WithDeath"/> sets: GEDCOM allows several, the preferred one first.
    /// </summary>
    /// <remarks>
    /// The generic <see cref="IndividualEventKind.Event"/> is never built as occurred, because its payload is a description.
    /// GEDCOM requires a <see cref="EventDetail.Type"/> for it, which must be set on the built document.
    /// </remarks>
    /// <param name="kind">The kind of event.</param>
    /// <param name="date">The date in GEDCOM form, or null for none.</param>
    /// <param name="place">The place, or null for none.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
    public IndividualBuilder WithEvent(IndividualEventKind kind, string? date, string? place = null)
    {
        if ((uint)kind > (uint)IndividualEventKind.Event)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown event kind.");
        }

        AddEvent(kind).Set(date, place);
        return this;
    }

    /// <inheritdoc cref="GedcomBuilder.AddIndividual"/>
    public IndividualBuilder AddIndividual(string xref, string? givenName = null, string? surname = null, Sex? sex = null) =>
        _root.AddIndividual(xref, givenName, surname, sex);

    /// <inheritdoc cref="GedcomBuilder.AddFamily"/>
    public FamilyBuilder AddFamily(string xref, string? husbandXref = null, string? wifeXref = null) =>
        _root.AddFamily(xref, husbandXref, wifeXref);

    /// <inheritdoc cref="GedcomBuilder.AddMultimedia"/>
    public MultimediaBuilder AddMultimedia(string xref, string? title = null, string? filePath = null, string? format = null) =>
        _root.AddMultimedia(xref, title, filePath, format);

    /// <inheritdoc cref="GedcomBuilder.Build"/>
    public GedcomDocument Build() => _root.Build();

    /// <summary>Builds a new record, without its family and multimedia links.</summary>
    internal Individual BuildRecord()
    {
        // The SourceOrder puts the name and the events before the family links, which the writer would otherwise write first.
        var individual = new Individual { Xref = _xref, Sex = _sex };
        var order = 0;
        if (BuildName() is { } name)
        {
            name.SourceOrder = order++;
            individual.Names.Add(name);
        }

        foreach (var (kind, values) in _events)
        {
            var individualEvent = new IndividualEvent { Kind = kind, SourceOrder = order++ };
            individualEvent.Occurred = !values.Fill(individualEvent.Detail) && kind != IndividualEventKind.Event;
            individual.Events.Add(individualEvent);
        }

        return individual;
    }

    private static string WithoutSlashes(string? part) =>
        part is null ? "" : string.Join(' ', part.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    // The name piece: the part without the slashes and white space around it, so /Smith/ is Smith. A slash inside stays.
    private static string Piece(string part)
    {
        var span = part.AsSpan();
        var start = 0;
        var end = span.Length;
        while (start < end && IsEdge(span[start]))
        {
            start++;
        }

        while (end > start && IsEdge(span[end - 1]))
        {
            end--;
        }

        return start == 0 && end == span.Length ? part : part[start..end];

        static bool IsEdge(char c) => c == '/' || char.IsWhiteSpace(c);
    }

    private EventValues AddEvent(IndividualEventKind kind)
    {
        var values = new EventValues();
        _events.Add((kind, values));
        return values;
    }

    private PersonalName? BuildName()
    {
        var given = WithoutSlashes(_givenName);
        var surname = WithoutSlashes(_surname);
        if (given.Length == 0 && surname.Length == 0)
        {
            return null;
        }

        var name = new PersonalName
        {
            Value = surname.Length == 0 ? given : given.Length == 0 ? $"/{surname}/" : $"{given} /{surname}/",
        };
        if (given.Length > 0)
        {
            name.Pieces.Givens.Add(Piece(_givenName!));
        }

        if (surname.Length > 0)
        {
            name.Pieces.Surnames.Add(Piece(_surname!));
        }

        return name;
    }
}
