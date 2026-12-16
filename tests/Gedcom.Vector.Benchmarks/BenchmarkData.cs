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

    /// <summary>Creates the file's bytes.</summary>
    public static byte[] CreateGedcom()
    {
        var sb = new StringBuilder();
        sb.AppendLine("0 HEAD");
        sb.AppendLine("1 SOUR FAMTree");
        sb.AppendLine("1 GEDC");
        sb.AppendLine("2 VERS 5.5.1");
        sb.AppendLine("2 FORM LINEAGE-LINKED");
        sb.AppendLine("1 CHAR UTF-8");

        for (int i = 1; i <= 4000; i++)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @I{i}@ INDI");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 NAME John{i} /Doe/");
            sb.AppendLine("2 GIVN John");
            sb.AppendLine("2 SURN Doe");
            sb.AppendLine("1 SEX M");
            sb.AppendLine("1 BIRT");
            sb.AppendLine("2 DATE 1 JAN 1900");
            sb.AppendLine("2 PLAC New York, USA");

            // Individuals 1 to 2000 are spouses in families 1 to 1000; 2001 to 4000 are children in families 1 to 2000.
            if (i <= 2000)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMS @F{(i + 1) / 2}@");
            }
            else
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"1 FAMC @F{i - 2000}@");
            }
        }

        for (int i = 1; i <= 2000; i++)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"0 @F{i}@ FAM");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 HUSB @I{i * 2 - 1}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 WIFE @I{i * 2}@");
            sb.AppendLine(CultureInfo.InvariantCulture, $"1 CHIL @I{i + 2000}@");
            sb.AppendLine("1 MARR");
            sb.AppendLine("2 DATE 1 JUN 1925");
        }

        sb.AppendLine("0 TRLR");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
