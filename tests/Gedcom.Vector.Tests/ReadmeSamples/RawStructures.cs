using Gedcom.Vector;
using Gedcom.Vector.Model;

namespace ReadmeSamples;

internal static class RawStructures
{
    public static void Run()
    {
        var custom = GedcomStructure.ParseGedcomText(
            "1 _MYTAG Some text\n2 CONT second line\n2 _SUB @I1@\n", GedcomSpecVersion.Gedcom551);

        Console.WriteLine(custom.Value);                        // "Some text\nsecond line" (CONT folded)
        Console.WriteLine(custom.Children[0].ValueIsPointer);   // True

        Console.WriteLine(custom.ToGedcomText(GedcomSpecVersion.Gedcom70, baseLevel: 1));
        // 1 _MYTAG Some text
        // 2 CONT second line
        // 2 _SUB @I1@
    }
}
