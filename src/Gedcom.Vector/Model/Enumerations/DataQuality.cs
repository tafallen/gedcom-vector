namespace Gedcom.Vector.Model;

/// <summary>The certainty assessment of a source citation, the payload of <c>QUAY</c>.</summary>
public enum DataQuality
{
    /// <summary>Tag <c>0</c>: unreliable evidence or estimated data.</summary>
    Unreliable,

    /// <summary>Tag <c>1</c>: questionable reliability of evidence.</summary>
    Questionable,

    /// <summary>Tag <c>2</c>: secondary evidence, data officially recorded sometime after the event.</summary>
    Secondary,

    /// <summary>Tag <c>3</c>: direct and primary evidence used, or by dominance of the evidence.</summary>
    Direct,
}
