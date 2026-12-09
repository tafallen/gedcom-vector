using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// Renames the xrefs of a 5.5.1 document that 7.0 does not allow, with every pointer to them, extensions included (Plan
/// 6b Ruling 5): upper case, then <c>_</c> for every character outside <c>A-Z</c>, <c>0-9</c> and <c>_</c>, then
/// <c>_2</c>, <c>_3</c> and so on while the name is taken. A name that would be longer than a diagnostic shows (22
/// characters) is generated instead, as for a created record: the first letter of the record's tag (<c>X</c> for an xref
/// that only pointers name) and the next free number. Names are given in record order, then in the order of the
/// structures. <see cref="Find"/> runs before the conversion rows, so that the xrefs of records the conversion drops are
/// not used again; <see cref="Run"/> runs after the loss sweep, so that every other entry of the report has the xrefs of
/// the source and nothing dropped is reported as renamed.
/// </summary>
internal sealed class XrefRows
{
    private readonly ConversionSession _session;
    private readonly HashSet<string> _used;

    // A record is named @VOID@, so pointers to it are not void.
    private readonly bool _voidIsRecord;

    // The new name of each renamed xref, and the number to try next for each name that was asked for.
    private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _nextNumber = new(StringComparer.Ordinal);

    private XrefRows(ConversionSession session)
    {
        _session = session;
        _used = session.UsedXrefs;
        _used.Add(GedcomValueCodec.VoidPointer);
        _voidIsRecord = session.Records.Exists(static r => r.Xref == GedcomValueCodec.VoidPointer);
    }

    /// <summary>Gets how many names were tried (a test counter).</summary>
    internal int Probes { get; private set; }

    /// <summary>Returns the renaming <paramref name="session"/> needs, or null when 7.0 allows all its xrefs. Allocates nothing then.</summary>
    public static XrefRows? Find(ConversionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        foreach (var record in session.Records)
        {
            if (HasInvalid(record))
            {
                return new XrefRows(session);
            }
        }

        return null;
    }

    /// <summary>
    /// Renames, and reports <see cref="GedcomDiagnosticCode.XrefRenamed"/> for each renamed record and, for an xref that
    /// no record has, at the first structure with it.
    /// </summary>
    public void Run()
    {
        foreach (var record in _session.Records)
        {
            if (record.Xref is { } xref && !GedcomValueCodec.IsRecordXref70(xref))
            {
                Report(DiagnosticArguments.SafeXref(xref), ConversionSession.PathOf([record.Tag]), record.Tag, NameOf(xref, record.Tag));
            }
        }

        var path = new List<string>(16);
        foreach (var record in _session.Records)
        {
            Rename(record, path, DiagnosticArguments.SafeXref(record.Xref));
        }
    }

    // A pointer to a record named @VOID@ needs no check of its own: the record is invalid.
    private static bool HasInvalid(GedcomStructure node)
    {
        if ((node.Xref is { } xref && !GedcomValueCodec.IsRecordXref70(xref))
            || (node.ValueIsPointer && !GedcomValueCodec.IsXref70(node.Value)))
        {
            return true;
        }

        foreach (var child in node.ChildSpan)
        {
            if (HasInvalid(child))
            {
                return true;
            }
        }

        return false;
    }

    private void Rename(GedcomStructure node, List<string> path, string? recordXref)
    {
        path.Add(node.Tag);
        if (node.Xref is { } xref && !GedcomValueCodec.IsRecordXref70(xref))
        {
            node.Xref = NameAt(xref, node, path, recordXref);
        }

        if (node.ValueIsPointer && node.Value is { } pointer
            && (pointer == GedcomValueCodec.VoidPointer ? _voidIsRecord : !GedcomValueCodec.IsXref70(pointer)))
        {
            node.Value = NameAt(pointer, node, path, recordXref);
        }

        foreach (var child in node.ChildSpan)
        {
            Rename(child, path, recordXref);
        }

        path.RemoveAt(path.Count - 1);
    }

    // The records are named and reported first, so an xref without a name here is on no record.
    private string NameAt(string xref, GedcomStructure node, List<string> path, string? recordXref)
    {
        if (!_names.TryGetValue(xref, out var name))
        {
            name = NameOf(xref, null);
            Report(recordXref, ConversionSession.PathOf(path), node.Tag, name);
        }

        return name;
    }

    // A record's tag gives the prefix of a generated name; an xref that only pointers name has none.
    private string NameOf(string xref, string? recordTag)
    {
        if (!_names.TryGetValue(xref, out var name))
        {
            name = NewName(Normalize(xref)) ?? _session.NewXref(PrefixOf(recordTag));
            _names.Add(xref, name);
        }

        return name;
    }

    // Each number is tried once for each name, so any number of xrefs that ask for one name takes linear time. Null when
    // every free name is too long to show; the number it stopped at is kept, so the next asker stops at once.
    private string? NewName(string name)
    {
        var number = _nextNumber.GetValueOrDefault(name, 1);
        while (true)
        {
            var xref = number == 1 ? "@" + name + "@" : "@" + name + "_" + number.ToString(CultureInfo.InvariantCulture) + "@";
            if (DiagnosticArguments.SafeXref(xref) is null)
            {
                _nextNumber[name] = number;
                return null;
            }

            number++;
            Probes++;
            if (_used.Add(xref))
            {
                _nextNumber[name] = number;
                return xref;
            }
        }
    }

    private static char PrefixOf(string? tag)
    {
        var first = tag is { Length: > 0 } ? tag[0] : 'X';
        return char.IsAsciiLetter(first) ? char.ToUpperInvariant(first) : 'X';
    }

    // The name between the @ signs; a malformed xref may have no closing one, or nothing before it.
    private static string Normalize(string xref)
    {
        var name = xref.AsSpan(1);
        if (name.EndsWith("@"))
        {
            name = name[..^1];
        }

        return name.IsEmpty ? "_" : string.Create(name.Length, name, static (target, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                // ASCII only, so that the result is the same on every platform.
                var c = char.IsAsciiLetterLower(source[i]) ? (char)(source[i] - 'a' + 'A') : source[i];
                target[i] = GedcomValueCodec.IsXrefCharacter70(c) ? c : '_';
            }
        });
    }

    private void Report(string? recordXref, string tagPath, string tag, string name)
    {
        const GedcomDiagnosticCode code = GedcomDiagnosticCode.XrefRenamed;
        var message = DiagnosticMessages.Format(DiagnosticMessages.For(code).Template, DiagnosticArguments.SafeTag(tag))
            .Replace("{0}", DiagnosticArguments.SafeXref(name) ?? "?", StringComparison.Ordinal);
        _session.Report.Add(new ConversionEntry(recordXref, tagPath, code, message, ConversionAction.Transformed));
    }
}
