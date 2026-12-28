using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// Builds one level-0 record tree at a time from tokenized lines: keeps a level stack, folds <c>CONC</c> and
/// <c>CONT</c> into their parent's value, repairs malformed lines leniently with diagnostics, and records what became
/// of every line. Each physical line value is unescaped exactly once, on its own, as it is read: a value starting with
/// <c>@@</c> loses its first <c>@</c> (except, in 5.5.1, one starting <c>@@#</c>), so folding never creates a new leading <c>@@</c>. The pointer flag is taken from
/// the raw value of a structure's own line; a value with spaces between <c>@</c> signs is a pointer only as
/// <see cref="SpacedXrefs"/> or <see cref="PointersByForm"/> say. Text of a placeholder structure (empty tag) stays verbatim and is never a
/// pointer. ANSEL conversion is left to the document reader, which runs it on the folded value.
/// </summary>
internal sealed class GedcomStructureReader
{
    private const int LargeBuilderCapacity = 65536;

    // The deepest level a line can have: the tokenizer reads at most three digits.
    private const int MaxLevel = 999;

    private readonly GedcomLineReader _lines;
    private readonly GedcomStringPool _pool;

    /// <summary>The longest decoded value <see cref="ValuePool"/> is asked for; a longer one is copied.</summary>
    internal const int PooledValueMaxLength = 256;

    /// <summary>The slots of the value pool of one read, as <see cref="CreateValuePool"/> makes it: the most values it holds.</summary>
    internal const int PooledValueSlots = 4096;

    // Tags have their own pool: a file has a few dozen distinct tags, so their table stays small and in cache instead
    // of sharing the xref pool, which holds one entry per record. Each tag is marked once, as it is added, with whether
    // its values are pooled, so a line's test is one flag.
    private readonly GedcomStringPool _tags = new(64, IsPooledTag);
    private readonly DiagnosticBag _diagnostics;
    private readonly LineAccounting? _accounting;

    // Open structures indexed by level; _open[0] is the current record.
    private readonly List<GedcomStructure> _open = [];

    // Per level: a reusable builder and whether it currently holds the folded value of _open[level].
    private StringBuilder?[] _builders = new StringBuilder?[8];
    private bool[] _building = new bool[8];

    // Per level: the children read so far for _open[level], stored on it as one exact-size array when it closes.
    private List<GedcomStructure>?[] _childBuffers = new List<GedcomStructure>?[8];

    private string? _recordXref;
    private int _receiverLevel = -1;
    private int _blankRun;
    private int _lineNumber;
    private bool _leadingWhitespaceReported;
    private GedcomDiagnostic? _blankDiagnostic;
    private GedcomStructure? _completed;
    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>>? _spacedXrefs;

    // Where the 5.5.1 "@@#" exemption left a leading "@@" undecoded: the structure and the character offset in its
    // value of the first "@". One list for the record being read, one for the record just returned.
    private List<(GedcomStructure Structure, int Offset)> _kept = [];
    private List<(GedcomStructure Structure, int Offset)> _completedKept = [];

    // Set by UseVersion, after which the two lists above are never read again, so nothing more is added to them: a
    // structure in them would outlive its record, which a node pool takes back once the record is mapped.
    private bool _versionSet;

    /// <summary>
    /// Gets what <see cref="GedcomDiagnosticCode.BlankLinesIgnored"/>, raised once per read, gave: the diagnostic, or
    /// <see cref="DiagnosticBag.NotStored"/> when it was suppressed or left out; null when it was not raised.
    /// </summary>
    internal GedcomDiagnostic? BlankLinesDiagnostic => _blankDiagnostic;

    /// <summary>
    /// Gets what <see cref="GedcomDiagnosticCode.LeadingWhitespace"/>, raised once per read, gave, as
    /// <see cref="BlankLinesDiagnostic"/> does.
    /// </summary>
    internal GedcomDiagnostic? LeadingWhitespaceDiagnostic { get; private set; }

    /// <summary>
    /// Gets how many diagnostics the bag stored once the first line was processed: those of the first line are below it.
    /// -1 before any line is read. A parallel read places them where a single-threaded read raises them, before the
    /// mapping of the record before.
    /// </summary>
    internal int FirstLineDiagnosticsEnd { get; private set; } = -1;

    /// <summary>Gets the number of the last line read (a test counter, and the line a rejection names).</summary>
    internal int LineNumber => _lineNumber;

    /// <summary>
    /// Gets a value indicating whether a record is open: after <see cref="ReadRecord"/> returned a record, that the
    /// line starting the next one was already read.
    /// </summary>
    internal bool HasOpenRecord => _open.Count > 0;

    /// <summary>Gets how many diagnostic tag paths were built (a test counter).</summary>
    internal int PathsBuilt { get; private set; }

    /// <summary>Gets a value indicating whether the lines are ANSEL read as Latin-1, so undefined bytes in values are counted.</summary>
    public bool IsAnsel { get; init; }

    /// <summary>
    /// Gets the xrefs with spaces that records of this 5.5.1 file have, as <see cref="FoundSpacedXrefs"/> of an earlier
    /// read gives them: a value that is one of them is a pointer. Null when there are none or they are not known yet; every
    /// value with spaces is then text.
    /// </summary>
    public HashSet<string>? SpacedXrefs
    {
        init => _spacedXrefs = value?.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>
    /// Gets a value indicating whether a 5.5.1 value is a pointer with spaces by its form alone. For text in which the
    /// first <c>@</c> of every other value is doubled, as this library writes it, and for text without its records.
    /// </summary>
    public bool PointersByForm { get; init; }

    /// <summary>
    /// Gets the pool the structures and their children arrays are rented from, or null to allocate each one. The caller
    /// returns each record's tree to it once done with the record.
    /// </summary>
    public RawNodePool? NodePool { get; init; }

    /// <summary>
    /// Gets the pool a line's decoded value is taken from, or null to copy every value. Only values of the tags
    /// <see cref="IsPooledTag"/> lists, at most <see cref="PooledValueMaxLength"/> characters, are pooled: tags whose
    /// values real trees repeat. Set for the typed read, where equal values then share one instance in the model.
    /// </summary>
    public GedcomValuePool? ValuePool { get; init; }

    /// <summary>Creates a value pool for one read, of <see cref="PooledValueSlots"/> slots.</summary>
    internal static GedcomValuePool CreateValuePool() => new(PooledValueSlots);

    // Places, citation pages, name pieces, sex, types and extension values: the values real trees repeat. Not DATE:
    // sharing date texts measured about 4.5% slower on the typed read with no gain in time, unlike the others.
    internal static bool IsPooledTag(string tag) =>
        tag.StartsWith('_') || tag is "PAGE" or "PLAC" or "SEX" or "GIVN" or "SURN" or "TYPE";

    /// <summary>Gets the xrefs with spaces of the level-0 records read so far, or null when there are none.</summary>
    public HashSet<string>? FoundSpacedXrefs { get; private set; }

    /// <summary>
    /// Gets the number of undefined ANSEL bytes in the values read so far. Tags, xrefs and pointers are kept as Latin-1
    /// and lose nothing, so they do not count.
    /// </summary>
    public int UndefinedAnselCount { get; private set; }

    /// <summary>Gets the first line with such a byte, or null when there is none.</summary>
    public int? FirstUndefinedAnselLine { get; private set; }

    /// <summary>
    /// The version whose escape rule decodes line values; 5.5.1 until <see cref="UseVersion"/> is called. The header
    /// record itself is therefore decoded as 5.5.1.
    /// </summary>
    public GedcomSpecVersion Version { get; private set; } = GedcomSpecVersion.Gedcom551;

    /// <summary>
    /// Switches decoding to <paramref name="version"/> once the header has been read. The header record is already
    /// returned and the level-0 line that ends it is already read, both decoded as 5.5.1. Only a raw value starting
    /// <c>@@#</c> decodes differently (5.5.1 leaves it unchanged), so for 7.0 one <c>@</c> is stripped here from every
    /// first-line value and continuation segment of those two records where that exemption fired.
    /// </summary>
    public void UseVersion(GedcomSpecVersion version)
    {
        Version = version;
        _versionSet = true;
        if (version == GedcomSpecVersion.Gedcom70)
        {
            StripKept(_completedKept);
            StripKept(_kept);
        }

        _completedKept.Clear();
        _kept.Clear();
    }

    // Offsets were recorded in increasing order, so removing from the end keeps the earlier ones valid.
    private static void StripKept(List<(GedcomStructure Structure, int Offset)> kept)
    {
        for (var i = kept.Count - 1; i >= 0; i--)
        {
            var (structure, offset) = kept[i];
            if (structure.Value is { } value && offset < value.Length && value[offset] == '@')
            {
                structure.Value = value.Remove(offset, 1);
            }
        }
    }

    public GedcomStructureReader(GedcomLineReader lines, GedcomStringPool pool, DiagnosticBag diagnostics, LineAccounting? accounting)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(diagnostics);
        _lines = lines;
        _pool = pool;
        _diagnostics = diagnostics;
        _accounting = accounting;
    }

    /// <summary>Returns the next complete level-0 record tree, or null when the input is exhausted.</summary>
    public GedcomStructure? ReadRecord()
    {
        while (_lines.TryReadLine(out var text, out var lineNumber))
        {
            _lineNumber = lineNumber;
            Process(GedcomLineTokenizer.Tokenize(text), text, _lines.LastLineTruncated);
            if (FirstLineDiagnosticsEnd < 0)
            {
                FirstLineDiagnosticsEnd = _diagnostics.Position;
            }

            if (_completed is { } completed)
            {
                _completed = null;
                return completed;
            }
        }

        if (_open.Count == 0)
        {
            return null;
        }

        var last = _open[0];
        CloseFrom(0);
        _receiverLevel = -1;
        _recordXref = null;
        return last;
    }

    private void Process(GedcomLine line, ReadOnlySpan<char> text, bool truncated)
    {
        switch (line.Kind)
        {
            case GedcomLineKind.Blank:
                ProcessBlank(truncated);
                break;
            case GedcomLineKind.NoLevel:
                ProcessNoLevel(text, truncated);
                _blankRun = 0;
                break;
            default:
                ProcessStructure(line, truncated);
                _blankRun = 0;
                break;
        }
    }

    // A blank line stays accounted by the one BlankLinesIgnored diagnostic. When a level-less line follows, the run of
    // blank lines before it becomes line breaks in the value it is appended to.
    private void ProcessBlank(bool truncated)
    {
        string? path = null;
        if (truncated)
        {
            Add(GedcomDiagnosticCode.LineTooLong, _open.Count, null, null, ref path);
        }

        _blankRun++;
        _blankDiagnostic ??= Add(GedcomDiagnosticCode.BlankLinesIgnored, _open.Count, null, null, ref path);
        Account(LineDispositionKind.Diagnostic, null, _blankDiagnostic);
    }

    // A level-less line keeps its text exactly, leading whitespace included (so it raises no LeadingWhitespace note).
    // With no structure before it, it becomes a level-0 placeholder record holding the text as its value. After a
    // line at the deepest level its text goes to that line's parent instead: a line break in a value is written as a
    // CONT line one level down, and none can be written below level 999.
    private void ProcessNoLevel(ReadOnlySpan<char> text, bool truncated)
    {
        CountUndefinedAnsel(text, _lineNumber);
        var receiver = Math.Min(_receiverLevel, MaxLevel - 1);
        var count = receiver + 1;
        string? path = null;
        if (truncated)
        {
            Add(GedcomDiagnosticCode.LineTooLong, count, null, null, ref path);
        }

        if (_receiverLevel < 0)
        {
            var placeholder = NewStructure();
            placeholder.Value = text.ToString();
            placeholder.SourceLine = _lineNumber;
            _recordXref = null;
            RotateKept();
            Push(placeholder);
            _receiverLevel = 0;
            Add(GedcomDiagnosticCode.LineWithoutLevelUnplaced, count, null, null, ref path);
            Account(LineDispositionKind.Structure, placeholder, null);
            return;
        }

        for (var i = 0; i < _blankRun; i++)
        {
            Append(receiver, newline: true, default);
        }

        Append(receiver, newline: true, text);
        Add(GedcomDiagnosticCode.LineWithoutLevel, count, null, null, ref path);
        Account(LineDispositionKind.Folded, _open[receiver], null);
    }

    // Structure and NoTag lines. A NoTag line becomes a placeholder structure with an empty tag at its level, so the
    // lines after it stay under the right parent and its xref is kept.
    private void ProcessStructure(GedcomLine line, bool truncated)
    {
        var level = line.Level;
        var skipped = level > _open.Count;
        if (skipped)
        {
            level = _open.Count;
        }

        var tagSpan = line.Tag;
        // A parent being folded into already holds more than its own line, so its stale Value is not a pointer.
        var isContinuation = tagSpan.SequenceEqual("CONC") || tagSpan.SequenceEqual("CONT");
        if (isContinuation
            && level > 0
            && line.Xref.IsEmpty
            && (_building[level - 1] || !_open[level - 1].ValueIsPointer))
        {
            Fold(line, level, skipped, truncated);
            return;
        }

        if (level == 0 && _open.Count > 0)
        {
            _completed = _open[0];
            RotateKept();
        }

        CloseFrom(level);
        var tagless = line.Kind == GedcomLineKind.NoTag;
        var isPointer = line.HasValue && !tagless && (GedcomValueCodec.IsPointer(line.Value) || IsPointerWithSpaces(line.Value));

        // A pointer is an xref, so it is pooled with the record xrefs it names. Other values are copied, except those of
        // a pooled tag when the caller gave a value pool: pooling every short value made the raw read about 13% slower.
        var structure = NewStructure();
        // Without a value pool a line does the work it did before value pooling: no mark is asked for.
        var pooledTag = false;
        structure.Tag = ValuePool is null ? _tags.GetOrAdd(tagSpan) : _tags.GetOrAdd(tagSpan, out pooledTag);
        structure.Xref = line.Xref.IsEmpty ? null : _pool.GetOrAdd(line.Xref);
        structure.Value = !line.HasValue ? null
            : isPointer ? _pool.GetOrAdd(line.Value)
            : pooledTag ? PooledValue(line.Value)
            : (tagless ? line.Value : GedcomValueCodec.DecodeSegment(line.Value, Version)).ToString();
        structure.ValueIsPointer = isPointer;
        structure.SourceLine = _lineNumber;

        if (level > 0)
        {
            (_childBuffers[level - 1] ??= []).Add(structure);
        }
        else
        {
            _recordXref = DiagnosticArguments.SafeXref(structure.Xref);
            if (line.XrefHasSpaces)
            {
                (FoundSpacedXrefs ??= new HashSet<string>(StringComparer.Ordinal)).Add(structure.Xref!);
            }
        }

        if (!isPointer)
        {
            CountUndefinedAnsel(line.Value, _lineNumber);
        }

        if (line.HasValue && !isPointer && !tagless && KeptByExemption(line.Value))
        {
            _kept.Add((structure, 0));
        }

        Push(structure);
        _receiverLevel = level;

        var xrefOnSubstructure = level > 0 && !line.Xref.IsEmpty;
        if (tagless || truncated || NeedsLeadingWhitespace(line) || line.ExtraDelimiter || skipped || line.XrefMalformed || line.TagInvalid || xrefOnSubstructure || isContinuation)
        {
            var count = _open.Count;
            string? path = null;
            AddLineFlags(line, truncated, count, null, structure.Tag, ref path);
            if (skipped) Add(GedcomDiagnosticCode.LevelSkipped, count, null, structure.Tag, ref path);
            if (tagless) Add(GedcomDiagnosticCode.MissingTag, count, null, null, ref path);
            if (line.XrefMalformed) Add(GedcomDiagnosticCode.MalformedXref, count, null, structure.Tag, ref path);
            if (line.TagInvalid) Add(GedcomDiagnosticCode.InvalidTag, count, null, structure.Tag, ref path);
            if (xrefOnSubstructure) Add(GedcomDiagnosticCode.XrefOnSubstructure, count, null, structure.Tag, ref path);
            if (isContinuation) Add(GedcomDiagnosticCode.ContinuationMisplaced, count, null, structure.Tag, ref path);
        }

        Account(LineDispositionKind.Structure, structure, null);
    }

    // The value of a line with a pooled tag (so ValuePool is set and the line has a tag), decoded as today, from the
    // pool when it is short enough.
    private string PooledValue(ReadOnlySpan<char> raw)
    {
        var decoded = GedcomValueCodec.DecodeSegment(raw, Version);
        return decoded.Length <= PooledValueMaxLength ? ValuePool!.GetOrAdd(decoded) : decoded.ToString();
    }

    private GedcomStructure NewStructure() => NodePool is { } pool ? pool.Rent() : new GedcomStructure();

    private bool IsPointerWithSpaces(ReadOnlySpan<char> value) =>
        (_spacedXrefs is { } xrefs && xrefs.Contains(value)) || (PointersByForm && GedcomValueCodec.IsPointer(value, Version));

    private void Fold(GedcomLine line, int level, bool skipped, bool truncated)
    {
        CloseFrom(level);
        var targetLevel = level - 1;
        var target = _open[targetLevel];
        var afterChildren = _childBuffers[targetLevel] is { Count: > 0 };
        var isCont = line.Tag[3] == 'T';
        if (isCont || line.HasValue)
        {
            // Each line value carries its own leading "@@" escape and is decoded here, once. Placeholder text is verbatim.
            var segment = target.Tag.Length == 0 ? line.Value : GedcomValueCodec.DecodeSegment(line.Value, Version);
            CountUndefinedAnsel(segment, _lineNumber);
            Append(targetLevel, newline: isCont, segment);
            if (target.Tag.Length > 0 && KeptByExemption(line.Value))
            {
                _kept.Add((target, _builders[targetLevel]!.Length - segment.Length));
            }
        }

        _receiverLevel = targetLevel;
        if (truncated || NeedsLeadingWhitespace(line) || line.ExtraDelimiter || skipped || afterChildren)
        {
            var tag = isCont ? "CONT" : "CONC";
            string? path = null;
            AddLineFlags(line, truncated, level, tag, tag, ref path);
            if (skipped) Add(GedcomDiagnosticCode.LevelSkipped, level, tag, tag, ref path);
            if (afterChildren) Add(GedcomDiagnosticCode.ContinuationAfterChildren, level, tag, tag, ref path);
        }

        Account(LineDispositionKind.Folded, target, null);
    }

    // True when a raw line value kept its leading "@@" because 5.5.1 does not decode "@@#", while UseVersion may still
    // need to undo that.
    private bool KeptByExemption(ReadOnlySpan<char> raw) =>
        !_versionSet && Version == GedcomSpecVersion.Gedcom551 && raw.StartsWith("@@#", StringComparison.Ordinal);

    private void RotateKept()
    {
        (_completedKept, _kept) = (_kept, _completedKept);
        _kept.Clear();
    }

    private bool NeedsLeadingWhitespace(GedcomLine line) => line.HadLeadingWhitespace && !_leadingWhitespaceReported;

    // Diagnostics any non-blank line can raise: a cut over-long line, the once-per-file leading whitespace note and
    // the once-per-line note that extra spaces were read as one delimiter.
    private void AddLineFlags(GedcomLine line, bool truncated, int count, string? extraTag, string? tag, ref string? path)
    {
        if (truncated)
        {
            Add(GedcomDiagnosticCode.LineTooLong, count, extraTag, tag, ref path);
        }

        if (NeedsLeadingWhitespace(line))
        {
            _leadingWhitespaceReported = true;
            LeadingWhitespaceDiagnostic = Add(GedcomDiagnosticCode.LeadingWhitespace, count, extraTag, tag, ref path);
        }

        if (line.ExtraDelimiter)
        {
            Add(GedcomDiagnosticCode.ExtraDelimiter, count, extraTag, tag, ref path);
        }
    }

    // The path of _open[0..count-1] plus extraTag is built only when the diagnostic would be stored, and at most once
    // per line (path carries it from one diagnostic of the line to the next).
    private GedcomDiagnostic Add(GedcomDiagnosticCode code, int count, string? extraTag, string? tag, ref string? path)
    {
        if (path is null && !_diagnostics.IsFullFor(code))
        {
            path = BuildPath(count, extraTag);
        }

        return _diagnostics.Add(code, _lineNumber, _recordXref, path, DiagnosticArguments.SafeTag(tag));
    }

    private void Account(LineDispositionKind kind, GedcomStructure? structure, GedcomDiagnostic? diagnostic) =>
        _accounting?.Record(_lineNumber, new LineDisposition(kind, structure, diagnostic));

    // Dot-separated tags of _open[0..count-1], then extraTag; unsafe tags become "?". Null when there is nothing.
    private string? BuildPath(int count, string? extraTag)
    {
        PathsBuilt++;
        if (count == 0 && extraTag is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        for (var i = 0; i < count; i++)
        {
            if (i > 0) builder.Append('.');
            builder.Append(DiagnosticArguments.SafeTag(_open[i].Tag) ?? "?");
        }

        if (extraTag is not null)
        {
            if (count > 0) builder.Append('.');
            builder.Append(DiagnosticArguments.SafeTag(extraTag) ?? "?");
        }

        return builder.ToString();
    }

    private void Push(GedcomStructure structure)
    {
        if (_open.Count == _builders.Length)
        {
            Array.Resize(ref _builders, _builders.Length * 2);
            Array.Resize(ref _building, _building.Length * 2);
            Array.Resize(ref _childBuffers, _childBuffers.Length * 2);
        }

        _open.Add(structure);
    }

    private void Append(int level, bool newline, ReadOnlySpan<char> text)
    {
        var builder = _builders[level];
        if (!_building[level])
        {
            builder ??= _builders[level] = new StringBuilder();
            builder.Clear();
            builder.Append(_open[level].Value);
            _building[level] = true;

            // Text appended to a pointer value makes it ordinary text.
            if (_open[level].ValueIsPointer)
            {
                CountUndefinedAnsel(_open[level].Value, _open[level].SourceLine ?? _lineNumber);
                _open[level].ValueIsPointer = false;
            }
        }

        if (newline)
        {
            builder!.Append('\n');
        }

        builder!.Append(text);
    }

    private void CountUndefinedAnsel(ReadOnlySpan<char> value, int line)
    {
        if (IsAnsel && AnselDecoder.CountUndefined(value) is > 0 and var count)
        {
            UndefinedAnselCount += count;
            FirstUndefinedAnselLine = Math.Min(FirstUndefinedAnselLine ?? line, line);
        }
    }

    // Closes _open[count..]: writes back folded values and pops them off the level stack.
    private void CloseFrom(int count)
    {
        for (var i = _open.Count - 1; i >= count; i--)
        {
            if (_building[i])
            {
                var builder = _builders[i]!;
                _open[i].Value = builder.ToString();
                _building[i] = false;
                if (builder.Capacity > LargeBuilderCapacity)
                {
                    _builders[i] = null;
                }
            }

            if (_childBuffers[i] is { Count: > 0 } children)
            {
                GedcomStructure[] array;
                if (NodePool is { } pool)
                {
                    array = pool.RentArray(children.Count);
                    children.CopyTo(array);
                }
                else
                {
                    array = [.. children];
                }

                _open[i].SetChildren(array);
                children.Clear();
            }
        }

        _open.RemoveRange(count, _open.Count - count);
    }
}
