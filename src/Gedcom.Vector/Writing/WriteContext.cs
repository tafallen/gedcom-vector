using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Writing;

/// <summary>
/// The state of one document write shared by every <see cref="ChildWriter{T}"/>: the version and options, the line
/// writers (the body, and the header written last into its own buffer), the diagnostics with the current record xref
/// and tag path, one pooled queue per level, and the extension URIs written so far. As the line writers' observer it
/// raises <see cref="GedcomDiagnosticCode.LineLengthExceeded"/>, <see cref="GedcomDiagnosticCode.PointerFlagOnText"/> and
/// <see cref="GedcomDiagnosticCode.InvalidXref"/> at the current path.
/// </summary>
internal sealed class WriteContext : ILineWriterObserver, IDisposable
{
    private const int MaxDiagnostics = 10_000;

    private readonly List<string> _path = new(16);
    private readonly List<WriteQueue> _queues = [];
    private readonly DiagnosticBag _diagnostics;
    private readonly GedcomLineWriter _body;
    private readonly bool _checkXrefs;
    private GedcomLineWriter? _head;
    private GedcomLineWriter _writer;
    private Dictionary<string, string>? _uriByTag;
    private List<KeyValuePair<string, string>>? _uris;
    private Stack<GedcomStructure>? _uriWork;
    private string? _recordXref;
    private string _lineTag = "";
    private GedcomStructure? _extensionRoot;
    private StructurePathFinder? _extensionPaths;
    private bool _probeHit;
    private bool _quiet;

    /// <summary>
    /// Creates the context of one write in <paramref name="version"/>. With <paramref name="checkXrefs"/> set, a 7.0 write
    /// raises <see cref="GedcomDiagnosticCode.InvalidXref"/>. The diagnostics go to <paramref name="collector"/> when given.
    /// </summary>
    public WriteContext(GedcomSpecVersion version, GedcomWriteOptions options, bool checkXrefs = true, DiagnosticBag? collector = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        Version = version;
        Versions = version == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        Options = options;
        _diagnostics = collector ?? new DiagnosticBag(MaxDiagnostics);
        _checkXrefs = checkXrefs && version == GedcomSpecVersion.Gedcom70;
        _body = new GedcomLineWriter(version, options.LineEnding, options.MaxLineLength, this);
        _writer = _body;
    }

    /// <summary>Gets the GEDCOM version being written.</summary>
    public GedcomSpecVersion Version { get; }

    /// <summary>Gets <see cref="Version"/> as a rule filter.</summary>
    public GedcomVersions Versions { get; }

    /// <summary>Gets the options of the write.</summary>
    public GedcomWriteOptions Options { get; }

    /// <summary>Gets the diagnostics raised so far, in the order raised.</summary>
    public IReadOnlyList<GedcomDiagnostic> Diagnostics => _diagnostics.Items;

    /// <summary>
    /// Gets every extension tag written with an <see cref="GedcomStructure.ExtensionUri"/> (including those met in the
    /// <c>HEAD</c> dry run), in first-seen order with the first URI seen for each tag. Collected for 7.0 writes only,
    /// for <c>HEAD.SCHMA</c>.
    /// </summary>
    internal IReadOnlyList<KeyValuePair<string, string>> ExtensionUris => (IReadOnlyList<KeyValuePair<string, string>>?)_uris ?? [];

    /// <summary>Gets the buffer of everything but the header.</summary>
    internal GedcomLineWriter Body => _body;

    /// <summary>Gets the buffer the header is written into.</summary>
    internal GedcomLineWriter Head => _head ??= new GedcomLineWriter(Version, Options.LineEnding, Options.MaxLineLength, this);

    /// <summary>
    /// Writes <paramref name="element"/> at <paramref name="level"/>: its line (<paramref name="tag"/>, the optional
    /// <paramref name="xref"/> and <paramref name="value"/>), then its children with <paramref name="map"/> under
    /// <paramref name="typeId"/>. A level-0 element starts a record: its xref and the tag path are reset.
    /// </summary>
    /// <exception cref="InvalidOperationException"><paramref name="xref"/> cannot be written as GEDCOM text.</exception>
    public void WriteElement<TElement>(TElement element, string tag, string typeId, StructureMap<TElement> map, int level, string? value = null, string? xref = null)
        where TElement : class
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(map);
        WriteElementLine(level, xref, tag, value, isPointer: false);
        _path.Add(tag);
        map.WriteChildren(element, typeId, this, level + 1);
        _path.RemoveAt(_path.Count - 1);
    }

    /// <summary>
    /// Writes <paramref name="header"/> as <c>HEAD</c> into <see cref="Head"/> with <paramref name="map"/>, or, when
    /// <paramref name="kept"/> is set, that <c>HEAD</c> the reader kept as an extension record, verbatim. A dry run
    /// raises no diagnostic and keeps no text; it only collects the extension URIs, so that <c>SCHMA</c> can list them.
    /// With <paramref name="first"/> set the header goes into <see cref="Body"/> instead, which must still be empty: for a
    /// version without <c>SCHMA</c>, whose header needs nothing from the records.
    /// </summary>
    internal void WriteHeader(Header header, StructureMap<Header> map, GedcomStructure? kept, bool dryRun, bool first = false)
    {
        if (first && (dryRun || _body.Length > 0))
        {
            throw new InvalidOperationException("A header written first goes into the empty body, and is not a dry run.");
        }

        _writer = first ? _body : Head;
        _quiet = dryRun;
        try
        {
            if (kept is null)
            {
                WriteElement(header, "HEAD", "HEAD", map, 0);
            }
            else
            {
                WriteExtension(kept, 0);
            }
        }
        finally
        {
            _quiet = false;
            _writer = _body;
            if (dryRun)
            {
                // Dispose returns the chunks and empties the writer, which stays usable for the real header.
                _head?.Dispose();
            }
        }
    }

    /// <summary>
    /// Writes the trailer at the end of the body: <paramref name="kept"/>, a <c>TRLR</c> the reader kept as an extension
    /// record (one with substructures), verbatim, or else <c>0 TRLR</c>.
    /// </summary>
    internal void WriteTrailer(GedcomStructure? kept)
    {
        if (kept is not null)
        {
            WriteExtension(kept, 0);
            return;
        }

        _lineTag = "TRLR";
        _body.WriteLine(0, null, "TRLR", default, isPointer: false);
    }

    /// <summary>
    /// Raises <see cref="GedcomDiagnosticCode.NotWrittenInVersion"/> for a level-0 extension <paramref name="record"/>
    /// that is not written: a kept <c>HEAD</c> that gives way to a populated header built in code (Ruling 6).
    /// </summary>
    internal void ReportNotWritten(GedcomStructure record)
    {
        BeginRecord(record.Xref);
        Report(GedcomDiagnosticCode.NotWrittenInVersion, record.Tag);
    }

    /// <summary>
    /// Raises <see cref="GedcomDiagnosticCode.RepeatedHeaderOrTrailer"/> for a level-0 extension <paramref name="record"/>
    /// that is not written: a repeated <c>HEAD</c> or <c>TRLR</c>, since a file holds one of each (Ruling 6).
    /// </summary>
    internal void ReportRepeated(GedcomStructure record)
    {
        BeginRecord(record.Xref);
        Report(GedcomDiagnosticCode.RepeatedHeaderOrTrailer, record.Tag);
    }

    /// <summary>
    /// Raises <see cref="GedcomDiagnosticCode.ContentNotWritable"/> at the current tag path (the element being written),
    /// with <paramref name="member"/>, the member's model property name (<c>Type.Property</c>), as the message argument,
    /// so the entry is unambiguous at the element's path; property names carry no payload. Content set in code
    /// that no rule of the version written can write as it stands. Nothing is raised during the header dry run.
    /// </summary>
    internal void ReportNotWritable(string member) => Report(GedcomDiagnosticCode.ContentNotWritable, null, DiagnosticArguments.SafeMember(member));

    /// <summary>Returns whether a level-0 <paramref name="record"/> is a <c>HEAD</c> or <c>TRLR</c>, which the document writer places itself.</summary>
    internal static bool IsHeaderOrTrailer(GedcomStructure record) =>
        string.Equals(record.Tag, "HEAD", StringComparison.Ordinal) || string.Equals(record.Tag, "TRLR", StringComparison.Ordinal);

    /// <summary>Returns the text written into the body (for tests).</summary>
    internal string GetText() => string.Create(_body.Length, _body, static (span, body) => body.CopyTo(span));

    /// <summary>Empties the queue for children at <paramref name="level"/>; one pooled queue per level, reused.</summary>
    internal void OpenQueue(int level)
    {
        while (_queues.Count <= level)
        {
            _queues.Add(new WriteQueue());
        }

        _queues[level].Clear();
    }

    /// <summary>Queues <paramref name="item"/> among the children at <paramref name="level"/>.</summary>
    internal void Enqueue(int level, in WriteItem item)
    {
        _queues[level].Add(item);
    }

    /// <summary>Returns the <see cref="WriteItem.ListId"/> for the elements of <paramref name="list"/> among the children at <paramref name="level"/> (see <see cref="WriteQueue.Enter"/>).</summary>
    internal ushort EnterList<TElement>(int level, List<TElement> list, bool oneRule)
        where TElement : GedcomElement =>
        _queues[level].Enter(list, ReadOnlySpan<GedcomElement?>.CastUp<TElement>(CollectionsMarshal.AsSpan(list)), oneRule);

    /// <summary>
    /// Returns the entry at <paramref name="index"/> of <paramref name="list"/>, which is the property
    /// <paramref name="member"/> of <paramref name="owner"/>. Every loop of a write over a list of model objects reads its
    /// entries here, or runs after a check that did, so that a null one is refused with its place and never lost.
    /// </summary>
    /// <exception cref="InvalidOperationException">The entry is null.</exception>
    internal T Entry<T>(List<T> list, int index, object owner, string member)
        where T : class => list[index] ?? throw NullEntry(owner, member, index);

    /// <summary>Queues the extensions of <paramref name="element"/> among its children at <paramref name="level"/>.</summary>
    internal void EnqueueExtensions(GedcomElement element, int level)
    {
        if (element.ExtensionsOrNull is { } extensions)
        {
            EnqueueExtensions(extensions, element, nameof(element.Extensions), level);
        }
    }

    /// <summary>
    /// Queues <paramref name="extensions"/>, the property <paramref name="member"/> of <paramref name="owner"/>, among the
    /// children at <paramref name="level"/>.
    /// </summary>
    internal void EnqueueExtensions(List<GedcomExtension> extensions, GedcomElement owner, string member, int level)
    {
        for (var i = 0; i < extensions.Count; i++)
        {
            var extension = Entry(extensions, i, owner, member);
            Enqueue(level, WriteItem.ForExtension(extension.Structure, extension.SourceOrder));
        }
    }

    /// <summary>
    /// Queues the extension records of <paramref name="document"/>, except a kept <c>HEAD</c> or <c>TRLR</c>: the document writer
    /// writes one header first and one trailer last (Ruling 6).
    /// </summary>
    internal void EnqueueExtensionRecords(GedcomDocument document)
    {
        if (document.ExtensionRecordsOrNull is not { } records)
        {
            return;
        }

        for (var i = 0; i < records.Count; i++)
        {
            var record = Entry(records, i, document, nameof(document.ExtensionRecords));
            if (!IsHeaderOrTrailer(record.Structure))
            {
                Enqueue(0, WriteItem.ForExtension(record.Structure, record.SourceOrder));
            }
        }
    }

    /// <summary>Writes the children queued at <paramref name="level"/> in <see cref="WriteQueue.Arrange"/> order and empties the queue.</summary>
    internal void FlushQueue(int level)
    {
        var queue = _queues[level];
        if (queue.Count > 1)
        {
            queue.Arrange();
        }

        // Writing an item fills the queues of deeper levels only, so this queue is not changed while it is read.
        for (var i = 0; i < queue.Count; i++)
        {
            WriteQueued(queue[i], level);
        }

        queue.Clear();
    }

    /// <summary>
    /// Writes one scalar line now. A pointer value that is not pointer-shaped is written as text with
    /// <see cref="GedcomDiagnosticCode.PointerFlagOnText"/> (Ruling 9).
    /// </summary>
    internal void WriteScalar(int level, string tag, ReadOnlySpan<char> value, bool isPointer)
    {
        if (isPointer && !value.IsEmpty && !GedcomValueCodec.IsXref70(value))
        {
            isPointer = CheckPointer(value, tag);
        }

        _lineTag = tag;
        _writer.WriteLine(level, null, tag, value, isPointer);
    }

    /// <summary>Records that a writer in probe mode would have written something.</summary>
    internal void ProbeHit() => _probeHit = true;

    /// <summary>Starts a probe (Ruling 5).</summary>
    internal void BeginProbe() => _probeHit = false;

    /// <summary>Ends a probe and returns whether its writer would have written anything.</summary>
    internal bool EndProbe()
    {
        var hit = _probeHit;
        _probeHit = false;
        return hit;
    }

    /// <summary>Puts <paramref name="tag"/> on the tag path; pair with <see cref="PopPath"/>.</summary>
    internal void PushPath(string tag) => _path.Add(tag);

    /// <summary>Removes the tag <see cref="PushPath"/> added.</summary>
    internal void PopPath() => _path.RemoveAt(_path.Count - 1);

    /// <summary>
    /// Raises <paramref name="code"/> at the tag path plus <paramref name="tag"/>, with the record xref and no line, and
    /// <paramref name="tag"/> as the message argument. Nothing is raised during the header dry run.
    /// </summary>
    internal void Report(GedcomDiagnosticCode code, string tag) => Report(code, DiagnosticArguments.SafeTag(tag) ?? "?", DiagnosticArguments.SafeTag(tag));

    /// <inheritdoc/>
    void ILineWriterObserver.LineLengthExceeded(GedcomStructure? structure)
    {
        if (structure is null)
        {
            Report(GedcomDiagnosticCode.LineLengthExceeded, _lineTag);
            return;
        }

        ReportInExtension(GedcomDiagnosticCode.LineLengthExceeded, structure);
    }

    /// <inheritdoc/>
    void ILineWriterObserver.PointerFlagOnText(GedcomStructure structure) =>
        ReportInExtension(GedcomDiagnosticCode.PointerFlagOnText, structure);

    /// <inheritdoc/>
    void ILineWriterObserver.InvalidXref(GedcomStructure structure)
    {
        if (_checkXrefs)
        {
            ReportInExtension(GedcomDiagnosticCode.InvalidXref, structure);
        }
    }

    /// <summary>Returns the line writers' chunks to the pool.</summary>
    public void Dispose()
    {
        _body.Dispose();
        _head?.Dispose();
        foreach (var queue in _queues)
        {
            queue.Dispose();
        }
    }

    // Not inlined, so that Entry stays small. The lists of an event's Detail are reached through the event.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private InvalidOperationException NullEntry(object owner, string member, int index)
    {
        var type = owner is IEventDetailOwner && member != nameof(GedcomElement.Extensions) ? nameof(EventDetail) : owner.GetType().Name;
        var place = "";
        if (owner is not GedcomDocument)
        {
            var under = _path.Count > 1 ? " under " + BuildPath(null) : "";
            var record = _recordXref is null ? "" : " in record " + _recordXref;
            place = under.Length + record.Length > 0 ? "," + under + record : "";
        }

        return new InvalidOperationException(type + "." + member + " has a null entry at index " + index.ToString(CultureInfo.InvariantCulture) + place + ".");
    }

    private static bool IsWritableXref(string xref, int level) =>
        xref.Length > 0 && xref[0] == '@' && (xref.AsSpan().IndexOfAny(' ', '\r', '\n') < 0 || (level == 0 && GedcomValueCodec.SpacedXrefLength(xref) == xref.Length));

    private void WriteQueued(in WriteItem item, int level)
    {
        if (item.Structure is { } structure)
        {
            WriteExtension(structure, level);
            return;
        }

        var tag = item.Rule!.Tag;
        if (level > MapContext.MaxModelledLevel)
        {
            // Writing recurses once per level of elements, so it stops where reading does (Ruling 6).
            var record = _recordXref is null ? "" : " in record " + _recordXref;
            throw new InvalidOperationException(
                "A " + (DiagnosticArguments.SafeTag(tag) ?? "?") + " element under " + BuildPath(null) + record
                + " is nested below level 100, the deepest level the model holds, and cannot be written. Content deeper"
                + " than that can be kept as an extension (GedcomExtension).");
        }

        WriteElementLine(level, item.Xref, tag, item.Value, item.IsPointer);
        _path.Add(tag);
        item.Map!.WriteElement(item.Element!, item.Rule.TypeId, item.Rule.PairedTypeId, this, level);
        _path.RemoveAt(_path.Count - 1);
    }

    private void WriteElementLine(int level, string? xref, string tag, string? value, bool isPointer)
    {
        if (level == 0)
        {
            BeginRecord(xref);
        }

        if (xref is not null && !IsWritableXref(xref, level))
        {
            throw new InvalidOperationException(
                "A " + (DiagnosticArguments.SafeTag(tag) ?? "?") + " record has an xref that cannot be written as GEDCOM text: it is empty, does not start with @, or has a line break or a space where GEDCOM 5.5.1 allows none.");
        }

        if (xref is not null && _checkXrefs && !GedcomValueCodec.IsRecordXref70(xref))
        {
            Report(GedcomDiagnosticCode.InvalidXref, tag);
        }

        if (isPointer && !string.IsNullOrEmpty(value) && !GedcomValueCodec.IsXref70(value))
        {
            isPointer = CheckPointer(value, tag);
        }

        _lineTag = tag;
        _writer.WriteLine(level, xref, tag, value.AsSpan(), isPointer);
    }

    // Handles a pointer value that is not a valid 7.0 xref, the one check valid pointers pay for. Returns whether it is
    // written as a pointer: text is not, and is reported; a pointer that only 5.5.1 allows is reported in a 7.0 write.
    private bool CheckPointer(ReadOnlySpan<char> value, string tag)
    {
        if (!GedcomValueCodec.IsPointer(value, Version))
        {
            Report(GedcomDiagnosticCode.PointerFlagOnText, tag);
            return false;
        }

        if (_checkXrefs)
        {
            Report(GedcomDiagnosticCode.InvalidXref, tag);
        }

        return true;
    }

    private void WriteExtension(GedcomStructure structure, int level)
    {
        if (level == 0)
        {
            BeginRecord(structure.Xref);
        }

        if (Version == GedcomSpecVersion.Gedcom70)
        {
            CollectUris(structure);
        }

        _extensionRoot = structure;
        _lineTag = structure.Tag;
        try
        {
            _writer.WriteStructure(structure, level);
        }
        catch (InvalidOperationException exception)
        {
            var where = _path.Count == 0 ? "at level 0" : "under " + BuildPath(null);
            var record = _recordXref is null ? "" : " in record " + _recordXref;
            throw new InvalidOperationException("An extension " + where + record + " cannot be written. " + exception.Message, exception);
        }
        finally
        {
            _extensionRoot = null;
            _extensionPaths = null;
        }
    }

    // In file order, without recursion: an extension can be nested to level 999.
    private void CollectUris(GedcomStructure structure)
    {
        CollectUri(structure);
        if (structure.ChildCount == 0)
        {
            return;
        }

        var work = _uriWork ??= new Stack<GedcomStructure>();
        PushChildren(work, structure);
        while (work.Count > 0)
        {
            var node = work.Pop();
            CollectUri(node);
            PushChildren(work, node);
        }
    }

    private static void PushChildren(Stack<GedcomStructure> work, GedcomStructure structure)
    {
        var children = structure.ChildSpan;
        for (var i = children.Length - 1; i >= 0; i--)
        {
            // The line writer reports a null child, with its path.
            if (children[i] is { } child)
            {
                work.Push(child);
            }
        }
    }

    private void CollectUri(GedcomStructure structure)
    {
        if (structure.ExtensionUri is { } uri)
        {
            _uriByTag ??= new Dictionary<string, string>(StringComparer.Ordinal);
            if (_uriByTag.TryAdd(structure.Tag, uri))
            {
                (_uris ??= []).Add(new KeyValuePair<string, string>(structure.Tag, uri));
            }
        }
    }

    private void BeginRecord(string? xref)
    {
        _recordXref = DiagnosticArguments.SafeXref(xref);
        _path.Clear();
    }

    // A line inside an extension is named by its full path from the extension root, not by the root's tag. The path is
    // looked up only when it will be kept, and each lookup goes on from the last one: an extension can have very many
    // reported lines, and starting from its root for each would take quadratic time.
    private void ReportInExtension(GedcomDiagnosticCode code, GedcomStructure structure)
    {
        if (_quiet)
        {
            return;
        }

        var tag = DiagnosticArguments.SafeTag(structure.Tag);
        if (_extensionRoot is null || _diagnostics.IsFullFor(code))
        {
            Report(code, tag ?? "?", tag);
            return;
        }

        _extensionPaths ??= new StructurePathFinder(_extensionRoot);
        Report(code, _extensionPaths.Find(structure), tag);
    }

    private void Report(GedcomDiagnosticCode code, string? suffix, string? tag)
    {
        if (_quiet)
        {
            return;
        }

        _diagnostics.Add(code, line: null, _recordXref, _diagnostics.IsFullFor(code) ? null : BuildPath(suffix), tag);
    }

    // The dot path of the tag path plus suffix ("?" for an unsafe tag). Built only when a diagnostic is raised.
    private string BuildPath(string? suffix)
    {
        var builder = new StringBuilder();
        foreach (var segment in _path)
        {
            if (builder.Length > 0)
            {
                builder.Append('.');
            }

            builder.Append(DiagnosticArguments.SafeTag(segment) ?? "?");
        }

        if (suffix is not null)
        {
            if (builder.Length > 0)
            {
                builder.Append('.');
            }

            builder.Append(suffix);
        }

        return builder.ToString();
    }
}
