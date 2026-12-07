using System.Text;
using Gedcom.Vector.Diagnostics;

namespace Gedcom.Vector.Model;

/// <summary>
/// Finds the tag paths of structures under one root. It walks the tree in file order and goes on from where the last
/// search ended, so finding any number of structures in that order visits each structure once. Nothing has to be
/// tracked for structures whose path is never asked for.
/// </summary>
internal sealed class StructurePathFinder
{
    // The structures from the root to the current one, and those still to visit with their depths, the next one on top.
    private readonly List<GedcomStructure> _chain = [];
    private readonly Stack<(GedcomStructure Structure, int Depth)> _pending = new();

    /// <summary>Creates a finder that starts at <paramref name="root"/>.</summary>
    public StructurePathFinder(GedcomStructure root)
    {
        Root = root;
        _pending.Push((root, 0));
    }

    /// <summary>Gets the structure the paths start from.</summary>
    public GedcomStructure Root { get; }

    /// <summary>Gets how many structures were visited (a test counter).</summary>
    internal int Visited { get; private set; }

    /// <summary>
    /// Returns the dot-separated tags from the root to <paramref name="target"/>, "?" for an empty or unsafe tag, so no
    /// value text can leak. The target must be the one found last, or come after it in file order.
    /// </summary>
    public string Find(GedcomStructure target)
    {
        while ((_chain.Count == 0 || !ReferenceEquals(_chain[^1], target)) && _pending.Count > 0)
        {
            var (structure, depth) = _pending.Pop();
            Visited++;
            _chain.RemoveRange(depth, _chain.Count - depth);
            _chain.Add(structure);
            var children = structure.ChildSpan;
            for (var i = children.Length - 1; i >= 0; i--)
            {
                _pending.Push((children[i], depth + 1));
            }
        }

        var path = new StringBuilder();
        foreach (var node in _chain)
        {
            if (path.Length > 0)
            {
                path.Append('.');
            }

            path.Append(DiagnosticArguments.SafeTag(node.Tag) ?? "?");
        }

        return path.ToString();
    }
}
