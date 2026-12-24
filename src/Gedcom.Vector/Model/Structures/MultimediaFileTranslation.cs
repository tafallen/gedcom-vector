namespace Gedcom.Vector.Model;

/// <summary>Another format of a multimedia file, the <c>TRAN</c> structure under <c>FILE</c> (7.0 <c>FILE-TRAN</c>).</summary>
public sealed class MultimediaFileTranslation : GedcomElement
{
    /// <summary>Gets or sets the path or URL of the other file, the <c>TRAN</c> payload.</summary>
    public string? Path { get; set; }

    /// <summary>Gets or sets its format (<c>FORM</c>, 7.0 <c>FORM</c>).</summary>
    public string? Format { get; set; }

    /// <summary>Returns a translation with another path that shares everything else with this one.</summary>
    internal MultimediaFileTranslation WithPath(string? path)
    {
        var copy = (MultimediaFileTranslation)MemberwiseClone();
        copy.Path = path;
        return copy;
    }
}
