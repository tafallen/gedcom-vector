namespace Gedcom.Vector.Conversion;

/// <summary>What a version conversion does with a structure the target GEDCOM version cannot hold (Ruling 3).</summary>
internal enum DowngradeStrategy
{
    /// <summary>The structure is dropped with its substructures and reported (the default).</summary>
    ReportAndDrop,

    /// <summary>
    /// The structure's tag gains a leading underscore, so it is kept as an extension with its substructures unchanged,
    /// and it is reported.
    /// </summary>
    ReportAndKeepAsExtension,
}
