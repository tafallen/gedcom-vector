using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Gedcom.Vector;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Nothing this app prints holds a value of the input, a name or a path. It prints counts, line numbers, record indexes,
// codes, enum names, the two configured limits and, for a failure, the exception type (a message can hold a path or a
// value). What the dates and ages parse to is printed only as counts and one hash; for a file with very few events,
// trying every date could find the one behind the hash.
const int ExitOk = 0;
const int ExitUsage = 1;
const int ExitRead = 2;
const int ExitWrite = 3;
const int ExitSelfCheck = 4;

// Every run uses a thread with a 256 KB stack, a quarter of the usual 1 MB, so the deeply nested inputs of
// tools/Compare-AotJit.ps1 check the stack use of the library as compiled, Native AOT included.
const int StackSize = 256 * 1024;

int exitCode = ExitUsage;
var worker = new Thread(() => exitCode = RunCommand(args), StackSize);
worker.Start();
worker.Join();
return exitCode;

static int RunCommand(string[] args)
{
    if (args.Length < 2)
    {
        return Usage();
    }

    string input = args[0];
    string output = args[1];
    string? configFile = null;
    GedcomSpecVersion? target = null;
    bool structuresMode = false;
    bool modelMode = false;

    switch (args[2..])
    {
        case []:
            break;
        case ["--target", "5.5.1"]:
            target = GedcomSpecVersion.Gedcom551;
            break;
        case ["--target", "7.0"]:
            target = GedcomSpecVersion.Gedcom70;
            break;
        case ["--config", var file]:
            configFile = file;
            break;
        case ["--structures"]:
            structuresMode = true;
            break;
        case ["--model"]:
            modelMode = true;
            break;
        default:
            return Usage();
    }

    bool gedzipInput = HasExtension(input, ".gdz");
    bool gedzipOutput = HasExtension(output, ".gdz");
    if (!gedzipInput && !HasExtension(input, ".ged"))
    {
        return Usage();
    }

    if (structuresMode || modelMode)
    {
        if (gedzipInput || gedzipOutput)
        {
            return Usage();
        }

        return structuresMode ? RunStructures(input, output) : RunModel(input, output);
    }

    // A GEDZIP always holds 7.0.
    if (gedzipOutput && target == GedcomSpecVersion.Gedcom551)
    {
        return Usage();
    }

    return Run(input, output, gedzipInput, gedzipOutput, target, configFile);
}

static bool HasExtension(string path, string extension) =>
    string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);

static int Usage()
{
    Console.Error.WriteLine("Usage: Gedcom.Vector.AotSmoke <in> <out> [--target 5.5.1|7.0 | --structures | --model | --config <file>]");
    Console.Error.WriteLine("<in> is .ged or .gdz. An <out> that ends in .gdz gets a GEDZIP, which is always 7.0. --structures and --model take no .gdz.");
    return ExitUsage;
}

static int Fail(int exitCode, string what, Exception exception)
{
    Console.Error.WriteLine(what + ": " + exception.GetType().Name);
    return exitCode;
}

// The public API: GedcomImportAdapter, GedcomExportWriter and GedzipAdapter, created directly or, with a
// configuration file, resolved from a container that AddGedcomImport set up.
static int Run(string input, string output, bool gedzipInput, bool gedzipOutput, GedcomSpecVersion? target, string? configFile)
{
    var summary = new StringBuilder();
    IGedcomImportAdapter reader = new GedcomImportAdapter();
    IGedcomExportWriter writer = new GedcomExportWriter();
    ServiceProvider? provider = null;
    try
    {
        if (configFile is not null)
        {
            try
            {
                using var json = File.OpenRead(configFile);
                var configuration = new ConfigurationBuilder().AddJsonStream(json).Build();
                var services = new ServiceCollection();
                services.AddGedcomImport(configuration);
                provider = services.BuildServiceProvider();
                var options = provider.GetRequiredService<IOptions<GedcomImportOptions>>().Value;
                reader = provider.GetRequiredService<IGedcomImportAdapter>();
                writer = provider.GetRequiredService<IGedcomExportWriter>();
                AppendLine(summary, "MaxFileSizeBytes", options.MaxFileSizeBytes.ToString(CultureInfo.InvariantCulture));
                AppendLine(summary, "MaxDiagnostics", options.MaxDiagnostics.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                return Fail(ExitRead, "Cannot use the configuration", ex);
            }
        }

        GedcomDocument document;
        try
        {
            using var stream = OpenInput(input);
            document = gedzipInput ? GedzipAdapter.ParseGedzip(stream, reader) : reader.Parse(stream);
        }
        catch (Exception ex)
        {
            return Fail(ExitRead, "Cannot read the input", ex);
        }

        // The adapter reports a file over the size limit and reads nothing of it.
        foreach (var diagnostic in document.Diagnostics)
        {
            if (diagnostic.Code == GedcomDiagnosticCode.FileTooLarge)
            {
                Console.Error.WriteLine("Cannot read the input: " + CodeText(diagnostic.Code));
                return ExitRead;
            }
        }

        GedcomWriteResult written;
        try
        {
            using var buffer = new MemoryStream();
            written = gedzipOutput
                ? GedzipAdapter.CreateGedzip(document, writer, buffer)
                : writer.Write(document, buffer, new GedcomWriteOptions { TargetVersion = target });
            WriteOutput(output, buffer.ToArray());
        }
        catch (Exception ex)
        {
            return Fail(ExitWrite, "Cannot write the output", ex);
        }

        AppendRecordCounts(summary, document);
        AppendCodes(summary, "ReadDiagnostic", document.Diagnostics);
        AppendCodes(summary, "WriteDiagnostic", written.Diagnostics);
        if (written.Conversion is { } conversion)
        {
            AppendLine(summary, "Conversion", conversion.From + " to " + conversion.To);
            AppendCount(summary, "ConversionEntry", conversion.Entries.Count);
            foreach (var entry in conversion.Entries)
            {
                AppendLine(summary, "ConversionEntry", CodeText(entry.Code) + " " + entry.Action);
            }

            AppendCodes(summary, "ConversionDiagnostic", conversion.Diagnostics);
        }

        Print(summary);
        return ExitOk;
    }
    finally
    {
        provider?.Dispose();
    }
}

// The raw reader, through internals: the level-0 records with the model mapper off, and their text round trip.
static int RunStructures(string input, string output)
{
    GedcomDocument document;
    try
    {
        using var stream = OpenInput(input);
        document = GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = false }).Document;
    }
    catch (Exception ex)
    {
        return Fail(ExitRead, "Cannot read the input", ex);
    }

    var recordTexts = new List<string>(document.ExtensionRecords.Count);
    try
    {
        foreach (var record in document.ExtensionRecords)
        {
            recordTexts.Add(record.Structure.ToGedcomText(document.SourceVersion));
        }

        WriteOutput(output, new UTF8Encoding(false).GetBytes(string.Concat(recordTexts)));
    }
    catch (Exception ex)
    {
        return Fail(ExitWrite, "Cannot write the output", ex);
    }

    long structures = 0;
    var pending = new Stack<GedcomStructure>();
    foreach (var record in document.ExtensionRecords)
    {
        pending.Push(record.Structure);
        while (pending.Count > 0)
        {
            structures++;
            foreach (var child in pending.Pop().ChildSpan)
            {
                pending.Push(child);
            }
        }
    }

    // Re-parse each record's text; only the index of the first record that fails is printed.
    string roundTrip = "ok";
    for (int i = 0; i < recordTexts.Count && roundTrip == "ok"; i++)
    {
        string failed = "failed " + i.ToString(CultureInfo.InvariantCulture);
        try
        {
            if (!SameStructure(document.ExtensionRecords[i].Structure, GedcomStructure.ParseGedcomText(recordTexts[i], document.SourceVersion)))
            {
                roundTrip = failed;
            }
        }
        catch (Exception ex)
        {
            Fail(ExitSelfCheck, "Round trip failed", ex);
            roundTrip = failed;
        }
    }

    var summary = new StringBuilder();
    AppendLine(summary, "SourceVersion", document.SourceVersion.ToString());
    AppendCount(summary, "Records", document.ExtensionRecords.Count);
    AppendLine(summary, "Structures", structures.ToString(CultureInfo.InvariantCulture));
    AppendCodes(summary, "ReadDiagnostic", document.Diagnostics);
    AppendLine(summary, "RoundTrip", roundTrip);
    Print(summary);
    return roundTrip == "ok" ? ExitOk : ExitSelfCheck;
}

// The model, through internals: what the dates and ages parse to, and the same-version export, which is the output file.
static int RunModel(string input, string output)
{
    var summary = new StringBuilder();
    GedcomDocument document;
    try
    {
        using var stream = OpenInput(input);
        document = ReadModel(stream);

        // One line per individual and family event in document order, hashed and never printed: the sort range of an
        // exact date is the date itself. Dates and ages are parsed on first use.
        var events = new StringBuilder();
        int eventCount = 0;
        int undated = 0;
        var kinds = new SortedDictionary<GedcomDateKind, int>();
        foreach (var kind in Enum.GetValues<GedcomDateKind>())
        {
            kinds[kind] = 0;
        }

        void AddEvent(GedcomDate? date, string ages)
        {
            eventCount++;
            if (date is null)
            {
                undated++;
            }
            else
            {
                kinds[date.Kind]++;
            }

            AppendDate(events, date, ages);
        }

        foreach (var record in document.Individuals)
        {
            foreach (var item in record.Events)
            {
                AddEvent(item.Detail.Date, AgeKind(item.Age));
            }
        }

        foreach (var record in document.Families)
        {
            foreach (var item in record.Events)
            {
                AddEvent(item.Detail.Date, AgeKind(item.HusbandAge) + "," + AgeKind(item.WifeAge));
            }
        }

        AppendCount(summary, "Events", eventCount);
        AppendCount(summary, "EventsWithoutDate", undated);
        foreach (var (kind, count) in kinds)
        {
            AppendCount(summary, "Date" + kind, count);
        }

        AppendLine(summary, "EventsSha256", Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false).GetBytes(events.ToString()))));
    }
    catch (Exception ex)
    {
        return Fail(ExitRead, "Cannot read the input", ex);
    }

    byte[] first;
    try
    {
        first = Export(document);
        WriteOutput(output, first);
    }
    catch (Exception ex)
    {
        return Fail(ExitWrite, "Cannot write the output", ex);
    }

    // The export is read back and exported again, and the two must be byte-identical (a first export may reorder
    // substructures; the second must be stable).
    string roundTrip = "failed";
    try
    {
        using var again = new MemoryStream(first, writable: false);
        if (first.AsSpan().SequenceEqual(Export(ReadModel(again))))
        {
            roundTrip = "ok";
        }
    }
    catch (Exception ex)
    {
        Fail(ExitSelfCheck, "Round trip failed", ex);
    }

    AppendRecordCounts(summary, document);
    AppendCodes(summary, "ReadDiagnostic", document.Diagnostics);
    AppendLine(summary, "RoundTrip", roundTrip);

    // Last, because it adds records to the document.
    string addPeople = "failed";
    try
    {
        addPeople = AddsPeople(document) ? "ok" : "failed";
    }
    catch (Exception ex)
    {
        Fail(ExitSelfCheck, "Adding people failed", ex);
    }

    AppendLine(summary, "AddPeople", addPeople);

    string packMedia = "failed";
    try
    {
        packMedia = PacksMedia() ? "ok" : "failed";
    }
    catch (Exception ex)
    {
        Fail(ExitSelfCheck, "Packing media failed", ex);
    }

    AppendLine(summary, "PackMedia", packMedia);

    string namedEncoding = "failed";
    try
    {
        namedEncoding = ReadsNamedEncoding() ? "ok" : "failed";
    }
    catch (Exception ex)
    {
        Fail(ExitSelfCheck, "Reading a named encoding failed", ex);
    }

    AppendLine(summary, "NamedEncoding", namedEncoding);

    string nullEntry = "failed";
    try
    {
        nullEntry = NamesANullEntry() ? "ok" : "failed";
    }
    catch (Exception ex)
    {
        Fail(ExitSelfCheck, "Naming a null entry failed", ex);
    }

    AppendLine(summary, "NullEntry", nullEntry);
    Print(summary);
    return roundTrip == "ok" && addPeople == "ok" && packMedia == "ok" && namedEncoding == "ok" && nullEntry == "ok" ? ExitOk : ExitSelfCheck;
}

// Reads an invented Windows-1250 name (0xC8 and 0xE8 are C and c with a caron) from a file that declares ANSI.
static bool ReadsNamedEncoding()
{
    using var stream = new MemoryStream(Encoding.Latin1.GetBytes("0 HEAD\n1 CHAR ANSI\n0 @I1@ INDI\n1 NAME A /\u00C8erni\u00E8/\n0 TRLR\n"));
    var options = Options.Create(new GedcomImportOptions { EncodingName = "windows-1250" });
    var document = new GedcomImportAdapter(NullLogger<GedcomImportAdapter>.Instance, options).Parse(stream);
    return document.Individuals is [{ Names: [{ Surname: "\u010Cerni\u010D" }] }];
}

// Packs two invented files, one of them under a new name, and unpacks them into a temporary folder.
static bool PacksMedia()
{
    var document = new GedcomDocument { SourceVersion = GedcomSpecVersion.Gedcom70 };
    foreach (string path in new[] { "media/a%20b.jpg", "file:///x/c.txt" })
    {
        var record = new MultimediaRecord { Xref = document.Multimedia.Count == 0 ? "@O1@" : "@O2@" };
        record.Files.Add(new MultimediaFile { Path = path, Format = "text/plain" });
        document.Multimedia.Add(record);
    }

    using var archive = new MemoryStream();
    var options = new GedzipMediaOptions { Open = path => new MemoryStream(Encoding.UTF8.GetBytes(path)) };
    var packed = GedzipAdapter.CreateGedzipWithMedia(document, new GedcomExportWriter(), archive, options);
    if (packed.Media is not [{ Status: GedzipMediaStatus.Packed }, { Status: GedzipMediaStatus.Renamed }])
    {
        return false;
    }

    var folder = Directory.CreateTempSubdirectory("gedcom-vector-smoke-");
    try
    {
        var read = GedzipAdapter.ParseGedzip(archive, new GedcomImportAdapter());
        var unpacked = GedzipAdapter.ExtractMedia(archive, read, folder.FullName);
        return unpacked.Media is [{ Status: GedzipMediaStatus.Extracted }, { Status: GedzipMediaStatus.Extracted }]
            && File.ReadAllText(Path.Combine(folder.FullName, "media", "a b.jpg")) == "media/a b.jpg"
            && File.ReadAllText(Path.Combine(folder.FullName, "media", "c.txt")) == "/x/c.txt";
    }
    finally
    {
        folder.Delete(recursive: true);
    }
}

// Adds a parent, a family and a child through the tree context, each with a new xref, and then adds and deletes a photo
// and a source.
static bool AddsPeople(GedcomDocument document)
{
    var tree = document.ToContext();
    var parent = new Individual { Xref = tree.NewXref<Individual>() };
    tree.AddIndividual(parent);
    var family = new Family { Xref = tree.NewXref<Family>(), Husband = new IndividualReference { Xref = parent.Xref } };
    tree.AddFamily(family);
    var child = new Individual { Xref = tree.NewXref<Individual>() };
    tree.AddIndividual(child);
    var link = tree.AddChild(family, child);
    if (link.FamilyXref != family.Xref || tree.ChildrenOf(parent) is not [var only] || !ReferenceEquals(only, child))
    {
        return false;
    }

    if (!tree.RemoveChild(family, child) || tree.ChildrenOf(parent).Count != 0 || tree.RemoveChild(family, child))
    {
        return false;
    }

    tree.AddChild(family, child);
    var photo = new MultimediaRecord { Xref = tree.NewXref<MultimediaRecord>() };
    tree.AddMultimedia(photo);
    child.Media.Add(new MultimediaLink { MultimediaXref = photo.Xref });
    if (tree.MediaFor(child.Xref) is not [var shown] || !ReferenceEquals(shown, photo)
        || !tree.DeleteMultimedia(photo.Xref) || child.Media.Count != 0)
    {
        return false;
    }

    var source = new SourceRecord { Xref = tree.NewXref<SourceRecord>() };
    tree.AddSource(source);
    child.Citations.Add(new SourceCitation { SourceXref = source.Xref });
    return ReferenceEquals(tree.GetSource(source.Xref), source) && tree.CountLinksTo(source.Xref) == 1
        && tree.DeleteSource(source.Xref) && child.Citations.Count == 0 && tree.CountLinksTo(source.Xref) == 0;
}

// The message has the name of the type that holds the list, which must survive trimming.
static bool NamesANullEntry()
{
    var document = new GedcomDocument { Multimedia = { new MultimediaRecord { Xref = "@O1@", Files = { null! } } } };
    try
    {
        new GedcomExportWriter().WriteToString(document);
        return false;
    }
    catch (InvalidOperationException ex)
    {
        return ex.Message == "MultimediaRecord.Files has a null entry at index 0, in record @O1@.";
    }
}

static FileStream OpenInput(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

// The bytes are complete before the file is opened, so only a failing disk can cut the file short, and then it is
// deleted if this run made it. What was there before may be no file, such as /dev/full, so it is never deleted. A file
// that cannot be opened is left as it is.
static void WriteOutput(string path, byte[] bytes)
{
    var isNew = !Path.Exists(path);
    var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
    try
    {
        using (stream)
        {
            stream.Write(bytes);
        }
    }
    catch
    {
        if (isNew)
        {
            File.Delete(path);
        }

        throw;
    }
}

static GedcomDocument ReadModel(Stream stream) =>
    GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;

static byte[] Export(GedcomDocument document)
{
    using var stream = new MemoryStream();
    GedcomDocumentWriter.Write(document, stream);
    return stream.ToArray();
}

static void Print(StringBuilder summary)
{
    using var stdout = Console.OpenStandardOutput();
    stdout.Write(new UTF8Encoding(false).GetBytes(summary.ToString()));
}

static void AppendLine(StringBuilder sb, string key, string value) =>
    sb.Append(key).Append('=').Append(value).Append('\n');

static void AppendCount(StringBuilder sb, string list, int count) =>
    AppendLine(sb, "Count", list + " " + count.ToString(CultureInfo.InvariantCulture));

static void AppendRecordCounts(StringBuilder sb, GedcomDocument document)
{
    AppendLine(sb, "SourceVersion", document.SourceVersion.ToString());
    AppendCount(sb, "Individuals", document.Individuals.Count);
    AppendCount(sb, "Families", document.Families.Count);
    AppendCount(sb, "Sources", document.Sources.Count);
    AppendCount(sb, "Repositories", document.Repositories.Count);
    AppendCount(sb, "SharedNotes", document.SharedNotes.Count);
    AppendCount(sb, "Multimedia", document.Multimedia.Count);
    AppendCount(sb, "Submitters", document.Submitters.Count);
    AppendCount(sb, "Submission", document.Submission is null ? 0 : 1);
    AppendCount(sb, "ExtensionRecords", document.ExtensionRecords.Count);
}

// The count, then one line per diagnostic in the order raised, with its line number when it has one.
static void AppendCodes(StringBuilder sb, string key, IReadOnlyCollection<GedcomDiagnostic> diagnostics)
{
    AppendCount(sb, key, diagnostics.Count);
    foreach (var diagnostic in diagnostics)
    {
        string line = diagnostic.Line is { } n ? " line " + n.ToString(CultureInfo.InvariantCulture) : "";
        AppendLine(sb, key, CodeText(diagnostic.Code) + line);
    }
}

static string CodeText(GedcomDiagnosticCode code) => "GV" + ((int)code).ToString(CultureInfo.InvariantCulture);

static string AgeKind(GedcomAge? age) => age is null ? "-" : age.Kind.ToString();

// The date kind, whether the first calendar is known ('?' for an extension calendar, '-' when there is no date value),
// the bounds of the sort range and the age kinds; never the raw text.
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
