using Gedcom.Vector.Dates;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>What a <see cref="ChildMapper{T}"/> knows about the child it maps.</summary>
/// <param name="Context">The read context.</param>
/// <param name="Index">The child's index among its parent's children: its <c>SourceOrder</c>.</param>
/// <param name="TypeId">The child's structure type id, from its rule.</param>
/// <param name="Target">The record kind a pointer payload must name, from its rule; null when the rule takes no pointer.</param>
/// <param name="Repeated">True when the child repeats a single rule that overflows to a list (<see cref="ChildRule.OverflowsToList"/>): its delegate raises <see cref="GedcomDiagnosticCode.RepeatedBeyondCardinality"/> once it has mapped the repeat.</param>
internal readonly record struct MapScope(MapContext Context, int Index, string TypeId, RecordKind? Target = null, bool Repeated = false);

/// <summary>A pointer queued while mapping, checked against the record index when the document is complete.</summary>
/// <param name="Xref">The pointer, verbatim including the <c>@</c> delimiters.</param>
/// <param name="Expected">The record kind the pointer must name.</param>
/// <param name="Line">The source line of the structure whose payload is the pointer, 0 for none.</param>
/// <param name="Context">
/// The id of the diagnostic's context in the read's pointer contexts (<see cref="MapContext.PointerContexts"/>): that
/// structure's tag and the enclosing record's xref, already filtered for diagnostics (null when unsafe or absent), and
/// the diagnostic tag path ending in that structure's tag, captured when the pointer was queued and shared by every
/// pointer with the same path (null when the diagnostics were already full then). The structure itself is not kept, so
/// its record's raw tree can be collected once mapped.
/// </param>
internal readonly record struct PendingPointer(string Xref, RecordKind Expected, int Line, int Context);

/// <summary>
/// What the record index keeps of a level-0 record: its xref, pooled tag, source line (0 when it has none) and kind, for
/// the DuplicateXref diagnostic. Keeping these values rather than the record lets each record's raw tree be collected as
/// soon as it is mapped.
/// </summary>
internal readonly record struct IndexedRecord(string Xref, string Tag, int Line, RecordKind Kind);

/// <summary>
/// The state of one document read shared by every map delegate: the version, the diagnostics, the optional model
/// accounting, the enclosing record and the tag path. Its helpers record each structure exactly once.
/// </summary>
internal sealed class MapContext
{
    /// <summary>
    /// The deepest level the model holds (Plan 6b Ruling 6). A structure below it is kept whole as an extension of its
    /// parent with <see cref="GedcomDiagnosticCode.NestingTooDeep"/>, so mapping recurses at most this deep; the converter
    /// does not convert below it either, and the writer writes no modelled element below it.
    /// </summary>
    internal const int MaxModelledLevel = 100;

    private const string VoidPointer = "@VOID@";

    // The most distinct diagnostic tag paths kept; a path beyond it is still built, just not shared.
    private const int MaxInternedPaths = 4096;

    private readonly List<string> _path = new(16);
    private readonly ChunkedList<PendingPointer> _pointers = new();
    // The contexts the pointers' diagnostics are raised with; apart from the value checks', which a document may keep.
    private readonly DiagnosticContexts _pointerContexts = new();
    // Records with an xref, in record order, in fixed-size chunks so that growing never copies or leaves garbage.
    private readonly ChunkedList<IndexedRecord> _indexed = new();
    private Dictionary<string, RecordKind>? _recordIndex;
    // Diagnostic tag paths, each built once and shared; looked up from _pathBuffer without allocating a key.
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> _pathLookup;
    private char[] _pathBuffer = new char[128];

    // Parses of the date texts checked so far under Full, so each distinct text is parsed once per read.
    private readonly DateParseCache _dates = new();
    // The value checks queued under OnAccess, in mapping order.
    private readonly ValueCheckQueue _pendingValueChecks = new();
    private GedcomSpecVersion _version;

    /// <summary>Creates the context for one read.</summary>
    public MapContext(GedcomSpecVersion version, DiagnosticBag diagnostics, MappingAccounting? accounting)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        Version = version;
        Diagnostics = diagnostics;
        Accounting = accounting;
        _pathLookup = _paths.GetAlternateLookup<ReadOnlySpan<char>>();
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

    /// <summary>
    /// Gets when the date, time and age values are checked: <see cref="GedcomValueChecks.Full"/> parses and
    /// checks them as they are mapped; <see cref="GedcomValueChecks.OnAccess"/> parses nothing and queues each check in
    /// <see cref="PendingValueChecks"/>, for <see cref="DeferredValueChecks"/> to run when the document's diagnostics are
    /// first read; <see cref="GedcomValueChecks.None"/> neither parses nor checks them. Any other value acts as
    /// <see cref="GedcomValueChecks.Full"/>.
    /// </summary>
    public GedcomValueChecks ValueChecks { get; init; } = GedcomValueChecks.Full;

    /// <summary>
    /// Gets the value checks queued under <see cref="GedcomValueChecks.OnAccess"/>, in mapping order; empty under any
    /// other <see cref="ValueChecks"/>.
    /// </summary>
    public ValueCheckQueue PendingValueChecks => _pendingValueChecks;

    /// <summary>
    /// Checks a mapped date as <see cref="ValueChecks"/> says: under <see cref="GedcomValueChecks.Full"/> gives it its
    /// parse (shared by equal date texts) and reports its <see cref="Mapping.ValueChecks.DateCode(GedcomDate, string, GedcomSpecVersion)"/> at
    /// <paramref name="at"/>; under <see cref="GedcomValueChecks.OnAccess"/> queues that check.
    /// </summary>
    public void CheckDate(GedcomDate date, GedcomStructure at, string typeId)
    {
        switch (ValueChecks)
        {
            case GedcomValueChecks.None:
                return;
            case GedcomValueChecks.OnAccess:
                Queue(date, at, Mapping.ValueChecks.Position(typeId));
                return;
        }

        _dates.Parse(date);
        if (Mapping.ValueChecks.DateCode(date, typeId, Version) is { } code)
        {
            Report(code, at);
        }
    }

    /// <summary>
    /// Checks a mapped time as <see cref="ValueChecks"/> says: under <see cref="GedcomValueChecks.Full"/> reports its
    /// <see cref="Mapping.ValueChecks.TimeCode"/> at <paramref name="at"/>; under <see cref="GedcomValueChecks.OnAccess"/>
    /// queues that check.
    /// </summary>
    public void CheckTime(GedcomTime time, GedcomStructure at)
    {
        switch (ValueChecks)
        {
            case GedcomValueChecks.None:
                return;
            case GedcomValueChecks.OnAccess:
                Queue(time, at, DatePosition.Any);
                return;
        }

        if (Mapping.ValueChecks.TimeCode(time, Version) is { } code)
        {
            Report(code, at);
        }
    }

    /// <summary>
    /// Checks a mapped age as <see cref="ValueChecks"/> says: under <see cref="GedcomValueChecks.Full"/> reports its
    /// <see cref="Mapping.ValueChecks.AgeCode"/> at <paramref name="at"/>; under <see cref="GedcomValueChecks.OnAccess"/>
    /// queues that check.
    /// </summary>
    public void CheckAge(GedcomAge age, GedcomStructure at)
    {
        switch (ValueChecks)
        {
            case GedcomValueChecks.None:
                return;
            case GedcomValueChecks.OnAccess:
                Queue(age, at, DatePosition.Any);
                return;
        }

        if (Mapping.ValueChecks.AgeCode(age, Version) is { } code)
        {
            Report(code, at);
        }
    }

    // Queues the check of a value at `at`, a child of the structure on top of the tag path, with what Report would give
    // its diagnostic now and the position it would take. The path is not built once the diagnostics are full: no value
    // code is always kept, so a diagnostic queued then is suppressed when the checks run.
    private void Queue(object value, GedcomStructure at, DatePosition position) =>
        _pendingValueChecks.Add(new PendingValueCheck(
            value,
            position,
            Version,
            at.SourceLine ?? 0,
            _pendingValueChecks.Contexts.ContextId(DiagnosticArguments.SafeTag(at.Tag), RecordXref, Diagnostics.IsFull ? null : InternPath(at.Tag)),
            Diagnostics.Position));

    /// <summary>Gets the diagnostics of the read.</summary>
    public DiagnosticBag Diagnostics { get; }

    /// <summary>Gets the model accounting, or null when it is off.</summary>
    public MappingAccounting? Accounting { get; }

    /// <summary>
    /// Gets the pool the read's raw structures come from, or null when there is none. Every raw structure the model keeps
    /// goes through <see cref="Keep"/>, so the pool never takes it back.
    /// </summary>
    internal RawNodePool? NodePool { get; init; }

    /// <summary>Marks <paramref name="structure"/>, which the model now holds, as kept by the node pool, if there is one.</summary>
    internal void Keep(GedcomStructure structure) => NodePool?.Keep(structure);

    /// <summary>Gets the xref of the record being mapped, filtered for diagnostics.</summary>
    public string? RecordXref { get; private set; }

    /// <summary>Gets how many times the record index dictionary was built (a test counter).</summary>
    internal int RecordIndexBuilds { get; private set; }

    /// <summary>Gets the slot count of the record index dictionary, 0 before it is built (a test check).</summary>
    internal int RecordIndexCapacity => _recordIndex?.EnsureCapacity(0) ?? 0;

    /// <summary>Gets how many diagnostic tag path strings were built: once per distinct path (a test counter).</summary>
    internal int PathsBuilt { get; private set; }

    /// <summary>Gets how many diagnostic tag paths were looked up, built or not (a test counter).</summary>
    internal int PathLookups { get; private set; }

    /// <summary>
    /// Gets the level of the children being mapped: the number of tags on the path. A record is at level 0, so its
    /// children are mapped at level 1.
    /// </summary>
    internal int Depth => _path.Count;

    /// <summary>
    /// Gets or sets structures already reported with <see cref="GedcomDiagnosticCode.NestingTooDeep"/> (by a
    /// conversion's rows), which are kept for their depth without a second report; null for a read.
    /// </summary>
    internal IReadOnlySet<GedcomStructure>? ReportedTooDeep { get; init; }

    /// <summary>Gets the pointers queued so far, in the order met.</summary>
    public IReadOnlyList<PendingPointer> Pointers => _pointers;

    /// <summary>Gets the contexts the queued pointers' <see cref="PendingPointer.Context"/> ids name.</summary>
    internal DiagnosticContexts PointerContexts => _pointerContexts;

    /// <summary>Starts a level-0 record: sets the record and its xref and empties the tag path.</summary>
    public void BeginRecord(GedcomStructure record)
    {
        ArgumentNullException.ThrowIfNull(record);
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
            _indexed.Add(new IndexedRecord(record.Xref, record.Tag, record.SourceLine ?? 0, kind));
        }
    }

    /// <summary>
    /// Appends the records indexed and the pointers queued by <paramref name="chunk"/>, the context of a run of records
    /// read on their own after the ones this context has, so that one <see cref="ResolvePointers"/> here sees them all in
    /// file order; each pointer's context id is moved by this context's count of pointer contexts. Its queued value checks
    /// are not taken, as their positions are the chunk's, but their contexts are: the caller adds the returned offset to
    /// each check's context id as it takes it into <see cref="PendingValueChecks"/>.
    /// </summary>
    /// <returns>What to add to a context id of one of the chunk's value checks to make it an id of this context's.</returns>
    internal int Append(MapContext chunk)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        for (var i = 0; i < chunk._indexed.Count; i++)
        {
            _indexed.Add(chunk._indexed.ItemAt(i));
        }

        var offset = _pointerContexts.Append(chunk._pointerContexts);
        for (var i = 0; i < chunk._pointers.Count; i++)
        {
            var pointer = chunk._pointers.ItemAt(i);
            _pointers.Add(pointer with { Context = pointer.Context + offset });
        }

        return _pendingValueChecks.Contexts.Append(chunk._pendingValueChecks.Contexts);
    }

    // Builds the index once, at its exact size, in record order; a later record with a taken xref raises DuplicateXref.
    private Dictionary<string, RecordKind> BuildRecordIndex()
    {
        RecordIndexBuilds++;
        var index = new Dictionary<string, RecordKind>(_indexed.Count, StringComparer.Ordinal);
        for (var i = 0; i < _indexed.Count; i++)
        {
            ref readonly var record = ref _indexed.ItemAt(i);
            if (!index.TryAdd(record.Xref, record.Kind))
            {
                var tag = DiagnosticArguments.SafeTag(record.Tag);
                Diagnostics.Add(GedcomDiagnosticCode.DuplicateXref, record.Line == 0 ? null : record.Line, DiagnosticArguments.SafeXref(record.Xref), tag ?? "?", tag);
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
        for (var i = 0; i < _pointers.Count; i++)
        {
            ref readonly var pointer = ref _pointers.ItemAt(i);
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
    /// Raises <see cref="GedcomDiagnosticCode.RepeatedBeyondCardinality"/> for <paramref name="child"/> when its rule
    /// reported it as a repeat (<see cref="MapScope.Repeated"/>). An overflowing rule's delegate calls this once it has
    /// mapped the repeat, so a repeat it keeps whole instead raises only that reason.
    /// </summary>
    public void ReportRepeated(GedcomStructure child, MapScope scope)
    {
        if (scope.Repeated)
        {
            Report(GedcomDiagnosticCode.RepeatedBeyondCardinality, child);
        }
    }

    /// <summary>
    /// Accepts <paramref name="child"/> as a leaf, a structure with no substructures: records it as modelled and returns
    /// true, and the caller reads its payload. A child with any substructure is kept whole as an extension of
    /// <paramref name="parent"/> with <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/>, and false is returned.
    /// A value whose substructures the model holds (a <c>DATE</c> with its <c>TIME</c>) uses <see cref="Scalar{TParts}"/>.
    /// </summary>
    public bool Leaf(GedcomStructure child, GedcomElement parent, MapScope scope)
    {
        if (child.ChildCount > 0)
        {
            KeepExtension(child, parent, scope.Index);
            Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return false;
        }

        Accounting?.Record(child, MappingDisposition.Modelled);
        return true;
    }

    /// <summary>
    /// Accepts <paramref name="child"/> as one scalar value whose substructures are leaves declared as rules of
    /// <paramref name="map"/> (so the spec coverage tests see them), such as a <c>DATE</c> with its <c>TIME</c>; the
    /// allowed tags follow the read's version. A child with no substructures is recorded as modelled at once, with
    /// <paramref name="parts"/> null, and true is returned. Otherwise, when every substructure is accepted (see
    /// <see cref="StructureMap{T}.AcceptsAsLeaves"/>), creates <paramref name="parts"/>, records the child and its
    /// substructures as modelled, passes each substructure to its rule's delegate to fill <paramref name="parts"/>, and
    /// returns true; the caller then builds the value from them. Otherwise keeps the whole child as an extension of
    /// <paramref name="parent"/> with <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/> and returns false.
    /// </summary>
    public bool Scalar<TParts>(GedcomStructure child, GedcomElement parent, MapScope scope, StructureMap<TParts> map, out TParts? parts)
        where TParts : class, new()
    {
        parts = null;
        if (child.ChildCount == 0)
        {
            Accounting?.Record(child, MappingDisposition.Modelled);
            return true;
        }

        if (!map.AcceptsAsLeaves(child, scope.TypeId, Versions))
        {
            KeepExtension(child, parent, scope.Index);
            Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return false;
        }

        parts = new TParts();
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
        Keep(child);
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
    /// Parses the payload of <paramref name="child"/> as a comma separated list of enumeration values (Ruling 10): each
    /// non-empty token, trimmed, is parsed on its own and added to <paramref name="values"/>, keeping its text. Raises
    /// <see cref="GedcomDiagnosticCode.UnknownEnumValue"/> once when any token is outside the enumeration, except tokens
    /// starting with <c>_</c> (extension values). The caller records the child.
    /// </summary>
    public void EnumList<TEnum>(GedcomStructure child, List<GedcomEnumValue<TEnum>> values)
        where TEnum : struct, System.Enum
    {
        var remaining = (child.Value ?? "").AsSpan();
        var unknown = false;
        while (!remaining.IsEmpty)
        {
            var comma = remaining.IndexOf(',');
            var token = (comma < 0 ? remaining : remaining[..comma]).Trim();
            remaining = comma < 0 ? default : remaining[(comma + 1)..];
            if (token.IsEmpty)
            {
                continue;
            }

            var value = GedcomEnumValue.Parse<TEnum>(token.ToString());
            unknown |= value.HasUnknownStandardToken;
            values.Add(value);
        }

        if (unknown)
        {
            Report(GedcomDiagnosticCode.UnknownEnumValue, child);
        }
    }

    /// <summary>
    /// Queues the pointer payload of <paramref name="child"/>, a child of the structure on top of the tag path, to be
    /// checked once every record is read. The record kind it must name is the rule's <see cref="ChildRule.Target"/>,
    /// carried in <paramref name="scope"/>, so the two cannot drift. The diagnostic tag path is captured now from the
    /// shared path table (no allocation when the path was seen before), unless the diagnostics are already full.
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

        var context = _pointerContexts.ContextId(DiagnosticArguments.SafeTag(child.Tag), RecordXref, Diagnostics.IsFull ? null : InternPath(child.Tag));
        _pointers.Add(new PendingPointer(xref, expected, child.SourceLine ?? 0, context));
    }

    /// <summary>
    /// Raises <paramref name="code"/> at <paramref name="at"/>, a child of the structure on top of the tag path: its
    /// line, the record xref, the path ending in its tag, and its tag as the message argument.
    /// </summary>
    public GedcomDiagnostic Report(GedcomDiagnosticCode code, GedcomStructure at) =>
        Diagnostics.Add(code, at.SourceLine, RecordXref, Diagnostics.IsFullFor(code) ? null : InternPath(at.Tag), DiagnosticArguments.SafeTag(at.Tag));

    private void ReportRecord(GedcomDiagnosticCode code, GedcomStructure record)
    {
        var tag = DiagnosticArguments.SafeTag(record.Tag);
        Diagnostics.Add(code, record.SourceLine, DiagnosticArguments.SafeXref(record.Xref), tag ?? "?", tag);
    }

    private void ReportPointer(GedcomDiagnosticCode code, in PendingPointer pointer)
    {
        // The path was captured when the pointer was queued (null when the diagnostics were full then).
        ref readonly var context = ref _pointerContexts.At(pointer.Context);
        Diagnostics.Add(code, pointer.Line == 0 ? null : pointer.Line, context.RecordXref, context.Path, context.Tag);
    }

    // A 5.5.1 ROLE payload may be a free-text descriptor in parentheses, such as "(Witness)".
    private bool IsRoleDescriptor(string raw)
    {
        var text = raw.AsSpan().Trim();
        return Versions == GedcomVersions.V551 && text.Length >= 2 && text[0] == '(' && text[^1] == ')';
    }

    // The dot path of the tag path plus tag ("?" for an unsafe tag), written into a reusable buffer and looked up in the
    // path table, so each distinct path string is built once per read and a repeated path allocates nothing.
    private string InternPath(string tag)
    {
        PathLookups++;
        var length = 0;
        foreach (var segment in _path)
        {
            length = AppendSegment(length, segment);
            length = AppendChar(length, '.');
        }

        length = AppendSegment(length, tag);
        var key = _pathBuffer.AsSpan(0, length);
        if (_pathLookup.TryGetValue(key, out var path))
        {
            return path;
        }

        PathsBuilt++;
        path = key.ToString();
        if (_paths.Count < MaxInternedPaths)
        {
            _paths.Add(path, path);
        }

        return path;
    }

    private int AppendSegment(int length, string tag)
    {
        var safe = DiagnosticArguments.SafeTag(tag) ?? "?";
        EnsureBuffer(length + safe.Length);
        safe.CopyTo(_pathBuffer.AsSpan(length));
        return length + safe.Length;
    }

    private int AppendChar(int length, char c)
    {
        EnsureBuffer(length + 1);
        _pathBuffer[length] = c;
        return length + 1;
    }

    private void EnsureBuffer(int needed)
    {
        if (needed > _pathBuffer.Length)
        {
            Array.Resize(ref _pathBuffer, Math.Max(needed, _pathBuffer.Length * 2));
        }
    }

    private static class ElementSink<TElement>
        where TElement : GedcomElement
    {
        internal static readonly Action<TElement, GedcomExtension> Keep = static (element, extension) => element.Extensions.Add(extension);
    }
}
