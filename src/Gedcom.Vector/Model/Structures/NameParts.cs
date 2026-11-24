namespace Gedcom.Vector.Model;

// Derives a name's given name and surname for PersonalName: from the pieces when they have any, else from the payload.
internal static class NameParts
{
    internal static string? Given(NamePieces? pieces, string? value)
    {
        if (Join(pieces?.GivensOrNull) is { } joined)
        {
            return joined;
        }

        if (value is null)
        {
            return null;
        }

        var slash = value.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0)
        {
            return Trimmed(value.AsSpan());
        }

        if (Trimmed(value.AsSpan(0, slash)) is { } before)
        {
            return before;
        }

        // Surname-first value such as "/Smith/ John": the text after the closing slash.
        var close = value.IndexOf('/', slash + 1);
        return close < 0 ? null : Trimmed(value.AsSpan(close + 1));
    }

    internal static string? Surname(NamePieces? pieces, string? value)
    {
        if (Join(pieces?.SurnamesOrNull) is { } joined)
        {
            return joined;
        }

        if (value is null)
        {
            return null;
        }

        var open = value.IndexOf('/', StringComparison.Ordinal);
        if (open < 0)
        {
            return null;
        }

        var rest = value.AsSpan(open + 1);
        var close = rest.IndexOf('/');
        return Trimmed(close < 0 ? rest : rest[..close]);
    }

    private static string? Join(List<string>? entries)
    {
        if (entries is null || entries.Count == 0)
        {
            return null;
        }

        if (entries.Count == 1)
        {
            return Trimmed(entries[0].AsSpan());
        }

        var parts = new List<string>(entries.Count);
        foreach (var entry in entries)
        {
            if (Trimmed(entry.AsSpan()) is { } trimmed)
            {
                parts.Add(trimmed);
            }
        }

        return parts.Count == 0 ? null : string.Join(' ', parts);
    }

    private static string? Trimmed(ReadOnlySpan<char> text)
    {
        text = text.Trim();
        return text.IsEmpty ? null : text.ToString();
    }
}
