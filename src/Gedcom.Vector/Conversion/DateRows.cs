using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of dates, times and ages (Rulings 10 and 11). A payload is rewritten only when it is not valid in
/// the target version; a 7.0 <c>PHRASE</c> going to 5.5.1 is merged into the payload or dropped. The payload is parsed
/// as the mapper parses it for the source version (a <c>PHRASE</c> counts only where the source's rules give the type
/// one), and written by <see cref="DateConversion"/>. A <c>PHRASE</c> with substructures is never consumed: the loss
/// sweep reports it with them.
/// </summary>
internal static class DateRows
{
    private const string Phrase = "PHRASE";

    /// <summary>
    /// Every type id whose rule reads a date payload (<c>DATE</c> and the 7.0 <c>SDATE</c>), from the registry: the rules
    /// whose type id the date map serves, as <c>CommonMaps.MapDate</c> requires.
    /// </summary>
    public static string[] DateTypeIds()
    {
        var typeIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var map in MappingRegistry.Maps)
        {
            foreach (var rule in map.Rules)
            {
                if (MappingRegistry.TryGetMap(rule.TypeId, out var target) && ReferenceEquals(target, CommonMaps.DatePartsMap))
                {
                    typeIds.Add(rule.TypeId);
                }
            }
        }

        return [.. typeIds];
    }

    /// <summary>Every type id whose rule reads a <c>TIME</c> payload, from the registry.</summary>
    public static string[] TimeTypeIds() => TypeIdsWithTag("TIME");

    /// <summary>Every type id whose rule reads an <c>AGE</c> payload (event and spouse ages), from the registry.</summary>
    public static string[] AgeTypeIds() => TypeIdsWithTag("AGE");

    /// <summary>
    /// A 5.5.1 date to 7.0. Text moved to a <c>PHRASE</c> is merged into any <c>PHRASE</c> the date already has
    /// (<c>existing; new</c>); other substructures stay in place. Where the 7.0 type has no <c>PHRASE</c> (an exact date),
    /// a rewritten date keeps its payload and the text is reported dropped, and a date with nothing but text is kept as
    /// <c>_DATE</c>, since 5.5.1 does not allow it either.
    /// </summary>
    public static void DateTo70(ConversionScope scope, GedcomStructure node)
    {
        var date = new GedcomDate(node.Value ?? "");
        if (date.IsValidIn(GedcomSpecVersion.Gedcom70))
        {
            return;
        }

        var (value, phrase, _) = DateConversion.ToVersion(date, GedcomSpecVersion.Gedcom70);
        if (phrase is not null && !HasPhrase(scope.TypeId, GedcomVersions.V70))
        {
            if (value.Length == 0)
            {
                scope.KeepAsExtension();
                return;
            }

            // The text has no PHRASE to go to: lost, or kept as _PHRASE by the strategy.
            node.Value = value;
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
            var lost = new GedcomStructure { Tag = Phrase, Value = phrase };
            node.Children.Add(lost);
            scope.Lose(lost, GedcomDiagnosticCode.ValueNotConvertible);
            return;
        }

        node.Value = value;
        if (phrase is not null)
        {
            AddPhrase(node, phrase);
        }

        scope.Report(DateConversion.MergesPhrase(date, GedcomSpecVersion.Gedcom70) ? GedcomDiagnosticCode.PhraseMerged : GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
    }

    /// <summary>
    /// A 7.0 date to 5.5.1: its <c>PHRASE</c> merged into <c>INT date (phrase)</c> or <c>(phrase)</c>, or dropped and
    /// reported at the <c>PHRASE</c>; the payload rewritten when 5.5.1 cannot hold it. Where the date must be exact (the
    /// 7.0 type has no <c>PHRASE</c>), <c>(phrase)</c> is not allowed in 5.5.1 either, so a date with nothing but text,
    /// or that 5.5.1 has no form for (<c>5 MAR 44 BCE</c>), is kept as <c>_DATE</c>, as <see cref="DateTo70"/> keeps it.
    /// </summary>
    public static void DateTo551(ConversionScope scope, GedcomStructure node)
    {
        var phraseNode = ConsumablePhrase(scope, node);
        var date = new GedcomDate(node.Value ?? "") { Phrase = phraseNode is null ? null : phraseNode.Value ?? "" };
        if (phraseNode is null && date.Kind != GedcomDateKind.PhraseOnly && date.IsValidIn(GedcomSpecVersion.Gedcom551))
        {
            return;
        }

        var (value, _, lossy) = DateConversion.ToVersion(date, GedcomSpecVersion.Gedcom551);
        if (new GedcomDate(value).Kind == GedcomDateKind.PhraseOnly && !HasPhrase(scope.TypeId, GedcomVersions.V70))
        {
            scope.KeepAsExtension();
            return;
        }

        var changed = !string.Equals(value, node.Value ?? "", StringComparison.Ordinal);
        node.Value = value;
        if (phraseNode is null)
        {
            if (changed)
            {
                scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
            }

            return;
        }

        if (!lossy)
        {
            node.Children.Remove(phraseNode);
            scope.Report(GedcomDiagnosticCode.PhraseMerged, ConversionAction.Transformed);
            return;
        }

        if (changed)
        {
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }

        scope.Lose(phraseNode, GedcomDiagnosticCode.ValueNotConvertible);
    }

    /// <summary>
    /// A time to the target's form (for 5.5.1 without its UTC <c>Z</c>). One that is no time is left as written in 5.5.1,
    /// and kept as <c>_TIME</c> in 7.0, which allows no other text there (<see cref="ConversionScope.KeepAsExtension"/>).
    /// </summary>
    public static void TimeToTarget(ConversionScope scope, GedcomStructure node)
    {
        var time = new GedcomTime(node.Value ?? "");
        if (time.IsValidIn(scope.Target))
        {
            return;
        }

        if (scope.Target == GedcomSpecVersion.Gedcom70 && !time.IsParsed)
        {
            scope.KeepAsExtension();
            return;
        }

        var (value, _, _) = DateConversion.ToVersion(time, scope.Target);
        if (!string.Equals(value, node.Value ?? "", StringComparison.Ordinal))
        {
            node.Value = value;
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }
    }

    /// <summary>A 5.5.1 age to 7.0: keywords with their <c>PHRASE</c>, a bound with its space.</summary>
    public static void AgeTo70(ConversionScope scope, GedcomStructure node)
    {
        var age = new GedcomAge(node.Value ?? "");
        if (age.IsValidIn(GedcomSpecVersion.Gedcom70))
        {
            return;
        }

        var (value, phrase, _) = DateConversion.ToVersion(age, GedcomSpecVersion.Gedcom70);
        if (string.Equals(value, node.Value ?? "", StringComparison.Ordinal) && phrase is null)
        {
            return;
        }

        node.Value = value;
        if (phrase is not null)
        {
            AddPhrase(node, phrase);
        }

        scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
    }

    /// <summary>
    /// A 7.0 age to 5.5.1: weeks as days, the <c>PHRASE</c> dropped and reported at it. An empty age with nothing but a
    /// <c>PHRASE</c> has no 5.5.1 form: it is removed and reported (a spouse it leaves bare goes with it, see
    /// <see cref="SpouseAgeTo551"/>).
    /// </summary>
    public static void AgeTo551(ConversionScope scope, GedcomStructure node)
    {
        var phraseNode = ConsumablePhrase(scope, node);
        var age = new GedcomAge(node.Value ?? "") { Phrase = phraseNode is null ? null : phraseNode.Value ?? "" };
        if (phraseNode is null && age.IsValidIn(GedcomSpecVersion.Gedcom551))
        {
            return;
        }

        if (IsBareEmptyAge(node))
        {
            scope.Lose(node, GedcomDiagnosticCode.ValueNotConvertible);
            return;
        }

        var (value, _, _) = DateConversion.ToVersion(age, GedcomSpecVersion.Gedcom551);
        if (age.Kind != GedcomAgeKind.Empty && !string.Equals(value, node.Value ?? "", StringComparison.Ordinal))
        {
            node.Value = value;
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }

        if (phraseNode is not null)
        {
            scope.Lose(phraseNode, GedcomDiagnosticCode.ValueNotConvertible);
        }
    }

    /// <summary>
    /// A 7.0 event <c>HUSB</c> or <c>WIFE</c> to 5.5.1, before its age: when its only substructure is an empty age with
    /// nothing but a <c>PHRASE</c>, the age is reported dropped and the spouse removed with it, since 5.5.1 has no spouse
    /// of an event without an age. Under <see cref="DowngradeStrategy.ReportAndKeepAsExtension"/> the whole spouse is
    /// kept as <c>_HUSB</c> or <c>_WIFE</c> with its age, reported at the spouse.
    /// </summary>
    public static void SpouseAgeTo551(ConversionScope scope, GedcomStructure node)
    {
        if (!string.IsNullOrEmpty(node.Value) || node.ChildCount != 1 || node.Children[0] is not { Tag: "AGE" } age || !IsBareEmptyAge(age))
        {
            return;
        }

        if (scope.Strategy == DowngradeStrategy.ReportAndKeepAsExtension)
        {
            scope.Lose(node, GedcomDiagnosticCode.ValueNotConvertible);
            return;
        }

        scope.ReportChild(age, GedcomDiagnosticCode.ValueNotConvertible, ConversionAction.Dropped);
        scope.Remove();
    }

    // An AGE with no payload and at most a PHRASE without substructures.
    private static bool IsBareEmptyAge(GedcomStructure age) =>
        new GedcomAge(age.Value ?? "").Kind == GedcomAgeKind.Empty
        && (age.ChildCount == 0 || (age.ChildCount == 1 && age.Children[0] is { Tag: Phrase, ChildCount: 0 }));

    // The source's PHRASE of the structure, when the source rules give its type one and it has no substructures.
    private static GedcomStructure? ConsumablePhrase(ConversionScope scope, GedcomStructure node)
    {
        var versions = scope.Source == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        if (node.ChildCount == 0 || !HasPhrase(scope.TypeId, versions))
        {
            return null;
        }

        var phrase = node.Children.Find(static c => c.Tag == Phrase);
        return phrase is { ChildCount: 0 } ? phrase : null;
    }

    private static bool HasPhrase(string typeId, GedcomVersions versions) => MappingRegistry.Covers(typeId, Phrase, versions, out _);

    // Adds the phrase, merged into a PHRASE the structure already has, after its other substructures.
    internal static void AddPhrase(GedcomStructure node, string phrase)
    {
        var existing = node.ChildCount == 0 ? null : node.Children.Find(static c => c.Tag == Phrase);
        if (existing is null)
        {
            node.Children.Add(new GedcomStructure { Tag = Phrase, Value = phrase });
        }
        else
        {
            existing.Value = string.IsNullOrEmpty(existing.Value) ? phrase : existing.Value + "; " + phrase;
        }
    }

    private static string[] TypeIdsWithTag(string tag)
    {
        var typeIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var map in MappingRegistry.Maps)
        {
            foreach (var rule in map.Rules)
            {
                if (rule.Tag == tag)
                {
                    typeIds.Add(rule.TypeId);
                }
            }
        }

        return [.. typeIds];
    }
}
