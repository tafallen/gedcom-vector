namespace Gedcom.Vector.Model;

/// <summary>The data the system that wrote the file was given (<c>HEAD.SOUR.DATA</c>, 7.0 <c>HEAD-SOUR-DATA</c>).</summary>
public sealed class HeaderSourceData : GedcomElement
{
    /// <summary>Gets or sets the name of the data (the <c>DATA</c> payload).</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the date the data was published or created (<c>DATE</c>, 7.0 <c>DATE-exact</c>).</summary>
    public GedcomDate? Date { get; set; }

    /// <summary>Gets or sets the copyright of the data (<c>COPR</c>, 7.0 <c>COPR</c>).</summary>
    public string? Copyright { get; set; }
}
