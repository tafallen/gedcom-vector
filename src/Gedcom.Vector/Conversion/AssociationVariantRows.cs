using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of associations and of name and place variants. The 5.5.1 <c>ASSO.RELA</c> free text becomes
/// the 7.0 <c>ROLE OTHER</c> with a <c>PHRASE</c>, and back (Ruling 12). The 5.5.1 <c>ROMN</c> and <c>FONE</c> become
/// the 7.0 <c>TRAN</c> with a <c>LANG</c>, and back (Ruling 13); the 5.5.1 <c>TYPE</c> text is lost.
/// </summary>
internal static class AssociationVariantRows
{
    private const string Other = "OTHER";
    private const string Latin = "und-Latn";
    private const string Undetermined = "und";

    /// <summary>
    /// 5.5.1 <c>ASSO.RELA</c> to 7.0 <c>ROLE OTHER</c> with the text as its <c>PHRASE</c>. An extension value, which 7.0
    /// allows in every enumeration, stays.
    /// </summary>
    public static void RelaToRole(ConversionScope scope, GedcomStructure node)
    {
        var text = node.Value;
        node.Tag = "ROLE";
        if (string.IsNullOrEmpty(text))
        {
            node.Value = Other;
        }
        else if (!EnumRows.IsEmptyOrExtension(text))
        {
            node.Value = Other;
            DateRows.AddPhrase(node, text);
        }

        scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
    }

    /// <summary>
    /// 7.0 <c>ASSO.ROLE</c> to 5.5.1 <c>RELA</c>, which is free text: the enumeration word as written, except
    /// <c>OTHER</c>, which becomes its <c>PHRASE</c> (or <c>OTHER</c> without one). A <c>PHRASE</c> under any other
    /// role is dropped and reported with <see cref="GedcomDiagnosticCode.ValueNotConvertible"/>. A <c>ROLE</c> of any
    /// other parent is not touched; a citation event's <c>ROLE</c> goes to <see cref="EnumRows.EventRoleTo551"/>.
    /// </summary>
    public static void RoleToRela(ConversionScope scope, GedcomStructure node)
    {
        if (scope.Parent?.Tag == "EVEN")
        {
            EnumRows.EventRoleTo551(scope, node);
            return;
        }

        if (scope.Parent?.Tag != "ASSO")
        {
            return;
        }

        var phrase = node.Children.Find(static c => c.Tag == "PHRASE");
        if (string.Equals(node.Value, Other, StringComparison.OrdinalIgnoreCase))
        {
            // A PHRASE with substructures stays, for the loss sweep to report with them.
            if (phrase is not null && phrase.ChildCount > 0)
            {
                phrase = null;
            }

            node.Value = string.IsNullOrEmpty(phrase?.Value) ? Other : phrase.Value;
            if (phrase is not null)
            {
                node.Children.Remove(phrase);
            }
        }
        else if (phrase is not null)
        {
            scope.Lose(phrase, GedcomDiagnosticCode.ValueNotConvertible);
        }

        node.Tag = "RELA";
        scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
    }

    /// <summary>5.5.1 <c>ROMN</c> to 7.0 <c>TRAN</c> with <c>LANG und-Latn</c>.</summary>
    public static void RomnToTran(ConversionScope scope, GedcomStructure node) => ToTran(scope, node, static _ => Latin);

    /// <summary>5.5.1 <c>FONE</c> to 7.0 <c>TRAN</c>: <c>kana</c> is <c>ja-Kana</c>, <c>hangul</c> <c>ko-Hang</c>, any other <c>und</c>.</summary>
    public static void FoneToTran(ConversionScope scope, GedcomStructure node) => ToTran(scope, node, static method =>
    {
        if (string.Equals(method, "kana", StringComparison.OrdinalIgnoreCase))
        {
            return "ja-Kana";
        }

        return string.Equals(method, "hangul", StringComparison.OrdinalIgnoreCase) ? "ko-Hang" : Undetermined;
    });

    /// <summary>
    /// 7.0 <c>TRAN</c> to 5.5.1: <c>ROMN</c> when its <c>LANG</c> has the script subtag <c>Latn</c>, else <c>FONE</c>,
    /// with <c>TYPE</c> set to the <c>LANG</c> value. With no <c>LANG</c> it is a <c>FONE</c> with no <c>TYPE</c>.
    /// </summary>
    public static void TranTo551(ConversionScope scope, GedcomStructure node)
    {
        var lang = node.Children.Find(static c => c.Tag == "LANG");
        var language = lang?.Value;
        node.Tag = language is not null && HasLatinScript(language) ? "ROMN" : "FONE";
        if (lang is not null)
        {
            if (string.IsNullOrEmpty(language) && lang.ChildCount == 0)
            {
                node.Children.Remove(lang);
            }
            else
            {
                lang.Tag = "TYPE";
            }
        }

        scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
    }

    private static void ToTran(ConversionScope scope, GedcomStructure node, Func<string?, string> languageOf)
    {
        var type = node.Children.Find(static c => c.Tag == "TYPE");
        var language = languageOf(type?.Value);
        node.Tag = "TRAN";
        var lang = new GedcomStructure { Tag = "LANG", Value = language };
        if (type is null)
        {
            node.Children.Insert(0, lang);
        }
        else
        {
            lang.Children.AddRange(type.Children);
            type.Children.Clear();
            node.Children[node.Children.IndexOf(type)] = lang;
        }

        scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);

        // kana and hangul move into LANG (FONE only); any other method text has no place in 7.0. Its substructures
        // already moved to LANG; the text alone is lost (or kept as _TYPE after the LANG, by the strategy).
        if (type is not null && language is not ("ja-Kana" or "ko-Hang"))
        {
            node.Children.Insert(node.Children.IndexOf(lang) + 1, type);
            scope.Lose(type, GedcomDiagnosticCode.ValueNotConvertible);
        }
    }

    private static bool HasLatinScript(string language)
    {
        var parts = language.Split('-');
        for (var i = 1; i < parts.Length; i++)
        {
            if (string.Equals(parts[i], "Latn", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
