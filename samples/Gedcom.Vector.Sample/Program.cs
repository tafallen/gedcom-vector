using Gedcom.Vector;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

// Gedcom.Vector 2.0 in one pass: build, write, read, query, convert, edit, write again.
// The data is invented, and the output reports counts and statuses only.

// 1. Build a small tree. It is a GEDCOM 7.0 document.
GedcomDocument built = new GedcomBuilder()
    .AddIndividual("@I1@", "Alex", "Example", Sex.Male).WithBirth("1 JAN 1950", "Springfield")
    .AddIndividual("@I2@", "Sam", "Sample", Sex.Female)
    .AddIndividual("@I3@", "Robin", "Example", Sex.Male).WithBirth("5 MAY 1975")
    .AddFamily("@F1@", husbandXref: "@I1@", wifeXref: "@I2@").WithMarriage("2 FEB 1972").WithChild("@I3@")
    .AddMultimedia("@M1@", title: "Portrait", filePath: "portrait.png", format: "image/png").LinkTo("@I1@")
    .Build();

var writer = new GedcomExportWriter();
var importer = new GedcomImportAdapter();
var failed = false;

// 2. Write it, then read it back.
using var stream = new MemoryStream();
failed |= Report("write", writer.Write(built, stream).Diagnostics);
stream.Position = 0;
GedcomDocument document = importer.Parse(stream);
failed |= Report("read", document.Diagnostics);
Console.WriteLine($"read: {document.Individuals.Count} individuals, {document.Families.Count} families, {document.Multimedia.Count} multimedia");

// 3. Query through the context.
GedcomTreeContext context = document.ToContext();
if (context.GetIndividual("@I1@") is not { } father
    || context.GetFamily("@F1@") is not { } family
    || context.ChildrenOf(father) is not [{ } child, ..])
{
    Console.WriteLine("query: the tree is missing a person, a family or a child");
    return 1;
}

Console.WriteLine($"query: {context.ChildrenOf(father).Count} child, {context.SpousesOf(father).Count} spouse, {context.ParentsOf(child).Count} parents of the child, {context.MediaFor("@I1@").Count} media");
failed |= CheckFails(context.ParentsOf(child).Count == 2, "the child has two parents");
failed |= CheckFails(context.MediaFor("@I1@").Count == 1, "the father has one media record");

// 4. Write it as 5.5.1. The result says what the older format could not hold.
string old = writer.WriteToString(document, new GedcomWriteOptions { TargetVersion = GedcomSpecVersion.Gedcom551 }, out GedcomWriteResult converted);
failed |= Report("convert", converted.Diagnostics);
Console.WriteLine($"convert: {converted.Conversion?.Entries.Count ?? 0} conversion entries, {old.Length} characters");

// 5. Edit through the context, then write again.
context.AddIndividual(new Individual { Xref = "@I4@", Names = { new PersonalName { Value = "Taylor /Example/" } } });
family.Children.Add(new IndividualReference { Xref = "@I4@" });
context.UpdateFamily(family); // also adds the child's FAMC link back to the family
failed |= CheckFails(context.ChildrenOf(father).Count == 2, "the family has two children after the edit");
failed |= CheckFails(context.GetIndividual("@I4@") is { ChildOfFamilies: [{ FamilyXref: "@F1@" }] }, "the new child links to the family");

using var edited = new MemoryStream();
failed |= Report("write edited", writer.Write(context.Document, edited).Diagnostics);
Console.WriteLine($"edit: {context.Document.Individuals.Count} individuals, {edited.Length} bytes written");

return failed ? 1 : 0;

static bool Report(string step, IEnumerable<GedcomDiagnostic> diagnostics)
{
    var failed = false;
    foreach (GedcomDiagnostic d in diagnostics)
    {
        // The code, severity and line only; the message can name a tag from the file.
        Console.WriteLine($"{step}: GV{(int)d.Code} {d.Severity} {(d.Line is { } line ? $"line {line}" : "no line")}");
        failed |= d.Severity == GedcomDiagnosticSeverity.Error;
    }

    return failed;
}

static bool CheckFails(bool ok, string what)
{
    if (!ok)
    {
        Console.WriteLine($"check failed: {what}");
    }

    return !ok;
}
