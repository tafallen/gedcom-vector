using System;
using System.IO;

namespace Gedcom.Vector.Tests;

/// <summary>Cleans up the temporary directories of the tests.</summary>
internal static class TemporaryDirectory
{
    /// <summary>
    /// Deletes a directory with its content, if it can. Another process, such as a virus scanner, can hold a new file
    /// open; the directory then stays in the temporary folder, and the test does not fail.
    /// </summary>
    public static void DeleteBestEffort(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
