namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that carries an <see cref="EventDetail"/>: an event or attribute. Internal: it exists for the
/// mapper, not as public API. It extends the owner interfaces the shared event-detail rules need and forwards each to
/// <see cref="Detail"/> (default interface members), so an owner only supplies <see cref="Detail"/> and the same rules
/// serve every event and attribute type.
/// </summary>
internal interface IEventDetailOwner : IContactOwner, INoteOwner, ICitationOwner, IMediaOwner
{
    /// <summary>Gets the details of the event or attribute; never null.</summary>
    EventDetail Detail { get; }

    /// <inheritdoc/>
    Address? IContactOwner.Address
    {
        get => Detail.Address;
        set => Detail.Address = value;
    }

    /// <inheritdoc/>
    Contact? IContactOwner.Contact
    {
        get => Detail.Contact;
        set => Detail.Contact = value;
    }

    /// <inheritdoc/>
    List<NoteStructure> INoteOwner.Notes => Detail.Notes;

    /// <inheritdoc/>
    List<SourceCitation> ICitationOwner.Citations => Detail.Citations;

    /// <inheritdoc/>
    List<MultimediaLink> IMediaOwner.Media => Detail.Media;

    /// <inheritdoc/>
    List<NoteStructure>? INoteOwner.NotesOrNull => Detail.NotesOrNull;

    /// <inheritdoc/>
    List<SourceCitation>? ICitationOwner.CitationsOrNull => Detail.CitationsOrNull;

    /// <inheritdoc/>
    List<MultimediaLink>? IMediaOwner.MediaOrNull => Detail.MediaOrNull;
}
