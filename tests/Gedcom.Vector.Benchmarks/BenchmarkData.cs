using System;
using System.Globalization;
using System.Text;

namespace Gedcom.Vector.Benchmarks;

/// <summary>
/// The benchmark file every row reads: 4,000 individuals and 2,000 families in GEDCOM 5.5.1, UTF-8. Its bytes are those
/// of the 2.0.0 gate references, so changing them changes what every gated row measures.
/// </summary>
internal static class BenchmarkData
{
    /// <summary>The number of lines of the file: a 6-line header, 9 lines per individual, 6 per family and the trailer.</summary>
    public const int LineCount = 48_007;

    /// <summary>The number of level-0 records: the header, 4,000 individuals, 2,000 families and the trailer.</summary>
    public const int RecordCount = 6_002;

    /// <summary>The scale of the large-file benchmarks: ten times the individuals and families of the benchmark file.</summary>
    public const int LargeScale = 10;

    /// <summary>Creates the file's bytes.</summary>
    public static byte[] CreateGedcom() => CreateGedcom(1);

    /// <summary>
    /// Creates the file's bytes at a scale: <paramref name="scale"/> times the individuals and families, with distinct
    /// xrefs, one header and one trailer. Scale 1 gives the bytes of <see cref="CreateGedcom()"/> exactly.
    /// </summary>
    public static byte[] CreateGedcom(int scale)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(scale, 1);
        var individuals = 4000 * scale;
        var families = 2000 * scale;
        var sb = new StringBuilder();
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR FAMTree");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");
        sb.AppendLine("1 CHAR UTF-8");

        for (int n = 1; n <= individuals; n++)
        {
            // Block b holds individuals 4000b + 1 to 4000b + 4000 and families 2000b + 1 to 2000b + 2000; i is the number within the block.
            var i = (n - 1) % 4000 + 1;
            var fOff = (n - 1) / 4000 * 2000;
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @I{n}@ INDI");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 NAME John{n} /Doe/");
            sb.AppendLine("2 GIVN John");
            sb.AppendLine("2 SURN Doe");
            sb.AppendLine("1 SEX M");
            sb.AppendLine("1 BIRT");
            sb.AppendLine("2 DATE 1 JAN 1900");
            sb.AppendLine("2 PLAC New York, USA");

            // Individuals 1 to 2000 are spouses in families 1 to 1000; 2001 to 4000 are children in families 1 to 2000.
            if (i <= 2000)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMS @F{fOff + (i + 1) / 2}@");
            }
            else
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMC @F{fOff + i - 2000}@");
            }
        }

        for (int n = 1; n <= families; n++)
        {
            var i = (n - 1) % 2000 + 1;
            var iOff = (n - 1) / 2000 * 4000;
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @F{n}@ FAM");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 HUSB @I{iOff + i * 2 - 1}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 WIFE @I{iOff + i * 2}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 CHIL @I{iOff + i + 2000}@");
            sb.AppendLine("1 MARR");
            sb.AppendLine("2 DATE 1 JUN 1925");
        }

        sb.AppendLine("0 TRLR");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
