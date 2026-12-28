namespace Gedcom.Vector.Diagnostics;

/// <summary>Stable identifiers for the diagnostics the reading pipeline can raise.</summary>
public enum GedcomDiagnosticCode
{
    /// <summary>Blank lines were found and ignored, except that blank lines directly before a line without a level become line breaks in the value that line is appended to (Info).</summary>
    BlankLinesIgnored = 1001,

    /// <summary>A line had leading whitespace, which was ignored (Info).</summary>
    LeadingWhitespace = 1002,

    /// <summary>A line had no level; its text, leading whitespace included, was appended to the previous value after a line break, with one more line break per blank line before it. After a line at level 999 it was appended to the value of that line's parent, since no continuation line can be written below level 999 (Warning).</summary>
    LineWithoutLevel = 1003,

    /// <summary>A line had no level and there was no previous structure to append to; it was kept as a level-0 record with an empty tag holding the line's text, which is kept verbatim (Warning).</summary>
    LineWithoutLevelUnplaced = 1004,

    /// <summary>A line had no tag (Warning).</summary>
    MissingTag = 1005,

    /// <summary>A line had a tag that is not a valid GEDCOM tag (Warning).</summary>
    InvalidTag = 1006,

    /// <summary>A cross-reference identifier was malformed (Warning).</summary>
    MalformedXref = 1007,

    /// <summary>A cross-reference identifier appeared on a substructure rather than a record (Warning).</summary>
    XrefOnSubstructure = 1008,

    /// <summary>A line's level was more than one deeper than its parent (Warning).</summary>
    LevelSkipped = 1009,

    /// <summary>A CONC or CONT appeared at level 0, with an xref, or under a pointer; it was kept as an ordinary structure (Warning).</summary>
    ContinuationMisplaced = 1010,

    /// <summary>A CONC or CONT appeared after other child structures of its parent (Info).</summary>
    ContinuationAfterChildren = 1011,

    /// <summary>A line exceeded the maximum line length; the excess was discarded, so data was lost (Error).</summary>
    LineTooLong = 1012,

    /// <summary>More than one space separated the level, cross-reference identifier and tag of a line; the run was read as one delimiter (Info).</summary>
    ExtraDelimiter = 1013,

    /// <summary>The document has no HEAD record (Warning).</summary>
    MissingHeader = 2001,

    /// <summary>The GEDCOM version could not be determined or is not recognised (Warning).</summary>
    UnknownVersion = 2002,

    /// <summary>A GEDCOM 7.0 document declared or used a non-UTF-8 encoding (Error).</summary>
    NonUtf8Encoding = 2003,

    /// <summary>The document has no TRLR record (Warning).</summary>
    MissingTrailer = 2004,

    /// <summary>A record appeared after the TRLR record (Warning).</summary>
    RecordAfterTrailer = 2005,

    /// <summary>The file is larger than the configured maximum file size, from the start or by growing while it was read; the document holds nothing of it (Error).</summary>
    FileTooLarge = 2006,

    /// <summary>
    /// Some bytes are not valid in the encoding the file was read in. In a file read as UTF-8 they were read as
    /// Windows-1252; in UTF-16 or ANSEL each became U+FFFD. It is raised once per file: its line is the first one
    /// affected, and its message gives the number of places. It is never suppressed by the maximum number of diagnostics
    /// (Warning).
    /// </summary>
    UndecodableText = 2007,

    /// <summary>A standard tag is not defined at this position in the file's GEDCOM version; the structure was kept as an extension (Info).</summary>
    UnmodelledStandardTag = 3001,

    /// <summary>A structure appeared more often than its cardinality allows; the extra occurrence was kept as an extension (Warning).</summary>
    CardinalityExceeded = 3002,

    /// <summary>A structure has substructures the model does not hold at its position; the whole structure was kept as an extension (Warning).</summary>
    UnexpectedSubstructure = 3003,

    /// <summary>An enumerated payload is not in its enumeration; the text was kept as written (Warning).</summary>
    UnknownEnumValue = 3004,

    /// <summary>
    /// A payload is of the wrong kind, for example text where a pointer is required, or a structure lacks the content it
    /// requires (a <c>HUSB</c> with no pointer, a bare <c>HUSB</c> under a family event); it was kept as written (Warning).
    /// </summary>
    InvalidPayload = 3005,

    /// <summary>A pointer names no record; it was kept as written (Warning).</summary>
    DanglingPointer = 3006,

    /// <summary>A pointer names a record of the wrong type; it was kept as written (Warning).</summary>
    PointerTargetMismatch = 3007,

    /// <summary>A record reuses an earlier record's cross-reference identifier; both records were kept (Warning).</summary>
    DuplicateXref = 3008,

    /// <summary>A record that requires a cross-reference identifier has none; it was mapped with an empty one (Warning).</summary>
    MissingRecordXref = 3009,

    /// <summary>
    /// A structure appeared more often than the file's GEDCOM version allows, where the model holds a list (a repeated
    /// 5.5.1 name piece or family <c>NCHI</c>); the extra occurrence was mapped into the list (Warning).
    /// </summary>
    RepeatedBeyondCardinality = 3010,

    /// <summary>A <c>DATE</c> payload is not a date this library can read; it was kept as written (Warning).</summary>
    UnparsedDate = 3011,

    /// <summary>A <c>TIME</c> payload is not a time this library can read; it was kept as written (Warning).</summary>
    UnparsedTime = 3012,

    /// <summary>An <c>AGE</c> payload is not an age this library can read; it was kept as written (Warning).</summary>
    UnparsedAge = 3013,

    /// <summary>
    /// A date, time or age can be read but is not valid in the file's GEDCOM version or at its position (for example
    /// <c>abt 1900</c>, a 7.0-only form in a 5.5.1 file, or a range in a change date); it was kept as written (Warning).
    /// </summary>
    ValueNotValidHere = 3014,

    /// <summary>A date uses a calendar or year this library cannot place in time, so it has no sort range (Info).</summary>
    DateNotSortable = 3015,

    /// <summary>
    /// A <c>FORM</c> or <c>TITL</c> stands beside the one <c>FILE</c> of an <c>OBJE</c> instead of under it, as GEDCOM 5.5
    /// and version 1.x of this library wrote it; it was read as the file's own, and is written under the file.
    /// In 7.0 a <c>FORM</c> word such as <c>jpg</c> was also read as its media type, <c>image/jpeg</c> (Info).
    /// </summary>
    MisplacedMediaValue = 3016,

    /// <summary>
    /// A structure is nested below level 100, the deepest level the model holds; it was kept whole as an extension of its
    /// parent, with its substructures, and is written back as read. Raised once for each structure kept, not for the
    /// structures under it (Warning).
    /// </summary>
    NestingTooDeep = 3017,

    /// <summary>
    /// The writer added or changed a required header line (<c>GEDC.VERS</c>, the 5.5.1 <c>GEDC.FORM</c> or <c>CHAR</c>) so
    /// that it names the written version and encoding, or a conversion to 5.5.1, which requires <c>HEAD.SUBM</c>, pointed a
    /// header without one to the first submitter record (an entry of the conversion report) (Info).
    /// </summary>
    HeaderValueRewritten = 4001,

    /// <summary>
    /// A model member holds content the written GEDCOM version cannot hold at this position; it was not written (Warning).
    /// </summary>
    NotWrittenInVersion = 4002,

    /// <summary>A structure has its pointer flag set on a value that is not a pointer; it was written as text (Warning).</summary>
    PointerFlagOnText = 4003,

    /// <summary>A line could not be folded within the maximum line length and was written longer (Info).</summary>
    LineLengthExceeded = 4004,

    /// <summary>
    /// A model member set in code holds a value that no rule of the written GEDCOM version can write as it stands (for
    /// example a status date without a status, a medium without a format, or another kind on a spouse sealing, which is
    /// written as <c>SLGS</c>); that value was not written (Warning).
    /// </summary>
    ContentNotWritable = 4005,

    /// <summary>A file holds one header and one trailer; a repeated <c>HEAD</c> or <c>TRLR</c> was not written (Warning).</summary>
    RepeatedHeaderOrTrailer = 4006,

    /// <summary>
    /// A record's xref or a pointer written in GEDCOM 7.0 is one that 7.0 does not allow: it holds something other than
    /// <c>A</c> to <c>Z</c>, digits and <c>_</c> between the <c>@</c> signs, or a record is named <c>@VOID@</c>. It was
    /// written unchanged (Warning).
    /// </summary>
    InvalidXref = 4007,

    /// <summary>
    /// A structure is not defined in the target GEDCOM version of a conversion; it was dropped with its substructures
    /// (Warning).
    /// </summary>
    NotInTargetVersion = 5001,

    /// <summary>
    /// A structure not defined in the target GEDCOM version of a conversion was kept as an extension: its tag gained a
    /// leading underscore and its substructures were kept unchanged (Info).
    /// </summary>
    /// <remarks>
    /// In a conversion to 5.5.1 this holds for <c>UID</c>, <c>EXID</c> and <c>RESN</c> whatever the
    /// <see cref="Conversion.DowngradeStrategy"/>. 5.5.1 holds one <c>RESN</c> word: the strongest of a 7.0 list stays
    /// (<c>confidential</c>, then <c>privacy</c>, then <c>locked</c>) and the other items are kept beside it as
    /// <c>_RESN</c>, with this code at the <c>RESN</c>. A <c>RESN</c> where 5.5.1 has none is kept whole.
    /// One of only commas is handled by the strategy.
    /// It holds there likewise for a <c>DATE</c> that must be exact and that 5.5.1 can hold only as text: <c>sometime</c>,
    /// or a date it has no form for, such as <c>5 MAR 44 BCE</c>.
    /// In a conversion to 7.0 it holds likewise for these structures when neither version allows the payload and there is
    /// no <c>PHRASE</c> to take it: <c>SEX</c>, <c>QUAY</c>, <c>RESN</c>, <c>STAT</c>, the <c>ADOP</c> of an adoption,
    /// the <c>EVEN</c> of a source's <c>DATA</c>, <c>NCHI</c>, <c>NMR</c>, <c>TIME</c> and a
    /// <c>DATE</c> that must be exact and is only text. Of a list, only the items that
    /// 7.0 does not allow are kept so, beside the others.
    /// In both directions it holds likewise for a structure that the source version does not define where it stands, or
    /// whose payload is of the wrong kind there (text for a pointer, say), when the target version does not define it
    /// either: a <c>BIRT.RIN</c>, an <c>ALIA</c> with a name, or a tag that no version has. It holds also when the target
    /// version allows one such structure there and the parent has it already. It does not hold for a record
    /// with a value where neither version gives it one (<c>0 @S1@ SOUR text</c>): the value becomes a <c>NOTE</c> of the
    /// record (<see cref="ValueRewritten"/>), except on a <c>SUBN</c>, which 7.0 does not have.
    /// </remarks>
    KeptAsExtension = 5002,

    /// <summary>A conversion created a record to hold content the target GEDCOM version keeps in a record (Info).</summary>
    RecordCreated = 5003,

    /// <summary>A conversion rewrote an identifier structure in the target GEDCOM version's form (Info).</summary>
    IdentifierConverted = 5004,

    /// <summary>A conversion rewrote a payload in the target GEDCOM version's form (Info).</summary>
    ValueRewritten = 5005,

    /// <summary>A conversion merged text into a <c>PHRASE</c> or out of one (Info).</summary>
    PhraseMerged = 5006,

    /// <summary>A conversion gave a structure the tag the target GEDCOM version uses for it (Info).</summary>
    TagRenamed = 5007,

    /// <summary>
    /// A payload has no form in the target GEDCOM version of a conversion; the structure or its payload was dropped
    /// (Warning). A 7.0 <c>RESN</c> that holds only commas is one; any other restriction is kept.
    /// </summary>
    ValueNotConvertible = 5008,

    /// <summary>
    /// A <c>@VOID@</c> pointer, which the target GEDCOM version of a conversion cannot express, was dropped with its
    /// substructures (Warning).
    /// </summary>
    VoidPointerDropped = 5009,

    /// <summary>
    /// A conversion to GEDCOM 7.0 renamed an xref that 7.0 does not allow, with every pointer to it (Info). There is one
    /// entry for each renamed record, and one for each such xref that only pointers name, at the first of them. The
    /// message gives the new xref.
    /// </summary>
    /// <remarks>
    /// For a renamed record, the entry's <see cref="Conversion.ConversionEntry.RecordXref"/> is the old xref, shown, as in
    /// every diagnostic, only when it has at most 22 characters. For an xref that only pointers name, the entry is at the
    /// first pointer: its <see cref="Conversion.ConversionEntry.RecordXref"/> is the xref of the record that holds that
    /// pointer, null when that record has none or its xref is over 22 characters, and the old xref is not given. The new
    /// xref always shows: a record's name that would be longer is generated instead, like the xref of a created record
    /// (<c>@I1@</c>, say), and an xref that only pointers name always gets a generated name (<c>@X1@</c>), since it may be
    /// text that only looks like a pointer. Where the GEDCOM rules allow no pointer, such text is not renamed: a
    /// <c>NAME</c> of <c>@john.smith@</c> stays that text, with no entry, and is written escaped (<c>@@john.smith@</c>).
    /// Renamed records keep their place in the document.
    /// </remarks>
    XrefRenamed = 5010,

    /// <summary>
    /// A conversion to GEDCOM 7.0 added the <c>TYPE</c> that 7.0 requires, and 5.5.1 does not, under an <c>EVEN</c>, a
    /// <c>FACT</c> or an <c>IDNO</c> that had none, or had one with no text (Info). An <c>EVEN</c> whose text is one line
    /// other than <c>Y</c> gives that text to the <c>TYPE</c> and keeps none; otherwise the <c>TYPE</c> is <c>Event</c>,
    /// <c>Fact</c> or <c>Identifier</c>. A conversion back to 5.5.1 keeps the <c>TYPE</c>.
    /// </summary>
    TypeAdded = 5011,

    /// <summary>The configured maximum number of diagnostics was reached and further Info and Warning ones were suppressed; Error diagnostics and <see cref="UndecodableText"/> are never suppressed. It is always the last entry, and its message gives the suppressed count (Warning).</summary>
    DiagnosticsTruncated = 9001,
}
