using System.Collections.Frozen;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The payload shape a <see cref="ChildRule"/> accepts.</summary>
internal enum PointerShape
{
    /// <summary>The payload is not a pointer (text, or no payload).</summary>
    None,

    /// <summary>
    /// The structure takes no payload at all (its 7.0 <c>payloads.tsv</c> row is empty): any payload, text or pointer,
    /// is the wrong shape. A null payload and an empty string are both no payload.
    /// </summary>
    Empty,

    /// <summary>The payload must be a pointer (<c>@X1@</c>, or <c>@VOID@</c>).</summary>
    Required,

    /// <summary>
    /// The payload may be a pointer, text or nothing: the 5.5.1 <c>NOTE</c> and <c>SOUR</c>, which are either a pointer
    /// or an inline structure. The map delegate tells the forms apart.
    /// </summary>
    Optional,

    /// <summary>
    /// The payload may be a pointer or nothing, but not text: the 5.5.1 <c>OBJE</c> and <c>REPO</c>, whose inline form has
    /// no payload.
    /// </summary>
    PointerOrEmpty,
}

/// <summary>Maps one child structure into <paramref name="parent"/>.</summary>
/// <typeparam name="T">The parent model type.</typeparam>
/// <param name="parent">The model object the child belongs to.</param>
/// <param name="child">The child structure.</param>
/// <param name="scope">The read context, the child's index among its siblings and the child's structure type id.</param>
internal delegate void ChildMapper<in T>(T parent, GedcomStructure child, MapScope scope);

/// <summary>
/// Checks, when <paramref name="parent"/> of type <paramref name="typeId"/> is written, for members its rules cannot write
/// as they stand, and reports each with <see cref="WriteContext.ReportNotWritable"/> at the element's tag path. The
/// write side of a member that no rule's writer sees (a family pointer on an event type that takes none).
/// </summary>
/// <typeparam name="T">The parent model type.</typeparam>
internal delegate void WriteCheck<in T>(T parent, string typeId, WriteContext context);

/// <summary>One row of a <see cref="StructureMap"/>: a child tag the parent's model holds, and where it applies.</summary>
internal abstract class ChildRule
{
    private protected ChildRule(
        string tag,
        string typeId,
        GedcomVersions versions,
        string[]? under,
        bool single,
        PointerShape pointer,
        RecordKind? target,
        bool takesXref,
        bool overflowsToList,
        string? writtenInOtherVersionAs,
        int index)
    {
        ArgumentException.ThrowIfNullOrEmpty(tag);
        ArgumentException.ThrowIfNullOrEmpty(typeId);
        if ((versions & GedcomVersions.Both) == 0 || (versions & ~GedcomVersions.Both) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(versions), versions, "A rule applies to 5.5.1, 7.0 or both.");
        }

        if ((pointer is PointerShape.None or PointerShape.Empty) != (target is null))
        {
            throw new ArgumentException("A pointer rule needs a target record kind, and only a pointer rule may have one.", nameof(target));
        }

        if (overflowsToList && !single)
        {
            throw new ArgumentException("Only a single rule can overflow into a list.", nameof(overflowsToList));
        }

        Tag = tag;
        TypeId = typeId;
        Versions = versions;
        Under = under;
        Single = single;
        Pointer = pointer;
        Target = target;
        TakesXref = takesXref;
        OverflowsToList = overflowsToList;
        WrittenInOtherVersionAs = writtenInOtherVersionAs;
        Index = index;
    }

    /// <summary>Gets the child tag.</summary>
    public string Tag { get; }

    /// <summary>
    /// Gets the child's structure type id: the 7.0 URI after <c>https://gedcom.io/terms/v7/</c> (for example
    /// <c>INDI-NAME</c>), or <c>g551-</c> plus a name for a 5.5.1-only structure (for example <c>g551-FONE</c>).
    /// </summary>
    public string TypeId { get; }

    /// <summary>Gets the versions the rule applies to; in another version the tag is unmodelled at this position.</summary>
    public GedcomVersions Versions { get; }

    /// <summary>Gets the parent type ids the rule applies under, or null for every type id the map serves.</summary>
    public string[]? Under { get; }

    /// <summary>Gets a value indicating whether the child may appear at most once under one parent.</summary>
    public bool Single { get; }

    /// <summary>Gets the payload shape the rule accepts.</summary>
    public PointerShape Pointer { get; }

    /// <summary>Gets the record kind a pointer payload must name, or null when the rule takes no pointer.</summary>
    public RecordKind? Target { get; }

    /// <summary>
    /// Gets a value indicating whether the structure may carry a cross-reference identifier: true for the level-0
    /// record rules only. A structure with an xref under any other rule is kept whole as an extension.
    /// </summary>
    public bool TakesXref { get; }

    /// <summary>
    /// Gets a value indicating whether a repeat of this <see cref="Single"/> rule is still mapped, because the model
    /// member is a list (spec 6.2 step 4: a repeated tag is mapped where the model can hold it), with
    /// <see cref="GedcomDiagnosticCode.RepeatedBeyondCardinality"/> instead of
    /// <see cref="GedcomDiagnosticCode.CardinalityExceeded"/>. <see cref="Single"/> keeps the spec's cardinality.
    /// </summary>
    public bool OverflowsToList { get; }

    /// <summary>
    /// Gets the tag under which the other GEDCOM version writes this rule's content, when it differs (the 7.0
    /// <c>SNOTE</c> record and the 5.5.1 <c>NOTE</c> record name each other). While a rule for that tag exists in the
    /// version being written, this rule is not probed for <see cref="GedcomDiagnosticCode.NotWrittenInVersion"/> (Ruling 5).
    /// </summary>
    public string? WrittenInOtherVersionAs { get; }

    /// <summary>Gets a value indicating whether the rule has a write delegate.</summary>
    public abstract bool HasWriter { get; }

    /// <summary>
    /// Gets the structure type id the other version gives the content this rule writes, when its
    /// <see cref="WrittenInOtherVersionAs"/> names a rule of the same map with another type id (<c>record-SNOTE</c> for
    /// <c>g551-record-NOTE</c>); null otherwise. Set once, when the owning map is frozen. The element this rule queues is
    /// probed for members of the other version under both type ids (Ruling 5).
    /// </summary>
    internal string? PairedTypeId { get; set; }

    /// <summary>Gets the rule's position in its map, in declaration order.</summary>
    internal int Index { get; }

    /// <summary>Returns whether the rule applies in <paramref name="version"/> under a parent of type <paramref name="parentTypeId"/>.</summary>
    internal bool AppliesTo(GedcomVersions version, string parentTypeId)
    {
        if ((Versions & version) == 0)
        {
            return false;
        }

        if (Under is null)
        {
            return true;
        }

        foreach (var typeId in Under)
        {
            if (string.Equals(typeId, parentTypeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal bool Overlaps(ChildRule other)
    {
        if (!string.Equals(Tag, other.Tag, StringComparison.Ordinal) || (Versions & other.Versions) == 0)
        {
            return false;
        }

        if (Under is null || other.Under is null)
        {
            return true;
        }

        foreach (var typeId in Under)
        {
            if (Array.IndexOf(other.Under, typeId) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>A <see cref="ChildRule"/> with the delegate that maps the child into a <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The parent model type.</typeparam>
internal sealed class ChildRule<T> : ChildRule
    where T : class
{
    internal ChildRule(
        string tag,
        string typeId,
        GedcomVersions versions,
        ChildMapper<T> map,
        string[]? under,
        bool single,
        PointerShape pointer,
        RecordKind? target,
        bool takesXref,
        bool overflowsToList,
        ChildWriter<T>? write,
        string? writtenInOtherVersionAs,
        int index)
        : base(tag, typeId, versions, under, single, pointer, target, takesXref, overflowsToList, writtenInOtherVersionAs, index)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
        Write = write;
    }

    /// <summary>Gets the delegate that maps the child. It records the child (and what it consumes) in the accounting, normally through a <see cref="MapContext"/> helper.</summary>
    public ChildMapper<T> Map { get; }

    /// <summary>
    /// Gets the delegate that writes the parent's members this rule holds. It is null only for a rule of a parts map,
    /// whose substructures the owning scalar writes.
    /// </summary>
    public ChildWriter<T>? Write { get; }

    /// <inheritdoc/>
    public override bool HasWriter => Write is not null;
}

/// <summary>The child rules of one or more structure types, and the type ids it serves, for <see cref="MappingRegistry"/>.</summary>
internal abstract class StructureMap
{
    private protected StructureMap(string[] servedTypeIds)
    {
        ArgumentNullException.ThrowIfNull(servedTypeIds);
        if (servedTypeIds.Length == 0)
        {
            throw new ArgumentException("A map serves at least one structure type id.", nameof(servedTypeIds));
        }

        ServedTypeIds = servedTypeIds;
    }

    /// <summary>Gets the structure type ids whose children this map maps (the document map serves <c>""</c>).</summary>
    public IReadOnlyList<string> ServedTypeIds { get; }

    /// <summary>Gets the rules in declaration order: the 7.0 grammar's order for the structure, then 5.5.1-only rules.</summary>
    public abstract IReadOnlyList<ChildRule> Rules { get; }

    /// <summary>Returns the rule for <paramref name="tag"/> in <paramref name="version"/> under a parent of type <paramref name="parentTypeId"/>, if any.</summary>
    public abstract ChildRule? FindRule(string tag, GedcomVersions version, string parentTypeId);

    /// <summary>
    /// Gets a value indicating whether this is a parts map: one whose model type is neither a <see cref="GedcomElement"/>
    /// nor the document, so it reads the substructures of one scalar value (a date's <c>TIME</c> and <c>PHRASE</c>).
    /// Its rules have no writers; the owning scalar's writer writes them through <see cref="LineScope.Leaf"/>.
    /// </summary>
    internal abstract bool IsPartsMap { get; }

    /// <summary>
    /// Writes the children of <paramref name="element"/>, whose own line is at <paramref name="level"/> and whose type id
    /// is <paramref name="typeId"/>, at <paramref name="level"/> + 1 (see <see cref="StructureMap{T}.WriteChildren"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException"><paramref name="element"/> is not of this map's model type.</exception>
    internal abstract void WriteElement(GedcomElement element, string typeId, string? pairedTypeId, WriteContext context, int level);

    /// <summary>
    /// Returns whether the payload of <paramref name="child"/> has the wrong shape for <paramref name="shape"/>: a pointer
    /// where the rule takes none, no pointer where the rule requires one, text where it takes a pointer or nothing, or any payload where it takes none.
    /// </summary>
    internal static bool IsWrongShape(PointerShape shape, GedcomStructure child) => shape switch
    {
        PointerShape.None => child.ValueIsPointer,
        PointerShape.Empty => !string.IsNullOrEmpty(child.Value),
        PointerShape.Required => !child.ValueIsPointer,
        PointerShape.PointerOrEmpty => !child.ValueIsPointer && !string.IsNullOrEmpty(child.Value),
        _ => false,
    };
}

/// <summary>
/// The table that maps the children of a structure into a <typeparamref name="T"/>. Built once, in a static field,
/// from fluent <see cref="Add"/> calls; shared by every read, so it holds no per-read state.
/// </summary>
/// <typeparam name="T">The parent model type.</typeparam>
internal sealed class StructureMap<T> : StructureMap
    where T : class
{
    // Above this many rules the per-call Single tracking moves from the stack to the heap.
    private const int MaxStackRules = 256;

    private static readonly bool ElementModel = typeof(GedcomElement).IsAssignableFrom(typeof(T));

    private static readonly bool PartsModel = !ElementModel && typeof(T) != typeof(GedcomDocument);

    private readonly List<ChildRule<T>> _rules = [];
    private FrozenDictionary<string, ChildRule<T>[]>? _byTag;
    private WritePlan[] _writePlans = [];
    private WriteCheck<T>? _writeCheck;
    private Func<GedcomStructure, GedcomVersions, MisplacedChildren>? _findMisplaced;
    private Action<T, GedcomStructure, MisplacedChildren, MapContext>? _mapMisplaced;

    /// <summary>Creates an empty map serving <paramref name="servedTypeIds"/>.</summary>
    public StructureMap(params string[] servedTypeIds)
        : base(servedTypeIds)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ChildRule> Rules => _rules;

    /// <inheritdoc/>
    internal override bool IsPartsMap => PartsModel;

    /// <summary>Adds a rule. Rules are declared in the 7.0 grammar's order for the structure, 5.5.1-only rules after them.</summary>
    /// <param name="tag">The child tag.</param>
    /// <param name="typeId">The child's structure type id.</param>
    /// <param name="versions">The versions that define the tag here.</param>
    /// <param name="map">The delegate that maps the child; a static lambda.</param>
    /// <param name="single">Whether the child may appear at most once under one parent.</param>
    /// <param name="pointer">The payload shape the rule accepts.</param>
    /// <param name="target">The record kind a pointer must name; required exactly when <paramref name="pointer"/> is neither <see cref="PointerShape.None"/> nor <see cref="PointerShape.Empty"/>.</param>
    /// <param name="under">The parent type ids the rule applies under, or null for every type id the map serves.</param>
    /// <param name="takesXref">Whether the structure may carry an xref: set for the level-0 record rules only.</param>
    /// <param name="overflowsToList">Whether a repeat of a <paramref name="single"/> rule is still mapped into its list member (see <see cref="ChildRule.OverflowsToList"/>).</param>
    /// <param name="write">The delegate that writes the parent's members this rule holds; a static lambda. Required on an element map, never set on a parts map.</param>
    /// <param name="writtenInOtherVersionAs">The tag the other version writes this content under (see <see cref="ChildRule.WrittenInOtherVersionAs"/>).</param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">The map has already been used for mapping, a writer is given to a parts map, or an element map's rule has none.</exception>
    public StructureMap<T> Add(
        string tag,
        string typeId,
        GedcomVersions versions,
        ChildMapper<T> map,
        bool single = false,
        PointerShape pointer = PointerShape.None,
        RecordKind? target = null,
        string[]? under = null,
        bool takesXref = false,
        bool overflowsToList = false,
        ChildWriter<T>? write = null,
        string? writtenInOtherVersionAs = null) =>
        AddRule(new ChildRule<T>(tag, typeId, versions, map, under, single, pointer, target, takesXref, overflowsToList, write, writtenInOtherVersionAs, _rules.Count));

    /// <summary>
    /// Adds a rule for a leaf holding one string member, the text-rule helper: read with <see cref="MapContext.Leaf"/>
    /// and then <paramref name="set"/>(parent, payload or <c>""</c>); written with <see cref="WriteScope.Text"/> of
    /// <paramref name="get"/>(parent), so null writes nothing and <c>""</c> the bare tag.
    /// </summary>
    /// <param name="tag">The child tag.</param>
    /// <param name="typeId">The child's structure type id.</param>
    /// <param name="versions">The versions that define the tag here.</param>
    /// <param name="get">Reads the member; a static lambda.</param>
    /// <param name="set">Sets the member; a static lambda.</param>
    /// <param name="single">Whether the child may appear at most once under one parent.</param>
    /// <param name="under">The parent type ids the rule applies under, or null for every type id the map serves.</param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">The model type is not a <see cref="GedcomElement"/>, or the map has already been used for mapping.</exception>
    public StructureMap<T> AddText(
        string tag,
        string typeId,
        GedcomVersions versions,
        Func<T, string?> get,
        Action<T, string> set,
        bool single = true,
        string[]? under = null)
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(set);
        if (!ElementModel)
        {
            throw new InvalidOperationException(
                "The text rule for " + tag + " (" + typeId + ") belongs in an element map, whose model type is a GedcomElement; a parts map uses AddPart.");
        }

        return Add(
            tag,
            typeId,
            versions,
            (parent, child, scope) =>
            {
                if (scope.Context.Leaf(child, (GedcomElement)(object)parent, scope))
                {
                    set(parent, child.Value ?? "");
                }
            },
            single: single,
            under: under,
            write: (parent, scope) => scope.Text(get(parent)));
    }

    /// <summary>
    /// Adds a rule of a parts map: a substructure of one scalar value, read into the parts object. It has no writer:
    /// the owning scalar's writer writes it through <see cref="LineScope.Leaf"/>.
    /// </summary>
    /// <param name="tag">The child tag.</param>
    /// <param name="typeId">The child's structure type id.</param>
    /// <param name="versions">The versions that define the tag here.</param>
    /// <param name="map">The delegate that reads the child into the parts object; a static lambda.</param>
    /// <param name="single">Whether the child may appear at most once under one parent.</param>
    /// <param name="pointer">The payload shape the rule accepts.</param>
    /// <param name="target">The record kind a pointer must name.</param>
    /// <param name="under">The parent type ids the rule applies under, or null for every type id the map serves.</param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">This is not a parts map, or the map has already been used for mapping.</exception>
    public StructureMap<T> AddPart(
        string tag,
        string typeId,
        GedcomVersions versions,
        ChildMapper<T> map,
        bool single = false,
        PointerShape pointer = PointerShape.None,
        RecordKind? target = null,
        string[]? under = null)
    {
        if (!PartsModel)
        {
            throw new InvalidOperationException("The parts rule for " + tag + " (" + typeId + ") belongs in a parts map, whose model type is not an element.");
        }

        return Add(tag, typeId, versions, map, single, pointer, target, under);
    }

    /// <summary>
    /// Sets the check <see cref="WriteChildren"/> runs on each element before its rules write it, for members no rule
    /// can write as they stand (see <see cref="WriteCheck{T}"/>). At most one per map.
    /// </summary>
    /// <param name="check">The check; a static lambda.</param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">The map already has a check, is a parts map, or has been used.</exception>
    public StructureMap<T> CheckWrite(WriteCheck<T> check)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (PartsModel || _writeCheck is not null || Volatile.Read(ref _byTag) is not null)
        {
            throw new InvalidOperationException("A write check belongs to an element map, one per map, set before the map is used.");
        }

        _writeCheck = check;
        return this;
    }

    /// <summary>
    /// Sets how <see cref="MapChildren"/> reads children without a rule that belong under one of their siblings. They are
    /// not rules: nothing is written for them and the spec coverage tests do not see them. At most one per map.
    /// </summary>
    /// <param name="find">Finds them in a structure, for the read's version; a static method that allocates nothing.</param>
    /// <param name="map">
    /// Reads those found into the target, once every other child is mapped; it records each in the accounting.
    /// <see cref="GedcomDiagnosticCode.MisplacedMediaValue"/> is raised for each at its place among the other children.
    /// </param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">The map already has this set, is a parts map, or has been used.</exception>
    public StructureMap<T> MoveMisplaced(
        Func<GedcomStructure, GedcomVersions, MisplacedChildren> find,
        Action<T, GedcomStructure, MisplacedChildren, MapContext> map)
    {
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(map);
        if (PartsModel || _findMisplaced is not null || Volatile.Read(ref _byTag) is not null)
        {
            throw new InvalidOperationException("Misplaced children belong to an element map, set once per map, before the map is used.");
        }

        _findMisplaced = find;
        _mapMisplaced = map;
        return this;
    }

    /// <inheritdoc/>
    public override ChildRule? FindRule(string tag, GedcomVersions version, string parentTypeId) => Find(tag, version, parentTypeId);

    /// <inheritdoc/>
    internal override void WriteElement(GedcomElement element, string typeId, string? pairedTypeId, WriteContext context, int level)
    {
        if (element is not T parent)
        {
            throw new InvalidOperationException("The map for " + ServedTypeIds[0] + " cannot write a " + element.GetType().Name + ".");
        }

        WriteChildren(parent, typeId, context, level + 1, pairedTypeId);
    }

    /// <summary>
    /// Writes the children of <paramref name="parent"/>, a structure of type <paramref name="typeId"/>, at
    /// <paramref name="level"/>:
    /// <list type="number">
    /// <item>The map's <see cref="CheckWrite">write check</see>, if any, reports members no rule can write as they stand
    /// (<see cref="GedcomDiagnosticCode.ContentNotWritable"/>).</item>
    /// <item>Each rule that applies in the version written under <paramref name="typeId"/> runs its writer, in declaration
    /// order: scalars are written at once, elements queued.</item>
    /// <item>A rule that applies in the other version under <paramref name="typeId"/>, or in either version under
    /// <paramref name="pairedTypeId"/>, whose tag has no rule in the version written under <paramref name="typeId"/> and
    /// whose <see cref="ChildRule.WrittenInOtherVersionAs"/> names no rule there, runs in probe mode; if it would write
    /// anything, <see cref="GedcomDiagnosticCode.NotWrittenInVersion"/> is raised at its tag and nothing is written
    /// (Ruling 5).</item>
    /// <item>The parent's extensions (for the document, its extension records) are queued.</item>
    /// <item>The queue is written: items with a <c>SourceOrder</c> in ascending order, ties in queue order, then the items
    /// without one in queue order; the elements of one list in list order (<see cref="WriteQueue.Arrange"/>).</item>
    /// </list>
    /// </summary>
    internal void WriteChildren(T parent, string typeId, WriteContext context, int level, string? pairedTypeId = null)
    {
        context.OpenQueue(level);
        _writeCheck?.Invoke(parent, typeId, context);
        foreach (var step in GetWritePlan(typeId, pairedTypeId, context.Versions))
        {
            var rule = step.Rule;
            if (!step.Probe)
            {
                rule.Write!(parent, new WriteScope(context, rule, level, probe: false));
                continue;
            }

            context.BeginProbe();
            rule.Write!(parent, new WriteScope(context, rule, level, probe: true));
            if (context.EndProbe())
            {
                context.Report(GedcomDiagnosticCode.NotWrittenInVersion, rule.Tag);
            }
        }

        if (parent is GedcomElement element)
        {
            context.EnqueueExtensions(element.ExtensionsOrNull, level);
        }
        else if (parent is GedcomDocument document)
        {
            context.EnqueueExtensionRecords(document.ExtensionRecordsOrNull);
        }

        context.FlushQueue(level);
    }

    // The rules WriteChildren runs for one (typeId, pairedTypeId, versions), in rule order: those that apply are written,
    // other-version rules that IsProbed keeps are probed, the rest are skipped. All of it depends only on those three
    // values, so it is worked out once and cached. A cache miss copies the array; two threads may both add the same plan.
    private WriteStep[] GetWritePlan(string typeId, string? pairedTypeId, GedcomVersions versions)
    {
        var plans = Volatile.Read(ref _writePlans);
        foreach (var plan in plans)
        {
            if (plan.Versions == versions
                && string.Equals(plan.TypeId, typeId, StringComparison.Ordinal)
                && string.Equals(plan.PairedTypeId, pairedTypeId, StringComparison.Ordinal))
            {
                return plan.Steps;
            }
        }

        var steps = BuildWritePlan(typeId, pairedTypeId, versions);
        Volatile.Write(ref _writePlans, [.. plans, new WritePlan(typeId, pairedTypeId, versions, steps)]);
        return steps;
    }

    private WriteStep[] BuildWritePlan(string typeId, string? pairedTypeId, GedcomVersions versions)
    {
        _ = Volatile.Read(ref _byTag) ?? Freeze();
        var steps = new List<WriteStep>();
        foreach (var rule in _rules)
        {
            if (rule.Write is null)
            {
                continue;
            }

            if (rule.AppliesTo(versions, typeId))
            {
                steps.Add(new WriteStep(rule, Probe: false));
            }
            else if (IsProbed(rule, versions, typeId, pairedTypeId))
            {
                steps.Add(new WriteStep(rule, Probe: true));
            }
        }

        return [.. steps];
    }

    private readonly record struct WriteStep(ChildRule<T> Rule, bool Probe);

    private sealed record WritePlan(string TypeId, string? PairedTypeId, GedcomVersions Versions, WriteStep[] Steps);

    // A rule that does not apply in the version written under typeId is probed when it holds content of this element's
    // other forms: a rule of the other version under typeId, or a rule of either version under the paired type id (the
    // 7.0 SNOTE pointer pairs with NOTE, whose 7.0 MIME, LANG, TRAN and SOUR the pointer form cannot hold). It is not
    // probed when the version written has a rule for its tag here, or for the tag it is written under there.
    private bool IsProbed(ChildRule<T> rule, GedcomVersions versions, string typeId, string? pairedTypeId) =>
        (rule.AppliesTo(versions ^ GedcomVersions.Both, typeId) || (pairedTypeId is not null && rule.AppliesTo(GedcomVersions.Both, pairedTypeId)))
        && Find(rule.Tag, versions, typeId) is null
        && (rule.WrittenInOtherVersionAs is not { } writtenAs || Find(writtenAs, versions, typeId) is null);

    /// <summary>
    /// Maps every child of <paramref name="structure"/> into <paramref name="target"/>. A child without a rule for its
    /// tag, the read's version and <paramref name="typeId"/> goes to <paramref name="keepExtension"/> with its sibling
    /// index (plus <see cref="GedcomDiagnosticCode.UnmodelledStandardTag"/> for a standard tag); so does a repeated
    /// <see cref="ChildRule.Single"/> child (<see cref="GedcomDiagnosticCode.CardinalityExceeded"/>; a rule that
    /// <see cref="ChildRule.OverflowsToList"/> maps it with <see cref="GedcomDiagnosticCode.RepeatedBeyondCardinality"/>), a payload of the
    /// wrong shape (<see cref="GedcomDiagnosticCode.InvalidPayload"/>), an xref the rule does not take, and every child
    /// below <see cref="MapContext.MaxModelledLevel"/> (<see cref="GedcomDiagnosticCode.NestingTooDeep"/>). Every other
    /// child goes to its rule's delegate. Children that <see cref="MoveMisplaced"/> finds are read into a sibling's model
    /// object instead.
    /// </summary>
    /// <param name="target">The model object being filled.</param>
    /// <param name="structure">The structure whose children are mapped; it is not recorded here.</param>
    /// <param name="typeId">The structure type id of <paramref name="structure"/>, for <see cref="ChildRule.Under"/>.</param>
    /// <param name="context">The read context.</param>
    /// <param name="keepExtension">Adds a kept child to <paramref name="target"/>; a static delegate.</param>
    public void MapChildren(T target, GedcomStructure structure, string typeId, MapContext context, Action<T, GedcomExtension> keepExtension)
    {
        var children = structure.ChildSpan;
        if (children.IsEmpty)
        {
            return;
        }

        // Below the deepest modelled level each child is kept whole, so mapping recurses no deeper (Ruling 6).
        if (context.Depth > MapContext.MaxModelledLevel)
        {
            for (var i = 0; i < children.Length; i++)
            {
                Keep(target, children[i], i, context, keepExtension);
                if (context.ReportedTooDeep?.Contains(children[i]) != true)
                {
                    context.Report(GedcomDiagnosticCode.NestingTooDeep, children[i]);
                }
            }

            return;
        }

        var count = _rules.Count;
        Span<bool> used = count <= MaxStackRules ? stackalloc bool[count] : new bool[count];
        if (_findMisplaced is { } find && find(structure, context.Versions) is { Any: true } misplaced)
        {
            MapAroundMisplaced(target, structure, misplaced, typeId, context, keepExtension, used);
            return;
        }

        for (var i = 0; i < children.Length; i++)
        {
            MapChild(target, children[i], i, typeId, context, keepExtension, used);
        }
    }

    // MapChildren for a structure with misplaced children: they are read last, when the sibling they belong to is mapped.
    private void MapAroundMisplaced(
        T target,
        GedcomStructure structure,
        MisplacedChildren misplaced,
        string typeId,
        MapContext context,
        Action<T, GedcomExtension> keepExtension,
        Span<bool> used)
    {
        var children = structure.ChildSpan;
        for (var i = 0; i < children.Length; i++)
        {
            if (misplaced.Contains(i))
            {
                context.Report(GedcomDiagnosticCode.MisplacedMediaValue, children[i]);
                continue;
            }

            MapChild(target, children[i], i, typeId, context, keepExtension, used);
        }

        _mapMisplaced!(target, structure, misplaced, context);
    }

    /// <summary>
    /// Maps one child. <paramref name="used"/> holds one flag per rule, set when a <see cref="ChildRule.Single"/> rule's
    /// delegate has run for this parent; it must be at least <see cref="Rules"/> long.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A child rejected here, before its delegate runs, for the form of its line (a payload of the wrong shape, or an
    /// xref the rule does not take) leaves a single slot free: it is not a value of the rule at all, so a later
    /// well-formed occurrence may still fill the slot. An xref on a substructure raises nothing new, since the reader
    /// already raised <see cref="GedcomDiagnosticCode.XrefOnSubstructure"/>; at level 0 (a <c>HEAD</c> or <c>TRLR</c>
    /// with an xref) the reader raises nothing, so it is <see cref="GedcomDiagnosticCode.InvalidPayload"/>.
    /// </para>
    /// <para>
    /// A child its delegate rejects (a <c>DATE</c> with a substructure the model cannot hold, kept whole with
    /// <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/>) does use up the slot, so a later <c>DATE</c> is
    /// <see cref="GedcomDiagnosticCode.CardinalityExceeded"/>. That keeps line order: the writer emits scalar members
    /// first and extensions after them (Ruling 1), so if the later <c>DATE</c> were typed it would be written ahead of
    /// the extension <c>DATE</c> that preceded it. Kept as an extension too, it stays behind it.
    /// </para>
    /// </remarks>
    internal void MapChild(
        T target,
        GedcomStructure child,
        int index,
        string parentTypeId,
        MapContext context,
        Action<T, GedcomExtension> keepExtension,
        Span<bool> used)
    {
        var rule = Find(child.Tag, context.Versions, parentTypeId);
        if (rule is null)
        {
            Keep(target, child, index, context, keepExtension);
            if (child.Tag.Length > 0 && child.Tag[0] != '_')
            {
                context.Report(GedcomDiagnosticCode.UnmodelledStandardTag, child);
            }

            return;
        }

        var repeated = rule.Single && used[rule.Index];
        if (repeated && !rule.OverflowsToList)
        {
            Keep(target, child, index, context, keepExtension);
            context.Report(GedcomDiagnosticCode.CardinalityExceeded, child);
            return;
        }

        if (IsWrongShape(rule.Pointer, child))
        {
            Keep(target, child, index, context, keepExtension);
            context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            return;
        }

        if (child.Xref is not null && !rule.TakesXref)
        {
            Keep(target, child, index, context, keepExtension);
            if (parentTypeId.Length == 0)
            {
                context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            }

            return;
        }

        // An overflowing rule maps the repeat into its list; its delegate raises RepeatedBeyondCardinality itself, only
        // when it maps the repeat (a repeat it keeps whole has its own reason).
        if (rule.Single && !repeated)
        {
            used[rule.Index] = true;
        }

        rule.Map(target, child, new MapScope(context, index, rule.TypeId, rule.Target, repeated));
    }

    /// <summary>
    /// Returns whether every child of <paramref name="structure"/> can be read as part of one scalar value: each has a
    /// rule for its tag in <paramref name="version"/> under <paramref name="typeId"/> and a payload of the rule's shape,
    /// and a <see cref="ChildRule.Single"/> rule matches at most one of them. A child with substructures of its own is
    /// accepted only when this map also serves the child's type id and accepts its substructures the same way (a nested
    /// scalar, such as <c>FORM.MEDI.PHRASE</c>). Nothing is recorded or reported. See <see cref="MapContext.Scalar{TParts}"/>.
    /// </summary>
    internal bool AcceptsAsLeaves(GedcomStructure structure, string typeId, GedcomVersions version)
    {
        var children = structure.ChildSpan;
        var count = _rules.Count;
        Span<bool> used = count <= MaxStackRules ? stackalloc bool[count] : new bool[count];
        foreach (var child in children)
        {
            var rule = Find(child.Tag, version, typeId);
            if (rule is null || IsWrongShape(rule.Pointer, child) || child.Xref is not null || (rule.Single && used[rule.Index]))
            {
                return false;
            }

            if (child.ChildCount > 0 && !(Serves(rule.TypeId) && AcceptsAsLeaves(child, rule.TypeId, version)))
            {
                return false;
            }

            used[rule.Index] = true;
        }

        return true;
    }

    /// <summary>
    /// Records every child of <paramref name="structure"/> (and, for a nested scalar, its substructures) as modelled
    /// and passes it to its rule's delegate, which reads its payload into <paramref name="parts"/>. Call only after
    /// <see cref="AcceptsAsLeaves"/> returned true.
    /// </summary>
    internal void MapLeaves(T parts, GedcomStructure structure, string typeId, MapContext context)
    {
        var children = structure.ChildSpan;
        for (var i = 0; i < children.Length; i++)
        {
            var child = children[i];
            var rule = Find(child.Tag, context.Versions, typeId)
                ?? throw new InvalidOperationException("MapLeaves was called for a structure AcceptsAsLeaves rejects.");
            context.Accounting?.Record(child, MappingDisposition.Modelled);
            rule.Map(parts, child, new MapScope(context, i, rule.TypeId, rule.Target));
            if (child.ChildCount > 0)
            {
                // The nested scalar's tag goes on the path, so a diagnostic from one of its sub-leaves names it.
                context.PushPath(child.Tag);
                MapLeaves(parts, child, rule.TypeId, context);
                context.PopPath();
            }
        }
    }

    private bool Serves(string typeId)
    {
        foreach (var served in ServedTypeIds)
        {
            if (string.Equals(served, typeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void Keep(T target, GedcomStructure child, int index, MapContext context, Action<T, GedcomExtension> keepExtension)
    {
        context.Accounting?.Record(child, MappingDisposition.Extension);
        context.Keep(child);
        keepExtension(target, new GedcomExtension { Structure = child, SourceOrder = index });
    }

    private StructureMap<T> AddRule(ChildRule<T> rule)
    {
        if (Volatile.Read(ref _byTag) is not null)
        {
            throw new InvalidOperationException("Rules cannot be added to a map that has been used for mapping.");
        }

        if (PartsModel && rule.Write is not null)
        {
            throw new InvalidOperationException(
                "The rule for " + rule.Tag + " (" + rule.TypeId + ") is a parts rule; the owning scalar's writer writes it, so it takes no writer.");
        }

        if (!PartsModel && rule.Write is null)
        {
            throw new InvalidOperationException(
                "The rule for " + rule.Tag + " (" + rule.TypeId + ") has no writer; every rule of an element map writes its content.");
        }

        if (rule.Under is { } under)
        {
            foreach (var typeId in under)
            {
                var served = false;
                foreach (var servedTypeId in ServedTypeIds)
                {
                    served |= string.Equals(servedTypeId, typeId, StringComparison.Ordinal);
                }

                if (!served)
                {
                    throw new InvalidOperationException(
                        "The rule for " + rule.Tag + " (" + rule.TypeId + ") applies under " + typeId + ", which this map does not serve.");
                }
            }
        }

        foreach (var existing in _rules)
        {
            if (existing.Overlaps(rule))
            {
                throw new InvalidOperationException(
                    "The rule for " + rule.Tag + " (" + rule.TypeId + ") overlaps the rule for " + existing.TypeId
                    + " in the same versions and under the same parents.");
            }
        }

        _rules.Add(rule);
        return this;
    }

    private ChildRule<T>? Find(string tag, GedcomVersions version, string parentTypeId)
    {
        var byTag = Volatile.Read(ref _byTag) ?? Freeze();
        if (!byTag.TryGetValue(tag, out var candidates))
        {
            return null;
        }

        foreach (var rule in candidates)
        {
            if (rule.AppliesTo(version, parentTypeId))
            {
                return rule;
            }
        }

        return null;
    }

    // Built on first use, after the static initialiser's Add calls. Two threads may both build it; the results are equal.
    private FrozenDictionary<string, ChildRule<T>[]> Freeze()
    {
        var groups = new Dictionary<string, List<ChildRule<T>>>(StringComparer.Ordinal);
        foreach (var rule in _rules)
        {
            if (!groups.TryGetValue(rule.Tag, out var list))
            {
                list = [];
                groups.Add(rule.Tag, list);
            }

            list.Add(rule);
        }

        var arrays = new Dictionary<string, ChildRule<T>[]>(groups.Count, StringComparer.Ordinal);
        foreach (var (tag, list) in groups)
        {
            arrays.Add(tag, [.. list]);
        }

        // A rule that names the tag the other version writes it under pairs its type id with that rule's.
        foreach (var rule in _rules)
        {
            if (rule.WrittenInOtherVersionAs is not { } writtenAs)
            {
                continue;
            }

            var otherVersions = rule.Versions ^ GedcomVersions.Both;
            foreach (var candidate in _rules)
            {
                if (candidate.Tag == writtenAs && (candidate.Versions & otherVersions) != 0 && candidate.TypeId != rule.TypeId)
                {
                    rule.PairedTypeId = candidate.TypeId;
                    break;
                }
            }
        }

        var frozen = arrays.ToFrozenDictionary(StringComparer.Ordinal);
        Volatile.Write(ref _byTag, frozen);
        return frozen;
    }
}
