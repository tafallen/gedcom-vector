using System.Runtime.ExceptionServices;
using System.Text;

namespace Gedcom.Vector.Tests.Parsing;

/// <summary>Builds deeply nested GEDCOM files and runs code on a thread with a small stack.</summary>
internal static class DeepInput
{
    /// <summary>The stack the deep tests run on: a quarter of the usual 1 MB.</summary>
    internal const int SmallStack = 256 * 1024;

    /// <summary>
    /// A 7.0 file whose individual holds a chain of <c>NOTE</c> (odd levels) and <c>SOUR</c> citations (even levels)
    /// down to <paramref name="depth"/>, every one of them modelled by 7.0.
    /// </summary>
    internal static string NoteSourceChain70(int depth)
    {
        var builder = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @S1@ SOUR\n0 @I1@ INDI\n");
        for (var level = 1; level <= depth; level++)
        {
            builder.Append(level).Append(level % 2 == 1 ? " NOTE Note " + level + "\n" : " SOUR @S1@\n");
        }

        return builder.Append("0 TRLR\n").ToString();
    }

    /// <summary>
    /// A 5.5.1 file with the same chain to <paramref name="depth"/>, whose source xref 7.0 does not allow, so a
    /// conversion to 7.0 renames every pointer in it. 5.5.1 has no <c>SOUR</c> under a <c>NOTE</c>, so the chain is an
    /// extension from level 3 down.
    /// </summary>
    internal static string NoteSourceChain551(int depth)
    {
        var builder = new StringBuilder("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n0 @s-1@ SOUR\n0 @I1@ INDI\n");
        for (var level = 1; level <= depth; level++)
        {
            builder.Append(level).Append(level % 2 == 0 ? " NOTE Note " + level + "\n" : " SOUR @s-1@\n");
        }

        return builder.Append("0 TRLR\n").ToString();
    }

    /// <summary>
    /// Runs <paramref name="action"/> on a new thread with <see cref="SmallStack"/> and rethrows what it throws. A stack
    /// overflow cannot be caught: it ends the test run with "Stack overflow" on the console.
    /// </summary>
    internal static void RunOnSmallStack(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            },
            SmallStack);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
