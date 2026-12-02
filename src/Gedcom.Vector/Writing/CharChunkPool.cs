using System.Buffers;

namespace Gedcom.Vector.Writing;

/// <summary>
/// Rents and returns the fixed-size character chunks a <see cref="GedcomLineWriter"/> buffers its text in. The pool is
/// shared, so repeated writes reuse the same chunks instead of allocating new ones.
/// </summary>
internal static class CharChunkPool
{
    /// <summary>The length of every chunk, in characters.</summary>
    public const int ChunkSize = 8192;

    private static readonly ArrayPool<char> Pool = ArrayPool<char>.Create(ChunkSize, 512);

    /// <summary>Rents a chunk of exactly <see cref="ChunkSize"/> characters; its content is undefined.</summary>
    public static char[] Rent() => Pool.Rent(ChunkSize);

    /// <summary>Returns a chunk, clearing it first because it held genealogical text.</summary>
    public static void Return(char[] chunk) => Pool.Return(chunk, clearArray: true);
}
