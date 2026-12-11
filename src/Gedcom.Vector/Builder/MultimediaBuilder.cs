using Gedcom.Vector.Conversion;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Builder;

/// <summary>Sets the details of a multimedia record added with <see cref="GedcomBuilder.AddMultimedia"/>.</summary>
public sealed class MultimediaBuilder
{
    private readonly GedcomBuilder _root;
    private readonly string _xref;
    private readonly List<string> _targets = [];
    private readonly HashSet<string> _knownTargets = new(StringComparer.Ordinal);
    private string? _title;
    private string? _filePath;
    private string? _format;

    internal MultimediaBuilder(GedcomBuilder root, string xref, string? title, string? filePath, string? format)
    {
        _root = root;
        _xref = xref;
        _title = title;
        _filePath = filePath;
        _format = format;
    }

    /// <summary>Gets the xrefs given to <see cref="LinkTo"/>, each once, in call order.</summary>
    internal IReadOnlyList<string> Targets => _targets;

    /// <summary>Sets the path or URL of the file, replacing an earlier one.</summary>
    /// <param name="filePath">The path or URL.</param>
    /// <returns>This builder.</returns>
    public MultimediaBuilder WithFilePath(string filePath)
    {
        _filePath = filePath;
        return this;
    }

    /// <summary>Sets the title of the file, replacing an earlier one.</summary>
    /// <param name="title">The title.</param>
    /// <returns>This builder.</returns>
    public MultimediaBuilder WithTitle(string title)
    {
        _title = title;
        return this;
    }

    /// <summary>Sets the format of the file, replacing an earlier one. White space around it is removed.</summary>
    /// <remarks>
    /// Either form can be given for <c>bmp</c>, <c>gif</c>, <c>jpg</c>, <c>ole</c>, <c>pcx</c>, <c>pdf</c>, <c>png</c>,
    /// <c>tif</c> and <c>wav</c>: a GEDCOM 7.0 document stores the media type and a 5.5.1 document the short form. Any other
    /// format, such as <c>mp4</c>, is stored as given, so for GEDCOM 7.0 give its media type (<c>video/mp4</c>).
    /// </remarks>
    /// <param name="format">A short form such as <c>jpg</c>, or a media type such as <c>image/jpeg</c>.</param>
    /// <returns>This builder.</returns>
    public MultimediaBuilder WithFormat(string format)
    {
        _format = format;
        return this;
    }

    /// <summary>
    /// Links an individual or family to this record. The target may be added later, but <see cref="Build"/> throws when it is
    /// missing. Null, and a target already linked, are ignored: a null call adds nothing and returns this builder.
    /// </summary>
    /// <param name="xref">The xref of the individual or family, or null for none.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException"><paramref name="xref"/> is malformed.</exception>
    public MultimediaBuilder LinkTo(string? xref)
    {
        _root.ThrowIfMalformed(xref, nameof(xref));
        if (xref is not null && _knownTargets.Add(xref))
        {
            _targets.Add(xref);
        }

        return this;
    }

    /// <inheritdoc cref="GedcomBuilder.AddIndividual"/>
    public IndividualBuilder AddIndividual(string xref, string? givenName = null, string? surname = null, Sex? sex = null) =>
        _root.AddIndividual(xref, givenName, surname, sex);

    /// <inheritdoc cref="GedcomBuilder.AddFamily"/>
    public FamilyBuilder AddFamily(string xref, string? husbandXref = null, string? wifeXref = null) =>
        _root.AddFamily(xref, husbandXref, wifeXref);

    /// <inheritdoc cref="GedcomBuilder.AddMultimedia"/>
    public MultimediaBuilder AddMultimedia(string xref, string? title = null, string? filePath = null, string? format = null) =>
        _root.AddMultimedia(xref, title, filePath, format);

    /// <inheritdoc cref="GedcomBuilder.Build"/>
    public GedcomDocument Build() => _root.Build();

    /// <summary>Builds a new record, with its format in the form <paramref name="version"/> uses.</summary>
    internal MultimediaRecord BuildRecord(GedcomSpecVersion version)
    {
        var record = new MultimediaRecord { Xref = _xref };
        var file = new MultimediaFile
        {
            Path = GedcomBuilder.NullIfBlank(_filePath),
            Title = GedcomBuilder.NullIfBlank(_title),
            Format = GedcomBuilder.TrimmedOrNull(_format) is { } format
                ? (version == GedcomSpecVersion.Gedcom70 ? MediaTypeTable.FindType(format) : MediaTypeTable.FindWord(format)) ?? format
                : null,
        };
        if (file.Path is not null || file.Title is not null || file.Format is not null)
        {
            record.Files.Add(file);
        }

        return record;
    }
}
