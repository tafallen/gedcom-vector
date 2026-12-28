namespace Gedcom.Vector.Diagnostics;

/// <summary>
/// Collects diagnostics. Error diagnostics and <see cref="GedcomDiagnosticCode.UndecodableText"/> (raised once per file,
/// and the only sign of damaged text) are always kept; other Info and Warning ones are kept up to a cap. When any were
/// suppressed, <see cref="Items"/> ends with one truncation entry that gives the final suppressed count. A bag can leave
/// codes out altogether: they are neither stored nor counted.
/// </summary>
internal sealed class DiagnosticBag
{
    // The most distinct (code, tag) messages kept for sharing; a message beyond it is formatted on its own.
    private const int MaxCachedMessages = 256;

    /// <summary>What <see cref="Add"/> returns for a diagnostic it does not store. It is never in <see cref="Items"/>.</summary>
    internal static readonly GedcomDiagnostic NotStored = new(
        GedcomDiagnosticCode.DiagnosticsTruncated,
        DiagnosticMessages.For(GedcomDiagnosticCode.DiagnosticsTruncated).Severity,
        "The diagnostic was not stored.");

    private readonly int _max;
    private readonly GedcomDiagnosticCode[] _leftOut;
    private readonly List<GedcomDiagnostic> _items = [];
    private readonly Dictionary<(GedcomDiagnosticCode Code, string? Tag), string> _messages = [];

    // Info and Warning diagnostics stored: the count the cap applies to. Those always kept and the truncation entry are not in it.
    private int _counted;

    // The count the entry at the end of _items was built for (0: none there).
    private int _entryCount;

    internal DiagnosticBag(int maxDiagnostics, params GedcomDiagnosticCode[] leftOut)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDiagnostics, 1);
        _max = maxDiagnostics;
        _leftOut = leftOut;
    }

    /// <summary>Gets codes that are kept past the cap, as an Error is; a caller that acts on a code lists it here.</summary>
    internal GedcomDiagnosticCode[] AlwaysKeep { get; init; } = [];

    /// <summary>
    /// Gets the diagnostics in the order raised, ending with the truncation entry (with the count so far) when any were
    /// suppressed. Reading it more than once, or adding after reading it, never duplicates the entry.
    /// </summary>
    internal IReadOnlyList<GedcomDiagnostic> Items
    {
        get
        {
            if (SuppressedCount > 0 && _entryCount != SuppressedCount)
            {
                var entry = Truncation(SuppressedCount);
                if (_entryCount == 0)
                {
                    _items.Add(entry);
                }
                else
                {
                    _items[^1] = entry;
                }

                _entryCount = SuppressedCount;
            }

            return _items;
        }
    }

    /// <summary>Returns a read-only view of the list <see cref="Items"/> returns; reading <see cref="Items"/> brings its end up to date.</summary>
    internal IReadOnlyList<GedcomDiagnostic> AsReadOnly() => _items.AsReadOnly();

    internal int SuppressedCount { get; private set; }

    /// <summary>Gets the codes this bag leaves out: neither stored nor counted.</summary>
    internal GedcomDiagnosticCode[] LeftOut => _leftOut;

    /// <summary>Gets the <paramref name="index"/>th diagnostic stored, below <see cref="Position"/>; the truncation entry is never one.</summary>
    internal GedcomDiagnostic StoredAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Position);
        return _items[index];
    }

    /// <summary>Gets the cap: the most Info and Warning diagnostics stored.</summary>
    internal int Max => _max;

    /// <summary>
    /// Gets how many diagnostics are stored, the truncation entry not counted: the index in <see cref="Items"/> the next
    /// stored one takes.
    /// </summary>
    internal int Position => _items.Count - (_entryCount == 0 ? 0 : 1);

    /// <summary>Gets how many messages were formatted rather than taken from the cache (a test counter).</summary>
    internal int MessagesFormatted { get; private set; }

    /// <summary>Gets a value indicating whether the cap is reached: a further Info or Warning is not stored.</summary>
    internal bool IsFull => _counted >= _max;

    /// <summary>
    /// Gets a value indicating whether a diagnostic with <paramref name="code"/> would not be stored. A caller skips
    /// building details (line, xref, tag path) only then; one that is always kept always needs them.
    /// </summary>
    internal bool IsFullFor(GedcomDiagnosticCode code) =>
        IsLeftOut(code) || (_counted >= _max && !IsAlwaysKept(code, DiagnosticMessages.For(code).Severity));

    private bool IsLeftOut(GedcomDiagnosticCode code) => Array.IndexOf(_leftOut, code) >= 0;

    private bool IsAlwaysKept(GedcomDiagnosticCode code, GedcomDiagnosticSeverity severity) =>
        severity == GedcomDiagnosticSeverity.Error || code == GedcomDiagnosticCode.UndecodableText || Array.IndexOf(AlwaysKeep, code) >= 0;

    /// <summary>
    /// Adds a diagnostic. Returns it when stored, and <see cref="NotStored"/> when suppressed or left out (the entry that
    /// ends <see cref="Items"/> carries the count).
    /// </summary>
    internal GedcomDiagnostic Add(
        GedcomDiagnosticCode code,
        int? line = null,
        string? recordXref = null,
        string? tagPath = null,
        string? tag = null)
    {
        if (IsLeftOut(code))
        {
            return NotStored;
        }

        var (severity, template) = DiagnosticMessages.For(code);
        var alwaysKept = IsAlwaysKept(code, severity);
        if (!alwaysKept && _counted >= _max)
        {
            SuppressedCount++;
            return NotStored;
        }

        DropEntry();
        var diagnostic = new GedcomDiagnostic(code, severity, Message(code, template, tag), line, recordXref, tagPath);
        _items.Add(diagnostic);
        if (!alwaysKept)
        {
            _counted++;
        }

        return diagnostic;
    }

    /// <summary>
    /// Adds a diagnostic already built (by another bag), storing or suppressing it under the same rules as
    /// <see cref="Add"/>. Its message is kept as it is.
    /// </summary>
    internal void AddExisting(GedcomDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        if (IsLeftOut(diagnostic.Code))
        {
            return;
        }

        var alwaysKept = IsAlwaysKept(diagnostic.Code, diagnostic.Severity);
        if (!alwaysKept && _counted >= _max)
        {
            SuppressedCount++;
            return;
        }

        DropEntry();
        _items.Add(diagnostic);
        if (!alwaysKept)
        {
            _counted++;
        }
    }

    /// <summary>Counts <paramref name="count"/> diagnostics suppressed elsewhere (by another bag) as suppressed here.</summary>
    internal void AddSuppressed(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        SuppressedCount += count;
    }

    /// <summary>Returns what <see cref="Restore"/> needs to take back everything added from now on.</summary>
    internal (int Items, int Counted, int Suppressed) Save()
    {
        DropEntry();
        return (_items.Count, _counted, SuppressedCount);
    }

    /// <summary>Makes the bag hold what it held at <see cref="Save"/>.</summary>
    internal void Restore((int Items, int Counted, int Suppressed) saved)
    {
        DropEntry();
        _items.RemoveRange(saved.Items, _items.Count - saved.Items);
        _counted = saved.Counted;
        SuppressedCount = saved.Suppressed;
    }

    // Drops the truncation entry from the end; Items puts it back, with the count, when next read.
    private void DropEntry()
    {
        if (_entryCount != 0)
        {
            _items.RemoveAt(_items.Count - 1);
            _entryCount = 0;
        }
    }

    // Built per count and never cached: a cached message could carry a stale count.
    private static GedcomDiagnostic Truncation(int count)
    {
        var (severity, template) = DiagnosticMessages.For(GedcomDiagnosticCode.DiagnosticsTruncated);
        return new GedcomDiagnostic(
            GedcomDiagnosticCode.DiagnosticsTruncated,
            severity,
            DiagnosticMessages.Format(template, DiagnosticArguments.Count(count)));
    }

    // Repeated diagnostics with the same code and tag share one message string.
    private string Message(GedcomDiagnosticCode code, string template, string? tag)
    {
        if (_messages.TryGetValue((code, tag), out var message))
        {
            return message;
        }

        MessagesFormatted++;
        message = DiagnosticMessages.Format(template, tag);
        if (_messages.Count < MaxCachedMessages)
        {
            _messages.Add((code, tag), message);
        }

        return message;
    }
}
