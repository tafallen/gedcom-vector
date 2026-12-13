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
    private readonly Dictionary<char, int> _nextNumber = [];

    // By depth, the ancestor last searched for a RESN and the payload found.
    private readonly List<(GedcomStructure Ancestor, string? Restriction)> _restrictions = [];
    private HashSet<string>? _xrefs;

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

    /// <summary>
    /// Gets the diagnostics raised while the rows ran: media lines moved under their file (<see cref="MisplacedMedia"/>)
    /// and structures not converted for their depth (<see cref="MarkTooDeep"/>).
    /// </summary>
    public DiagnosticBag MovedDiagnostics { get; } = new(new GedcomReadOptions().MaxDiagnostics);

    /// <summary>Gets or sets the renaming of the xrefs that the target version does not allow, or null when none needs it.</summary>
    public XrefRows? Xrefs { get; set; }

    /// <summary>Gets the structures <see cref="MarkTooDeep"/> marked, or null when there are none.</summary>
    public IReadOnlySet<GedcomStructure>? TooDeep => _tooDeep;

    /// <summary>
    /// Gets every xref in use, collected on first use: those on records and (malformed) substructures alike, and every
    /// pointer payload, so a new xref never resolves a dangling pointer by accident. An xref taken later is added.
    /// </summary>
    public HashSet<string> UsedXrefs => _xrefs ??= CollectXrefs(Records);

    /// <summary>
    /// Marks <paramref name="node"/> as a structure the source version already held as an extension (no source rule, or
    /// a payload of the wrong shape): it and its subtree are left as written and the <see cref="LossSweep"/> skips them.
    /// </summary>
    public void MarkSourceExtension(GedcomStructure node) => _sourceExtensions.Add(node);

    /// <summary>
    /// Marks <paramref name="node"/>, below <see cref="MapContext.MaxModelledLevel"/>, as a source extension (the source
    /// document holds it as one) and raises <see cref="GedcomDiagnosticCode.NestingTooDeep"/> for it at
    /// <paramref name="tagPath"/>. The mapping of the result raises it for no marked structure again.
    /// </summary>
    public void MarkTooDeep(GedcomStructure node, string tagPath, string? recordXref)
    {
        MarkSourceExtension(node);
        (_tooDeep ??= new HashSet<GedcomStructure>(ReferenceEqualityComparer.Instance)).Add(node);
        MovedDiagnostics.Add(GedcomDiagnosticCode.NestingTooDeep, node.SourceLine, recordXref, tagPath, DiagnosticArguments.SafeTag(node.Tag));
    }

    /// <summary>Returns whether <see cref="MarkSourceExtension"/> marked <paramref name="node"/>.</summary>
    public bool IsSourceExtension(GedcomStructure node) => _sourceExtensions.Contains(node);

    /// <summary>Adds an entry for a structure: its message is the code's template with the tags only, plus the optional fixed <paramref name="note"/>.</summary>
    public void AddEntry(string? recordXref, string tagPath, GedcomDiagnosticCode code, ConversionAction action, string? tag, ReadOnlySpan<string> safeArguments, string? note = null)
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

        Report.Add(new ConversionEntry(recordXref, tagPath, code, message, action));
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

    private string? FindRestriction(GedcomStructure structure)
    {
        RestrictionSearches++;
        foreach (var child in structure.ChildSpan)
        {
            if (child.Tag == "RESN" && !string.IsNullOrEmpty(child.Value))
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
/// <c>Children</c>), drop it (<see cref="Remove"/>) and add level-0 records (<see cref="AddRecord"/>, with an xref from
/// <see cref="NewXref"/>). Every change is reported with <see cref="Report"/>. Rows run children first unless they are
/// <see cref="ConversionRow.BeforeChildren"/> rows: the substructures a row sees are already converted, and structures a
/// row adds are in the target version's form and are not converted again (the <see cref="LossSweep"/> still checks them).
/// </summary>
internal sealed class ConversionScope
{
    private readonly ConversionSession _session;

    // The tag the structure had in the source, so a report names it whether the row renames before or after reporting.
    private readonly string _sourceTag;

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
        TagPath = tagPath;
    }

    /// <summary>Gets the structure being converted.</summary>
    public GedcomStructure Node { get; }

    /// <summary>Gets the structure's parent, or null for a level-0 record.</summary>
    public GedcomStructure? Parent { get; }

    /// <summary>
    /// Gets the structure's ancestors, from its level-0 record down to its parent (empty for a level-0 record). The list
    /// is the walk's own and is valid only while the row runs.
    /// </summary>
    public IReadOnlyList<GedcomStructure> Ancestors { get; }

    /// <summary>Gets the structure's type id in the source version, for a row that serves several.</summary>
    public string TypeId { get; }

    /// <summary>Gets the parent's structure type id in the source version (<c>""</c> for a level-0 record).</summary>
    public string ParentTypeId { get; }

    /// <summary>Gets the enclosing level-0 record's xref, filtered for diagnostics (null when it has none or it is unsafe).</summary>
    public string? RecordXref { get; }

    /// <summary>Gets the source tag path from the level-0 record to the structure.</summary>
    public string TagPath { get; }

    /// <summary>Gets the level-0 records being converted, in document order. Add records with <see cref="AddRecord"/>.</summary>
    public IReadOnlyList<GedcomStructure> Records => _session.Records;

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
        _session.AddEntry(RecordXref, TagPath, code, action, _sourceTag, safeArguments);

    /// <summary>
    /// As <see cref="Report"/>, with <paramref name="note"/> appended to the message in parentheses. The note must be fixed
    /// text built from program constants, never a payload value.
    /// </summary>
    public void ReportNoted(GedcomDiagnosticCode code, ConversionAction action, string note) =>
        _session.AddEntry(RecordXref, TagPath, code, action, _sourceTag, [], note);

    /// <summary>
    /// Reports what was done with <paramref name="child"/>, a substructure of this structure (one a row removed or
    /// rewrote, say), at its own tag path. The message is the code's template with the child's tag.
    /// </summary>
    public void ReportChild(GedcomStructure child, GedcomDiagnosticCode code, ConversionAction action)
    {
        ArgumentNullException.ThrowIfNull(child);
        _session.AddEntry(RecordXref, TagPath + "." + (DiagnosticArguments.SafeTag(child.Tag) ?? "?"), code, action, child.Tag, []);
    }

    /// <summary>
    /// Reports what was done with the level-0 record <paramref name="record"/> (one a row added, say), at the record's
    /// own xref and tag rather than this structure's. The message is the code's template with the record's tag.
    /// </summary>
    public void ReportRecord(GedcomStructure record, GedcomDiagnosticCode code, ConversionAction action)
    {
        ArgumentNullException.ThrowIfNull(record);
        _session.AddEntry(DiagnosticArguments.SafeXref(record.Xref), ConversionSession.PathOf([record.Tag]), code, action, record.Tag, []);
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
            Node.Children.Remove(node);
        }
    }

    /// <summary>Drops the structure, with its substructures, from its parent (or a level-0 record from the records).</summary>
    public void Remove()
    {
        if (Removed)
        {
            return;
        }

        var siblings = Parent is null ? _session.Records : Parent.Children;
        for (var i = 0; i < siblings.Count; i++)
        {
            if (ReferenceEquals(siblings[i], Node))
            {
                siblings.RemoveAt(i);
                break;
            }
        }

        Removed = true;
    }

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
