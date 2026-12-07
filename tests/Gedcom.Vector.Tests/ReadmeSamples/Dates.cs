using Gedcom.Vector.Model;

namespace ReadmeSamples;

internal static class Dates
{
    public static void Run()
    {
        var range = new GedcomDate("BET 1 JAN 1900 AND 1905");
        Console.WriteLine(range.Kind);       // Between
        Console.WriteLine(range.SortRange);  // EarliestJdn = 2415021 (1 Jan 1900), LatestJdn = 2417211 (31 Dec 1905)

        // The same day in two calendars has the same sort range.
        var julian = new GedcomDate("@#DJULIAN@ 12 MAR 1700");
        var gregorian = new GedcomDate("23 MAR 1700");
        Console.WriteLine(julian.SortRange == gregorian.SortRange); // True

        var free = new GedcomDate("sometime in spring");
        Console.WriteLine($"{free.Kind} {free.IsSortable}");      // Unparsed False
    }
}
