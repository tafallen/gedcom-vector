using System.Diagnostics.CodeAnalysis;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of the enumerations and media formats (Ruling 12): <c>NAME.TYPE</c>, <c>PEDI</c>, <c>MEDI</c> and
/// the 5.5.1 <c>FORM.TYPE</c>, <c>RESN</c>, the event <c>ROLE</c> and the file <c>FORM</c>. A value already in the
/// target's spelling is not reported. Converting to 7.0, text that is no known word becomes the <c>PHRASE</c> of
/// <c>OTHER</c> where 7.0 has them (of <c>EVEN</c>, any event, for the cited event), and elsewhere the structure is kept
/// as an extension (<see cref="ConversionScope.KeepAsExtension"/>). An extension value (<c>_</c> and capital letters,
/// digits or <c>_</c>), which 7.0 allows in every enumeration, stays. A value converted to 5.5.1 that is no known word is left as
/// written (the mapper raises its own diagnostic).
/// </summary>
internal static class EnumRows
{
    private const string Other = "OTHER";
    private const string AnyEvent = "EVEN";

    /// <summary>The tag of a restriction that the target version cannot hold as a <c>RESN</c>.</summary>
    public const string KeptRestriction = "_RESN";

    /// <summary>5.5.1 <c>NAME.TYPE</c> to 7.0: a known word in upper case, any other text as <c>OTHER</c> with a <c>PHRASE</c>.</summary>
    public static void NameTypeTo70(ConversionScope scope, GedcomStructure node)
    {
        if (string.IsNullOrEmpty(node.Value))
        {
            return;
        }

        if (EnumSpellingTable.Find(EnumSpellingTable.NameTypes, node.Value) is { } word)
        {
            Rewrite(scope, node, word.ToUpperInvariant());
            return;
        }

        if (EnumSpellingTable.Find(EnumSpellingTable.NameTypes70Only, node.Value) is { } only)
        {
            Rewrite(scope, node, only.ToUpperInvariant());
            return;
        }

        ToPhrase(node, Other);
        scope.Report(GedcomDiagnosticCode.PhraseMerged, ConversionAction.Transformed);
    }

    /// <summary>
    /// 7.0 <c>NAME.TYPE</c> to 5.5.1: a word in lower case; <c>OTHER</c> with a <c>PHRASE</c> becomes the phrase text (5.5.1
    /// accepts free text), <c>OTHER</c> alone stays <c>OTHER</c>.
    /// </summary>
    public static void NameTypeTo551(ConversionScope scope, GedcomStructure node)
    {
        if (string.Equals(node.Value, Other, StringComparison.OrdinalIgnoreCase))
        {
            // A PHRASE with substructures stays, for the loss sweep to report with them.
            var phrase = node.Children.Find(static c => c.Tag == "PHRASE" && c.ChildCount == 0);
            if (!string.IsNullOrEmpty(phrase?.Value))
            {
                node.Value = phrase.Value;
                node.Children.Remove(phrase);
                scope.Report(GedcomDiagnosticCode.PhraseMerged, ConversionAction.Transformed);
            }

            return;
        }

        var word = EnumSpellingTable.Find(EnumSpellingTable.NameTypes, node.Value) ?? EnumSpellingTable.Find(EnumSpellingTable.NameTypes70Only, node.Value);
        if (word is not null)
        {
            Rewrite(scope, node, word);
        }
    }

    /// <summary>5.5.1 <c>PEDI</c> to 7.0: the word in upper case, any other text as <c>OTHER</c> with a <c>PHRASE</c>.</summary>
    public static void PedigreeTo70(ConversionScope scope, GedcomStructure node) => ToWordOrPhrase<Pedigree>(scope, node, Other);

    /// <summary>7.0 <c>PEDI</c> to 5.5.1: the word in lower case; <c>OTHER</c> has no 5.5.1 form and is dropped.</summary>
    public static void PedigreeTo551(ConversionScope scope, GedcomStructure node) => ToLowerOrDropOther(scope, node, EnumSpellingTable.Pedigrees);

    /// <summary>5.5.1 <c>MEDI</c> to 7.0: the word in upper case, any other text as <c>OTHER</c> with a <c>PHRASE</c>.</summary>
    public static void MediumTo70(ConversionScope scope, GedcomStructure node) => ToWordOrPhrase<Medium>(scope, node, Other);

    /// <summary>5.5.1 citation <c>EVEN</c> to 7.0: the event's tag in upper case, any other text as <c>EVEN</c> with a <c>PHRASE</c>.</summary>
    public static void CitedEventTo70(ConversionScope scope, GedcomStructure node) => ToWordOrPhrase<EventAttributeType>(scope, node, AnyEvent);

    /// <summary>
    /// 5.5.1 <c>FORM.TYPE</c> to the 7.0 <c>FORM.MEDI</c>: renamed, the word in upper case, any other text as
    /// <c>OTHER</c> with a <c>PHRASE</c>. Beside a <c>MEDI</c>, of which 7.0 allows one, it is kept as <c>_TYPE</c>.
    /// </summary>
    public static void FormTypeTo70(ConversionScope scope, GedcomStructure node)
    {
        if (scope.HasSibling("MEDI"))
        {
            scope.KeepAsExtension(ConversionScope.OnlyOneAllowed);
            return;
        }

        var before = node.Value;
        node.Tag = "MEDI";
        if (Word<Medium>(before) is { } word)
        {
            node.Value = word;
        }
        else if (!IsEmptyOrExtension(before))
        {
            ToPhrase(node, Other);
            scope.Report(GedcomDiagnosticCode.PhraseMerged, ConversionAction.Transformed);
            return;
        }

        scope.Report(string.Equals(before, node.Value, StringComparison.Ordinal) ? GedcomDiagnosticCode.TagRenamed : GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
    }

    /// <summary>7.0 <c>MEDI</c> to 5.5.1: the word in lower case; <c>OTHER</c> has no 5.5.1 form and is dropped.</summary>
    public static void MediumTo551(ConversionScope scope, GedcomStructure node) => ToLowerOrDropOther(scope, node, EnumSpellingTable.Media);

    /// <summary>5.5.1 <c>SEX</c> to 7.0: the letter in upper case.</summary>
    public static void SexTo70(ConversionScope scope, GedcomStructure node) => ToWord<Sex>(scope, node);

    /// <summary>5.5.1 <c>FAMC.STAT</c> to 7.0: the word in upper case.</summary>
    public static void LinkStatusTo70(ConversionScope scope, GedcomStructure node) => ToWord<ChildLinkStatus>(scope, node);

    /// <summary>7.0 <c>FAMC.STAT</c> to 5.5.1: the word in lower case.</summary>
    public static void LinkStatusTo551(ConversionScope scope, GedcomStructure node)
    {
        if (Word<ChildLinkStatus>(node.Value) is { } word)
        {
            Rewrite(scope, node, word.ToLowerInvariant());
        }
    }

    /// <summary>5.5.1 <c>ADOP.FAMC.ADOP</c> to 7.0: the word in upper case.</summary>
    public static void AdopterTo70(ConversionScope scope, GedcomStructure node) => ToWord<AdoptingParent>(scope, node);

    /// <summary>5.5.1 ordinance <c>STAT</c> to 7.0: the word in upper case, <c>PRE-1970</c> as <c>PRE_1970</c> and <c>DNS/CAN</c> as <c>DNS_CAN</c>.</summary>
    public static void OrdinanceStatusTo70(ConversionScope scope, GedcomStructure node)
    {
        // Two words the model knows from 5.5 are in neither version's list.
        if (GedcomEnumTables.Get<OrdinanceStatus>().Parse(node.Value ?? "") is OrdinanceStatus.Cleared or OrdinanceStatus.Qualified)
        {
            scope.KeepAsExtension();
            return;
        }

        ToWord<OrdinanceStatus>(scope, node);
    }

    /// <summary>7.0 ordinance <c>STAT</c> to 5.5.1: <c>PRE_1970</c> as <c>PRE-1970</c> and <c>DNS_CAN</c> as <c>DNS/CAN</c>.</summary>
    public static void OrdinanceStatusTo551(ConversionScope scope, GedcomStructure node)
    {
        switch (GedcomEnumTables.Get<OrdinanceStatus>().Parse(node.Value ?? ""))
        {
            case OrdinanceStatus.Pre1970:
                Rewrite(scope, node, "PRE-1970");
                break;
            case OrdinanceStatus.DnsCan:
                Rewrite(scope, node, "DNS/CAN");
                break;
        }
    }

    /// <summary>5.5.1 citation <c>QUAY</c> to 7.0, the same four digits.</summary>
    public static void QualityTo70(ConversionScope scope, GedcomStructure node) => ToWord<DataQuality>(scope, node);

    /// <summary>5.5.1 <c>NCHI</c> and <c>NMR</c> to 7.0, whose payload is a whole number; any other text is kept as <c>_NCHI</c> or <c>_NMR</c>.</summary>
    public static void CountTo70(ConversionScope scope, GedcomStructure node)
    {
        var count = node.Value?.Trim();
        if (string.IsNullOrEmpty(count) || !count.All(char.IsAsciiDigit))
        {
            scope.KeepAsExtension();
            return;
        }

        Rewrite(scope, node, count);
    }

    /// <summary>
    /// 5.5.1 <c>RESN</c> to 7.0: each word in upper case. A list keeps its commas and spacing. Items that are no word of
    /// 7.0 are kept as a <c>_RESN</c> sibling (see <see cref="RestrictionParts70"/>), and a <c>RESN</c> of nothing else,
    /// or of nothing at all, becomes the <c>_RESN</c>.
    /// </summary>
    public static void RestrictionTo70(ConversionScope scope, GedcomStructure node) => ListTo70(scope, node, RestrictionParts70(node.Value ?? ""));

    /// <summary>
    /// 5.5.1 <c>SOUR.DATA.EVEN</c>, the list of the events a source records, to 7.0: as <see cref="RestrictionTo70"/>. The
    /// period and place of the list stay with the known items; the <c>_EVEN</c> sibling has the others only.
    /// </summary>
    public static void RecordedEventsTo70(ConversionScope scope, GedcomStructure node) => ListTo70(scope, node, ListParts70(node.Value ?? "", Word<EventAttributeType>));

    /// <summary>
    /// Splits a <c>RESN</c> payload into the items 7.0 allows, in 7.0 spelling, and the others as written; either part is
    /// null when it has none. Empty items are left out, unless the payload has no other: then it is the second part whole.
    /// </summary>
    public static (string? Known, string? Unknown) RestrictionParts70(string value) =>
        ListParts70(value, static item => EnumSpellingTable.Find(EnumSpellingTable.Restrictions, item)?.ToUpperInvariant());

    private static void ListTo70(ConversionScope scope, GedcomStructure node, (string? Known, string? Unknown) parts)
    {
        if (parts.Known is null)
        {
            scope.KeepAsExtension();
            return;
        }

        Rewrite(scope, node, parts.Known);
        if (parts.Unknown is not null)
        {
            scope.InsertAfter(new GedcomStructure { Tag = "_" + node.Tag, Value = parts.Unknown });
            scope.Report(GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension);
        }
    }

    // As RestrictionParts70, for the words that find gives the 7.0 spelling of (null for any other text). A list with
    // nothing to take out keeps its commas and spacing.
    private static (string? Known, string? Unknown) ListParts70(string value, Func<string, string?> find)
    {
        var items = value.Split(',');
        var known = new List<string>(items.Length);
        var unknown = new List<string>();
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i].Trim();
            if (item.Length == 0)
            {
                continue;
            }

            if ((IsEmptyOrExtension(item) ? item : find(item)) is { } word)
            {
                known.Add(word);
                items[i] = items[i].Replace(item, word, StringComparison.Ordinal);
            }
            else
            {
                unknown.Add(item);
            }
        }

        if (known.Count == items.Length)
        {
            return (string.Join(',', items), null);
        }

        if (known.Count == 0 && unknown.Count == 0)
        {
            return (null, value);
        }

        return (known.Count == 0 ? null : string.Join(", ", known), unknown.Count == 0 ? null : string.Join(", ", unknown));
    }

    /// <summary>
    /// 7.0 <c>RESN</c> to 5.5.1, which holds one word: the strongest of the list in lower case (<c>confidential</c>, then
    /// <c>privacy</c>, then <c>locked</c>), wherever it is; with no known word, the first item as written. The other items
    /// are never dropped, so that no restriction is lost unseen: whatever the <see cref="DowngradeStrategy"/> they are kept
    /// as a <c>_RESN</c> sibling, reported with <see cref="GedcomDiagnosticCode.KeptAsExtension"/>, and where 5.5.1 has no
    /// <c>RESN</c> (a multimedia record, the family's <c>NCHI</c>) the structure is kept whole as <c>_RESN</c> likewise.
    /// Empty items are ignored, wherever they are, so <c>,PRIVACY</c> keeps its restriction. A payload with no item
    /// (only commas and spaces) is handled as a structure 5.5.1 cannot hold, with
    /// <see cref="GedcomDiagnosticCode.ValueNotConvertible"/>.
    /// </summary>
    public static void RestrictionTo551(ConversionScope scope, GedcomStructure node)
    {
        if (string.IsNullOrEmpty(node.Value))
        {
            return;
        }

        var items = node.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (items.Length == 0)
        {
            scope.Lose(node, GedcomDiagnosticCode.ValueNotConvertible);
            return;
        }

        if (!MappingRegistry.Covers(scope.ParentTypeId, "RESN", GedcomVersions.V551, out _))
        {
            scope.Report(GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension);
            node.Tag = KeptRestriction;
            return;
        }

        var (at, word) = Strongest(items);
        if (items.Length == 1)
        {
            // An unknown word is left as written, unless there are commas to take away.
            if (word is not null || node.Value.Contains(',', StringComparison.Ordinal))
            {
                Rewrite(scope, node, word ?? items[0]);
            }

            return;
        }

        // An item that keeps its spelling is not reported as rewritten: the entry for the others says what changed.
        node.Value = items[at];
        if (word is not null)
        {
            Rewrite(scope, node, word);
        }

        scope.InsertAfter(new GedcomStructure { Tag = KeptRestriction, Value = string.Join(",", items.Where((_, i) => i != at)) });
        scope.Report(GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension);
    }

    // The index of the item with the strongest known word, and that word; the first item and null when none is known.
    private static (int Index, string? Word) Strongest(string[] items)
    {
        foreach (var word in EnumSpellingTable.Restrictions)
        {
            var at = Array.FindIndex(items, item => string.Equals(item, word, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
            {
                return (at, word);
            }
        }

        return (0, null);
    }

    /// <summary>
    /// 5.5.1 citation <c>EVEN.ROLE</c> to 7.0: a known word in upper case, <c>(text)</c> as <c>OTHER</c> with the text as
    /// its <c>PHRASE</c>, and so any other text.
    /// </summary>
    public static void EventRoleTo70(ConversionScope scope, GedcomStructure node)
    {
        var value = node.Value;
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        if (value.Length >= 2 && value[0] == '(' && value[^1] == ')')
        {
            var text = value[1..^1].Trim();
            if (EnumSpellingTable.Find(EnumSpellingTable.EventRoles70Only, text) is { } only)
            {
                Rewrite(scope, node, only);
                return;
            }

            node.Value = Other;
            if (text.Length > 0)
            {
                DateRows.AddPhrase(node, text);
            }

            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
            return;
        }

        ToWordOrPhrase<AssociationRole>(scope, node, Other);
    }

    /// <summary>
    /// 7.0 citation <c>EVEN.ROLE</c> to 5.5.1, whose free text is <c>(text)</c>: <c>OTHER</c> becomes its <c>PHRASE</c> in
    /// parentheses (<c>(OTHER)</c> without one), and a 7.0 word 5.5.1 lacks is written in parentheses.
    /// </summary>
    public static void EventRoleTo551(ConversionScope scope, GedcomStructure node)
    {
        if (string.Equals(node.Value, Other, StringComparison.OrdinalIgnoreCase))
        {
            var phrase = node.Children.Find(static c => c.Tag == "PHRASE" && c.ChildCount == 0);
            node.Value = "(" + (string.IsNullOrEmpty(phrase?.Value) ? Other : phrase.Value) + ")";
            if (phrase is not null)
            {
                node.Children.Remove(phrase);
            }

            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }
        else if (EnumSpellingTable.Find(EnumSpellingTable.EventRoles70Only, node.Value) is { } word)
        {
            node.Value = "(" + word.ToUpperInvariant() + ")";
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }
        else if (EnumSpellingTable.Find(EnumSpellingTable.EventRoles, node.Value) is { } known)
        {
            Rewrite(scope, node, known);
        }
    }

    /// <summary>5.5.1 file <c>FORM</c> word to its 7.0 media type, for a <c>FILE.TRAN</c> in a 5.5.1 file too.</summary>
    public static void FormTo70(ConversionScope scope, GedcomStructure node)
    {
        if (scope.ParentTypeId is "FILE" or "FILE-TRAN" && MediaTypeTable.To70(node.Value) is { } type)
        {
            Rewrite(scope, node, type);
        }
    }

    /// <summary>7.0 file <c>FORM</c> media type to its 5.5.1 word.</summary>
    public static void FormTo551(ConversionScope scope, GedcomStructure node)
    {
        if (scope.ParentTypeId == "FILE" && MediaTypeTable.To551(node.Value) is { } word)
        {
            Rewrite(scope, node, word);
        }
    }

    // The 7.0 word of the value, in any case. Any other value, or none, has no 7.0 form: the structure becomes an extension.
    private static void ToWord<TEnum>(ConversionScope scope, GedcomStructure node)
        where TEnum : struct, Enum
    {
        if (Word<TEnum>(node.Value) is { } word)
        {
            Rewrite(scope, node, word);
        }
        else if (string.IsNullOrEmpty(node.Value) || !IsEmptyOrExtension(node.Value))
        {
            scope.KeepAsExtension();
        }
    }

    // The 7.0 word of the value, in any case, or the fallback word with the value as its PHRASE.
    private static void ToWordOrPhrase<TEnum>(ConversionScope scope, GedcomStructure node, string fallback)
        where TEnum : struct, Enum
    {
        if (IsEmptyOrExtension(node.Value))
        {
            return;
        }

        if (Word<TEnum>(node.Value) is { } word)
        {
            Rewrite(scope, node, word);
            return;
        }

        ToPhrase(node, fallback);
        scope.Report(GedcomDiagnosticCode.PhraseMerged, ConversionAction.Transformed);
    }

    private static void ToPhrase(GedcomStructure node, string word)
    {
        DateRows.AddPhrase(node, node.Value ?? "");
        node.Value = word;
    }

    // The 7.0 spelling of a word of the enumeration, or null.
    private static string? Word<TEnum>(string? value)
        where TEnum : struct, Enum
    {
        var table = GedcomEnumTables.Get<TEnum>();
        return value is not null && table.Parse(value) is { } known ? table.Format(known) : null;
    }

    // Nothing to convert: no value, or an extension value, which 7.0 allows in every enumeration (type-Enum: extTag).
    private static bool IsEmptyOrExtension([NotNullWhen(false)] string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        return value.Length > 1 && value[0] == '_' && value.All(static c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');
    }

    private static void ToLowerOrDropOther(ConversionScope scope, GedcomStructure node, string[] words)
    {
        if (string.Equals(node.Value, Other, StringComparison.OrdinalIgnoreCase))
        {
            scope.Lose(node, GedcomDiagnosticCode.ValueNotConvertible);
        }
        else if (EnumSpellingTable.Find(words, node.Value) is { } word)
        {
            Rewrite(scope, node, word);
        }
    }

    private static void Rewrite(ConversionScope scope, GedcomStructure node, string value)
    {
        if (!string.Equals(node.Value, value, StringComparison.Ordinal))
        {
            node.Value = value;
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }
    }
}
