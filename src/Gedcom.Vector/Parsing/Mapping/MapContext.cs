using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>What a <see cref="ChildMapper{T}"/> knows about the child it maps.</summary>
/// <param name="Context">The read context.</param>
/// <param name="Index">The child's index among its parent's children: its <c>SourceOrder</c>.</param>
/// <param name="TypeId">The child's structure type id, from its rule.</param>
/// <param name="Target">The record kind a pointer payload must name, from its rule; null when the rule takes no pointer.</param>
internal readonly record struct MapScope(MapContext Context, int Index, string TypeId, RecordKind? Target = null);

/// <summary>A pointer queued while mapping, checked against the record index when the document is complete.</summary>
/// <param name="Xref">The pointer, verbatim including the <c>@</c> delimiters.</param>
/// <param name="Expected">The record kind the pointer must name.</param>
/// <param name="At">The structure whose payload is the pointer.</param>
/// <param name="RecordXref">The enclosing record's xref, already filtered for diagnostics (null when unsafe or absent).</param>
/// <param name="Record">The enclosing level-0 record, from which a diagnostic's tag path to <paramref name="At"/> can be found.</param>
internal readonly record struct PendingPointer(string Xref, RecordKind Expected, GedcomStructure At, string? RecordXref, GedcomStructure? Record);

/// <summary>
/// The state of one document read shared by every map delegate: the version, the diagnostics, the optional model
/// accounting, the enclosing record and the tag path. Its helpers record each structure exactly once.
/// </summary>
internal sealed class MapContext
{
    private const string VoidPointer = "@VOID@";

    private readonly List<string> _path = new(16);
    private readonly List<PendingPointer> _pointers = [];
    // Records with an xref, in record order, in fixed-size chunks so that growing never copies or leaves garbage.
    private const int ChunkSize = 512;
    private readonly List<(GedcomStructure[] Records, RecordKind[] Kinds)> _indexChunks = [];
    private int _indexedCount;
    private Dictionary<string, RecordKind>? _recordIndex;
    private readonly Dictionary<GedcomStructure, GedcomStructure> _parents = new(ReferenceEqualityComparer.Instance);
    private GedcomStructure? _parentsOf;
    private GedcomSpecVersion _version;

    /// <summary>Creates the context for one read.</summary>
    public MapContext(GedcomSpecVersion version, DiagnosticBag diagnostics, MappingAccounting? accounting)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Version = version;
        Diagnostics = diagnostics;
        Accounting = accounting;
    }

    /// <summary>Gets or sets the GEDCOM version of the file; the reader sets it once the header is read.</summary>
    public GedcomSpecVersion Version
    {
        get => _version;
        set
        {
            _version = value;
            Versions = value == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        }
    }

    /// <summary>Gets <see cref="Version"/> as a rule filter.</summary>
    public GedcomVersions Versions { get; private set; }

    /// <summary>Gets the diagnostics of the read.</summary>
    public DiagnosticBag Diagnostics { get; }

    /// <summary>Gets the model accounting, or null when it is off.</summary>
    public MappingAccounting? Accounting { get; }

    /// <summary>Gets the level-0 record being mapped.</summary>
    public GedcomStructure? CurrentRecord { get; private set; }

    /// <summary>Gets the xref of the record being mapped, filtered for diagnostics.</summary>
    public string? RecordXref { get; private set; }

    /// <summary>Gets how many times the record index dictionary was built (a test counter).</summary>
    internal int RecordIndexBuilds { get; private set; }

    /// <summary>Gets the slot count of the record index dictionary, 0 before it is built (a test check).</summary>
    internal int RecordIndexCapacity => _recordIndex?.EnsureCapacity(0) ?? 0;

    /// <summary>Gets how many diagnostic tag paths were built from the record index (a test counter).</summary>
    internal int PathsBuilt { get; private set; }

    /// <summary>Gets how many per-record parent maps were built for pointer paths (a test counter).</summary>
    internal int ParentMapBuilds { get; private set; }

    /// <summary>Gets the pointers queued so far, in the order met.</summary>
    public IReadOnlyList<PendingPointer> Pointers => _pointers;

    /// <summary>Starts a level-0 record: sets the record and its xref and empties the tag path.</summary>
    public void BeginRecord(GedcomStructure record)
    {
        ArgumentNullException.ThrowIfNull(record);
        CurrentRecord = record;
        RecordXref = DiagnosticArguments.SafeXref(record.Xref);
        _path.Clear();
    }

    /// <summary>
    /// Maps <paramref name="child"/> into <paramref name="element"/>: sets its <see cref="GedcomElement.SourceOrder"/>
    /// to the child's index, records the child as modelled, and maps its children with <paramref name="map"/> (unmatched
    /// ones go to <see cref="GedcomElement.Extensions"/>) with the child's tag on the path.
    /// </summary>
    /// <returns><paramref name="element"/>, for the delegate to store.</returns>
    public TElement Element<TElement>(GedcomStructure child, MapScope scope, TElement element, StructureMap<TElement> map)
        where TElement : GedcomElement
    {
        element.SourceOrder = scope.Index;
        Accounting?.Record(child, MappingDisposition.Modelled);
        _path.Add(child.Tag);
        map.MapChildren(element, child, scope.TypeId, this, ElementSink<TElement>.Keep);
        _path.RemoveAt(_path.Count - 1);
        return element;
    }

    /// <summary>
    /// Maps a level-0 <paramref name="record"/> into <paramref name="element"/> as <see cref="Element{TElement}"/> does, after
    /// setting <see cref="GedcomRecord.Xref"/> to the record's xref (empty when it has none), adding the xref to the record
    /// index as <paramref name="kind"/> (see <see cref="IndexRecord"/>) and raising
    /// <see cref="GedcomDiagnosticCode.MissingRecordXref"/> when a typed record has no xref.
    /// </summary>
    /// <returns><paramref name="element"/>, for the delegate to store.</returns>
    public TRecord MapRecord<TRecord>(GedcomStructure record, MapScope scope, TRecord element, StructureMap<TRecord> map, RecordKind kind)
        where TRecord : GedcomRecord
    {
        element.Xref = record.Xref ?? "";
        if (string.IsNullOrEmpty(record.Xref) && kind != RecordKind.Extension)
        {
            ReportRecord(GedcomDiagnosticCode.MissingRecordXref, record);
        }

        IndexRecord(record, kind);
        return Element(record, scope, element, map);
    }

    /// <summary>
    /// Adds the xref of the level-0 <paramref name="record"/> to the record index as <paramref name="kind"/> (a record
    /// kept as an extension is <see cref="RecordKind.Extension"/>). A record without an xref is not indexed. The
    /// dictionary is built once in <see cref="ResolvePointers"/> at its exact size: an xref already in it keeps its first
    /// entry and raises <see cref="GedcomDiagnosticCode.DuplicateXref"/> on the later record, in record order.
    /// </summary>
    public void IndexRecord(GedcomStructure record, RecordKind kind)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (!string.IsNullOrEmpty(record.Xref))
        {
            var slot = _indexedCount % ChunkSize;
            if (slot == 0)
            {
                _indexChunks.Add((new GedcomStructure[ChunkSize], new RecordKind[ChunkSize]));
            }

            var chunk = _indexChunks[^1];
            chunk.Records[slot] = record;
            chunk.Kinds[slot] = kind;
            _indexedCount++;
        }
    }

    // Builds the index once, at its exact size, in record order; a later record with a taken xref raises DuplicateXref.
    private Dictionary<string, RecordKind> BuildRecordIndex()
    {
        RecordIndexBuilds++;
        var index = new Dictionary<string, RecordKind>(_indexedCount, StringComparer.Ordinal);
        for (var i = 0; i < _indexedCount; i++)
        {
            var (records, kinds) = _indexChunks[i / ChunkSize];
            var record = records[i % ChunkSize];
            if (!index.TryAdd(record.Xref!, kinds[i % ChunkSize]))
            {
                ReportRecord(GedcomDiagnosticCode.DuplicateXref, record);
            }
        }

        return index;
    }

    /// <summary>
    /// Checks every queued pointer against the record index, in one pass: <c>@VOID@</c> is accepted, a pointer to no
    /// record raises <see cref="GedcomDiagnosticCode.DanglingPointer"/>, and one to a record of another kind raises
    /// <see cref="GedcomDiagnosticCode.PointerTargetMismatch"/>. Call once, after every record is mapped.
    /// </summary>
    public void ResolvePointers()
    {
        var index = _recordIndex = BuildRecordIndex();
        foreach (var pointer in _pointers)
        {
            if (string.Equals(pointer.Xref, VoidPointer, StringComparison.Ordinal))
            {
                continue;
            }

            if (!index.TryGetValue(pointer.Xref, out var actual))
            {
                ReportPointer(GedcomDiagnosticCode.DanglingPointer, pointer);
            }
            else if (actual != pointer.Expected)
            {
                ReportPointer(GedcomDiagnosticCode.PointerTargetMismatch, pointer);
            }
        }
    }

    /// <summary>
    /// Accepts <paramref name="child"/> as a scalar when every substructure's tag is in
    /// <paramref name="allowedSubTags"/>, appears once and has no children: records the child and those substructures
    /// as modelled and returns true, and the caller reads their values. Otherwise keeps the whole child as an extension
    /// of <paramref name="parent"/> with <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/> and returns false.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="allowedSubTags"/> holds more than 64 tags.</exception>
    public bool Leaf(GedcomStructure child, GedcomElement parent, MapScope scope, ReadOnlySpan<string> allowedSubTags)
    {
        var subs = child.Children;
        if (subs.Count > 0)
        {
            if (allowedSubTags.Length > 64)
            {
                throw new ArgumentException("A leaf allows at most 64 substructure tags.", nameof(allowedSubTags));
            }

            ulong seen = 0;
            foreach (var sub in subs)
            {
                var at = IndexOf(allowedSubTags, sub.Tag);
                if (at < 0 || sub.Children.Count > 0 || (seen & (1UL << at)) != 0)
                {
                    KeepExtension(child, parent, scope.Index);
                    Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
                    return false;
                }

                seen |= 1UL << at;
            }
        }

        if (Accounting is { } accounting)
        {
            accounting.Record(child, MappingDisposition.Modelled);
            foreach (var sub in subs)
            {
                accounting.Record(sub, MappingDisposition.Modelled);
            }
        }

        return true;
    }

    /// <summary>
    /// Accepts <paramref name="child"/> as one scalar value whose substructures are leaves declared as rules of
    /// <paramref name="map"/> (so the spec coverage tests see them), such as a <c>DATE</c> with its <c>TIME</c>. Unlike
    /// <see cref="Leaf"/>, the allowed tags follow the read's version. When every substructure is accepted (see
    /// <see cref="StructureMap{T}.AcceptsAsLeaves"/>), records the child and its substructures as modelled, passes each
    /// substructure to its rule's delegate to fill <paramref name="parts"/>, and returns true; the caller then builds
    /// the value from <paramref name="parts"/>. Otherwise keeps the whole child as an extension of
    /// <paramref name="parent"/> with <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/> and returns false.
    /// </summary>
    public bool Scalar<TParts>(GedcomStructure child, GedcomElement parent, MapScope scope, StructureMap<TParts> map, TParts parts)
        where TParts : class
    {
        if (!map.AcceptsAsLeaves(child, scope.TypeId, Versions))
        {
            KeepExtension(child, parent, scope.Index);
            Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return false;
        }

        Accounting?.Record(child, MappingDisposition.Modelled);
        _path.Add(child.Tag);
        map.MapLeaves(parts, child, scope.TypeId, this);
        _path.RemoveAt(_path.Count - 1);
        return true;
    }

    /// <summary>
    /// Puts <paramref name="tag"/> on the diagnostic tag path while the substructures of a structure that is not an
    /// element (a nested scalar's sub-leaf) are read; pair with <see cref="PopPath"/>.
    /// </summary>
    internal void PushPath(string tag) => _path.Add(tag);

    /// <summary>Removes the tag <see cref="PushPath"/> added.</summary>
    internal void PopPath() => _path.RemoveAt(_path.Count - 1);

    /// <summary>
    /// Keeps <paramref name="child"/> verbatim as an extension of <paramref name="parent"/> at <paramref name="index"/>,
    /// for a delegate that rejects a child its rule matched (raise the diagnostic with <see cref="Report"/>).
    /// </summary>
    public void KeepExtension(GedcomStructure child, GedcomElement parent, int index)
    {
        Accounting?.Record(child, MappingDisposition.Extension);
        parent.Extensions.Add(new GedcomExtension { Structure = child, SourceOrder = index });
    }

    /// <summary>
    /// Parses the payload of <paramref name="child"/>, keeping its text. Raises
    /// <see cref="GedcomDiagnosticCode.UnknownEnumValue"/> when any of it is outside the enumeration, except for values
    /// starting with <c>_</c> (extension values, checked token by token in a list such as <c>RESN</c>) and, for
    /// <see cref="AssociationRole"/> in 5.5.1, a parenthesised role descriptor such as <c>(Witness)</c>, and, for
    /// <see cref="NameType"/> in 5.5.1, any user-defined text (the 5.5.1 grammar allows it).
    /// The caller records the child (normally with <see cref="Leaf"/>).
    /// </summary>
    public GedcomEnumValue<TEnum> Enum<TEnum>(GedcomStructure child)
        where TEnum : struct, System.Enum
    {
        var value = GedcomEnumValue.Parse<TEnum>(child.Value ?? "");
        if (value.HasUnknownStandardToken
            && !(typeof(TEnum) == typeof(AssociationRole) && IsRoleDescriptor(value.Raw))
            && !(typeof(TEnum) == typeof(NameType) && Versions == GedcomVersions.V551))
        {
            Report(GedcomDiagnosticCode.UnknownEnumValue, child);
        }

        return value;
    }

    /// <summary>
    /// Queues the pointer payload of <paramref name="child"/> to be checked once every record is read. The record kind
    /// it must name is the rule's <see cref="ChildRule.Target"/>, carried in <paramref name="scope"/>, so the two
    /// cannot drift.
    /// </summary>
    /// <exception cref="InvalidOperationException">The rule has no target, or the payload is not a pointer.</exception>
    public void Pointer(GedcomStructure child, MapScope scope)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (scope.Target is not { } expected)
        {
            throw new InvalidOperationException("The rule for " + scope.TypeId + " takes no pointer.");
        }

        if (!child.ValueIsPointer || child.Value is not { } xref)
        {
            throw new InvalidOperationException("Only a pointer payload can be queued; the rule for " + scope.TypeId + " got another kind.");
        }

        _pointers.Add(new PendingPointer(xref, expected, child, RecordXref, CurrentRecord));
    }

    /// <summary>
    /// Raises <paramref name="code"/> at <paramref name="at"/>, a child of the structure on top of the tag path: its
    /// line, the record xref, the path ending in its tag, and its tag as the message argument.
    /// </summary>
    public GedcomDiagnostic Report(GedcomDiagnosticCode code, GedcomStructure at) =>
        Diagnostics.Add(code, at.SourceLine, RecordXref, Diagnostics.IsFull ? null : PathTo(at.Tag), DiagnosticArguments.SafeTag(at.Tag));

    private void ReportRecord(GedcomDiagnosticCode code, GedcomStructure record)
    {
        var tag = DiagnosticArguments.SafeTag(record.Tag);
        Diagnostics.Add(code, record.SourceLine, DiagnosticArguments.SafeXref(record.Xref), tag ?? "?", tag);
    }

    private void ReportPointer(GedcomDiagnosticCode code, in PendingPointer pointer)
    {
        var at = pointer.At;
        var path = Diagnostics.IsFull ? null : PathFromRecord(pointer.Record, at);
        Diagnostics.Add(code, at.SourceLine, pointer.RecordXref, path, DiagnosticArguments.SafeTag(at.Tag));
    }

    // The dot path from the record's tag down to target. The parent of every structure of a record is found in one walk,
    // built on the record's first diagnostic and reused for the rest of its pointers (pointers are queued record by
    // record), so the work is linear in the record plus the depth of each path. Falls back to the target's own tag when
    // the record is unknown or does not hold the target.
    private string PathFromRecord(GedcomStructure? record, GedcomStructure target)
    {
        PathsBuilt++;
        if (record is null)
        {
            return DiagnosticArguments.SafeTag(target.Tag) ?? "?";
        }

        if (!ReferenceEquals(_parentsOf, record))
        {
            BuildParents(record);
        }

        var depth = 1;
        for (var node = target; !ReferenceEquals(node, record); depth++)
        {
            if (!_parents.TryGetValue(node, out var parent))
            {
                return DiagnosticArguments.SafeTag(target.Tag) ?? "?";
            }

            node = parent;
        }

        var tags = new string[depth];
        var current = target;
        for (var i = depth - 1; i >= 0; i--)
        {
            tags[i] = DiagnosticArguments.SafeTag(current.Tag) ?? "?";
            if (i > 0)
            {
                current = _parents[current];
            }
        }

        return string.Join('.', tags);
    }

    private void BuildParents(GedcomStructure record)
    {
        ParentMapBuilds++;
        _parents.Clear();
        _parentsOf = record;
        var pending = new Stack<GedcomStructure>();
        pending.Push(record);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            foreach (var child in node.Children)
            {
                _parents[child] = node;
                pending.Push(child);
            }
        }
    }

    // A 5.5.1 ROLE payload may be a free-text descriptor in parentheses, such as "(Witness)".
    private bool IsRoleDescriptor(string raw)
    {
        var text = raw.AsSpan().Trim();
        return Versions == GedcomVersions.V551 && text.Length >= 2 && text[0] == '(' && text[^1] == ')';
    }

    private string PathTo(string tag)
    {
        var builder = new StringBuilder();
        foreach (var segment in _path)
        {
            builder.Append(DiagnosticArguments.SafeTag(segment) ?? "?").Append('.');
        }

        return builder.Append(DiagnosticArguments.SafeTag(tag) ?? "?").ToString();
    }

    private static int IndexOf(ReadOnlySpan<string> tags, string tag)
    {
        for (var i = 0; i < tags.Length; i++)
        {
            if (string.Equals(tags[i], tag, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static class ElementSink<TElement>
        where TElement : GedcomElement
    {
        internal static readonly Action<TElement, GedcomExtension> Keep = static (element, extension) => element.Extensions.Add(extension);
    }
}
