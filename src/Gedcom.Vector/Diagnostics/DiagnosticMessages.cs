namespace Gedcom.Vector.Diagnostics;

/// <summary>The only place diagnostic message text lives. Templates are fixed text; only the tag placeholder is substituted.</summary>
internal static class DiagnosticMessages
{
    internal const string TagPlaceholder = "{tag}";

    internal static (GedcomDiagnosticSeverity Severity, string Template) For(GedcomDiagnosticCode code) => code switch
    {
        GedcomDiagnosticCode.BlankLinesIgnored => (GedcomDiagnosticSeverity.Info, "Blank lines were ignored."),
        GedcomDiagnosticCode.LeadingWhitespace => (GedcomDiagnosticSeverity.Info, "Leading whitespace on a line was ignored."),
        GedcomDiagnosticCode.LineWithoutLevel => (GedcomDiagnosticSeverity.Warning, "A line without a level was appended to the previous value."),
        GedcomDiagnosticCode.LineWithoutLevelUnplaced => (GedcomDiagnosticSeverity.Warning, "A line without a level had no previous structure to append to and was kept as a record without a tag."),
        GedcomDiagnosticCode.MissingTag => (GedcomDiagnosticSeverity.Warning, "A line has no tag."),
        GedcomDiagnosticCode.InvalidTag => (GedcomDiagnosticSeverity.Warning, "The tag " + TagPlaceholder + " is not a valid GEDCOM tag."),
        GedcomDiagnosticCode.MalformedXref => (GedcomDiagnosticSeverity.Warning, "A cross-reference identifier is malformed."),
        GedcomDiagnosticCode.XrefOnSubstructure => (GedcomDiagnosticSeverity.Warning, "A cross-reference identifier on the substructure " + TagPlaceholder + " is only valid on records."),
        GedcomDiagnosticCode.LevelSkipped => (GedcomDiagnosticSeverity.Warning, "A line level is more than one deeper than its parent."),
        GedcomDiagnosticCode.ContinuationMisplaced => (GedcomDiagnosticSeverity.Warning, "The continuation tag " + TagPlaceholder + " is misplaced and was kept as an ordinary structure."),
        GedcomDiagnosticCode.ContinuationAfterChildren => (GedcomDiagnosticSeverity.Info, "The continuation tag " + TagPlaceholder + " follows other child structures."),
        GedcomDiagnosticCode.LineTooLong => (GedcomDiagnosticSeverity.Error, "A line exceeded the maximum line length and its excess was discarded."),
        GedcomDiagnosticCode.ExtraDelimiter => (GedcomDiagnosticSeverity.Info, "Extra spaces between the level, cross-reference identifier and tag of a line were read as one delimiter."),
        GedcomDiagnosticCode.MissingHeader => (GedcomDiagnosticSeverity.Warning, "The document has no HEAD record."),
        GedcomDiagnosticCode.UnknownVersion => (GedcomDiagnosticSeverity.Warning, "The GEDCOM version is missing or not recognised."),
        GedcomDiagnosticCode.NonUtf8Encoding => (GedcomDiagnosticSeverity.Error, "GEDCOM 7.0 requires UTF-8 encoding. Non-UTF-8 encoding detected."),
        GedcomDiagnosticCode.FileTooLarge => (GedcomDiagnosticSeverity.Error, "The file is larger than the configured maximum file size; the document holds nothing of it."),
        GedcomDiagnosticCode.UndecodableText => (GedcomDiagnosticSeverity.Warning, "Text that is not valid in the file's encoding was read as Windows-1252 (UTF-8 files) or replaced (other files). Places affected: " + TagPlaceholder + "."),
        GedcomDiagnosticCode.MissingTrailer => (GedcomDiagnosticSeverity.Warning, "The document has no TRLR record."),
        GedcomDiagnosticCode.RecordAfterTrailer => (GedcomDiagnosticSeverity.Warning, "A record appears after the TRLR record."),
        GedcomDiagnosticCode.UnmodelledStandardTag => (GedcomDiagnosticSeverity.Info, "A standard tag " + TagPlaceholder + " is not defined at this position in this GEDCOM version; it was kept as an extension."),
        GedcomDiagnosticCode.CardinalityExceeded => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " appeared more often than allowed here; the extra occurrence was kept as an extension."),
        GedcomDiagnosticCode.UnexpectedSubstructure => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " has substructures the model does not hold at this position; the whole structure was kept as an extension."),
        GedcomDiagnosticCode.UnknownEnumValue => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " has a value outside its enumeration; the value was kept as written."),
        GedcomDiagnosticCode.InvalidPayload => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " has a payload of the wrong kind; it was kept as written."),
        GedcomDiagnosticCode.DanglingPointer => (GedcomDiagnosticSeverity.Warning, "A pointer in " + TagPlaceholder + " names no record; it was kept as written."),
        GedcomDiagnosticCode.PointerTargetMismatch => (GedcomDiagnosticSeverity.Warning, "A pointer in " + TagPlaceholder + " names a record of the wrong type; it was kept as written."),
        GedcomDiagnosticCode.DuplicateXref => (GedcomDiagnosticSeverity.Warning, "A " + TagPlaceholder + " record reuses an earlier record's cross-reference identifier; both records were kept."),
        GedcomDiagnosticCode.MissingRecordXref => (GedcomDiagnosticSeverity.Warning, "A " + TagPlaceholder + " record has no cross-reference identifier; it was mapped with an empty one."),
        GedcomDiagnosticCode.RepeatedBeyondCardinality => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " appeared more often than this GEDCOM version allows here; the extra occurrence was mapped."),
        GedcomDiagnosticCode.UnparsedDate => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is not a date this library can read; it was kept as written."),
        GedcomDiagnosticCode.UnparsedTime => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is not a time this library can read; it was kept as written."),
        GedcomDiagnosticCode.UnparsedAge => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is not an age this library can read; it was kept as written."),
        GedcomDiagnosticCode.ValueNotValidHere => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is not valid in this GEDCOM version or at this position; it was kept as written."),
        GedcomDiagnosticCode.DateNotSortable => (GedcomDiagnosticSeverity.Info, TagPlaceholder + " uses a calendar or year this library cannot place in time; it has no sort range."),
        GedcomDiagnosticCode.MisplacedMediaValue => (GedcomDiagnosticSeverity.Info, TagPlaceholder + " stands beside the media file instead of under it; it was read as the file's own."),
        GedcomDiagnosticCode.NestingTooDeep => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is nested below level 100, the deepest level the model holds; it was kept as an extension with its substructures."),
        GedcomDiagnosticCode.HeaderValueRewritten => (GedcomDiagnosticSeverity.Info, "The header line " + TagPlaceholder + " was added or changed to fit the written GEDCOM version or encoding."),
        GedcomDiagnosticCode.NotWrittenInVersion => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " holds content this GEDCOM version cannot hold here; it was not written."),
        GedcomDiagnosticCode.PointerFlagOnText => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " has its pointer flag set, but its value is not a pointer; it was written as text."),
        GedcomDiagnosticCode.LineLengthExceeded => (GedcomDiagnosticSeverity.Info, "A line of " + TagPlaceholder + " could not be folded within the maximum line length and was written longer."),
        GedcomDiagnosticCode.ContentNotWritable => (GedcomDiagnosticSeverity.Warning, "The model member " + TagPlaceholder + " holds a value that this GEDCOM version cannot write as it stands; that value was not written."),
        GedcomDiagnosticCode.RepeatedHeaderOrTrailer => (GedcomDiagnosticSeverity.Warning, "A repeated " + TagPlaceholder + " was not written; a file holds one header and one trailer."),
        GedcomDiagnosticCode.InvalidXref => (GedcomDiagnosticSeverity.Warning, "A cross-reference identifier in " + TagPlaceholder + " is not allowed in GEDCOM 7.0; it was written unchanged."),
        GedcomDiagnosticCode.NotInTargetVersion => (GedcomDiagnosticSeverity.Warning, TagPlaceholder + " is not defined here in the target GEDCOM version; it was dropped with its substructures."),
        GedcomDiagnosticCode.KeptAsExtension => (GedcomDiagnosticSeverity.Info, TagPlaceholder + " is not defined here in the target GEDCOM version; it was kept as the extension _" + TagPlaceholder + "."),
        GedcomDiagnosticCode.RecordCreated => (GedcomDiagnosticSeverity.Info, "A " + TagPlaceholder + " record was created for the target GEDCOM version."),
        GedcomDiagnosticCode.IdentifierConverted => (GedcomDiagnosticSeverity.Info, "The identifier " + TagPlaceholder + " was rewritten in the target GEDCOM version's form."),
        GedcomDiagnosticCode.ValueRewritten => (GedcomDiagnosticSeverity.Info, "The payload of " + TagPlaceholder + " was rewritten in the target GEDCOM version's form."),
        GedcomDiagnosticCode.PhraseMerged => (GedcomDiagnosticSeverity.Info, "Text of " + TagPlaceholder + " was merged into or out of a PHRASE for the target GEDCOM version."),
        GedcomDiagnosticCode.TagRenamed => (GedcomDiagnosticSeverity.Info, TagPlaceholder + " was given the tag the target GEDCOM version uses for it."),
        GedcomDiagnosticCode.ValueNotConvertible => (GedcomDiagnosticSeverity.Warning, "The payload of " + TagPlaceholder + " has no form in the target GEDCOM version; it was dropped."),
        GedcomDiagnosticCode.VoidPointerDropped => (GedcomDiagnosticSeverity.Warning, "A void pointer in " + TagPlaceholder + " cannot be written in the target GEDCOM version; it was dropped with its substructures."),
        GedcomDiagnosticCode.XrefRenamed => (GedcomDiagnosticSeverity.Info, "A cross-reference identifier in " + TagPlaceholder + " is not allowed in the target GEDCOM version; it was renamed to {0}."),
        GedcomDiagnosticCode.TypeAdded => (GedcomDiagnosticSeverity.Info, TagPlaceholder + " had no TYPE, which the target GEDCOM version requires; one was added."),
        GedcomDiagnosticCode.DiagnosticsTruncated => (GedcomDiagnosticSeverity.Warning, "The configured maximum number of diagnostics was reached; " + TagPlaceholder + " further Info or Warning diagnostics were suppressed."),
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "No message template for this diagnostic code."),
    };

    internal static string Format(string template, string? tag) =>
        template.Replace(TagPlaceholder, tag ?? "?", StringComparison.Ordinal);
}
