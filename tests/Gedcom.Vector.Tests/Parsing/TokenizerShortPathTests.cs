using System.Text.RegularExpressions;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>The tokenizer's short path gives what the full one gives, and takes the plain lines and no others.</summary>
public partial class TokenizerShortPathTests
{
    private const string Alphabet = "09 \t@_Az\u00C9-\u0663";
    private const int MaxLength = 6;

    [Fact]
    public void ShortAndFullPathsAgreeOnEveryShortLine()
    {
        var taken = 0;
        var wrong = Collect(line =>
        {
            if (!GedcomLineTokenizer.TryTokenizePlain(line, out var plain))
            {
                return true;
            }

            taken++;
            return Same(plain, GedcomLineTokenizer.TokenizeFull(line));
        });

        Assert.True(taken > 1000);
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    [Fact]
    public void TheShortPathTakesExactlyThePlainLines()
    {
        var wrong = Collect(line => GedcomLineTokenizer.TryTokenizePlain(line, out _) == PlainLine().IsMatch(line));

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    /// <summary>True when two results are equal in every member, with their spans at the same place of the input.</summary>
    internal static bool Same(GedcomLine a, GedcomLine b) =>
        a.Kind == b.Kind
        && a.Level == b.Level
        && a.HadLeadingWhitespace == b.HadLeadingWhitespace
        && a.HasValue == b.HasValue
        && a.XrefMalformed == b.XrefMalformed
        && a.TagInvalid == b.TagInvalid
        && a.ExtraDelimiter == b.ExtraDelimiter
        && a.XrefHasSpaces == b.XrefHasSpaces
        && SamePlace(a.Text, b.Text)
        && SamePlace(a.Xref, b.Xref)
        && SamePlace(a.Tag, b.Tag)
        && SamePlace(a.Value, b.Value);

    private static bool SamePlace(ReadOnlySpan<char> a, ReadOnlySpan<char> b) => (a.IsEmpty && b.IsEmpty) || a == b;

    private delegate bool LineCheck(ReadOnlySpan<char> line);

    // Runs the check on every string of up to MaxLength characters of the alphabet; gives the first ten that fail it.
    private static List<string> Collect(LineCheck check)
    {
        var wrong = new List<string>();
        Span<char> line = stackalloc char[MaxLength];
        for (var length = 0; length <= MaxLength; length++)
        {
            var count = (int)Math.Pow(Alphabet.Length, length);
            for (var number = 0; number < count; number++)
            {
                for (int i = 0, rest = number; i < length; i++, rest /= Alphabet.Length)
                {
                    line[i] = Alphabet[rest % Alphabet.Length];
                }

                if (!check(line[..length]) && wrong.Count < 10)
                {
                    wrong.Add("\"" + line[..length].ToString() + "\"");
                }
            }
        }

        return wrong;
    }

    [GeneratedRegex(@"\A[0-9] [A-Za-z0-9_]+( .*)?\z", RegexOptions.Singleline)]
    private static partial Regex PlainLine();
}
