using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The state of one conversion shared by its rows and the <see cref="LossSweep"/>: the level-0 records being converted,
/// the versions, the strategy, the report and the xrefs in use.
/// </summary>
internal sealed class ConversionSession
{
    private readonly HashSet<GedcomStructure> _sourceExtensions = new(ReferenceEqualityComparer.Instance);
    private HashSet<GedcomStructure>? _tooDeep;
    private ConversionScope? _scope;
    private readonly Dictionary<char, int> _nextNumber = [];

    // By depth, the ancestor last searched for a RESN and the payload found.
    private readonly List<(GedcomStructure Ancestor, string? Restriction)> _restrictions = [];
    private HashSet<string>? _xrefs;

    // What rows removed and added among the children of the structures being visited, in the order of those children and
    // the innermost structure's last, until ApplyEdits; and every structure removed so far.
    private readonly List<(GedcomStructure Node, GedcomStructure? After)> _edits = [];
    private readonly HashSet<GedcomStructure> _removed = new(ReferenceEqualityComparer.Instance);

    // The structures reported as kept, with their entries, and the structures dropped since the first of them that have
    // substructures; both null in a conversion without any.
    private List<(GedcomStructure Node, ConversionEntry Entry)>? _kept;
    private List<GedcomStructure>? _dropped;

    // The structure last asked for a child's tag, and the tags of its children.
    private (GedcomStructure Parent, HashSet<string> Tags)? _childTags;

    public ConversionSession(List<GedcomStructure> records, GedcomSpecVersion source, GedcomSpecVersion target, DowngradeStrategy strategy, ConversionReport report)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(report);
        Records = records;
        Source = source;
        Target = target;
        Strategy = strategy;
        Report = report;
    }

    /// <summary>Gets the level-0 records, in document order; rows may add to it.</summary>
    public List<GedcomStructure> Records { get; }

    public GedcomSpecVersion Source { get; }

    public GedcomSpecVersion Target { get; }

    public DowngradeStrategy Strategy { get; }

    public ConversionReport Report { get; }

    /// <summary>Gets or sets the renaming of the xrefs that the target version does not allow, or null when none needs it.</summary>
    public XrefRows? Xrefs { get; set; }

    /// <summary>
    /// Returns the scope for a row that converts <paramref name="node"/>: one object for the whole conversion, as most rows
    /// find nothing to do. It is valid until the next call, so a row must not keep it. <paramref name="path"/> is the walk's
    /// own list of the tags down to the structure; the tag path is made of it only when the row asks.
    /// </summary>
    public ConversionScope ScopeOf(
        GedcomStructure node,
        GedcomStructure? parent,
        IReadOnlyList<GedcomStructure> ancestors,
        string typeId,
        string parentTypeId,
        string? recordXref,
        List<string> path)
    {
        _scope ??= new ConversionScope(this, node, parent, ancestors, typeId, parentTypeId, recordXref, "");
        _scope.Enter(node, parent, ancestors, typeId, parentTypeId, recordXref, path);
        return _scope;
    }

    /// <summary>Gets the structures <see cref="MarkTooDeep"/> marked, or null when there are none.</summary>
    public IReadOnlySet<GedcomStructure>? TooDeep => _tooDeep;

    /// <summary>
    /// Gets every xref in use, collected on first use: those on records and (malformed) substructures alike, and every
    /// pointer payload, so a new xref never resolves a dangling pointer by accident. An xref taken later is added.
    /// </summary>
    public HashSet<string> UsedXrefs => _xrefs ??= CollectXrefs(Records);

    /// <summary>
    /// Marks <paramref name="node"/> as a structure the source version already held as an extension (no source rule, or
    /// a payload of the wrong shape): the rows do not see it or its subtree, and the <see cref="LossSweep"/> decides what
    /// becomes of it.
    /// </summary>
    public void MarkSourceExtension(GedcomStructure node) => _sourceExtensions.Add(node);

    /// <summary>Takes the mark of <see cref="MarkSourceExtension"/> off <paramref name="node"/>, which is converted after all.</summary>
    public void UnmarkSourceExtension(GedcomStructure node) => _sourceExtensions.Remove(node);

    /// <summary>Gets a value indicating whether any structure has the mark of <see cref="MarkSourceExtension"/>.</summary>
    public bool HasSourceExtensions => _sourceExtensions.Count > 0;

    /// <summary>
    /// Marks <paramref name="node"/>, below <see cref="MapContext.MaxModelledLevel"/>, as a source extension (the source
    /// document holds it as one) and raises <see cref="GedcomDiagnosticCode.NestingTooDeep"/> for it at
    /// <paramref name="tagPath"/>. The mapping of the result raises it for no marked structure again.
    /// </summary>
    public void MarkTooDeep(GedcomStructure node, string tagPath, string? recordXref)
    {
        MarkSourceExtension(node);
        (_tooDeep ??= new HashSet<GedcomStructure>(ReferenceEqualityComparer.Instance)).Add(node);
        Report.DiagnosticBag.Add(GedcomDiagnosticCode.NestingTooDeep, node.SourceLine, recordXref, tagPath, DiagnosticArguments.SafeTag(node.Tag));
    }

    /// <summary>Returns whether <see cref="MarkSourceExtension"/> marked <paramref name="node"/>.</summary>
    public bool IsSourceExtension(GedcomStructure node) => _sourceExtensions.Contains(node);

    /// <summary>Adds an entry for <paramref name="node"/>: its message is the code's template with the tags only, plus the optional fixed <paramref name="note"/>.</summary>
    public void AddEntry(GedcomStructure node, string? recordXref, string tagPath, GedcomDiagnosticCode code, ConversionAction action, string? tag, ReadOnlySpan<string> safeArguments, string? note = null)
    {
        var message = DiagnosticMessages.Format(DiagnosticMessages.For(code).Template, DiagnosticArguments.SafeTag(tag));
        for (var i = 0; i < safeArguments.Length; i++)
        {
            var placeholder = "{" + i.ToString(CultureInfo.InvariantCulture) + "}";
            message = message.Replace(placeholder, DiagnosticArguments.SafeTag(safeArguments[i]) ?? "?", StringComparison.Ordinal);
        }

        if (note is not null)
        {
            message += " (" + note + ")";
        }

        var entry = new ConversionEntry(recordXref, tagPath, code, message, action);
        Report.Add(entry);
        if (action == ConversionAction.KeptAsExtension)
        {
            (_kept ??= []).Add((node, entry));
        }
    }

    /// <summary>
    /// Notes that <paramref name="node"/> goes with its substructures, so that <see cref="RemoveUntrueEntries"/> finds
    /// what was reported as kept below it. Whoever drops a structure that can have converted substructures calls it.
    /// </summary>
    public void NoteDropped(GedcomStructure node)
    {
        if (_kept is not null && node.ChildCount > 0)
        {
            (_dropped ??= []).Add(node);
        }
    }

    /// <summary>
    /// Takes the entries of structures kept as extensions below a dropped structure out of the report, when everything is
    /// converted: the entry of the dropped one says what became of them. The substructures come first in the walk, and the
    /// <see cref="LossSweep"/> after all the rows, so it is not known earlier. All other entries stay true.
    /// </summary>
    public void RemoveUntrueEntries()
    {
        if (_dropped is null)
        {
            return;
        }

        var below = new HashSet<GedcomStructure>(ReferenceEqualityComparer.Instance);
        var work = new Stack<GedcomStructure>(_dropped);
        while (work.Count > 0)
        {
            foreach (var child in work.Pop().ChildSpan)
            {
                if (below.Add(child))
                {
                    work.Push(child);
                }
            }
        }

        var untrue = new HashSet<ConversionEntry>(ReferenceEqualityComparer.Instance);
        foreach (var (node, entry) in _kept!)
        {
            if (below.Contains(node))
            {
                untrue.Add(entry);
            }
        }

        Report.Remove(untrue);
    }

    /// <summary>Gets how many xrefs <see cref="NewXref"/> tried (a test counter).</summary>
    internal int XrefProbes { get; private set; }

    /// <summary>Returns the smallest unused <c>@{prefix}{n}@</c>, n from 1, and marks it used (Ruling 8).</summary>
    public string NewXref(char prefix)
    {
        // Xrefs are never given back, so every number below the next one stays used.
        var xrefs = UsedXrefs;
        for (var n = _nextNumber.GetValueOrDefault(prefix, 1); ; n++)
        {
            var xref = "@" + prefix + n.ToString(CultureInfo.InvariantCulture) + "@";
            XrefProbes++;
            if (xrefs.Add(xref))
            {
                _nextNumber[prefix] = n + 1;
                return xref;
            }
        }
    }

    /// <summary>Gets how many removals and insertions among siblings wait for <see cref="ApplyEdits"/>.</summary>
    public int PendingEdits => _edits.Count;

    /// <summary>Gets how many siblings <see cref="ApplyEdits"/> and <see cref="HasChildWithTag"/> went through (a test counter).</summary>
    internal int SiblingsRead { get; private set; }

    /// <summary>
    /// Drops <paramref name="node"/>, the structure being visited, from its siblings. It stays in their list until
    /// <see cref="ApplyEdits"/>, so that any number of removals takes one pass; <see cref="IsRemoved"/> is true at once.
    /// </summary>
    public void RemoveFromSiblings(GedcomStructure node)
    {
        NoteDropped(node);
        _removed.Add(node);
        _edits.Add((node, null));
    }

    /// <summary>Adds <paramref name="added"/> directly after <paramref name="node"/>, the structure being visited, with <see cref="ApplyEdits"/>.</summary>
    public void InsertAfter(GedcomStructure node, GedcomStructure added) => _edits.Add((node, added));

    /// <summary>Returns whether a row removed <paramref name="node"/>. A row that looks at siblings must pass over such a structure.</summary>
    public bool IsRemoved(GedcomStructure node) => _removed.Count > 0 && _removed.Contains(node);

    /// <summary>
    /// Makes the edits after the first <paramref name="start"/>, which are those among <paramref name="siblings"/>, in one
    /// pass. Called when all of them have been visited.
    /// </summary>
    public void ApplyEdits(List<GedcomStructure> siblings, int start)
    {
        if (_edits.Count == start)
        {
            return;
        }

        var result = new List<GedcomStructure>(siblings.Count + _edits.Count - start);
        var next = start;
        foreach (var sibling in siblings)
        {
            SiblingsRead++;
            if (!_removed.Contains(sibling))
            {
                result.Add(sibling);
            }

            for (; next < _edits.Count && ReferenceEquals(_edits[next].Node, sibling); next++)
            {
                if (_edits[next].After is { } added)
                {
                    result.Add(added);
                }
            }
        }

        siblings.Clear();
        siblings.AddRange(result);
        _edits.RemoveRange(start, _edits.Count - start);
    }

    /// <summary>
    /// Returns whether <paramref name="parent"/> has a child with <paramref name="tag"/>. The children of one structure are
    /// read once while rows ask about it, so a row that gives one of them a new tag must report it with
    /// <see cref="AddChildTag"/>.
    /// </summary>
    public bool HasChildWithTag(GedcomStructure parent, string tag) => ChildTags(parent).Contains(tag);

    /// <summary>Records that a child of <paramref name="parent"/> now has <paramref name="tag"/>, for <see cref="HasChildWithTag"/>.</summary>
    public void AddChildTag(GedcomStructure parent, string tag) => ChildTags(parent).Add(tag);

    /// <summary>Gets how many structures <see cref="NearestRestriction"/> searched (a test counter).</summary>
    internal int RestrictionSearches { get; private set; }

    /// <summary>
    /// Returns the payload of the nearest non-empty <c>RESN</c> under <paramref name="ancestors"/>, from the last one up, or
    /// null. An ancestor is searched once while the walk is inside it, so that any number of siblings can ask. The payload
    /// may be in either version's spelling.
    /// </summary>
    public string? NearestRestriction(IReadOnlyList<GedcomStructure> ancestors)
    {
        ArgumentNullException.ThrowIfNull(ancestors);
        string? nearest = null;
        for (var i = 0; i < ancestors.Count; i++)
        {
            if (i == _restrictions.Count)
            {
                _restrictions.Add((ancestors[i], FindRestriction(ancestors[i])));
            }
            else if (!ReferenceEquals(_restrictions[i].Ancestor, ancestors[i]))
            {
                _restrictions[i] = (ancestors[i], FindRestriction(ancestors[i]));
            }

            nearest = _restrictions[i].Restriction ?? nearest;
        }

        return nearest;
    }

    /// <summary>Adds <paramref name="record"/> to the records, ahead of a trailing <c>TRLR</c>, and marks its xref used.</summary>
    public void AddRecord(GedcomStructure record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var at = Records.Count > 0 && Records[^1].Tag == "TRLR" ? Records.Count - 1 : Records.Count;
        Records.Insert(at, record);
        if (record.Xref is { } xref)
        {
            _xrefs?.Add(xref);
        }
    }

    /// <summary>Returns the dot path of <paramref name="tags"/>, <c>?</c> for an unsafe tag.</summary>
    public static string PathOf(List<string> tags)
    {
        var safe = new string[tags.Count];
        for (var i = 0; i < tags.Count; i++)
        {
            safe[i] = DiagnosticArguments.SafeTag(tags[i]) ?? "?";
        }

        return string.Join('.', safe);
    }

    private HashSet<string> ChildTags(GedcomStructure parent)
    {
        if (_childTags is { } known && ReferenceEquals(known.Parent, parent))
        {
            return known.Tags;
        }

        var tags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var child in parent.ChildSpan)
        {
            SiblingsRead++;
            if (!IsRemoved(child))
            {
                tags.Add(child.Tag);
            }
        }

        _childTags = (parent, tags);
        return tags;
    }

    private string? FindRestriction(GedcomStructure structure)
    {
        RestrictionSearches++;
        foreach (var child in structure.ChildSpan)
        {
            // A restriction the target cannot hold is already kept as an extension when a later sibling asks.
            var restricts = child.Tag is "RESN" or EnumRows.KeptRestriction;
            if (restricts && !string.IsNullOrEmpty(child.Value) && !IsRemoved(child))
            {
                return child.Value;
            }
        }

        return null;
    }

    private static HashSet<string> CollectXrefs(List<GedcomStructure> records)
    {
        var xrefs = new HashSet<string>(StringComparer.Ordinal);
        var work = new Stack<GedcomStructure>(records);
        while (work.Count > 0)
        {
            var structure = work.Pop();
            if (structure.Xref is { } xref)
            {
                xrefs.Add(xref);
            }

            if (structure.ValueIsPointer && structure.Value is { } pointer)
            {
                xrefs.Add(pointer);
            }

            foreach (var child in structure.ChildSpan)
            {
                work.Push(child);
            }
        }

        return xrefs;
    }
}

/// <summary>
/// What a <see cref="ConversionRow"/> sees of the structure it converts, and what it may do. A row may rename the
/// structure (set its <c>Tag</c>), rewrite its payload (set its <c>Value</c>), insert or remove substructures (its
/// <c>Children</c>), drop it (<see cref="Remove"/>), add a sibling (<see cref="InsertAfter"/>) and add level-0 records (<see cref="AddRecord"/>, with an xref from
/// <see cref="NewXref"/>). Every change is reported with <see cref="Report"/>. Rows run children first unless they are
/// <see cref="ConversionRow.BeforeChildren"/> rows: the substructures a row sees are already converted, and structures a
/// row adds are in the target version's form and are not converted again (the <see cref="LossSweep"/> still checks them).
/// A dropped structure and an added sibling reach the parent's <c>Children</c> when all of those have been visited, so a
/// row that looks at siblings passes over the removed ones (<see cref="FirstRecord"/>, <see cref="HasSibling"/>).
/// </summary>
internal sealed class ConversionScope
{
    /// <summary>The note of an entry for a structure kept as an extension because of its payload, not its tag.</summary>
    internal const string ValueNotAllowed = "its value is not allowed there";

    /// <summary>The note of an entry for a structure kept as an extension because its parent has one, and the target version allows one.</summary>
    internal const string OnlyOneAllowed = "only one is allowed there";

    private readonly ConversionSession _session;

    // The tag the structure had in the source, so a report names it whether the row renames before or after reporting.
    private string _sourceTag;

    // The tag path, or null until it is asked for, and the tags it is made of.
    private string? _tagPath;
    private List<string>? _path;

    internal ConversionScope(
        ConversionSession session,
        GedcomStructure node,
        GedcomStructure? parent,
        IReadOnlyList<GedcomStructure> ancestors,
        string typeId,
        string parentTypeId,
        string? recordXref,
        string tagPath)
    {
        _session = session;
        Ancestors = ancestors;
        _sourceTag = node.Tag;
        Node = node;
        Parent = parent;
        TypeId = typeId;
        ParentTypeId = parentTypeId;
        RecordXref = recordXref;
        _tagPath = tagPath;
    }

    /// <summary>Makes this the scope of another structure, for <see cref="ConversionSession.ScopeOf"/>.</summary>
    internal void Enter(
        GedcomStructure node,
        GedcomStructure? parent,
        IReadOnlyList<GedcomStructure> ancestors,
        string typeId,
        string parentTypeId,
        string? recordXref,
        List<string> path)
    {
        Ancestors = ancestors;
        _sourceTag = node.Tag;
        Node = node;
        Parent = parent;
        TypeId = typeId;
        ParentTypeId = parentTypeId;
        RecordXref = recordXref;
        _path = path;
        _tagPath = null;
        Removed = false;
    }

    /// <summary>Gets the structure being converted.</summary>
    public GedcomStructure Node { get; private set; }

    /// <summary>Gets the structure's parent, or null for a level-0 record.</summary>
    public GedcomStructure? Parent { get; private set; }

    /// <summary>
    /// Gets the structure's ancestors, from its level-0 record down to its parent (empty for a level-0 record). The list
    /// is the walk's own and is valid only while the row runs.
    /// </summary>
    public IReadOnlyList<GedcomStructure> Ancestors { get; private set; }

    /// <summary>Gets the structure's type id in the source version, for a row that serves several.</summary>
    public string TypeId { get; private set; }

    /// <summary>Gets the parent's structure type id in the source version (<c>""</c> for a level-0 record).</summary>
    public string ParentTypeId { get; private set; }

    /// <summary>Gets the enclosing level-0 record's xref, filtered for diagnostics (null when it has none or it is unsafe).</summary>
    public string? RecordXref { get; private set; }

    /// <summary>Gets the source tag path from the level-0 record to the structure.</summary>
    public string TagPath => _tagPath ??= ConversionSession.PathOf(_path!);

    /// <summary>Gets the version converted from.</summary>
    public GedcomSpecVersion Source => _session.Source;

    /// <summary>Gets the version converted to.</summary>
    public GedcomSpecVersion Target => _session.Target;

    /// <summary>Gets what the conversion does with structures the target version cannot hold.</summary>
    public DowngradeStrategy Strategy => _session.Strategy;

    /// <summary>Gets whether <see cref="Remove"/> was called.</summary>
    public bool Removed { get; private set; }

    /// <summary>
    /// Reports what was done with the structure, at its record xref and tag path. The message is the code's template
    /// with the structure's source tag (the tag it had before any row renamed it); <c>{0}</c>, <c>{1}</c> and so on in it take <paramref name="safeArguments"/>, which must
    /// be tags (each is filtered with <see cref="DiagnosticArguments.SafeTag"/>), never payload values.
    /// </summary>
    public void Report(GedcomDiagnosticCode code, ConversionAction action, params string[] safeArguments) =>
        _session.AddEntry(Node, RecordXref, TagPath, code, action, _sourceTag, safeArguments);

    /// <summary>
    /// As <see cref="Report"/>, with <paramref name="note"/> appended to the message in parentheses. The note must be fixed
    /// text built from program constants, never a payload value.
    /// </summary>
    public void ReportNoted(GedcomDiagnosticCode code, ConversionAction action, string note) =>
        _session.AddEntry(Node, RecordXref, TagPath, code, action, _sourceTag, [], note);

    /// <summary>
    /// Reports what was done with <paramref name="child"/>, a substructure of this structure (one a row removed or
    /// rewrote, say), at its own tag path. The message is the code's template with the child's tag.
    /// </summary>
    public void ReportChild(GedcomStructure child, GedcomDiagnosticCode code, ConversionAction action)
    {
        ArgumentNullException.ThrowIfNull(child);
        _session.AddEntry(child, RecordXref, TagPath + "." + (DiagnosticArguments.SafeTag(child.Tag) ?? "?"), code, action, child.Tag, []);
    }

    /// <summary>
    /// Reports what was done with the level-0 record <paramref name="record"/> (one a row added, say), at the record's
    /// own xref and tag rather than this structure's. The message is the code's template with the record's tag.
    /// </summary>
    public void ReportRecord(GedcomStructure record, GedcomDiagnosticCode code, ConversionAction action)
    {
        ArgumentNullException.ThrowIfNull(record);
        _session.AddEntry(record, DiagnosticArguments.SafeXref(record.Xref), ConversionSession.PathOf([record.Tag]), code, action, record.Tag, []);
    }

    /// <summary>
    /// Handles a structure the target version cannot hold by the <see cref="Strategy"/> (Ruling 3): reported once with
    /// <paramref name="code"/> and removed, or, under <see cref="DowngradeStrategy.ReportAndKeepAsExtension"/>, reported
    /// with <see cref="GedcomDiagnosticCode.KeptAsExtension"/> and renamed <c>_</c> plus its tag with its subtree kept.
    /// <paramref name="node"/> is this structure or one of its substructures; the entry is at its own tag path.
    /// </summary>
    public void Lose(GedcomStructure node, GedcomDiagnosticCode code)
    {
        ArgumentNullException.ThrowIfNull(node);
        var self = ReferenceEquals(node, Node);
        var keep = Strategy == DowngradeStrategy.ReportAndKeepAsExtension;
        var reported = keep ? GedcomDiagnosticCode.KeptAsExtension : code;
        var action = keep ? ConversionAction.KeptAsExtension : ConversionAction.Dropped;
        if (self)
        {
            Report(reported, action);
        }
        else
        {
            ReportChild(node, reported, action);
        }

        if (keep)
        {
            node.Tag = "_" + node.Tag;
        }
        else if (self)
        {
            Remove();
        }
        else
        {
            _session.NoteDropped(node);
            Node.Children.Remove(node);
        }
    }

    /// <summary>
    /// Keeps the structure as an extension, <c>_</c> plus its tag, because the target version does not allow its payload
    /// and has no other form for it. Unlike <see cref="Lose"/> it does so whatever the <see cref="Strategy"/>: the payload
    /// is not allowed in the source version either, so the change of version is no reason to drop it. A
    /// <paramref name="note"/> other than <see cref="ValueNotAllowed"/> gives another such reason.
    /// </summary>
    public void KeepAsExtension(string note = ValueNotAllowed)
    {
        ReportNoted(GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension, note);
        Node.Tag = "_" + Node.Tag;
    }

    /// <summary>Drops the structure, with its substructures, from its parent (or a level-0 record from the records).</summary>
    public void Remove()
    {
        if (!Removed)
        {
            _session.RemoveFromSiblings(Node);
            Removed = true;
        }
    }

    /// <summary>Adds <paramref name="added"/>, in the target version's form, directly after the structure. Only for one that has a parent.</summary>
    public void InsertAfter(GedcomStructure added) => _session.InsertAfter(Node, added);

    /// <summary>Returns whether the structure's parent has a child with <paramref name="tag"/>, as the rows have left them so far.</summary>
    public bool HasSibling(string tag) => Parent is not null && _session.HasChildWithTag(Parent, tag);

    /// <summary>Gives the structure <paramref name="tag"/>, so that <see cref="HasSibling"/> finds it there for the siblings after it.</summary>
    public void RenameForSiblings(string tag)
    {
        Node.Tag = tag;
        if (Parent is not null)
        {
            _session.AddChildTag(Parent, tag);
        }
    }

    /// <summary>Returns the first level-0 record with <paramref name="tag"/> and an xref, or null.</summary>
    public GedcomStructure? FirstRecord(string tag) =>
        _session.Records.Find(r => r.Tag == tag && r.Xref is not null && !_session.IsRemoved(r));

    /// <summary>
    /// Returns the smallest unused <c>@{prefix}{n}@</c>, n from 1, checked against every xref in the document, defined or
    /// pointed to (Ruling 8).
    /// </summary>
    public string NewXref(char prefix) => _session.NewXref(prefix);

    /// <summary>Returns the payload of the nearest non-empty <c>RESN</c> on the structure's ancestors, from its parent up to its record, or null.</summary>
    public string? NearestRestriction() => _session.NearestRestriction(Ancestors);

    /// <summary>Adds a level-0 record in the target version's form, ahead of the trailer.</summary>
    public void AddRecord(GedcomStructure record) => _session.AddRecord(record);
}
