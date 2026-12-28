using System.Text;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Gedcom.Parsing;

public class AnselDecoderTests
{
    // As the reader does: a Latin-1 decoder gives one character per byte.
    private static string Decode(byte[] ansel) => AnselDecoder.Decode(Encoding.Latin1.GetString(ansel));

    [Fact]
    public void DecodePlainAsciiPassesThroughUnchanged()
    {
        var bytes = "John Doe"u8.ToArray();
        Assert.Equal("John Doe", Decode(bytes));
    }

    [Fact]
    public void DecodeOfAnAsciiStringReturnsTheSameInstance()
    {
        var value = new string("John Doe".AsSpan());
        Assert.Same(value, AnselDecoder.Decode(value));
        Assert.Equal("é", AnselDecoder.Decode("âe"));
    }

    [Fact]
    public void DecodeAcuteAccentBeforeEProducesPrecomposedEAcute()
    {
        // ANSEL stores the combining mark BEFORE the base character it modifies.
        var bytes = new byte[] { 0xE2, (byte)'e' };
        Assert.Equal("é", Decode(bytes)); // e with acute (é)
    }

    [Fact]
    public void DecodeGraveAccentBeforeEProducesPrecomposedEGrave()
    {
        var bytes = new byte[] { 0xE1, (byte)'e' };
        Assert.Equal("è", Decode(bytes)); // e with grave (è)
    }

    [Fact]
    public void DecodeTildeBeforeNProducesPrecomposedNTilde()
    {
        var bytes = new byte[] { 0xE4, (byte)'n' };
        Assert.Equal("ñ", Decode(bytes)); // n with tilde (ñ)
    }

    [Fact]
    public void DecodeDiaeresisBeforeUProducesPrecomposedUDiaeresis()
    {
        var bytes = new byte[] { 0xE8, (byte)'u' };
        Assert.Equal("ü", Decode(bytes)); // u with diaeresis (ü)
    }

    [Fact]
    public void DecodeCedillaBeforeCProducesPrecomposedCCedilla()
    {
        var bytes = new byte[] { 0xF0, (byte)'c' };
        Assert.Equal("ç", Decode(bytes)); // c with cedilla (ç)
    }

    [Fact]
    public void DecodeCircleAboveBeforeAProducesPrecomposedARing()
    {
        var bytes = new byte[] { 0xEA, (byte)'a' };
        Assert.Equal("å", Decode(bytes)); // a with ring above (å)
    }

    [Fact]
    public void DecodeSpacingCharacterMapsDirectly()
    {
        var bytes = new byte[] { 0xA2 }; // uppercase O with stroke
        Assert.Equal("Ø", Decode(bytes)); // Ø
    }

    // Written from GEDCOM 5.5.1 Appendix C and, for the rest of ANSI/NISO Z39.47, the Library of Congress code table.
    private static readonly Dictionary<int, char> Spacing = new()
    {
        [0xA1] = 'Ł', [0xA2] = 'Ø', [0xA3] = 'Đ', [0xA4] = 'Þ', [0xA5] = 'Æ', [0xA6] = 'Œ',
        [0xA7] = 'ʹ', [0xA8] = '·', [0xA9] = '♭', [0xAA] = '®', [0xAB] = '±', [0xAC] = 'Ơ',
        [0xAD] = 'Ư', [0xAE] = 'ʼ', [0xB0] = 'ʻ', [0xB1] = 'ł', [0xB2] = 'ø', [0xB3] = 'đ',
        [0xB4] = 'þ', [0xB5] = 'æ', [0xB6] = 'œ', [0xB7] = 'ʺ', [0xB8] = 'ı', [0xB9] = '£',
        [0xBA] = 'ð', [0xBC] = 'ơ', [0xBD] = 'ư', [0xC0] = '°', [0xC1] = 'ℓ', [0xC2] = '℗',
        [0xC3] = '©', [0xC4] = '♯', [0xC5] = '¿', [0xC6] = '¡', [0xCF] = 'ß',
    };

    private static readonly Dictionary<int, char> Combining = new()
    {
        [0xE0] = '̉', [0xE1] = '̀', [0xE2] = '́', [0xE3] = '̂', [0xE4] = '̃', [0xE5] = '̄',
        [0xE6] = '̆', [0xE7] = '̇', [0xE8] = '̈', [0xE9] = '̌', [0xEA] = '̊', [0xEB] = '︠',
        [0xEC] = '︡', [0xED] = '̕', [0xEE] = '̋', [0xEF] = '̐', [0xF0] = '̧', [0xF1] = '̨',
        [0xF2] = '̣', [0xF3] = '̤', [0xF4] = '̥', [0xF5] = '̳', [0xF6] = '̲', [0xF7] = '̦',
        [0xF8] = '̜', [0xF9] = '̮', [0xFA] = '︢', [0xFB] = '︣', [0xFE] = '̓',
    };

    public static TheoryData<int> HighBytes => new(Enumerable.Range(0x80, 0x80));

    // No letter q with a mark has a code point of its own, so the mark stays visible after it.
    [Theory]
    [MemberData(nameof(HighBytes))]
    public void EveryHighByteDecodesAsTheStandardSays(int value)
    {
        var expected = Combining.TryGetValue(value, out var mark) ? "q" + mark
            : Spacing.TryGetValue(value, out var character) ? character + "q"
            : "�q";

        Assert.Equal(expected, Decode([(byte)value, (byte)'q']));
        Assert.Equal(expected, AnselDecoder.Decode((char)value + "q"));
    }

    // Each half goes after its own letter, as every other mark does, so a half without its partner is kept too.
    [Theory]
    [InlineData("ëtìs", "t︠s︡")]
    [InlineData("únûg", "n︢g︣")]
    [InlineData("ëts", "t︠s")]
    [InlineData("âëeìa", "é︠a︡")]
    [InlineData("ëâeìa", "e︠́a︡")]
    public void DoubleWidthMarksAreKeptAsTheirHalves(string ansel, string expected) =>
        Assert.Equal(expected, AnselDecoder.Decode(ansel));

    [Fact]
    public void AddedMarksComposeWithTheirLetter()
    {
        Assert.Equal("ảạșớ", AnselDecoder.Decode("àaòa÷sâ¼"));
    }

    [Fact]
    public void DecodeUnmappedHighByteProducesReplacementCharacter()
    {
        var bytes = new byte[] { 0x81 }; // not in the ANSEL table
        Assert.Equal("�", Decode(bytes));
    }

    [Fact]
    public void DecodeFullNameWithEmbeddedDiacriticDecodesAllCharactersInOrder()
    {
        // "Jos" + acute-e (Jos[é]) + " " + "Mu" + cedilla-c + "oz" -> "José Muçoz"
        var bytes = new List<byte>();
        bytes.AddRange("Jos"u8.ToArray());
        bytes.Add(0xE2);
        bytes.Add((byte)'e');
        bytes.AddRange(" Mu"u8.ToArray());
        bytes.Add(0xF0);
        bytes.Add((byte)'c');
        bytes.AddRange("oz"u8.ToArray());

        Assert.Equal("José Muçoz", Decode(bytes.ToArray()));
    }

    [Fact]
    public void DecodeTrailingCombiningMarkWithNoBaseCharacterAppendsMarkAnyway()
    {
        // Malformed input (a combining mark at end of string with nothing to attach to)
        // must not be silently dropped or throw.
        var bytes = new byte[] { (byte)'x', 0xE2 };
        Assert.Equal("x́", Decode(bytes));
    }

    // Letters, marks and their order as string.Normalize gives them: the test run has culture data (the first assert),
    // the decoder must not need it. Every byte with every two marks, the marks before it, after it or on both sides.
    [Fact]
    public void EveryLetterWithUpToTwoMarksComposesAsNormalizationFormC()
    {
        AssertNormalizes();
        var marks = Combining.Keys.ToArray();
        var letters = Enumerable.Range(0, 0x100).Where(b => !Combining.ContainsKey(b)).ToArray();
        var checks = 0;
        foreach (var letter in letters)
        {
            AssertComposed(letter, [], []);
            foreach (var first in marks)
            {
                AssertComposed(letter, [first], []);
                AssertComposed(letter, [], [first]);
                foreach (var second in marks)
                {
                    AssertComposed(letter, [first, second], []);
                    AssertComposed(letter, [first], [second]);
                    checks++;
                }
            }
        }

        Assert.Equal(letters.Length * 29 * 29, checks);
    }

    // Three marks: the ANSEL letters a composed character can start with, the four with a horn among them.
    [Fact]
    public void EveryLatinLetterWithThreeMarksComposesAsNormalizationFormC()
    {
        AssertNormalizes();
        var marks = Combining.Keys.ToArray();
        foreach (var letter in Enumerable.Range('A', 26).Concat(Enumerable.Range('a', 26)).Concat(Spacing.Keys))
        {
            foreach (var first in marks)
            {
                foreach (var second in marks)
                {
                    foreach (var third in marks)
                    {
                        AssertComposed(letter, [first, second, third], []);
                    }
                }
            }
        }
    }

    // Marks only, and more marks than any composed character holds.
    [Fact]
    public void MarksWithoutALetterAndLongRunsOfMarksAreOrderedAsNormalizationFormC()
    {
        AssertNormalizes();
        var marks = Combining.Keys.ToArray();
        foreach (var first in marks)
        {
            foreach (var second in marks)
            {
                var expected = string.Concat(Combining[first], Combining[second]).Normalize(NormalizationForm.FormC);
                Assert.Equal(expected, Decode([(byte)first, (byte)second]));
            }
        }

        AssertComposed('e', [.. marks, .. marks.Reverse()], marks);
        AssertComposed(0xAC, [.. marks.Reverse(), .. marks], marks);
    }

    private static void AssertNormalizes() => Assert.Equal("\u00E9", "e\u0301".Normalize(NormalizationForm.FormC));

    private static void AssertComposed(int letter, ReadOnlySpan<int> before, ReadOnlySpan<int> after)
    {
        var ansel = new StringBuilder();
        var text = new StringBuilder().Append(letter < 0x80 ? (char)letter : Spacing.GetValueOrDefault(letter, '\uFFFD'));
        foreach (var mark in before)
        {
            ansel.Append((char)mark);
            text.Append(Combining[mark]);
        }

        ansel.Append((char)letter);
        foreach (var mark in after)
        {
            ansel.Append((char)mark);
            text.Append(Combining[mark]);
        }

        var expected = text.ToString().Normalize(NormalizationForm.FormC);
        var actual = AnselDecoder.Decode(ansel.ToString());
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            Assert.Fail("Not in form C: " + Convert.ToHexString(Encoding.Latin1.GetBytes(ansel.ToString())));
        }
    }
}

