using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Model;

/// <summary>A GEDCOM structure (a line and its substructures) kept verbatim; used for extensions and unmodelled content.</summary>
public sealed class GedcomStructure
{
    // Null, an exact-size array the reader set (no list until Children is used), or the list Children created.
    private object? _children;

    // SourceLine without the nullable wrapper's padding: the node is 64 bytes instead of 72.
    private int _sourceLine;
    private bool _hasSourceLine;

    /// <summary>Gets or sets the structure tag, for example <c>NOTE</c> or <c>_TAG</c>.</summary>
    public string Tag { get; set; } = "";

    /// <summary>Gets or sets the cross-reference identifier of the line, verbatim including the <c>@</c> delimiters, if any.</summary>
    public string? Xref { get; set; }

    /// <summary>Gets or sets the line value with <c>CONC</c> and <c>CONT</c> continuations already folded.</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets a value indicating whether <see cref="Value"/> is a pointer to another record.</summary>
    public bool ValueIsPointer { get; set; }

    /// <summary>Gets or sets the extension URI resolved from <c>HEAD.SCHMA</c> for a GEDCOM 7.0 extension tag.</summary>
    public string? ExtensionUri { get; set; }

    /// <summary>Gets or sets the 1-based source line the structure was read from, if known.</summary>
    public int? SourceLine
    {
        get => _hasSourceLine ? _sourceLine : null;
        set
        {
            _hasSourceLine = value.HasValue;
            _sourceLine = value.GetValueOrDefault();
        }
    }

    /// <summary>
    /// Gets the substructures of this structure, in source order. The list is created on first access, so a structure
    /// read without substructures allocates none.
    /// </summary>
    public List<GedcomStructure> Children
    {
        get
        {
            if (_children is List<GedcomStructure> list)
            {
                return list;
            }

            list = _children is GedcomStructure[] array ? [.. array] : [];
            _children = list;
            return list;
        }
    }

    /// <summary>Gets how many substructures this structure has, without creating the list.</summary>
    internal int ChildCount => _children switch
    {
        GedcomStructure[] array => array.Length,
        List<GedcomStructure> list => list.Count,
        _ => 0,
    };

    /// <summary>
    /// Gets the substructures as a span (empty when there are none), without creating the list. Valid only while the
    /// children are not changed.
    /// </summary>
    internal ReadOnlySpan<GedcomStructure> ChildSpan =>
        _children is GedcomStructure[] array ? array : CollectionsMarshal.AsSpan(_children as List<GedcomStructure>);

    /// <summary>
    /// Sets the substructures of a structure that has none yet to <paramref name="children"/>, which this structure now
    /// owns; the reader calls it once per parent, so a read allocates one exact-size array per parent and no list.
    /// </summary>
    internal void SetChildren(GedcomStructure[] children)
    {
        Debug.Assert(ChildCount == 0, "SetChildren replaces substructures.");
        _children = children;
    }

    /// <summary>
    /// Gets or sets a value indicating whether a <see cref="RawNodePool"/> must never take this structure or its
    /// substructures back: the model holds it (see <see cref="RawNodePool.Keep"/>).
    /// </summary>
    internal bool IsKept { get; set; }

    /// <summary>
    /// Clears every member, so a <see cref="RawNodePool"/> can hand the structure out again, and returns the exact-size
    /// children array the reader set, if any (a list made by <see cref="Children"/> is dropped).
    /// </summary>
    internal GedcomStructure[]? Reset()
    {
        var array = _children as GedcomStructure[];
        _children = null;
        Tag = "";
        Xref = null;
        Value = null;
        ValueIsPointer = false;
        ExtensionUri = null;
        _sourceLine = 0;
        _hasSourceLine = false;
        IsKept = false;
        return array;
    }

    private const int MaxBaseLevel = 99;
    private const int MaxLevel = 999;

    /// <summary>
    /// Writes this structure and its substructures as GEDCOM text, one line per structure, each ending with a line feed:
    /// <c>level [xref] tag [value]</c>. Every line feed inside a value becomes a <c>CONT</c> line directly after the
    /// structure's own line, and no <c>CONC</c> folding is done to limit line length (that is the writer's concern).
    /// Each line value (the first line and every <c>CONT</c> segment) is escaped on its own with the same rules the
    /// reader undoes. A structure with an empty <see cref="Tag"/> (a placeholder for a malformed line) is written as
    /// <c>level [xref]</c> with no tag; its value, if any, follows on <c>CONC</c> and <c>CONT</c> lines.
    /// <see cref="ExtensionUri"/> and <see cref="SourceLine"/> are not written. A <see cref="Value"/> of <c>""</c> is
    /// written like <see langword="null"/>; the reader never produces <c>""</c>.
    /// </summary>
    /// <param name="version">The GEDCOM version whose escaping rules apply.</param>
    /// <param name="baseLevel">The level of this structure's line, 0 to 99; substructures follow at deeper levels.</param>
    /// <returns>The GEDCOM text.</returns>
    /// <remarks>
    /// <para>
    /// <c>\r\n</c>, a lone <c>\r</c> and <c>\n</c> in a value are all line breaks (as the reader treats them), so a
    /// value never injects a line, and it reads back with <c>\n</c>.
    /// </para>
    /// <para>
    /// Round-trip contract: <see cref="ParseGedcomText(string, GedcomSpecVersion)"/> given this text and the same
    /// <paramref name="version"/> returns a structure equal to this one in tags, xrefs, values, pointer flags and
    /// children, except that <see cref="ExtensionUri"/> is not carried, <see cref="SourceLine"/> counts from 1 within
    /// the text, <c>\r</c> in a value comes back as <c>\n</c>, and a <see cref="Value"/> of <c>""</c> comes back as
    /// <see langword="null"/>.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseLevel"/> is outside 0 to 99, or <paramref name="version"/> is not a defined version.</exception>
    /// <exception cref="InvalidOperationException">
    /// A structure has <see cref="ValueIsPointer"/> set but a value that is not a pointer; a line would need a
    /// level above 999; a <see cref="Tag"/> contains a space or a line break; an <see cref="Xref"/> is empty, does not start with <c>@</c>, or
    /// contains a line break, or a space that would not read back (an xref such as <c>@Note 1@</c>, which GEDCOM 5.5.1
    /// allows, does at level 0 before a valid tag when it has at most 22 characters, starts with a letter, a digit or <c>_</c> and has
    /// no tag after its first space); a <see cref="Tag"/> starts with
    /// <c>@</c> on a structure without an <see cref="Xref"/> (it would read back as an xref); or <see cref="Children"/> has a null entry. The message names the tag
    /// path, never a value.
    /// </exception>
    public string ToGedcomText(GedcomSpecVersion version, int baseLevel = 0)
    {
        GedcomSpecVersionCheck.ThrowIfUndefined(version, nameof(version));
        ArgumentOutOfRangeException.ThrowIfNegative(baseLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(baseLevel, MaxBaseLevel);

        using var writer = new GedcomLineWriter(version, GedcomLineEnding.Lf, 0);
        writer.WriteStructure(this, baseLevel);
        return string.Create(writer.Length, writer, static (span, w) => w.CopyTo(span));
    }

    /// <summary>
    /// Parses GEDCOM text holding exactly one top-level structure, applying the GEDCOM 7.0 value rules. Text written
    /// by <see cref="ToGedcomText"/> for another version must be parsed with
    /// <see cref="ParseGedcomText(string, GedcomSpecVersion)"/> and that same version, or escapes such as a 5.5.1
    /// <c>@#DJULIAN@</c> segment read back differently. See <see cref="ParseGedcomText(string, GedcomSpecVersion)"/>.
    /// </summary>
    /// <param name="text">The GEDCOM text.</param>
    /// <returns>The structure, with its substructures.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The text is not a single well-formed structure.</exception>
    public static GedcomStructure ParseGedcomText(string text) => ParseGedcomText(text, GedcomSpecVersion.Gedcom70);

    /// <summary>
    /// Parses GEDCOM text holding exactly one top-level structure, the inverse of <see cref="ToGedcomText"/>. The
    /// structure sits at the level of the first line, and deeper lines nest relative to it; the returned structure is a
    /// standalone root. <c>CONC</c> and <c>CONT</c> lines fold into values, a pointer value is flagged from its raw form
    /// and other values are unescaped (a value starting <c>@@</c> loses its first <c>@</c>, except in 5.5.1 one
    /// starting <c>@@#</c>, which stays unchanged; the text is already Unicode, so no ANSEL decoding happens). <see cref="SourceLine"/> counts from 1 within the text. Lenient input is accepted as the
    /// document reader accepts it (blank lines, leading whitespace, extra spaces before the tag, tagless placeholder
    /// lines, misplaced continuations and similar), except for the repairs that reshape or lose data, which throw
    /// instead (see the exceptions). Pass the version given to <see cref="ToGedcomText"/>; the round-trip contract
    /// is stated there.
    /// </summary>
    /// <param name="text">The GEDCOM text.</param>
    /// <param name="version">The GEDCOM version the text was written for; it decides how a value starting <c>@@#</c> decodes.</param>
    /// <returns>The structure, with its substructures.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    /// <exception cref="FormatException">
    /// The text is empty or whitespace, holds more than one top-level structure, or has a line without a level (GV1003,
    /// GV1004), a level that skips (GV1009) or a line over the reader's length cap (GV1012). The first line may be at
    /// any level from 0 to 999.
    /// </exception>
    /// <remarks>
    /// A 5.5.1 value with spaces between <c>@</c> signs, such as <c>1 NOTE @some words@</c>, is flagged as a pointer by its
    /// form alone, since the text has no other records to look in; <see cref="ToGedcomText"/> writes text of that form as
    /// <c>@@some words@</c>. A read of a whole file flags it only when a record of the file has that xref.
    /// </remarks>
    public static GedcomStructure ParseGedcomText(string text, GedcomSpecVersion version) =>
        ParseGedcomText(text, version, out _, out _);

    // The parse; linesRead and diagnostics are for tests. A second level-0 line ends the read at once.
    internal static GedcomStructure ParseGedcomText(string text, GedcomSpecVersion version, out int linesRead, out DiagnosticBag diagnostics)
    {
        linesRead = 0;
        diagnostics = null!;
        ArgumentNullException.ThrowIfNull(text);
        GedcomSpecVersionCheck.ThrowIfUndefined(version, nameof(version));
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException("The text holds no GEDCOM structure.");
        }

        var baseLevel = FirstLineLevel(text);

        // A first line at level N is parsed under N synthetic ancestors (pointer-valued, so a leading CONT or CONC is
        // kept as a structure instead of folding into one) that are stripped again afterwards.
        using var source = new StringReader(baseLevel == 0 ? text : BuildAncestorLines(baseLevel) + text);
        using var lines = new GedcomLineReader(source);

        // Capped like a file read; the diagnostics that reject the text are kept past the cap, so a flood of notes
        // cannot hide one.
        diagnostics = new DiagnosticBag(new GedcomReadOptions().MaxDiagnostics)
        {
            AlwaysKeep =
            [
                GedcomDiagnosticCode.LineWithoutLevel,
                GedcomDiagnosticCode.LineWithoutLevelUnplaced,
                GedcomDiagnosticCode.LevelSkipped,
                GedcomDiagnosticCode.LineTooLong,
            ],
        };
        var reader = new GedcomStructureReader(lines, new GedcomStringPool(), diagnostics, null) { PointersByForm = true };
        reader.UseVersion(version);
        var first = reader.ReadRecord();

        // When the first record is returned because a level-0 line started another, that line is already read: the
        // text holds a second structure and the rest of it is not read.
        var second = first is not null && reader.HasOpenRecord;
        linesRead = Math.Max(reader.LineNumber - baseLevel, 0);

        foreach (var diagnostic in diagnostics.Items)
        {
            if (diagnostic.Code is GedcomDiagnosticCode.LineWithoutLevel
                or GedcomDiagnosticCode.LineWithoutLevelUnplaced
                or GedcomDiagnosticCode.LevelSkipped
                or GedcomDiagnosticCode.LineTooLong)
            {
                var line = diagnostic.Line is { } l ? Math.Max(l - baseLevel, 1) : 0;
                throw new FormatException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"GV{(int)diagnostic.Code} at line {line}: {diagnostic.Message}"));
            }
        }

        if (first is null)
        {
            throw new FormatException("The text holds no GEDCOM structure.");
        }

        var root = first;
        var single = !second;
        for (var i = 0; i < baseLevel && single; i++)
        {
            single = root.ChildCount == 1;
            if (single)
            {
                root = root.Children[0];
            }
        }

        if (!single)
        {
            throw new FormatException(second
                ? string.Create(CultureInfo.InvariantCulture, $"The text holds more than one top-level structure; a second one starts at line {linesRead}.")
                : "The text holds more than one top-level structure.");
        }

        // The structure reader has already unescaped every line; the escaping rule is the same for both versions.
        _ = version;
        if (baseLevel > 0)
        {
            var work = new List<GedcomStructure>();
            work.Add(root);
            while (work.Count > 0)
            {
                var structure = work[^1];
                work.RemoveAt(work.Count - 1);
                structure.SourceLine -= baseLevel;
                work.AddRange(structure.ChildSpan);
            }
        }

        return root;
    }

    // The level of the first non-blank line, or 0 when it has no leading digits (the reader then reports the line).
    private static int FirstLineLevel(string text)
    {
        var span = text.AsSpan().TrimStart(" \t\r\n");
        var digits = 0;
        while (digits < span.Length && digits < 4 && char.IsAsciiDigit(span[digits]))
        {
            digits++;
        }

        if (digits is 0 or 4 || (digits < span.Length && span[digits] is not (' ' or '\r' or '\n')))
        {
            return 0;
        }

        return int.Parse(span[..digits], NumberStyles.None, CultureInfo.InvariantCulture);
    }

    private static string BuildAncestorLines(int count)
    {
        var builder = new StringBuilder(count * 10);
        for (var level = 0; level < count; level++)
        {
            builder.Append(level.ToString(CultureInfo.InvariantCulture)).Append(" X @X@\n");
        }

        return builder.ToString();
    }

    // False when this structure would write an invalid or line-injecting line (see ToGedcomText).
    internal bool IsWritable(int level)
    {
        if (level > MaxLevel || HasUnsafeCharacter(Tag) || (Xref is not null && (Xref.Length == 0 || (HasUnsafeCharacter(Xref) && !IsWritableSpacedXref(level)))))
        {
            return false;
        }

        // Shapes that would re-tokenize differently. The reader keeps a malformed xref token that lacks its closing
        // "@" (for example "@I1"), and a tag starting with "@" after an xref ("0 @I1@ @X"), so both stay writable.
        if ((Xref is not null && Xref[0] != '@') || (Xref is null && Tag.StartsWith('@')))
        {
            return false;
        }

        if (level == MaxLevel && Value is { Length: > 0 } value && (Tag.Length == 0 || value.AsSpan().IndexOfAny('\r', '\n') >= 0))
        {
            return false;
        }

        return true;
    }

    // An xref with spaces reads back only on a level-0 line, before a word that is clearly a tag.
    private bool IsWritableSpacedXref(int level) =>
        level == 0 && GedcomLineTokenizer.CanFollowSpacedXref(Tag) && GedcomValueCodec.SpacedXrefLength(Xref) == Xref!.Length;

    private static bool HasUnsafeCharacter(string text)
    {
        foreach (var c in text)
        {
            if (c is ' ' or '\r' or '\n')
            {
                return true;
            }
        }

        return false;
    }
}
