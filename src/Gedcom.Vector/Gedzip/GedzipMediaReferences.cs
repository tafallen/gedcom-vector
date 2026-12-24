using Gedcom.Vector.Model;

namespace Gedcom.Vector.Gedzip;

/// <summary>The files that the multimedia records of a document name.</summary>
internal static class GedzipMediaReferences
{
    /// <summary>
    /// Returns the payload of every <c>FILE</c> and of every <c>TRAN</c> under one, in document order, with the xref of its
    /// record. In 7.0 no other place names a file.
    /// </summary>
    public static IEnumerable<(string? Xref, string? Payload)> Of(GedcomDocument document)
    {
        foreach (var record in document.MultimediaOrNull ?? [])
        {
            foreach (var file in record?.FilesOrNull ?? [])
            {
                if (file is null)
                {
                    continue;
                }

                yield return (record!.Xref, file.Path);
                foreach (var translation in file.TranslationsOrNull ?? [])
                {
                    yield return (record.Xref, translation?.Path);
                }
            }
        }
    }
}
