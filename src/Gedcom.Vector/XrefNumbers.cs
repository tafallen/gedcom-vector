using System;
using System.Globalization;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>
/// The highest number that each letter has in the xrefs of the form <c>@I12@</c> seen so far, and the next xref after it.
/// </summary>
internal sealed class XrefNumbers : ModelWalker
{
    // The longest number that counts. It always fits a long, with room for the numbers handed out after it.
    private const int MaxDigits = 18;

    private readonly long[] _highest = new long[26];

    /// <summary>Gets the highest number of the letter, or 0 when there is none.</summary>
    public long Highest(char letter) => _highest[letter - 'A'];

    /// <summary>Returns the xref one above the highest of the letter, which then is the highest.</summary>
    public string Next(char letter) =>
        string.Create(CultureInfo.InvariantCulture, $"@{letter}{++_highest[letter - 'A']}@");

    /// <summary>Counts an xref or a pointer when it is exactly a capital letter and up to 18 digits.</summary>
    public void Note(string? xref)
    {
        if (xref is not { Length: >= 4 and <= MaxDigits + 3 } || xref[0] != '@' || xref[^1] != '@' || !char.IsAsciiLetterUpper(xref[1]))
        {
            return;
        }

        var number = 0L;
        foreach (var c in xref.AsSpan(2, xref.Length - 3))
        {
            if (!char.IsAsciiDigit(c))
            {
                return;
            }

            number = (number * 10) + (c - '0');
        }

        ref var highest = ref _highest[xref[1] - 'A'];
        highest = Math.Max(highest, number);
    }

    /// <summary>
    /// Counts every record xref and every pointer in the document, resolved or not. It never lowers a number.
    /// </summary>
    public void Scan(GedcomDocument document) => Walk(document);

    /// <inheritdoc/>
    protected override void VisitXref(string? xref) => Note(xref);
}
