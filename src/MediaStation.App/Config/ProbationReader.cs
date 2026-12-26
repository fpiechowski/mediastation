using System;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Config;

/// <summary>
/// The read of the probation file by a child (AD-17, AD-24): the readiness gate and the config error screen take this one rule. A child never writes
/// or deletes the file.
/// </summary>
internal static class ProbationReader
{
    /// <param name="read">The text of the probation file, <c>null</c> without a file.</param>
    public static ProbationRead Read(Func<string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        try
        {
            if (read() is not { } text)
            {
                return new ProbationRead.None();
            }

            return ProbationFile.Parse(text) switch
            {
                RequestParse<ProbationRecord>.Parsed parsed => new ProbationRead.Parsed(parsed.Value),
                RequestParse<ProbationRecord>.Invalid invalid => new ProbationRead.Unreadable(invalid.Reason),
                _ => new ProbationRead.Unreadable("unknown"),
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new ProbationRead.Unreadable("readFailed", ex);
        }
    }
}
