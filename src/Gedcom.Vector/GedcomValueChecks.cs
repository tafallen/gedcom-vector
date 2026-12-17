namespace Gedcom.Vector;

/// <summary>
/// When a read checks its date, time and age values and raises their diagnostics
/// (<see cref="Diagnostics.GedcomDiagnosticCode.UnparsedDate"/> to <see cref="Diagnostics.GedcomDiagnosticCode.DateNotSortable"/>).
/// </summary>
public enum GedcomValueChecks
{
    /// <summary>The checks run when the document's <c>Diagnostics</c> are first read.</summary>
    OnAccess = 0,

    /// <summary>The checks run during the read, as in 2.0.0: every value is parsed while the file is read.</summary>
    Full = 1,

    /// <summary>The checks never run and raise no diagnostics; a value is still parsed on its first use.</summary>
    None = 2,
}
