namespace Gedcom.Vector.Diagnostics;

/// <summary>
/// Filters diagnostic arguments so they never carry payload text: only tags of 1 to 31 characters of
/// <c>A-Z a-z 0-9 _</c> and well-formed xrefs of 3 to 22 characters pass.
/// </summary>
internal static class DiagnosticArguments
{
    private const int MaxTagLength = 31;
    private const int MinXrefLength = 3;
    private const int MaxXrefLength = 22;

    /// <summary>Returns <paramref name="tag"/> when it is safe to show in a diagnostic, otherwise null.</summary>
    public static string? SafeTag(string? tag)
    {
        if (tag is null || tag.Length is 0 or > MaxTagLength)
        {
            return null;
        }

        foreach (var c in tag)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                return null;
            }
        }

        return tag;
    }

    /// <summary>Returns <paramref name="xref"/> when it is a well-formed xref safe to show in a diagnostic, otherwise null.</summary>
    public static string? SafeXref(string? xref)
    {
        if (xref is null || xref.Length is < MinXrefLength or > MaxXrefLength || xref[0] != '@' || xref[^1] != '@')
        {
            return null;
        }

        foreach (var c in xref.AsSpan(1, xref.Length - 2))
        {
            if (c == '@' || char.IsWhiteSpace(c))
            {
                return null;
            }
        }

        return xref;
    }
}
