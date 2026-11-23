using System.Globalization;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>What the model mapper did with one structure.</summary>
internal enum MappingDisposition
{
    /// <summary>The structure was mapped to a model member; each of its substructures has its own disposition.</summary>
    Modelled,

    /// <summary>The structure and its whole subtree were kept verbatim as a <see cref="GedcomExtension"/> or an <see cref="ExtensionRecord"/>.</summary>
    Extension,
}

/// <summary>
/// Records exactly one <see cref="MappingDisposition"/> per structure the mapper handles, keyed by reference, and
/// keeps every raw level-0 record so a test can prove that nothing was dropped.
/// </summary>
internal sealed class MappingAccounting
{
    private readonly Dictionary<GedcomStructure, MappingDisposition> _dispositions = new(1024, ReferenceEqualityComparer.Instance);
    private readonly List<GedcomStructure> _records = [];

    /// <summary>Gets every raw level-0 record read, in source order.</summary>
    public IReadOnlyList<GedcomStructure> Records => _records;

    /// <summary>Gets the number of structures recorded.</summary>
    public int Count => _dispositions.Count;

    /// <summary>Records what became of <paramref name="structure"/>.</summary>
    /// <exception cref="InvalidOperationException">The structure already has a disposition. The message names its tag and line, never its value.</exception>
    public void Record(GedcomStructure structure, MappingDisposition kind)
    {
        ArgumentNullException.ThrowIfNull(structure);
        if (!_dispositions.TryAdd(structure, kind))
        {
            throw new InvalidOperationException(
                "The structure " + (DiagnosticArguments.SafeTag(structure.Tag) ?? "?") + " at line "
                + (structure.SourceLine?.ToString(CultureInfo.InvariantCulture) ?? "?") + " was recorded twice by the model mapper.");
        }
    }

    /// <summary>Gets the disposition of <paramref name="structure"/>, if it has one.</summary>
    public bool TryGet(GedcomStructure structure, out MappingDisposition kind) => _dispositions.TryGetValue(structure, out kind);

    /// <summary>Keeps a raw level-0 record for the accounting check.</summary>
    internal void AddRecord(GedcomStructure record) => _records.Add(record);
}
