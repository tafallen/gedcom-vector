using System.Collections.Frozen;
using System.Text;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Composes the letters and marks that ANSEL text decodes to, as Unicode normalization form C does, without
/// <see cref="string.Normalize()"/>: that needs the culture data of the platform and leaves the text as it is under
/// invariant globalization. It knows only what <see cref="AnselDecoder"/> can give it, whatever the platform.
/// </summary>
internal static class AnselComposition
{
    private const char Horn = '\u031B';
    private const int HornClass = 216;

    // For each mark, every letter that composes with it and the character they compose to, in pairs. A letter can itself
    // be composed: e with circumflex takes an acute. The horn is no ANSEL mark: it is part of four ANSEL letters.
    private static readonly (char Mark, string Pairs)[] Table =
    [
        ('\u0300', "AÀ EÈ IÌ NǸ OÒ UÙ WẀ YỲ aà eè iì nǹ oò uù wẁ yỳ ÂẦ ÊỀ ÔỒ ÜǛ âầ êề ôồ üǜ ĂẰ ăằ ĒḔ ēḕ ŌṐ ōṑ ƠỜ ơờ ƯỪ ưừ"), // grave
        ('\u0301', "AÁ CĆ EÉ GǴ IÍ KḰ LĹ MḾ NŃ OÓ PṔ RŔ SŚ UÚ WẂ YÝ ZŹ aá cć eé gǵ ií kḱ lĺ mḿ nń oó pṕ rŕ sś uú wẃ yý zź ÂẤ ÅǺ ÆǼ ÇḈ ÊẾ ÏḮ ÔỐ ÕṌ ØǾ ÜǗ âấ åǻ æǽ çḉ êế ïḯ ôố õṍ øǿ üǘ ĂẮ ăắ ĒḖ ēḗ ŌṒ ōṓ ŨṸ ũṹ ƠỚ ơớ ƯỨ ưứ"), // acute
        ('\u0302', "AÂ CĈ EÊ GĜ HĤ IÎ JĴ OÔ SŜ UÛ WŴ YŶ ZẐ aâ cĉ eê gĝ hĥ iî jĵ oô sŝ uû wŵ yŷ zẑ ẠẬ ạậ ẸỆ ẹệ ỌỘ ọộ"), // circumflex
        ('\u0303', "AÃ EẼ IĨ NÑ OÕ UŨ VṼ YỸ aã eẽ iĩ nñ oõ uũ vṽ yỹ ÂẪ ÊỄ ÔỖ âẫ êễ ôỗ ĂẴ ăẵ ƠỠ ơỡ ƯỮ ưữ"), // tilde
        ('\u0304', "AĀ EĒ GḠ IĪ OŌ UŪ YȲ aā eē gḡ iī oō uū yȳ ÄǞ ÆǢ ÕȬ ÖȪ ÜǕ äǟ æǣ õȭ öȫ üǖ ǪǬ ǫǭ ȦǠ ȧǡ ȮȰ ȯȱ ḶḸ ḷḹ ṚṜ ṛṝ"), // macron
        ('\u0306', "AĂ EĔ GĞ IĬ OŎ UŬ aă eĕ gğ iĭ oŏ uŭ ȨḜ ȩḝ ẠẶ ạặ"), // breve
        ('\u0307', "AȦ BḂ CĊ DḊ EĖ FḞ GĠ HḢ Iİ MṀ NṄ OȮ PṖ RṘ SṠ TṪ WẆ XẊ YẎ ZŻ aȧ bḃ cċ dḋ eė fḟ gġ hḣ mṁ nṅ oȯ pṗ rṙ sṡ tṫ wẇ xẋ yẏ zż ŚṤ śṥ ŠṦ šṧ ṢṨ ṣṩ"), // dot above
        ('\u0308', "AÄ EË HḦ IÏ OÖ UÜ WẄ XẌ YŸ aä eë hḧ iï oö tẗ uü wẅ xẍ yÿ ÕṎ õṏ ŪṺ ūṻ"), // diaeresis
        ('\u0309', "AẢ EẺ IỈ OỎ UỦ YỶ aả eẻ iỉ oỏ uủ yỷ ÂẨ ÊỂ ÔỔ âẩ êể ôổ ĂẲ ăẳ ƠỞ ơở ƯỬ ưử"), // hook above
        ('\u030A', "AÅ UŮ aå uů wẘ yẙ"), // circle above
        ('\u030B', "OŐ UŰ oő uű"), // double acute
        ('\u030C', "AǍ CČ DĎ EĚ GǦ HȞ IǏ KǨ LĽ NŇ OǑ RŘ SŠ TŤ UǓ ZŽ aǎ cč dď eě gǧ hȟ iǐ jǰ kǩ lľ nň oǒ rř sš tť uǔ zž ÜǙ üǚ"), // hacek
        ('\u031B', "OƠ UƯ oơ uư"), // horn
        ('\u0323', "AẠ BḄ DḌ EẸ HḤ IỊ KḲ LḶ MṂ NṆ OỌ RṚ SṢ TṬ UỤ VṾ WẈ YỴ ZẒ aạ bḅ dḍ eẹ hḥ iị kḳ lḷ mṃ nṇ oọ rṛ sṣ tṭ uụ vṿ wẉ yỵ zẓ ƠỢ ơợ ƯỰ ưự"), // dot below
        ('\u0324', "UṲ uṳ"), // double dot below
        ('\u0325', "AḀ aḁ"), // circle below
        ('\u0326', "SȘ TȚ sș tț"), // comma below
        ('\u0327', "CÇ DḐ EȨ GĢ HḨ KĶ LĻ NŅ RŖ SŞ TŢ cç dḑ eȩ gģ hḩ kķ lļ nņ rŗ sş tţ"), // cedilla
        ('\u0328', "AĄ EĘ IĮ OǪ UŲ aą eę iį oǫ uų"), // ogonek
        ('\u032E', "HḪ hḫ"), // half circle below
    ];

    // The combining classes of the ANSEL marks and the horn, in canonical order.
    private static readonly int[] Classes = [202, HornClass, 220, 230, 232];

    private static readonly FrozenDictionary<int, char> Composed = Index();

    /// <summary>
    /// Appends <paramref name="letter"/>, with the marks of <paramref name="before"/> and then <paramref name="after"/>
    /// (ANSEL bytes read as Latin-1), to <paramref name="target"/> in normalization form C: the marks in the order of
    /// their combining classes, each composed with the letter when the two have a character of their own and no mark of
    /// its class is left between them. The time is linear in the number of marks.
    /// </summary>
    public static void Append(StringBuilder target, char letter, ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        var (composed, horned) = letter switch
        {
            'Ơ' => ('O', true),
            'ơ' => ('o', true),
            'Ư' => ('U', true),
            'ư' => ('u', true),
            _ => (letter, false),
        };

        // The letter's place is known now, and the character there once its marks are read.
        var at = target.Length;
        target.Append(letter);
        foreach (var combiningClass in Classes)
        {
            var kept = false;
            if (horned && combiningClass == HornClass)
            {
                AppendMark(target, ref composed, Horn, ref kept);
            }

            AppendMarks(target, ref composed, before, combiningClass, ref kept);
            AppendMarks(target, ref composed, after, combiningClass, ref kept);
        }

        target[at] = composed;
    }

    /// <summary>Appends <paramref name="marks"/>, which follow no letter, to <paramref name="target"/> in the order of their combining classes.</summary>
    public static void AppendMarks(StringBuilder target, ReadOnlySpan<char> marks)
    {
        // Nothing composes with a mark.
        var none = '\0';
        foreach (var combiningClass in Classes)
        {
            var kept = true;
            AppendMarks(target, ref none, marks, combiningClass, ref kept);
        }
    }

    private static void AppendMarks(StringBuilder target, ref char letter, ReadOnlySpan<char> marks, int combiningClass, ref bool kept)
    {
        foreach (var latin1 in marks)
        {
            var mark = AnselDecoder.MarkOf(latin1);
            if (ClassOf(mark) == combiningClass)
            {
                AppendMark(target, ref letter, mark, ref kept);
            }
        }
    }

    // A kept mark keeps every later mark of its class from the letter.
    private static void AppendMark(StringBuilder target, ref char letter, char mark, ref bool kept)
    {
        if (!kept && Composed.TryGetValue(Key(letter, mark), out var composed))
        {
            letter = composed;
            return;
        }

        target.Append(mark);
        kept = true;
    }

    // The Unicode canonical combining class of each ANSEL mark: attached below, below, above right and, for the rest, above.
    private static int ClassOf(char mark) => mark switch
    {
        '\u0327' or '\u0328' => 202,
        '\u031C' or '\u0323' or '\u0324' or '\u0325' or '\u0326' or '\u032E' or '\u0332' or '\u0333' => 220,
        '\u0315' => 232,
        _ => 230,
    };

    private static int Key(char letter, char mark) => (letter << 16) | mark;

    private static FrozenDictionary<int, char> Index()
    {
        var composed = new Dictionary<int, char>();
        foreach (var (mark, pairs) in Table)
        {
            for (var i = 0; i < pairs.Length; i += 3)
            {
                composed.Add(Key(pairs[i], mark), pairs[i + 1]);
            }
        }

        return composed.ToFrozenDictionary();
    }
}
