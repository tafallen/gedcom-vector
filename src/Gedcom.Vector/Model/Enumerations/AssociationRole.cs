namespace Gedcom.Vector.Model;

/// <summary>The role of an associated individual, the payload of <c>ASSO.ROLE</c> (7.0 <c>enumset-role</c>).</summary>
public enum AssociationRole
{
    /// <summary>Tag <c>CHIL</c>: child.</summary>
    Child,

    /// <summary>Tag <c>CLERGY</c>: clergy.</summary>
    Clergy,

    /// <summary>Tag <c>FATH</c>: father.</summary>
    Father,

    /// <summary>Tag <c>FRIEND</c>: friend.</summary>
    Friend,

    /// <summary>Tag <c>GODP</c>: godparent.</summary>
    Godparent,

    /// <summary>Tag <c>HUSB</c>: husband.</summary>
    Husband,

    /// <summary>Tag <c>MOTH</c>: mother.</summary>
    Mother,

    /// <summary>Tag <c>MULTIPLE</c>: multiple roles.</summary>
    Multiple,

    /// <summary>Tag <c>NGHBR</c>: neighbor.</summary>
    Neighbor,

    /// <summary>Tag <c>OFFICIATOR</c>: officiator.</summary>
    Officiator,

    /// <summary>Tag <c>PARENT</c>: parent.</summary>
    Parent,

    /// <summary>Tag <c>SPOU</c>: spouse.</summary>
    Spouse,

    /// <summary>Tag <c>WIFE</c>: wife.</summary>
    Wife,

    /// <summary>Tag <c>WITN</c>: witness.</summary>
    Witness,

    /// <summary>Tag <c>OTHER</c>: another role, described by the <c>PHRASE</c>.</summary>
    Other,
}
