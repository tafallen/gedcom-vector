namespace Gedcom.Vector.Model;

/// <summary>The medium of a source, the payload of <c>MEDI</c> (7.0 <c>enumset-medi</c>, 5.5.1 <c>SOURCE_MEDIA_TYPE</c>).</summary>
public enum Medium
{
    /// <summary>Tag <c>AUDIO</c>: audio recording.</summary>
    Audio,

    /// <summary>Tag <c>BOOK</c>: book.</summary>
    Book,

    /// <summary>Tag <c>CARD</c>: card.</summary>
    Card,

    /// <summary>Tag <c>ELECTRONIC</c>: electronic.</summary>
    Electronic,

    /// <summary>Tag <c>FICHE</c>: microfiche.</summary>
    Fiche,

    /// <summary>Tag <c>FILM</c>: microfilm or other film.</summary>
    Film,

    /// <summary>Tag <c>MAGAZINE</c>: magazine.</summary>
    Magazine,

    /// <summary>Tag <c>MANUSCRIPT</c>: manuscript.</summary>
    Manuscript,

    /// <summary>Tag <c>MAP</c>: map.</summary>
    Map,

    /// <summary>Tag <c>NEWSPAPER</c>: newspaper.</summary>
    Newspaper,

    /// <summary>Tag <c>PHOTO</c>: photograph.</summary>
    Photo,

    /// <summary>Tag <c>TOMBSTONE</c>: tombstone.</summary>
    Tombstone,

    /// <summary>Tag <c>VIDEO</c>: video recording.</summary>
    Video,

    /// <summary>Tag <c>OTHER</c>: another medium.</summary>
    Other,
}
