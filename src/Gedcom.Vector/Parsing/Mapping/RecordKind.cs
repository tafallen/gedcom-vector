namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The kind of level-0 record a cross-reference identifier names, for pointer checks.</summary>
internal enum RecordKind : byte
{
    /// <summary>An <c>INDI</c> record.</summary>
    Individual,

    /// <summary>A <c>FAM</c> record.</summary>
    Family,

    /// <summary>A <c>SOUR</c> record.</summary>
    Source,

    /// <summary>A <c>REPO</c> record.</summary>
    Repository,

    /// <summary>A 7.0 <c>SNOTE</c> or 5.5.1 <c>NOTE</c> record.</summary>
    SharedNote,

    /// <summary>An <c>OBJE</c> record.</summary>
    Multimedia,

    /// <summary>A <c>SUBM</c> record.</summary>
    Submitter,

    /// <summary>A 5.5.1 <c>SUBN</c> record.</summary>
    Submission,

    /// <summary>Any other record, kept as an extension record.</summary>
    Extension,
}
