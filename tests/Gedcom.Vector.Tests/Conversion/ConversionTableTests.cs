using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Xunit;
using static Gedcom.Vector.Tests.Conversion.ConversionTestHelper;

namespace Gedcom.Vector.Tests.Conversion;

public class ConversionTableTests
{
    /// <summary>One worked example per conversion row: input text, target, expected output text and report codes.</summary>
    internal sealed record ConversionCase(string RowId, string Input, GedcomSpecVersion Target, string Expected, GedcomDiagnosticCode[] Codes);

    private const string Head551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
    private const string Head70 = "0 HEAD\n1 GEDC\n2 VERS 7.0\n";
    private const string Out551 = "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n";
    private const string Submitter = "0 @U1@ SUBM\n1 NAME N\n";

    private static readonly ConversionCase[] Cases =
    [
        new(
            "header-version-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            []),
        new(
            "header-version-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),

        // HEAD.CHAR and its VERS are implied by 7.0 (UTF-8 only): removed with no entry.
        new(
            "head-char-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n2 VERS 1.0\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),

        // GEDC.FORM LINEAGE-LINKED is implied by 7.0: removed with no entry; another form is dropped and reported.
        new(
            "gedc-form-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM Lineage-Linked\n1 CHAR UTF-8\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            []),
        new(
            "gedc-form-70",
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM EVENT-LINKED\n1 CHAR UTF-8\n1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion]),

        // 5.5.1 requires GEDC.FORM: added when absent, with no entry.
        new(
            "gedc-form-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            []),

        new(
            "head-lang-70",
            Head551 + "1 SUBM @U1@\n1 LANG English\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n1 LANG en\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-70",
            Head551 + "1 SUBM @U1@\n1 LANG Klingon\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG en\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n1 LANG English\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG en-GB\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n1 LANG English\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "head-lang-551",
            Head70 + "1 SUBM @U1@\n1 LANG tlh\n" + Submitter + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.ValueNotConvertible]),

        new(
            "subm-lang-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "1 LANG German\n1 LANG Klingon\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "1 LANG de\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "subm-lang-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "1 LANG de-AT\n1 LANG tlh\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "1 LANG German\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),

        // Ruling 5: AFN, RFN and RIN become EXID with a TYPE naming them.
        new(
            "afn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 AFN 1234\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EXID 1234\n2 TYPE https://gedcom.io/terms/v7/AFN\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted]),
        new(
            "rfn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "1 RFN srv:1\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "1 EXID srv:1\n2 TYPE https://gedcom.io/terms/v7/RFN\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted]),
        new(
            "rfn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 RFN srv:2\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EXID srv:2\n2 TYPE https://gedcom.io/terms/v7/RFN\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted]),
        new(
            "rin-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @F1@ FAM\n1 RIN 77\n0 @S1@ SOUR\n1 RIN 78\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @F1@ FAM\n1 EXID 77\n2 TYPE https://gedcom.io/terms/v7/RIN\n0 @S1@ SOUR\n1 EXID 78\n2 TYPE https://gedcom.io/terms/v7/RIN\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted, GedcomDiagnosticCode.IdentifierConverted]),

        // The 5.5.1 submission record has no 7.0 form: its RIN goes with it, reported once by the sweep.
        new(
            "rin-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @N1@ SUBN\n1 RIN 5\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion]),

        // Ruling 4: an EXID naming AFN, RFN or RIN is that tag again where 5.5.1 has it; any other is _EXID.
        new(
            "exid-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EXID 1234\n2 TYPE https://gedcom.io/terms/v7/AFN\n1 EXID srv:2\n2 TYPE https://gedcom.io/terms/v7/RFN\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 AFN 1234\n1 RFN srv:2\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted, GedcomDiagnosticCode.IdentifierConverted]),
        new(
            "exid-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @F1@ FAM\n1 EXID 77\n2 TYPE https://gedcom.io/terms/v7/RIN\n1 EXID 1234\n2 TYPE https://gedcom.io/terms/v7/AFN\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @F1@ FAM\n1 RIN 77\n1 _EXID 1234\n2 TYPE https://gedcom.io/terms/v7/AFN\n0 TRLR\n",
            [GedcomDiagnosticCode.IdentifierConverted, GedcomDiagnosticCode.KeptAsExtension]),
        new(
            "exid-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EXID abc\n2 TYPE https://example.com/t\n1 EXID def\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 _EXID abc\n2 TYPE https://example.com/t\n1 _EXID def\n0 TRLR\n",
            [GedcomDiagnosticCode.KeptAsExtension, GedcomDiagnosticCode.KeptAsExtension]),

        new(
            "uid-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 UID 11111111-2222-3333-4444-555555555555\n1 BIRT\n2 UID 99999999-2222-3333-4444-555555555555\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 _UID 11111111-2222-3333-4444-555555555555\n1 BIRT\n2 _UID 99999999-2222-3333-4444-555555555555\n0 TRLR\n",
            [GedcomDiagnosticCode.KeptAsExtension, GedcomDiagnosticCode.KeptAsExtension]),

        // Ruling 9: 5.5.1 requires a submitter.
        new(
            "subm-missing-551",
            Head70 + "0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n0 @U1@ SUBM\n1 NAME Unknown\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),
        new(
            "subm-missing-551",
            Head70 + "0 @U1@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U2@\n1 CHAR UTF-8\n0 @U1@ INDI\n0 @U2@ SUBM\n1 NAME Unknown\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),

        // Ruling 15: the 5.5.1 NOTE record and pointer are the 7.0 SNOTE record and pointer, and back. Inline notes stay.
        new(
            "record-note-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @N1@ NOTE First line\n1 CONT second line\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @N1@ SNOTE First line\n1 CONT second line\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),
        new(
            "record-snote-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @N1@ SNOTE First line\n1 CONT second line\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @N1@ NOTE First line\n1 CONT second line\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),
        new(
            "note-pointer-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NOTE @N1@\n1 NOTE inline\n0 @N1@ NOTE text\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SNOTE @N1@\n1 NOTE inline\n0 @N1@ SNOTE text\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed]),
        new(
            "snote-pointer-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SNOTE @N1@\n1 NOTE inline\n0 @N1@ SNOTE text\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NOTE @N1@\n1 NOTE inline\n0 @N1@ NOTE text\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed]),

        // The 5.5.1 header note is text only: a 7.0 header SNOTE is not renamed but lost, reported once by the sweep.
        new(
            "snote-pointer-551",
            Head70 + "1 SUBM @U1@\n1 SNOTE @N1@\n" + Submitter + "0 @N1@ SNOTE text\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @N1@ NOTE text\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.NotInTargetVersion]),

        // Ruling 6: an inline 5.5.1 citation becomes a SOUR record and a pointer; QUAY stays on the citation.
        new(
            "inline-sour-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR Parish register\n2 CONT page 2\n2 TEXT Baptism of Ann\n2 QUAY 2\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 QUAY 2\n0 @S1@ SOUR\n1 TITL Parish register\n2 CONT page 2\n1 TEXT Baptism of Ann\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),

        // Ruling 7: an embedded 5.5.1 OBJE becomes an OBJE record and a pointer; its TITL becomes the file's TITL.
        new(
            "embedded-obje-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n2 TITL Portrait\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE @O1@\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n2 TITL Portrait\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),

        // Associations: 5.5.1 RELA is free text, 7.0 ROLE OTHER with a PHRASE; an ASSO-level PHRASE is lost for 5.5.1.
        new(
            "rela-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA Godfather\n0 @I2@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 ROLE OTHER\n3 PHRASE Godfather\n0 @I2@ INDI\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),
        new(
            "role-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 ROLE GODP\n1 ASSO @I2@\n2 ROLE OTHER\n3 PHRASE Godfather\n1 ASSO @I2@\n2 ROLE OTHER\n1 ASSO @I2@\n2 ROLE FATH\n3 PHRASE Dad\n0 @I2@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA GODP\n1 ASSO @I2@\n2 RELA Godfather\n1 ASSO @I2@\n2 RELA OTHER\n1 ASSO @I2@\n2 RELA FATH\n0 @I2@ INDI\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.ValueNotConvertible, GedcomDiagnosticCode.TagRenamed]),
        new(
            "role-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 PHRASE Friend\n2 ROLE FRIEND\n0 @I2@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA FRIEND\n0 @I2@ INDI\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.NotInTargetVersion]),

        // Ruling 13: ROMN and FONE become TRAN with a LANG; the TYPE text is lost unless it is kana or hangul.
        new(
            "romn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 ROMN Nihon\n3 TYPE romaji\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 TRAN Nihon\n3 LANG und-Latn\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "romn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 ROMN Nihon\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 TRAN Nihon\n3 LANG und-Latn\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),
        new(
            "fone-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 FONE a\n3 TYPE kana\n2 FONE b\n3 TYPE Hangul\n2 FONE c\n3 TYPE pinyin\n2 FONE d\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 TRAN a\n3 LANG ja-Kana\n2 TRAN b\n3 LANG ko-Hang\n2 TRAN c\n3 LANG und\n2 TRAN d\n3 LANG und\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.ValueNotConvertible, GedcomDiagnosticCode.TagRenamed]),
        new(
            "plac-romn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Tokyo\n3 ROMN Toukyou\n4 TYPE romaji\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Tokyo\n3 TRAN Toukyou\n4 LANG und-Latn\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "plac-fone-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Seoul\n3 FONE x\n4 TYPE hangul\n3 FONE y\n4 TYPE other\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Seoul\n3 TRAN x\n4 LANG ko-Hang\n3 TRAN y\n4 LANG und\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "name-tran-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 TRAN a\n3 LANG ja-Latn\n2 TRAN b\n3 LANG ja-Kana\n2 TRAN c\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 ROMN a\n3 TYPE ja-Latn\n2 FONE b\n3 TYPE ja-Kana\n2 FONE c\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed]),
        new(
            "plac-tran-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Tokyo\n3 TRAN Toukyou\n4 LANG ja-Latn\n3 TRAN x\n4 LANG ja-Kana\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 PLAC Tokyo\n3 ROMN Toukyou\n4 TYPE ja-Latn\n3 FONE x\n4 TYPE ja-Kana\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.TagRenamed]),

        // Ruling 16: a 7.0 @VOID@ pointer is dropped with its subtree for 5.5.1, one entry per pointer.
        new(
            "void-pointer-551",
            Head70 + "1 SUBM @U1@\n" + Submitter
                + "0 @I1@ INDI\n1 FAMC @VOID@\n2 PHRASE x\n1 ASSO @VOID@\n2 ROLE FRIEND\n1 SOUR @VOID@\n2 PAGE 4\n1 OBJE @VOID@\n1 SNOTE @VOID@\n"
                + "0 @F1@ FAM\n1 HUSB @VOID@\n2 PHRASE Unknown father\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [
                GedcomDiagnosticCode.VoidPointerDropped, GedcomDiagnosticCode.VoidPointerDropped, GedcomDiagnosticCode.VoidPointerDropped,
                GedcomDiagnosticCode.VoidPointerDropped, GedcomDiagnosticCode.VoidPointerDropped, GedcomDiagnosticCode.VoidPointerDropped,
            ]),
    ];

    public static TheoryData<string> RowIds()
    {
        var data = new TheoryData<string>();
        foreach (var id in ConversionTable.Rows.Select(r => r.Id))
        {
            data.Add(id);
        }

        return data;
    }

    [Fact]
    public void EveryRowHasACase()
    {
        var rowIds = ConversionTable.Rows.Select(r => r.Id).ToList();
        var caseIds = Cases.Select(c => c.RowId).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(rowIds.Count, rowIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(rowIds.Order(StringComparer.Ordinal), caseIds.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRowIdNamesItsTarget()
    {
        foreach (var row in ConversionTable.Rows)
        {
            var suffix = row.Target == GedcomSpecVersion.Gedcom70 ? "-70" : "-551";
            Assert.True(row.Id.EndsWith(suffix, StringComparison.Ordinal), row.Id);
        }
    }

    [Fact]
    public void EachSourceTypeAndTargetHasAtMostOneRow()
    {
        var duplicates = ConversionTable.Rows
            .SelectMany(r => r.SourceTypeIds.Select(typeId => (TypeId: typeId, r.Target, r.BeforeChildren)))
            .GroupBy(k => k)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.TypeId + " " + g.Key.Target + " " + g.Key.BeforeChildren)
            .ToList();

        Assert.True(duplicates.Count == 0, string.Join(", ", duplicates));
    }

    [Theory]
    [MemberData(nameof(RowIds))]
    public void RowConvertsItsCase(string rowId)
    {
        var cases = Cases.Where(c => c.RowId == rowId).ToList();
        Assert.NotEmpty(cases);
        foreach (var conversionCase in cases)
        {
            var (output, result, writeDiagnostics) = ConvertAndWrite(conversionCase.Input, conversionCase.Target);

            Assert.Equal(conversionCase.Expected, output);
            Assert.Equal(conversionCase.Codes, result.Report.Entries.Select(e => e.Code).ToArray());

            // The converted document already names the target version: the target write rewrites no GEDC.VERS.
            Assert.DoesNotContain(writeDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten && d.TagPath == "HEAD.GEDC.VERS");
        }
    }
}
