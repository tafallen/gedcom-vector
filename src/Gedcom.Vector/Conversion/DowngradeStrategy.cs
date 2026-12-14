namespace Gedcom.Vector.Conversion;

/// <summary>What a version conversion does with a structure the target GEDCOM version cannot hold.</summary>
/// <remarks>
/// These are kept as extensions whatever the strategy, and reported with
/// <see cref="Diagnostics.GedcomDiagnosticCode.KeptAsExtension"/>: a 7.0 <c>UID</c>, <c>EXID</c> or <c>RESN</c> that
/// 5.5.1 cannot hold, a structure converted to 7.0 whose payload neither version allows (<c>QUAY 4</c>, <c>SEX male</c>),
/// and, in both directions, a structure that neither version defines where it stands (<c>BIRT.RIN</c>, or a tag that no
/// version has). The strategy is for what the source version defines and the target version does not.
/// </remarks>
public enum DowngradeStrategy
{
    /// <summary>The structure is dropped with its substructures and reported (the default).</summary>
    ReportAndDrop,

    /// <summary>
    /// The structure's tag gains a leading underscore, so it is kept as an extension with its substructures unchanged,
    /// and it is reported.
    /// </summary>
    ReportAndKeepAsExtension,
}
