namespace Gedcom.Vector.Conversion;

/// <summary>What a version conversion does with a structure the target GEDCOM version cannot hold.</summary>
/// <remarks>
/// These are kept as extensions whatever the strategy, and reported with
/// <see cref="Diagnostics.GedcomDiagnosticCode.KeptAsExtension"/>: a 7.0 <c>UID</c>, <c>EXID</c> or <c>RESN</c> that
/// 5.5.1 cannot hold (but not a <c>RESN</c> of only commas); in a conversion to 7.0, some structures whose payload
/// neither version allows (<c>QUAY 4</c>, <c>SEX male</c>; that code lists them); and, in both directions, a
/// <c>DATE</c> that must be exact and that the target version can hold only as text, and a structure that neither version
/// defines where it stands (<c>BIRT.RIN</c>, or a tag that no version has). The strategy is for the other structures that the
/// conversion finds no place for in the target version, among them a <c>LANG</c> with no counterpart there.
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
