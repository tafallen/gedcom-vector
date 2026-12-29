using System.Globalization;
using System.Runtime.CompilerServices;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Writes the children one <see cref="ChildRule"/> holds for <paramref name="parent"/>, through <paramref name="scope"/>:
/// scalars at once, elements queued to be written in source order. The write side of a <see cref="ChildMapper{T}"/>.
/// </summary>
/// <typeparam name="T">The parent model type.</typeparam>
/// <param name="parent">The model object whose members are written.</param>
/// <param name="scope">The rule's tag, the level and the write context.</param>
internal delegate void ChildWriter<in T>(T parent, WriteScope scope);

/// <summary>
/// What a <see cref="ChildWriter{T}"/> writes through: one rule under one parent, at the level of the rule's lines. In
/// probe mode (Ruling 5) nothing is written or queued; the context only learns that something would have been.
/// </summary>
internal readonly struct WriteScope
{
    private readonly WriteContext _context;
    private readonly ChildRule _rule;
    private readonly int _level;
    private readonly bool _probe;

    /// <summary>Creates the scope of <paramref name="rule"/> for lines at <paramref name="level"/>.</summary>
    internal WriteScope(WriteContext context, ChildRule rule, int level, bool probe)
    {
        _context = context;
        _rule = rule;
        _level = level;
        _probe = probe;
    }

    /// <summary>Gets the rule's tag: the tag of every line this scope writes.</summary>
    public string Tag => _rule.Tag;

    /// <summary>Gets the rule's structure type id: the type id of every element this scope queues.</summary>
    public string TypeId => _rule.TypeId;

    /// <summary>Gets the GEDCOM version being written.</summary>
    public GedcomSpecVersion Version => _context.Version;

    /// <summary>Gets the write context, for the options of the write.</summary>
    public WriteContext Context => _context;

    /// <summary>
    /// Gets a value indicating whether this scope only probes (Ruling 5): the rule belongs to the other version, and a
    /// writer that writes a line whatever the model holds (the 5.5.1 <c>CHAR</c>) checks it to write nothing then.
    /// </summary>
    public bool IsProbe => _probe;

    /// <summary>Gets the level of the rule's lines.</summary>
    public int Level => _level;

    /// <summary>Writes one line with <paramref name="value"/>: null writes nothing, and <c>""</c> writes the bare tag.</summary>
    public void Text(string? value)
    {
        if (value is not null)
        {
            Emit(value, isPointer: false);
        }
    }

    /// <summary>Writes one line per value, in list order.</summary>
    public void Texts(List<string>? values)
    {
        if (values is null)
        {
            return;
        }

        foreach (var value in values)
        {
            Text(value);
        }
    }

    /// <summary>
    /// Writes one pointer line: null writes nothing. A value that is not pointer-shaped is written as text with
    /// <see cref="GedcomDiagnosticCode.PointerFlagOnText"/> (Ruling 9).
    /// </summary>
    public void Pointer(string? xref)
    {
        if (xref is not null)
        {
            Emit(xref, isPointer: true);
        }
    }

    /// <summary>Writes one pointer line per xref, in list order.</summary>
    public void Pointers(List<string>? xrefs)
    {
        if (xrefs is null)
        {
            return;
        }

        foreach (var xref in xrefs)
        {
            Pointer(xref);
        }
    }

    /// <summary>Writes the enumeration value's <see cref="GedcomEnumValue{TEnum}.Raw"/> text verbatim; null writes nothing.</summary>
    public void Enum<TEnum>(GedcomEnumValue<TEnum>? value)
        where TEnum : struct, System.Enum
    {
        if (value is { } known)
        {
            Text(known.Raw);
        }
    }

    /// <summary>Writes an integer, formatted invariantly into a stack buffer; null writes nothing.</summary>
    public void Integer(int? value)
    {
        if (value is not { } number)
        {
            return;
        }

        Span<char> buffer = stackalloc char[11];
        number.TryFormat(buffer, out var written, default, CultureInfo.InvariantCulture);
        Emit(buffer[..written], isPointer: false);
    }

    /// <summary>
    /// Writes one line now, for a scalar with leaf substructures (a <c>DATE</c> with its <c>TIME</c>): its leaves follow
    /// through <see cref="LineScope.Leaf"/>. Null writes nothing, and the returned scope then writes no leaves.
    /// </summary>
    public LineScope Line(string? value, bool isPointer = false)
    {
        if (value is null)
        {
            return default;
        }

        if (_probe)
        {
            _context.ProbeHit();
            return default;
        }

        _context.WriteScalar(_level, _rule.Tag, value, isPointer);
        return new LineScope(_context, _level, _rule.Tag, outerTag: null);
    }

    /// <summary>
    /// Queues <paramref name="element"/> with its <see cref="GedcomElement.SourceOrder"/>, to be written with
    /// <paramref name="value"/> on its line and its children by <paramref name="map"/>. Null queues nothing. For an
    /// element of a list use <see cref="ListElement"/>, which keeps the list's order.
    /// </summary>
    public void Element<TElement>(TElement? element, string? value, StructureMap<TElement> map, bool isPointer = false)
        where TElement : GedcomElement =>
        Queue(element, value, map, isPointer, xref: null, listId: 0, listIndex: 0);

    /// <summary>
    /// Queues the element at <paramref name="index"/> of <paramref name="elements"/> as <see cref="Element"/> does, to be
    /// written in list order among those of the list that are queued, by this rule or another. The caller reads the element with
    /// <see cref="WriteContext.Entry"/>, which refuses a null.
    /// </summary>
    /// <param name="elements">The list.</param>
    /// <param name="index">The element's index.</param>
    /// <param name="value">The value of the element's line.</param>
    /// <param name="map">The map that writes the element's children.</param>
    /// <param name="isPointer">Whether <paramref name="value"/> is a pointer.</param>
    /// <param name="oneRule">
    /// Whether no other rule queues elements of the list in the version written, and this one goes through it in order.
    /// </param>
    /// <remarks>Not inlined, so that the many rules that find no element of their kind in a list stay small.</remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void ListElement<TElement>(List<TElement> elements, int index, string? value, StructureMap<TElement> map, bool isPointer = false, bool oneRule = false)
        where TElement : GedcomElement =>
        Queue(elements[index], value, map, isPointer, xref: null, EnterList(elements, oneRule), index);

    /// <summary>
    /// Queues every element of <paramref name="elements"/>, each with no value on its line. The list is the property
    /// <paramref name="member"/> of <paramref name="owner"/>, for the exception a null entry throws
    /// (<see cref="WriteContext.Entry"/>).
    /// </summary>
    public void Elements<TElement>(List<TElement>? elements, object owner, string member, StructureMap<TElement> map)
        where TElement : GedcomElement
    {
        if (elements is null)
        {
            return;
        }

        var listId = EnterList(elements, oneRule: true);
        for (var i = 0; i < elements.Count; i++)
        {
            Queue(_context.Entry(elements, i, owner, member), null, map, isPointer: false, xref: null, listId, i);
        }
    }

    /// <summary>Queues every element of <paramref name="elements"/>, each with the value <paramref name="value"/> gives it (a static lambda); a null entry throws.</summary>
    public void Elements<TElement>(List<TElement>? elements, object owner, string member, StructureMap<TElement> map, Func<TElement, string?> value, bool isPointer = false)
        where TElement : GedcomElement
    {
        if (elements is null)
        {
            return;
        }

        var listId = EnterList(elements, oneRule: true);
        for (var i = 0; i < elements.Count; i++)
        {
            var element = _context.Entry(elements, i, owner, member);
            Queue(element, value(element), map, isPointer, xref: null, listId, i);
        }
    }

    /// <summary>
    /// Queues a level-0 <paramref name="record"/> with its <see cref="GedcomRecord.Xref"/> (none when it is empty) and
    /// <paramref name="value"/> on its line. Null queues nothing.
    /// </summary>
    public void Record<TRecord>(TRecord? record, StructureMap<TRecord> map, string? value = null)
        where TRecord : GedcomRecord =>
        Queue(record, value, map, isPointer: false, XrefOf(record), listId: 0, listIndex: 0);

    /// <summary>Queues every record of <paramref name="records"/>, each with the value <paramref name="value"/> gives it (a static lambda), if any; a null entry throws.</summary>
    public void Records<TRecord>(List<TRecord>? records, object owner, string member, StructureMap<TRecord> map, Func<TRecord, string?>? value = null)
        where TRecord : GedcomRecord
    {
        if (records is null)
        {
            return;
        }

        var listId = EnterList(records, oneRule: true);
        for (var i = 0; i < records.Count; i++)
        {
            var record = _context.Entry(records, i, owner, member);
            Queue(record, value?.Invoke(record), map, isPointer: false, XrefOf(record), listId, i);
        }
    }

    /// <summary>
    /// Raises <paramref name="code"/> at this rule's tag path. In probe mode it counts as a hit instead: content that
    /// only reports itself is still content the other version holds.
    /// </summary>
    public void Report(GedcomDiagnosticCode code)
    {
        if (_probe)
        {
            _context.ProbeHit();
            return;
        }

        _context.Report(code, _rule.Tag);
    }

    /// <summary>
    /// Raises <see cref="GedcomDiagnosticCode.ContentNotWritable"/> at the tag path of the element being written, with
    /// <paramref name="member"/>, the member's model property name (<c>Type.Property</c>): the parent holds content
    /// this rule cannot write as it stands, so it is not written. In probe mode it counts as a hit instead.
    /// </summary>
    public void NotWritable(string member)
    {
        if (_probe)
        {
            _context.ProbeHit();
            return;
        }

        _context.ReportNotWritable(member);
    }

    /// <summary>
    /// Returns whether <paramref name="extensions"/>, the property <paramref name="member"/> of <paramref name="owner"/>,
    /// has any entry. A null entry throws, as it does in a list that is written.
    /// </summary>
    public bool HasEntries(List<GedcomExtension>? extensions, GedcomElement owner, string member)
    {
        for (var i = 0; i < (extensions?.Count ?? 0); i++)
        {
            _context.Entry(extensions!, i, owner, member);
        }

        return extensions is { Count: > 0 };
    }

    private static string? XrefOf(GedcomRecord? record) => string.IsNullOrEmpty(record?.Xref) ? null : record.Xref;

    // Most lists have one element, so they are let through without a call.
    private ushort EnterList<TElement>(List<TElement> elements, bool oneRule)
        where TElement : GedcomElement =>
        elements.Count < 2 || _probe ? (ushort)0 : _context.EnterList(_level, elements, oneRule);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Queue(GedcomElement? element, string? value, StructureMap map, bool isPointer, string? xref, ushort listId, int listIndex)
    {
        if (element is null)
        {
            return;
        }

        if (_probe)
        {
            _context.ProbeHit();
            return;
        }

        _context.Enqueue(_level, WriteItem.ForElement(element, map, _rule, value, isPointer, xref, listId, listIndex));
    }

    private void Emit(ReadOnlySpan<char> value, bool isPointer)
    {
        if (_probe)
        {
            _context.ProbeHit();
            return;
        }

        _context.WriteScalar(_level, _rule.Tag, value, isPointer);
    }
}

/// <summary>A line <see cref="WriteScope.Line"/> wrote (or did not), for writing its leaf substructures.</summary>
internal readonly struct LineScope
{
    private readonly WriteContext? _context;
    private readonly int _level;
    private readonly string? _tag;
    private readonly string? _outerTag;
    private readonly string[]? _outerPath;

    internal LineScope(WriteContext context, int level, string tag, string? outerTag, string[]? outerPath = null)
    {
        _context = context;
        _level = level;
        _tag = tag;
        _outerTag = outerTag;
        _outerPath = outerPath;
    }

    /// <summary>Gets a value indicating whether the line was written; only then are its leaves.</summary>
    public bool IsWritten => _context is not null;

    /// <summary>
    /// Raises <see cref="GedcomDiagnosticCode.NotWrittenInVersion"/> at the leaf <paramref name="tag"/> of this line, for
    /// a leaf the version written cannot hold (Ruling 5); nothing when the line was not written.
    /// </summary>
    public void NotWritten(string tag)
    {
        if (_context is null)
        {
            return;
        }

        var pushed = PushLinePath(_context);
        _context.Report(GedcomDiagnosticCode.NotWrittenInVersion, tag);
        PopLinePath(_context, pushed);
    }

    /// <summary>
    /// Writes one leaf at the next level when this line was written and <paramref name="value"/> is not null, and returns
    /// its scope, so a leaf can have leaves of its own (<c>FORM.MEDI.PHRASE</c>). A diagnostic at a leaf names every
    /// line above it, from the rule's line down.
    /// </summary>
    public LineScope Leaf(string tag, string? value, bool isPointer = false)
    {
        if (_context is null || value is null)
        {
            return default;
        }

        var pushed = PushLinePath(_context);
        _context.WriteScalar(_level + 1, tag, value, isPointer);
        PopLinePath(_context, pushed);

        // A leaf's scope keeps its parent's tag and the line above it as fields, so a leaf of the rule's line or of its
        // leaf allocates nothing; a leaf three lines down (a rare form: LDS STAT.DATE.TIME, FORM.MEDI.PHRASE) keeps the
        // lines above those in a small array.
        string[]? outerPath = null;
        if (_outerTag is not null)
        {
            var count = _outerPath?.Length ?? 0;
            outerPath = new string[count + 1];
            _outerPath?.CopyTo(outerPath, 0);
            outerPath[count] = _outerTag;
        }

        return new LineScope(_context, _level + 1, tag, _tag, outerPath);
    }

    /// <summary>
    /// Writes <paramref name="extensions"/>, the property <paramref name="member"/> of <paramref name="owner"/>, under this
    /// line when it was written, by their <see cref="GedcomExtension.SourceOrder"/>. Call it after the leaves. A null entry throws.
    /// </summary>
    public void Extensions(List<GedcomExtension>? extensions, GedcomElement owner, string member)
    {
        if (_context is null || extensions is not { Count: > 0 })
        {
            return;
        }

        // The queue of the level below is free: the elements that use it are written after the rules have run.
        _context.OpenQueue(_level + 1);
        _context.EnqueueExtensions(extensions, owner, member, _level + 1);
        var pushed = PushLinePath(_context);
        _context.FlushQueue(_level + 1);
        PopLinePath(_context, pushed);
    }

    // Puts the tags of the lines above a leaf of this line on the context's tag path: the outer path, the outer tag and
    // this line's tag. Returns how many were pushed.
    private int PushLinePath(WriteContext context)
    {
        var pushed = 0;
        if (_outerPath is not null)
        {
            foreach (var outer in _outerPath)
            {
                context.PushPath(outer);
                pushed++;
            }
        }

        if (_outerTag is not null)
        {
            context.PushPath(_outerTag);
            pushed++;
        }

        context.PushPath(_tag!);
        return pushed + 1;
    }

    private static void PopLinePath(WriteContext context, int pushed)
    {
        for (var i = 0; i < pushed; i++)
        {
            context.PopPath();
        }
    }
}
