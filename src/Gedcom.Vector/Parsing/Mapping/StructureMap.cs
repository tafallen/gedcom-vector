using System.Collections.Frozen;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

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
    /// The payload may be a pointer, text or nothing: the 5.5.1 <c>NOTE</c>, <c>SOUR</c>, <c>OBJE</c> and <c>REPO</c>
    /// that are either a pointer or an inline structure. The map delegate tells the forms apart.
    /// </summary>
    Optional,
}

/// <summary>Maps one child structure into <paramref name="parent"/>.</summary>
/// <typeparam name="T">The parent model type.</typeparam>
/// <param name="parent">The model object the child belongs to.</param>
/// <param name="child">The child structure.</param>
/// <param name="scope">The read context, the child's index among its siblings and the child's structure type id.</param>
internal delegate void ChildMapper<in T>(T parent, GedcomStructure child, MapScope scope);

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
        int index)
        : base(tag, typeId, versions, under, single, pointer, target, takesXref, overflowsToList, index)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
    }

    /// <summary>Gets the delegate that maps the child. It records the child (and what it consumes) in the accounting, normally through a <see cref="MapContext"/> helper.</summary>
    public ChildMapper<T> Map { get; }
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

    private readonly List<ChildRule<T>> _rules = [];
    private FrozenDictionary<string, ChildRule<T>[]>? _byTag;

    /// <summary>Creates an empty map serving <paramref name="servedTypeIds"/>.</summary>
    public StructureMap(params string[] servedTypeIds)
        : base(servedTypeIds)
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<ChildRule> Rules => _rules;

    /// <summary>Adds a rule. Rules are declared in the 7.0 grammar's order for the structure, 5.5.1-only rules after them.</summary>
    /// <param name="tag">The child tag.</param>
    /// <param name="typeId">The child's structure type id.</param>
    /// <param name="versions">The versions that define the tag here.</param>
    /// <param name="map">The delegate that maps the child; a static lambda.</param>
    /// <param name="single">Whether the child may appear at most once under one parent.</param>
    /// <param name="pointer">The payload shape the rule accepts.</param>
    /// <param name="target">The record kind a pointer must name; required exactly when <paramref name="pointer"/> is <see cref="PointerShape.Required"/> or <see cref="PointerShape.Optional"/>.</param>
    /// <param name="under">The parent type ids the rule applies under, or null for every type id the map serves.</param>
    /// <param name="takesXref">Whether the structure may carry an xref: set for the level-0 record rules only.</param>
    /// <param name="overflowsToList">Whether a repeat of a <paramref name="single"/> rule is still mapped into its list member (see <see cref="ChildRule.OverflowsToList"/>).</param>
    /// <returns>This map.</returns>
    /// <exception cref="InvalidOperationException">The map has already been used for mapping.</exception>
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
        bool overflowsToList = false) =>
        AddRule(new ChildRule<T>(tag, typeId, versions, map, under, single, pointer, target, takesXref, overflowsToList, _rules.Count));

    /// <inheritdoc/>
    public override ChildRule? FindRule(string tag, GedcomVersions version, string parentTypeId) => Find(tag, version, parentTypeId);

    /// <summary>
    /// Maps every child of <paramref name="structure"/> into <paramref name="target"/>. A child without a rule for its
    /// tag, the read's version and <paramref name="typeId"/> goes to <paramref name="keepExtension"/> with its sibling
    /// index (plus <see cref="GedcomDiagnosticCode.UnmodelledStandardTag"/> for a standard tag); so does a repeated
    /// <see cref="ChildRule.Single"/> child (<see cref="GedcomDiagnosticCode.CardinalityExceeded"/>; a rule that
    /// <see cref="ChildRule.OverflowsToList"/> maps it with <see cref="GedcomDiagnosticCode.RepeatedBeyondCardinality"/>), a payload of the
    /// wrong shape (<see cref="GedcomDiagnosticCode.InvalidPayload"/>) and an xref the rule does not take. Every other
    /// child goes to its rule's delegate.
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

        var count = _rules.Count;
        Span<bool> used = count <= MaxStackRules ? stackalloc bool[count] : new bool[count];
        for (var i = 0; i < children.Length; i++)
        {
            MapChild(target, children[i], i, typeId, context, keepExtension, used);
        }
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

        if (repeated)
        {
            // An overflowing rule maps the repeat into its list. Raised before the delegate runs, so a repeat the delegate
            // then keeps whole (a piece with a substructure) carries both diagnostics.
            context.Report(GedcomDiagnosticCode.RepeatedBeyondCardinality, child);
        }
        else if (rule.Single)
        {
            used[rule.Index] = true;
        }

        rule.Map(target, child, new MapScope(context, index, rule.TypeId, rule.Target));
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

    // A pointer where the rule takes none, no pointer where the rule requires one, or any payload where it takes none.
    private static bool IsWrongShape(PointerShape shape, GedcomStructure child) => shape switch
    {
        PointerShape.None => child.ValueIsPointer,
        PointerShape.Empty => !string.IsNullOrEmpty(child.Value),
        PointerShape.Required => !child.ValueIsPointer,
        _ => false,
    };

    private static void Keep(T target, GedcomStructure child, int index, MapContext context, Action<T, GedcomExtension> keepExtension)
    {
        context.Accounting?.Record(child, MappingDisposition.Extension);
        keepExtension(target, new GedcomExtension { Structure = child, SourceOrder = index });
    }

    private StructureMap<T> AddRule(ChildRule<T> rule)
    {
        if (Volatile.Read(ref _byTag) is not null)
        {
            throw new InvalidOperationException("Rules cannot be added to a map that has been used for mapping.");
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

        var frozen = arrays.ToFrozenDictionary(StringComparer.Ordinal);
        Volatile.Write(ref _byTag, frozen);
        return frozen;
    }
}
