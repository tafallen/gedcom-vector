using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Decodes ANSEL bytes, read as Latin-1, into Unicode text in normalization form C, with <see cref="AnselComposition"/>:
/// the same on every platform and under invariant globalization.
/// </summary>
internal static class AnselDecoder
{
    private static readonly char[] CombiningMarksArray = new char[256];
    private static readonly char[] SpacingCharactersArray = new char[256];

    static AnselDecoder()
    {
        // ANSEL non-spacing (combining) diacritics. In ANSEL these bytes appear
        // BEFORE the base character they modify, the reverse of Unicode combining
        // mark order.
        CombiningMarksArray[0xE1] = '̀'; // grave accent
        CombiningMarksArray[0xE2] = '́'; // acute accent
        CombiningMarksArray[0xE3] = '̂'; // circumflex accent
        CombiningMarksArray[0xE4] = '̃'; // tilde
        CombiningMarksArray[0xE5] = '̄'; // macron
        CombiningMarksArray[0xE6] = '̆'; // breve
        CombiningMarksArray[0xE7] = '̇'; // dot above
        CombiningMarksArray[0xE8] = '̈'; // umlaut (diaeresis)
        CombiningMarksArray[0xE9] = '̌'; // hacek
        CombiningMarksArray[0xEA] = '̊'; // circle above (angstrom)
        CombiningMarksArray[0xED] = '̕'; // high comma, off center
        CombiningMarksArray[0xEE] = '̋'; // double acute accent
        CombiningMarksArray[0xF0] = '̧'; // cedilla
        CombiningMarksArray[0xF1] = '̨'; // ogonek
        CombiningMarksArray[0xF6] = '̲'; // underscore
        CombiningMarksArray[0xFE] = '̓'; // high comma, centered

        // The rest of ANSI/NISO Z39.47, which GEDCOM 5.5.1 refers to but does not list. The ligature and the double
        // tilde each span two letters and are written as two halves, one before each letter; each half is kept as its
        // own Unicode half mark.
        CombiningMarksArray[0xE0] = '̉'; // hook above
        CombiningMarksArray[0xEB] = '︠'; // ligature, left half
        CombiningMarksArray[0xEC] = '︡'; // ligature, right half
        CombiningMarksArray[0xEF] = '̐'; // candrabindu
        CombiningMarksArray[0xF2] = '̣'; // dot below
        CombiningMarksArray[0xF3] = '̤'; // double dot below
        CombiningMarksArray[0xF4] = '̥'; // circle below
        CombiningMarksArray[0xF5] = '̳'; // double underscore
        CombiningMarksArray[0xF7] = '̦'; // left hook (comma below)
        CombiningMarksArray[0xF8] = '̜'; // right cedilla
        CombiningMarksArray[0xF9] = '̮'; // half circle below (upadhmaniya)
        CombiningMarksArray[0xFA] = '︢'; // double tilde, left half
        CombiningMarksArray[0xFB] = '︣'; // double tilde, right half

        // ANSEL spacing characters with no Unicode precomposed-with-diacritic
        // ambiguity - decode directly to their single Unicode codepoint.
        SpacingCharactersArray[0xA1] = 'Ł'; // L with stroke (uppercase)
        SpacingCharactersArray[0xA2] = 'Ø'; // O with stroke (uppercase)
        SpacingCharactersArray[0xA3] = 'Đ'; // D with stroke (uppercase)
        SpacingCharactersArray[0xA4] = 'Þ'; // thorn (uppercase)
        SpacingCharactersArray[0xA5] = 'Æ'; // ligature AE (uppercase)
        SpacingCharactersArray[0xA6] = 'Œ'; // ligature OE (uppercase)
        SpacingCharactersArray[0xA8] = '·'; // middle dot
        SpacingCharactersArray[0xA9] = '♭'; // musical flat
        SpacingCharactersArray[0xAA] = '®'; // registered trademark
        SpacingCharactersArray[0xAB] = '±'; // plus or minus
        SpacingCharactersArray[0xAE] = 'ʼ'; // alif
        SpacingCharactersArray[0xB0] = 'ʻ'; // ayn
        SpacingCharactersArray[0xB1] = 'ł'; // l with stroke (lowercase)
        SpacingCharactersArray[0xB2] = 'ø'; // o with stroke (lowercase)
        SpacingCharactersArray[0xB3] = 'đ'; // d with stroke (lowercase)
        SpacingCharactersArray[0xB4] = 'þ'; // thorn (lowercase)
        SpacingCharactersArray[0xB5] = 'æ'; // ligature ae (lowercase)
        SpacingCharactersArray[0xB6] = 'œ'; // ligature oe (lowercase)
        SpacingCharactersArray[0xB8] = 'ı'; // dotless i (lowercase)
        SpacingCharactersArray[0xB9] = '£'; // British pound
        SpacingCharactersArray[0xBA] = 'ð'; // eth
        SpacingCharactersArray[0xC3] = '©'; // copyright mark
        SpacingCharactersArray[0xC5] = '¿'; // inverted question mark
        SpacingCharactersArray[0xC6] = '¡'; // inverted exclamation mark
        SpacingCharactersArray[0xCF] = 'ß'; // ess-zed (sharp s)

        // The rest of ANSI/NISO Z39.47, as above.
        SpacingCharactersArray[0xA7] = 'ʹ'; // soft sign (prime)
        SpacingCharactersArray[0xAC] = 'Ơ'; // O with horn (uppercase)
        SpacingCharactersArray[0xAD] = 'Ư'; // U with horn (uppercase)
        SpacingCharactersArray[0xB7] = 'ʺ'; // hard sign (double prime)
        SpacingCharactersArray[0xBC] = 'ơ'; // o with horn (lowercase)
        SpacingCharactersArray[0xBD] = 'ư'; // u with horn (lowercase)
        SpacingCharactersArray[0xC0] = '°'; // degree sign
        SpacingCharactersArray[0xC1] = 'ℓ'; // script l
        SpacingCharactersArray[0xC2] = '℗'; // sound recording copyright
        SpacingCharactersArray[0xC4] = '♯'; // musical sharp
    }

    public static string Decode(string latin1String)
    {
        if (latin1String == null) return string.Empty;

        // An all-ASCII value decodes to itself, so the string is returned as it is rather than copied.
        return latin1String.AsSpan().ContainsAnyExceptInRange('\0', '\u007F') ? Decode(latin1String.AsSpan()) : latin1String;
    }

    public static string Decode(ReadOnlySpan<char> latin1Span)
    {
        bool hasAnselSpecial = false;
        for (int i = 0; i < latin1Span.Length; i++)
        {
            if (latin1Span[i] >= 0x80)
            {
                hasAnselSpecial = true;
                break;
            }
        }

        if (!hasAnselSpecial)
        {
            return latin1Span.ToString();
        }

        // Marks at the end have no letter after them (malformed). They follow the last one instead, so that none is lost.
        var end = latin1Span.Length;
        while (end > 0 && IsMark(latin1Span[end - 1]))
        {
            end--;
        }

        var trailing = latin1Span[end..];
        var builder = new StringBuilder(latin1Span.Length);
        if (end == 0)
        {
            AnselComposition.AppendMarks(builder, trailing);
        }

        var marks = 0;
        for (var i = 0; i < end; i++)
        {
            if (IsMark(latin1Span[i]))
            {
                marks++;
                continue;
            }

            var letter = DecodeBaseByte((byte)latin1Span[i]);
            var after = i == end - 1 ? trailing : default;
            if (marks == 0 && after.IsEmpty)
            {
                builder.Append(letter);
            }
            else
            {
                AnselComposition.Append(builder, letter, latin1Span.Slice(i - marks, marks), after);
                marks = 0;
            }
        }

        return builder.ToString();
    }

    public static string Decode(byte[] anselBytes) => Decode(Encoding.Latin1.GetString(anselBytes));

    /// <summary>Returns the Unicode mark of an ANSEL byte, read as Latin-1, that <see cref="IsMark"/> accepts.</summary>
    public static char MarkOf(char latin1) => CombiningMarksArray[(byte)latin1];

    /// <summary>Counts the bytes of <paramref name="latin1Span"/>, read as Latin-1, that decode to U+FFFD.</summary>
    public static int CountUndefined(ReadOnlySpan<char> latin1Span)
    {
        var first = latin1Span.IndexOfAnyExceptInRange('\0', '\u007F');
        if (first < 0)
        {
            return 0;
        }

        var count = 0;
        foreach (var c in latin1Span[first..])
        {
            if (IsUndefined(c))
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsMark(char latin1) => CombiningMarksArray[(byte)latin1] != '\0';

    private static bool IsUndefined(char latin1) =>
        latin1 >= 0x80 && CombiningMarksArray[(byte)latin1] == '\0' && SpacingCharactersArray[(byte)latin1] == '\0';

    private static char DecodeBaseByte(byte b)
    {
        if (b < 0x80)
        {
            return (char)b;
        }

        var ch = SpacingCharactersArray[b];
        return ch != '\0' ? ch : '\uFFFD';
    }
}
