using Gedcom.Vector.Dates;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The parses of the date texts already checked, so each distinct date text is parsed once: by a read under
/// <see cref="GedcomValueChecks.Full"/>, or by <see cref="DeferredValueChecks"/> when the checks were deferred.
/// </summary>
internal sealed class DateParseCache
{
    // The most distinct date texts whose parses are kept for reuse; a date beyond it is parsed on its own.
    private const int MaxCachedDates = 16_384;

    // Parses of date texts already read, without and with a PHRASE (the phrase changes the kind of an empty date).
    // Real trees repeat many dates, and every one is parsed for its checks.
    private readonly Dictionary<string, ParsedDate> _dates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ParsedDate> _phrasedDates = new(StringComparer.Ordinal);

    /// <summary>
    /// Gives <paramref name="date"/> its parse, from the parses of earlier dates with the same text and phrase presence
    /// when there is one.
    /// </summary>
    /// <param name="date">The date.</param>
    public void Parse(GedcomDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        var cache = date.Phrase is null ? _dates : _phrasedDates;
        if (!cache.TryGetValue(date.Raw, out var parsed))
        {
            parsed = date.Parsed;
            if (cache.Count < MaxCachedDates)
            {
                cache.Add(date.Raw, parsed);
            }

            return;
        }

        date.UseParse(parsed);
    }
}
