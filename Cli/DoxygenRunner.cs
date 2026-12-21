using System.Diagnostics;

namespace Rgl.Cli;

/// <summary>Lance Doxygen pour <c>rgl doc --cpp</c>. Injecté par <see cref="CliContext.Doxygen"/> : les tests y mettent un faux.</summary>
internal interface IDoxygenRunner
{
    /// <summary>Vrai si Doxygen peut être lancé.</summary>
    bool IsAvailable { get; }

    /// <summary>Lance Doxygen avec ce fichier de configuration, depuis ce dossier.</summary>
    /// <returns>Son code de sortie et ce qu'il a écrit ; <see langword="null"/> s'il n'a pas pu être lancé.</returns>
    (int Exit, string Output)? Run(string workingDirectory, string configuration);
}

/// <summary>
/// Lance Doxygen : celui que désigne la variable d'environnement <c>RGL_DOXYGEN</c>, sinon celui que <c>rgl setup</c> a installé dans le cache,
/// sinon celui du PATH.
/// </summary>
/// <param name="cacheRoot">Racine du cache de RGL, où <c>rgl setup</c> installe les outils.</param>
internal sealed class ProcessDoxygenRunner(string cacheRoot) : IDoxygenRunner
{
    private string Executable
    {
        get
        {
            if (Environment.GetEnvironmentVariable("RGL_DOXYGEN") is { Length: > 0 } custom) return custom;
            var installed = ToolInstaller.DoxygenExecutable(Rgl.Build.Toolchain.ZigToolchain.ToolsDirectory(cacheRoot));
            return File.Exists(installed) ? installed : "doxygen";
        }
    }

    /// <inheritdoc/>
    public bool IsAvailable => Run(Environment.CurrentDirectory, "--version") is { Exit: 0 };

    /// <inheritdoc/>
    public (int Exit, string Output)? Run(string workingDirectory, string configuration)
    {
        var info = new ProcessStartInfo(Executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add(configuration);
        try
        {
            using var process = Process.Start(info);
            if (process is null) return null;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, (output + error.Result).Trim());
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
