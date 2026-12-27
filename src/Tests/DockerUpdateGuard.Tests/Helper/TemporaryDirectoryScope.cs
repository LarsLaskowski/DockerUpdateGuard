using System.Diagnostics;

namespace DockerUpdateGuard.Tests.Helper;

/// <summary>
/// Temporary directory of its own named by <c>TMPDIR</c> for the scope (Unix); the variable is restored and the directory removed on disposal
/// </summary>
internal sealed class TemporaryDirectoryScope : IDisposable
{
    #region Constants

    /// <summary>
    /// Name of the environment variable that names the temporary directory
    /// </summary>
    private const string Variable = "TMPDIR";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Value of the variable before the scope, null when it was not set
    /// </summary>
    private readonly string? _previousValue;

    #endregion // Fields

    #region Constructors

    /// <summary>
    /// Constructor
    /// </summary>
    public TemporaryDirectoryScope()
    {
        FullPath = Directory.CreateTempSubdirectory("dug-test-tmp-").FullName;
        _previousValue = Environment.GetEnvironmentVariable(Variable);

        Environment.SetEnvironmentVariable(Variable, FullPath);
    }

    #endregion // Constructors

    #region Properties

    /// <summary>
    /// Full path of the temporary directory
    /// </summary>
    public string FullPath { get; }

    #endregion // Properties

    #region Static methods

    /// <summary>
    /// Run a shell script, for file names .NET cannot write or remove because they are no valid UTF-8
    /// </summary>
    /// <param name="script">Script that finds the argument in <c>$1</c></param>
    /// <param name="argument">Argument of the script</param>
    public static void RunShell(string script, string argument)
    {
        using (var process = Process.Start("/bin/sh", ["-c", script, "sh", argument]))
        {
            process.WaitForExit();

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"The shell script '{script}' ended with exit code {process.ExitCode}");
            }
        }
    }

    #endregion // Static methods

    #region Methods

    /// <summary>
    /// Create a directory in the temporary directory
    /// </summary>
    /// <param name="name">Name of the directory</param>
    /// <returns>Full path of the directory</returns>
    public string CreateDirectory(string name)
    {
        return Directory.CreateDirectory(Path.Combine(FullPath, name)).FullName;
    }

    /// <summary>
    /// Create a directory with one file in the temporary directory
    /// </summary>
    /// <param name="name">Name of the directory</param>
    /// <returns>Full path of the directory</returns>
    public string CreateDirectoryWithFile(string name)
    {
        var directory = CreateDirectory(name);

        File.WriteAllText(Path.Combine(directory, "layer.bin"), "content");

        return directory;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, _previousValue);

        if (OperatingSystem.IsWindows())
        {
            Directory.Delete(FullPath, true);
        }
        else
        {
            RunShell("rm -rf -- \"$1\"", FullPath);
        }
    }

    #endregion // IDisposable
}