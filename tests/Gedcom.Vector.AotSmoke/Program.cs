using System.Globalization;
using System.IO.Compression;
using System.Text;

using Gedcom.Vector;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;

const int ExitUsage = 2;
const int ExitUnreadable = 3;
const int ExitUnknownExtension = 4;

if (args.Length < 2 || args.Length > 4 || (args.Length == 3 && args[2] != "--structures" && args[2] != "--model"))
{
    return Usage();
}

string input = args[0];
string output = args[1];
GedcomSpecVersion? target = null;
bool structuresMode = args.Length == 3 && args[2] == "--structures";
bool modelMode = args.Length == 3 && args[2] == "--model";

if (args.Length == 4)
{
    if (args[2] != "--target")
    {
        return Usage();
    }

    switch (args[3])
    {
        case "5.5.1":
            target = GedcomSpecVersion.Gedcom551;
            break;
        case "7.0":
            target = GedcomSpecVersion.Gedcom70;
            break;
        default:
            return Usage();
    }
}

string extension = Path.GetExtension(input);
bool isGedzip = string.Equals(extension, ".gdz", StringComparison.OrdinalIgnoreCase);
if (!isGedzip && !string.Equals(extension, ".ged", StringComparison.OrdinalIgnoreCase))
{
    await Console.Error.WriteLineAsync("Unknown input extension '" + extension + "'; expected .ged or .gdz.");
    return ExitUnknownExtension;
}

if (structuresMode || modelMode)
{
    if (isGedzip)
    {
        await Console.Error.WriteLineAsync((structuresMode ? "--structures" : "--model") + " reads .ged input only.");
        return ExitUnknownExtension;
    }

    return structuresMode ? await RunStructuresAsync(input, output) : await RunModelAsync(input, output);
}

GedcomParseResult result;
try
{
    var importAdapter = new GedcomImportAdapter();
    using var inputStream = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
    result = isGedzip
        ? GedzipAdapter.ParseGedzip(inputStream, importAdapter)
        : importAdapter.Parse(inputStream);
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
{
    await Console.Error.WriteLineAsync("Cannot read input '" + input + "': " + ex.Message);
    return ExitUnreadable;
}

if (target is { } version)
{
    result.SpecVersion = version;
}

try
{
    using var outputStream = new FileStream(output, FileMode.Create, FileAccess.Write, FileShare.None);
    var writer = new GedcomExportWriter();
    if (isGedzip)
    {
        GedzipAdapter.CreateGedzip(result, writer, outputStream);
    }
    else
    {
        writer.Write(result, outputStream);
    }
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    await Console.Error.WriteLineAsync("Cannot write output '" + output + "': " + ex.Message);
    return ExitUsage;
}

var summary = new StringBuilder();
AppendLine(summary, "SpecVersion", result.SpecVersion.ToString());
AppendLine(summary, "Persons", result.Persons.Count.ToString(CultureInfo.InvariantCulture));
AppendLine(summary, "Families", result.Families.Count.ToString(CultureInfo.InvariantCulture));
AppendLine(summary, "Events", result.Events.Count.ToString(CultureInfo.InvariantCulture));
AppendLine(summary, "Media", result.Media.Count.ToString(CultureInfo.InvariantCulture));
AppendLine(summary, "Unparsed", result.UnparsedRecords.Count.ToString(CultureInfo.InvariantCulture));
AppendLine(summary, "Errors", result.Errors.Count.ToString(CultureInfo.InvariantCulture));
foreach (string error in result.Errors)
{
    AppendLine(summary, "Error", error);
}

using (var stdout = Console.OpenStandardOutput())
{
    byte[] bytes = new UTF8Encoding(false).GetBytes(summary.ToString());
    stdout.Write(bytes, 0, bytes.Length);
}

return 0;

static void AppendLine(StringBuilder sb, string key, string value) =>
    sb.Append(key).Append('=').Append(value).Append('\n');

static async Task<int> RunStructuresAsync(string input, string output)
{
    GedcomDocument document;
    try
    {
        using var inputStream = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
        // Structures mode compares the raw level-0 records, so the model mapper is off.
        document = GedcomDocumentReader.Read(inputStream, new GedcomReadOptions { MapModel = false }).Document;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        await Console.Error.WriteLineAsync("Cannot read input '" + input + "': " + ex.Message);
        return ExitUnreadable;
    }

    var text = new StringBuilder();
    var recordTexts = new List<string>(document.ExtensionRecords.Count);
    long structures = 0;
    var pending = new Stack<GedcomStructure>();
    foreach (var record in document.ExtensionRecords)
    {
        var recordText = record.Structure.ToGedcomText(document.SourceVersion);
        recordTexts.Add(recordText);
        text.Append(recordText);
        pending.Push(record.Structure);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            structures++;
            foreach (var child in node.ChildSpan)
            {
                pending.Push(child);
            }
        }
    }

    try
    {
        File.WriteAllBytes(output, new UTF8Encoding(false).GetBytes(text.ToString()));
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        await Console.Error.WriteLineAsync("Cannot write output '" + output + "': " + ex.Message);
        return ExitUsage;
    }

    // Re-parse each record's text; only the first failing record index is printed, never a value.
    string roundTrip = "ok";
    for (int i = 0; i < recordTexts.Count; i++)
    {
        bool same;
        try
        {
            same = SameStructure(document.ExtensionRecords[i].Structure, GedcomStructure.ParseGedcomText(recordTexts[i], document.SourceVersion));
        }
        catch (FormatException)
        {
            same = false;
        }

        if (!same)
        {
            roundTrip = "failed " + i.ToString(CultureInfo.InvariantCulture);
            break;
        }
    }

    var summary = new StringBuilder();
    AppendLine(summary, "SourceVersion", document.SourceVersion.ToString());
    AppendLine(summary, "Records", document.ExtensionRecords.Count.ToString(CultureInfo.InvariantCulture));
    AppendLine(summary, "Structures", structures.ToString(CultureInfo.InvariantCulture));
    AppendLine(summary, "Diagnostics", document.Diagnostics.Count.ToString(CultureInfo.InvariantCulture));
    foreach (var diagnostic in document.Diagnostics)
    {
        string line = diagnostic.Line is { } n ? "line " + n.ToString(CultureInfo.InvariantCulture) : "line -";
        AppendLine(summary, "Diagnostic", "GV" + ((int)diagnostic.Code).ToString(CultureInfo.InvariantCulture) + " " + line);
    }

    AppendLine(summary, "RoundTrip", roundTrip);

    using var stdout = Console.OpenStandardOutput();
    byte[] bytes = new UTF8Encoding(false).GetBytes(summary.ToString());
    stdout.Write(bytes, 0, bytes.Length);
    return 0;
}

static async Task<int> RunModelAsync(string input, string output)
{
    GedcomDocument document;
    try
    {
        using var inputStream = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
        document = GedcomDocumentReader.Read(inputStream, new GedcomReadOptions { MapModel = true }).Document;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        await Console.Error.WriteLineAsync("Cannot read input '" + input + "': " + ex.Message);
        return ExitUnreadable;
    }

    // One line per mapped object in document order: kind, xref ('-' when none), SourceOrder ('-' when null), extension
    // count. Never a value. The extension total walks the public model with plain loops; for now that is the
    // record-level and header-level Extensions plus ExtensionRecords (nested elements are not walked yet).
    var text = new StringBuilder();
    long extensions = 0;
    AppendObject(text, "Header", "-", document.Header, ref extensions);
    foreach (var record in document.Individuals)
    {
        AppendObject(text, "Individual", record.Xref, record, ref extensions);
    }

    foreach (var record in document.Families)
    {
        AppendObject(text, "Family", record.Xref, record, ref extensions);
    }

    foreach (var record in document.Sources)
    {
        AppendObject(text, "Source", record.Xref, record, ref extensions);
    }

    foreach (var record in document.Repositories)
    {
        AppendObject(text, "Repository", record.Xref, record, ref extensions);
    }

    foreach (var record in document.SharedNotes)
    {
        AppendObject(text, "SharedNote", record.Xref, record, ref extensions);
    }

    foreach (var record in document.Multimedia)
    {
        AppendObject(text, "Multimedia", record.Xref, record, ref extensions);
    }

    foreach (var record in document.Submitters)
    {
        AppendObject(text, "Submitter", record.Xref, record, ref extensions);
    }

    if (document.Submission is { } submission)
    {
        AppendObject(text, "Submission", submission.Xref, submission, ref extensions);
    }

    foreach (var record in document.ExtensionRecords)
    {
        AppendObject(text, "Extension", "-", record, ref extensions);
    }

    extensions += document.ExtensionRecords.Count;

    // One line per individual and family event in document order, after the object lines: date kind, whether the
    // first calendar is known ('?' for an extension calendar, '-' when there is no date value), the sort range
    // bounds and the age kind. Derived numbers and kinds only, never Raw.
    foreach (var record in document.Individuals)
    {
        foreach (var item in record.Events)
        {
            AppendDate(text, item.Detail.Date, AgeKind(item.Age));
        }
    }

    foreach (var record in document.Families)
    {
        foreach (var item in record.Events)
        {
            AppendDate(text, item.Detail.Date, AgeKind(item.HusbandAge) + "," + AgeKind(item.WifeAge));
        }
    }

    try
    {
        File.WriteAllBytes(output, new UTF8Encoding(false).GetBytes(text.ToString()));
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        await Console.Error.WriteLineAsync("Cannot write output '" + output + "': " + ex.Message);
        return ExitUsage;
    }

    var summary = new StringBuilder();
    AppendLine(summary, "SourceVersion", document.SourceVersion.ToString());
    AppendCount(summary, "Individuals", document.Individuals.Count);
    AppendCount(summary, "Families", document.Families.Count);
    AppendCount(summary, "Sources", document.Sources.Count);
    AppendCount(summary, "Repositories", document.Repositories.Count);
    AppendCount(summary, "SharedNotes", document.SharedNotes.Count);
    AppendCount(summary, "Multimedia", document.Multimedia.Count);
    AppendCount(summary, "Submitters", document.Submitters.Count);
    AppendCount(summary, "Submission", document.Submission is null ? 0 : 1);
    AppendCount(summary, "ExtensionRecords", document.ExtensionRecords.Count);
    AppendLine(summary, "Extensions", extensions.ToString(CultureInfo.InvariantCulture));
    foreach (var diagnostic in document.Diagnostics)
    {
        string line = diagnostic.Line is { } n ? " line " + n.ToString(CultureInfo.InvariantCulture) : "";
        AppendLine(summary, "Diagnostic", "GV" + ((int)diagnostic.Code).ToString(CultureInfo.InvariantCulture) + line);
    }

    using var stdout = Console.OpenStandardOutput();
    byte[] bytes = new UTF8Encoding(false).GetBytes(summary.ToString());
    stdout.Write(bytes, 0, bytes.Length);
    return 0;
}

static void AppendCount(StringBuilder sb, string list, int count) =>
    AppendLine(sb, "Count", list + " " + count.ToString(CultureInfo.InvariantCulture));

static string AgeKind(GedcomAge? age) => age is null ? "-" : age.Kind.ToString();

static void AppendDate(StringBuilder sb, GedcomDate? date, string ages)
{
    var range = date?.SortRange;
    sb.Append("Date ")
        .Append(date is null ? "-" : date.Kind.ToString()).Append(' ')
        .Append(date?.Start is { } start ? (start.Calendar.IsKnown ? "Known" : "?") : "-").Append(' ')
        .Append(range is { } r1 ? r1.EarliestJdn.ToString(CultureInfo.InvariantCulture) : "-").Append(' ')
        .Append(range is { } r2 ? r2.LatestJdn.ToString(CultureInfo.InvariantCulture) : "-").Append(' ')
        .Append(ages).Append('\n');
}

static void AppendObject(StringBuilder sb, string kind, string xref, GedcomElement element, ref long extensions)
{
    sb.Append(kind).Append(' ')
        .Append(xref.Length == 0 ? "-" : xref).Append(' ')
        .Append(element.SourceOrder is { } order ? order.ToString(CultureInfo.InvariantCulture) : "-").Append(' ')
        .Append(element.ExtensionCount.ToString(CultureInfo.InvariantCulture)).Append('\n');
    extensions += element.ExtensionCount;
}

// The ToGedcomText round-trip contract: tags, xrefs, values, pointer flags and children match (ExtensionUri and
// SourceLine are outside it).
static bool SameStructure(GedcomStructure expected, GedcomStructure actual)
{
    var pairs = new Stack<(GedcomStructure Expected, GedcomStructure Actual)>();
    pairs.Push((expected, actual));
    while (pairs.Count > 0)
    {
        var (e, a) = pairs.Pop();
        if (e.Tag != a.Tag || e.Xref != a.Xref || e.Value != a.Value || e.ValueIsPointer != a.ValueIsPointer || e.ChildCount != a.ChildCount)
        {
            return false;
        }

        var expectedChildren = e.ChildSpan;
        var actualChildren = a.ChildSpan;
        for (int i = 0; i < expectedChildren.Length; i++)
        {
            pairs.Push((expectedChildren[i], actualChildren[i]));
        }
    }

    return true;
}

static int Usage()
{
    Console.Error.WriteLine("Usage: Gedcom.Vector.AotSmoke <input> <output> [--target 5.5.1|7.0 | --structures | --model]");
    return ExitUsage;
}
