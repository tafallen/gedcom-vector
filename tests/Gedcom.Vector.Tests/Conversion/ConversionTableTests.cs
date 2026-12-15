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

        // 5.5.1 requires CHAR: UTF-8, the only encoding of 7.0, is added when absent, with no entry.
        new(
            "head-char-551",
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

        // The header points to the first submitter there is.
        new(
            "subm-missing-551",
            Head70 + "0 @I1@ INDI\n0 @U2@ SUBM\n1 NAME A\n0 @U1@ SUBM\n1 NAME B\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U2@\n1 CHAR UTF-8\n0 @I1@ INDI\n0 @U2@ SUBM\n1 NAME A\n0 @U1@ SUBM\n1 NAME B\n0 TRLR\n",
            [GedcomDiagnosticCode.HeaderValueRewritten]),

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

        // A 7.0 inline NOTE with citations becomes a 5.5.1 NOTE record (whose grammar takes SOUR) and a pointer; the
        // record's xref is the smallest unused @N<n>@. A NOTE with text only stays inline.
        new(
            "inline-note-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NOTE Met in 1900\n2 SOUR @S1@\n3 PAGE 4\n1 NOTE plain\n0 @N1@ SNOTE shared\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NOTE @N2@\n1 NOTE plain\n0 @N1@ NOTE shared\n0 @S1@ SOUR\n0 @N2@ NOTE Met in 1900\n1 SOUR @S1@\n2 PAGE 4\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated, GedcomDiagnosticCode.TagRenamed]),

        // The note's MIME, LANG and TRAN move to the record with it, where the sweep reports them (Ruling 15).
        new(
            "inline-note-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NOTE Met\n2 MIME text/plain\n2 LANG en\n2 TRAN Getroffen\n3 LANG de\n2 SOUR @S1@\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NOTE @N1@\n0 @S1@ SOUR\n0 @N1@ NOTE Met\n1 SOUR @S1@\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated, GedcomDiagnosticCode.NotInTargetVersion, GedcomDiagnosticCode.NotInTargetVersion, GedcomDiagnosticCode.NotInTargetVersion]),

        // The 5.5.1 header note is text only: a header NOTE with a citation stays inline and the sweep drops the SOUR.
        new(
            "inline-note-551",
            Head70 + "1 SUBM @U1@\n1 NOTE About\n2 SOUR @S1@\n" + Submitter + "0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n1 NOTE About\n" + Submitter + "0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion]),

        // A note whose only citation is @VOID@ loses it first (void-pointer-551) and stays inline.
        new(
            "inline-note-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NOTE Met\n2 SOUR @VOID@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NOTE Met\n0 TRLR\n",
            [GedcomDiagnosticCode.VoidPointerDropped]),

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
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE @O1@\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n2 TITL Portrait\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.RecordCreated]),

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

        // A citation event's ROLE shares the role-551 row: OTHER becomes its PHRASE in parentheses, other 7.0 words likewise.
        new(
            "role-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE OTHER\n4 PHRASE Witness\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE HUSB\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE WITN\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (Witness)\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE HUSB\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (WITN)\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),

        // An extension under RELA, or under a FONE TYPE, is carried to the new structure and kept, not lost silently.
        new(
            "rela-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA Godfather\n3 _X 1\n0 @I2@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 ROLE OTHER\n3 _X 1\n3 PHRASE Godfather\n0 @I2@ INDI\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),
        new(
            "fone-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 FONE a\n3 TYPE kana\n4 _X 1\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME Ann /Smith/\n2 TRAN a\n3 LANG ja-Kana\n4 _X 1\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed]),

        // 7.0-only words survive a round trip as words, not as OTHER with a PHRASE.
        new(
            "name-type-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE professional\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE PROFESSIONAL\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "even-role-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (WITN)\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE WITN\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),

        // A consumed leaf that has substructures stays, so the loss sweep reports it with them: nothing is lost silently.
        new(
            "role-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 ROLE OTHER\n3 PHRASE Godfather\n4 _X 1\n0 @I2@ INDI\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 ASSO @I2@\n2 RELA OTHER\n0 @I2@ INDI\n0 TRLR\n",
            [GedcomDiagnosticCode.TagRenamed, GedcomDiagnosticCode.NotInTargetVersion]),
        new(
            "role-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE OTHER\n4 PHRASE Witness\n5 _X 1\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (OTHER)\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.NotInTargetVersion]),
        new(
            "name-type-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME C /D/\n2 TYPE OTHER\n3 PHRASE Stage name\n4 _X 1\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NAME C /D/\n2 TYPE OTHER\n0 TRLR\n",
            [GedcomDiagnosticCode.NotInTargetVersion]),
        new(
            "embedded-obje-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE\n2 FILE a.png\n3 FORM image/png\n2 TITL Portrait\n3 _X 1\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE @O1@\n2 TITL Portrait\n3 _X 1\n0 @O1@ OBJE\n1 FILE a.png\n2 FORM image/png\n0 TRLR\n",
            [GedcomDiagnosticCode.RecordCreated]),

        // A link TITL that no file takes (each has its own) stays on the link, which holds a TITL in 7.0: not lost.
        new(
            "embedded-obje-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM jpg\n3 TITL Front\n2 TITL Portrait\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE @O1@\n2 TITL Portrait\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n2 TITL Front\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.RecordCreated]),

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

        // Ruling 12: enumeration words are respelled (5.5.1 lower case, 7.0 upper case); 5.5.1 free text is OTHER with a PHRASE.
        new(
            "name-type-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE aka\n1 NAME C /D/\n2 TYPE Stage name\n1 NAME E /F/\n2 TYPE MARRIED\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE AKA\n1 NAME C /D/\n2 TYPE OTHER\n3 PHRASE Stage name\n1 NAME E /F/\n2 TYPE MARRIED\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.PhraseMerged]),
        new(
            "name-type-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE AKA\n1 NAME C /D/\n2 TYPE OTHER\n3 PHRASE Stage name\n1 NAME E /F/\n2 TYPE PROFESSIONAL\n1 NAME G /H/\n2 TYPE OTHER\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE aka\n1 NAME C /D/\n2 TYPE Stage name\n1 NAME E /F/\n2 TYPE professional\n1 NAME G /H/\n2 TYPE OTHER\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "pedi-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI birth\n1 FAMC @F1@\n2 PEDI FOSTER\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI BIRTH\n1 FAMC @F1@\n2 PEDI FOSTER\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "pedi-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI BIRTH\n1 FAMC @F1@\n2 PEDI OTHER\n3 PHRASE Guardian\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI birth\n1 FAMC @F1@\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),
        new(
            "form-type-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n3 TYPE photo\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI PHOTO\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "medi-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @S1@ SOUR\n1 REPO @R1@\n2 CALN 12\n3 MEDI book\n0 @R1@ REPO\n1 NAME R\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @S1@ SOUR\n1 REPO @R1@\n2 CALN 12\n3 MEDI BOOK\n0 @R1@ REPO\n1 NAME R\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),

        // A word that neither version has is kept as the phrase of OTHER, as a free NAME.TYPE is. An extension value stays.
        new(
            "pedi-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI Step child\n1 FAMC @F1@\n2 PEDI _STEP\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI OTHER\n3 PHRASE Step child\n1 FAMC @F1@\n2 PEDI _STEP\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged]),
        new(
            "medi-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE\n2 FILE a.jpg\n3 FORM image/jpeg\n4 MEDI image\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 OBJE @O1@\n0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI OTHER\n4 PHRASE image\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.RecordCreated]),
        new(
            "form-type-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 TYPE image\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI OTHER\n4 PHRASE image\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged]),
        new(
            "even-role-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE Witness\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE godp\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE OTHER\n4 PHRASE Witness\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE GODP\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "sour-even-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN Parish visit\n3 ROLE CHIL\n1 SOUR @S1@\n2 EVEN birt\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN EVEN\n3 PHRASE Parish visit\n3 ROLE CHIL\n1 SOUR @S1@\n2 EVEN BIRT\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "medi-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM image/jpeg\n3 MEDI PHOTO\n0 @O2@ OBJE\n1 FILE b.jpg\n2 FORM image/jpeg\n3 MEDI OTHER\n4 PHRASE Daguerreotype\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @O1@ OBJE\n1 FILE a.jpg\n2 FORM jpg\n3 TYPE photo\n0 @O2@ OBJE\n1 FILE b.jpg\n2 FORM jpg\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible, GedcomDiagnosticCode.ValueRewritten]),

        // A 5.5.1 file reference is a path or an address; a 7.0 one is a URL (FilePathConversionTests has the forms).
        new(
            "file-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE photos\\my cat\n2 FORM image/png\n1 FILE b\n2 FORM image/png\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE photos/my%20cat\n2 FORM image/png\n1 FILE b\n2 FORM image/png\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "file-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE photos/my%20cat\n2 FORM image/x\n1 FILE b\n2 FORM image/x\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @O1@ OBJE\n1 FILE photos/my cat\n2 FORM image/x\n1 FILE b\n2 FORM image/x\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),

        // The 5.5.1 FORM words and the 7.0 media types: a value already in the target's spelling is not reported.
        new(
            "form-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM jpg\n1 FILE b\n2 FORM ole\n1 FILE c\n2 FORM mp4\n1 FILE d\n2 FORM image/png\n1 FILE e\n2 FORM TIF\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM image/jpeg\n1 FILE b\n2 FORM application/x-ole\n1 FILE c\n2 FORM application/x-mp4\n1 FILE d\n2 FORM image/png\n1 FILE e\n2 FORM image/tiff\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "form-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM image/jpeg\n1 FILE b\n2 FORM application/x-mp4\n1 FILE c\n2 FORM video/mp4\n1 FILE d\n2 FORM application/x-ole\n1 FILE e\n2 FORM image/vnd.zbrush.pcx\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM jpg\n1 FILE b\n2 FORM mp4\n1 FILE c\n2 FORM video/mp4\n1 FILE d\n2 FORM ole\n1 FILE e\n2 FORM pcx\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),

        new(
            "form-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM png\n1 FILE b\n2 FORM PDF\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM image/png\n1 FILE b\n2 FORM application/pdf\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "form-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM image/png\n1 FILE b\n2 FORM application/pdf\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @O1@ OBJE\n1 FILE a\n2 FORM png\n1 FILE b\n2 FORM pdf\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),

        // The words the versions spell differently: 5.5.1 PRE-1970 and DNS/CAN, and the status of a family link in lower case.
        new(
            "ord-stat-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BAPL\n2 STAT PRE-1970\n3 DATE 1 JAN 1960\n1 ENDL\n2 STAT DNS/CAN\n3 DATE 1 JAN 1960\n1 CONL\n2 STAT completed\n3 DATE 1 JAN 1960\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BAPL\n2 STAT PRE_1970\n3 DATE 1 JAN 1960\n1 ENDL\n2 STAT DNS_CAN\n3 DATE 1 JAN 1960\n1 CONL\n2 STAT COMPLETED\n3 DATE 1 JAN 1960\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "ord-stat-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BAPL\n2 STAT PRE_1970\n3 DATE 1 JAN 1960\n1 ENDL\n2 STAT DNS_CAN\n3 DATE 1 JAN 1960\n1 CONL\n2 STAT COMPLETED\n3 DATE 1 JAN 1960\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 BAPL\n2 STAT PRE-1970\n3 DATE 1 JAN 1960\n1 ENDL\n2 STAT DNS/CAN\n3 DATE 1 JAN 1960\n1 CONL\n2 STAT COMPLETED\n3 DATE 1 JAN 1960\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "famc-stat-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 STAT challenged\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 STAT CHALLENGED\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "famc-stat-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 STAT CHALLENGED\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 STAT challenged\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "adop-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ADOP\n2 FAMC @F1@\n3 ADOP both\n0 @F1@ FAM\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 ADOP\n2 FAMC @F1@\n3 ADOP BOTH\n0 @F1@ FAM\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "sex-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SEX m\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SEX M\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),


        // InvalidValueConversionTests has the other values 7.0 has no form for.
        new(
            "quay-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 QUAY 3\n1 SOUR @S1@\n2 QUAY 4\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 QUAY 3\n1 SOUR @S1@\n2 _QUAY 4\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.KeptAsExtension]),
        new(
            "count-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NCHI 2\n1 NMR once\n0 @F1@ FAM\n1 NCHI many\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NCHI 2\n1 _NMR once\n0 @F1@ FAM\n1 _NCHI many\n0 TRLR\n",
            [GedcomDiagnosticCode.KeptAsExtension, GedcomDiagnosticCode.KeptAsExtension]),

        new(
            "resn-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 RESN confidential\n0 @I2@ INDI\n1 RESN LOCKED\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 RESN CONFIDENTIAL\n0 @I2@ INDI\n1 RESN LOCKED\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "data-even-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT, baptisms\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @S1@ SOUR\n1 DATA\n2 EVEN BIRT\n2 _EVEN baptisms\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.KeptAsExtension]),
        new(
            "event-text-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT at home\n1 CONL text\n1 DEAT Y\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 NOTE at home\n1 CONL\n2 NOTE text\n1 DEAT Y\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "type-required-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EVEN Census\n1 IDNO 12345\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 EVEN\n2 TYPE Census\n1 IDNO 12345\n2 TYPE Identifier\n0 TRLR\n",
            [GedcomDiagnosticCode.TypeAdded, GedcomDiagnosticCode.TypeAdded]),
        new(
            "resn-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 RESN CONFIDENTIAL\n0 @I2@ INDI\n1 RESN CONFIDENTIAL, LOCKED\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 RESN confidential\n0 @I2@ INDI\n1 RESN confidential\n1 _RESN LOCKED\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.KeptAsExtension]),
        new(
            "even-role-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE (Witness)\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE chil\n0 @S1@ SOUR\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE OTHER\n4 PHRASE Witness\n1 SOUR @S1@\n2 EVEN BIRT\n3 ROLE CHIL\n0 @S1@ SOUR\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueRewritten]),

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

        // Rulings 10 and 11: dates, times and ages are rewritten only where the target cannot hold them
        // (DateConversionTests has the full tables).
        new(
            "date-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE INT 1 JAN 1900 (about then)\n1 DEAT\n2 DATE @#DJULIAN@ 12 MAR 1700\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE 1 JAN 1900\n3 PHRASE about then\n1 DEAT\n2 DATE JULIAN 12 MAR 1700\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "date-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE 1 JAN 1900\n3 PHRASE New Year\n1 DEAT\n2 DATE 44 BCE\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 BIRT\n2 DATE INT 1 JAN 1900 (New Year)\n1 DEAT\n2 DATE 44 B.C.\n0 TRLR\n",
            [GedcomDiagnosticCode.PhraseMerged, GedcomDiagnosticCode.ValueRewritten]),
        new(
            "time-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30z\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30Z\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "time-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30:00Z\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 CHAN\n2 DATE 1 JAN 2000\n3 TIME 10:30:00\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "age-70",
            Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 DEAT\n2 AGE CHILD\n0 TRLR\n",
            GedcomSpecVersion.Gedcom70,
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 DEAT\n2 AGE < 8y\n3 PHRASE Child\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten]),
        new(
            "age-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 DEAT\n2 AGE 1y 2w 3d\n1 BURI\n2 AGE > 10y\n3 PHRASE about\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @I1@ INDI\n1 DEAT\n2 AGE 1y 17d\n1 BURI\n2 AGE > 10y\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueRewritten, GedcomDiagnosticCode.ValueNotConvertible]),

        // 5.5.1 has no spouse of an event without an age: one left bare goes with its empty age.
        new(
            "spouse-age-551",
            Head70 + "1 SUBM @U1@\n" + Submitter + "0 @F1@ FAM\n1 MARR\n2 HUSB\n3 AGE\n4 PHRASE old\n0 TRLR\n",
            GedcomSpecVersion.Gedcom551,
            Out551 + "1 SUBM @U1@\n1 CHAR UTF-8\n" + Submitter + "0 @F1@ FAM\n1 MARR\n0 TRLR\n",
            [GedcomDiagnosticCode.ValueNotConvertible]),
    ];

    // The drop of a value 5.5.1 cannot hold is reported at the dropped structure's own path.
    [Fact]
    public void DroppedEnumValueIsReportedAtItsTagPath()
    {
        var input = Head70 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 FAMC @F1@\n2 PEDI OTHER\n0 @F1@ FAM\n1 CHIL @I1@\n0 TRLR\n";

        var (_, report) = Convert(input, GedcomSpecVersion.Gedcom551);

        var entry = Assert.Single(report.Entries);
        Assert.Equal(GedcomDiagnosticCode.ValueNotConvertible, entry.Code);
        Assert.Equal("INDI.FAMC.PEDI", entry.TagPath);
        Assert.Equal("@I1@", entry.RecordXref);
    }

    [Fact]
    public void ValueInTargetSpellingIsNotReported()
    {
        var (output, report) = Convert(Head551 + "1 SUBM @U1@\n" + Submitter + "0 @I1@ INDI\n1 NAME A /B/\n2 TYPE AKA\n0 TRLR\n", GedcomSpecVersion.Gedcom70);

        Assert.Contains("2 TYPE AKA\n", output, StringComparison.Ordinal);
        Assert.Empty(report.Entries);
    }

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

            // The converted document already names the target version, and for 5.5.1 its form and character set: the
            // target write rewrites no header line.
            Assert.DoesNotContain(writeDiagnostics, d => d.Code == GedcomDiagnosticCode.HeaderValueRewritten);
        }
    }
}
