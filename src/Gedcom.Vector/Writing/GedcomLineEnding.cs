namespace Gedcom.Vector.Writing;

/// <summary>The line terminator written after every GEDCOM line.</summary>
internal enum GedcomLineEnding
{
    /// <summary>Carriage return and line feed.</summary>
    CrLf,

    /// <summary>Line feed only.</summary>
    Lf,
}
