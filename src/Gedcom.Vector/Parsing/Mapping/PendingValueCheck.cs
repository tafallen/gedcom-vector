using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// A date, time or age check queued while mapping under <see cref="GedcomValueChecks.OnAccess"/>, run by
/// <see cref="DeferredValueChecks"/> when the document's diagnostics are first read.
/// </summary>
internal readonly record struct PendingValueCheck
{
    private readonly byte _version;

    /// <summary>Creates a queued check.</summary>
    /// <param name="value">The <see cref="GedcomDate"/>, <see cref="GedcomTime"/> or <see cref="GedcomAge"/> as mapped.</param>
    /// <param name="datePosition">The position rule of a date, from its structure type id; <see cref="DatePosition.Any"/> for a time or an age.</param>
    /// <param name="version">The version of the file, which decides what is valid.</param>
    /// <param name="line">The source line of the structure that holds the value, 0 for none.</param>
    /// <param name="context">The id of the diagnostic's tag, record xref and path in the queue's <see cref="ValueCheckQueue.Contexts"/>.</param>
    /// <param name="position">Where the read's diagnostics stood when the check was queued.</param>
    public PendingValueCheck(object value, DatePosition datePosition, GedcomSpecVersion version, int line, int context, int position)
    {
        Value = value;
        DatePosition = datePosition;
        _version = checked((byte)version);
        Line = line;
        Context = context;
        Position = position;
    }

    /// <summary>Gets the <see cref="GedcomDate"/>, <see cref="GedcomTime"/> or <see cref="GedcomAge"/> as mapped.</summary>
    public object Value { get; }

    /// <summary>Gets the position rule of a date; <see cref="DatePosition.Any"/> for a time or an age.</summary>
    public DatePosition DatePosition { get; }

    /// <summary>Gets the version of the file, which decides what is valid.</summary>
    public GedcomSpecVersion Version => (GedcomSpecVersion)_version;

    /// <summary>Gets the source line of the structure that holds the value, 0 for none.</summary>
    public int Line { get; }

    /// <summary>
    /// Gets the id of the diagnostic's context in the queue's <see cref="ValueCheckQueue.Contexts"/>: the structure's tag
    /// and the enclosing record's xref, already filtered for diagnostics (null when unsafe or absent), and the diagnostic
    /// tag path ending in the structure's tag, from the shared path table (null when the diagnostics were already full
    /// when the check was queued).
    /// </summary>
    public int Context { get; init; }

    /// <summary>
    /// Gets the <see cref="Diagnostics.DiagnosticBag.Position"/> of the read's diagnostics when the check was queued: where
    /// its diagnostic would have gone had the check run then.
    /// </summary>
    public int Position { get; init; }
}

/// <summary>
/// The value checks one read queued under <see cref="GedcomValueChecks.OnAccess"/>, in mapping order, with the table of
/// the contexts their diagnostics are raised with. Kept by the document until its diagnostics are first read, so it holds
/// only what the checks need.
/// </summary>
internal sealed class ValueCheckQueue
{
    private readonly ChunkedList<PendingValueCheck> _checks = new();

    /// <summary>Gets the contexts the checks' <see cref="PendingValueCheck.Context"/> ids name.</summary>
    public DiagnosticContexts Contexts { get; } = new();

    /// <summary>Gets how many checks are queued.</summary>
    public int Count => _checks.Count;

    /// <summary>Appends <paramref name="check"/>.</summary>
    public void Add(in PendingValueCheck check) => _checks.Add(check);

    /// <summary>Returns a read-only reference to the check at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is negative or not below <see cref="Count"/>.</exception>
    public ref readonly PendingValueCheck ItemAt(int index) => ref _checks.ItemAt(index);
}
