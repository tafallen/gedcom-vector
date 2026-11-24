namespace Gedcom.Vector.Diagnostics;

/// <summary>Collects diagnostics up to a cap, then records a single truncation entry.</summary>
internal sealed class DiagnosticBag
{
    // The most distinct (code, tag) messages kept for sharing; a message beyond it is formatted on its own.
    private const int MaxCachedMessages = 256;

    private readonly int _max;
    private readonly List<GedcomDiagnostic> _items = [];
    private readonly Dictionary<(GedcomDiagnosticCode Code, string? Tag), string> _messages = [];
    private GedcomDiagnostic? _truncation;

    internal DiagnosticBag(int maxDiagnostics)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDiagnostics, 1);
        _max = maxDiagnostics;
    }

    internal IReadOnlyList<GedcomDiagnostic> Items => _items;

    internal int SuppressedCount { get; private set; }

    /// <summary>Gets how many messages were formatted rather than taken from the cache (a test counter).</summary>
    internal int MessagesFormatted { get; private set; }

    /// <summary>Gets a value indicating whether the cap is reached: a further diagnostic is not stored, so callers skip building its details.</summary>
    internal bool IsFull => _truncation is not null || _items.Count >= _max;

    internal GedcomDiagnostic Add(
        GedcomDiagnosticCode code,
        int? line = null,
        string? recordXref = null,
        string? tagPath = null,
        string? tag = null)
    {
        if (_truncation is null && _items.Count >= _max)
        {
            var (tSeverity, tTemplate) = DiagnosticMessages.For(GedcomDiagnosticCode.DiagnosticsTruncated);
            _truncation = new GedcomDiagnostic(GedcomDiagnosticCode.DiagnosticsTruncated, tSeverity, tTemplate);
            _items.Add(_truncation);
        }

        if (_truncation is not null)
        {
            SuppressedCount++;
            return _truncation;
        }

        var (severity, template) = DiagnosticMessages.For(code);
        var diagnostic = new GedcomDiagnostic(code, severity, Message(code, template, tag), line, recordXref, tagPath);
        _items.Add(diagnostic);
        return diagnostic;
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
