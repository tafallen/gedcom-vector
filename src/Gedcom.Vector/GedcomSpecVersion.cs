namespace Gedcom.Vector;

/// <summary>
/// Specifies the version of the GEDCOM standard.
/// </summary>
public enum GedcomSpecVersion
{
    /// <summary>
    /// GEDCOM 5.5.1 standard format.
    /// </summary>
    Gedcom551,

    /// <summary>
    /// GEDCOM 7.0 standard format.
    /// </summary>
    Gedcom70
}

/// <summary>Checks <see cref="GedcomSpecVersion"/> values that come from callers.</summary>
internal static class GedcomSpecVersionCheck
{
    /// <summary>Returns whether <paramref name="version"/> is a member of the enumeration.</summary>
    public static bool IsDefined(GedcomSpecVersion version) => version is GedcomSpecVersion.Gedcom551 or GedcomSpecVersion.Gedcom70;

    /// <summary>Throws when <paramref name="version"/> is not a member of the enumeration.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="version"/> is not a defined version.</exception>
    public static void ThrowIfUndefined(GedcomSpecVersion version, string parameterName)
    {
        if (!IsDefined(version))
        {
            throw new ArgumentOutOfRangeException(parameterName, version, "Unknown GEDCOM version.");
        }
    }

    /// <summary>Throws when the <see cref="Model.GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a member of the enumeration.</summary>
    /// <exception cref="ArgumentException">The source version is not a defined version.</exception>
    public static void ThrowIfUndefinedSource(Model.GedcomDocument document, string parameterName)
    {
        if (!IsDefined(document.SourceVersion))
        {
            throw new ArgumentException("The document's SourceVersion is not a defined GEDCOM version.", parameterName);
        }
    }
}
