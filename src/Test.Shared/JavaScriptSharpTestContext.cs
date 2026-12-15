namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using JavaScriptSharp;

    /// <summary>
    /// Provides an isolated, self-cleaning working directory plus helpers for constructing
    /// <see cref="JavaScriptEnvironment"/> and <see cref="JavaScriptRunner"/> instances against the active
    /// test settings.  Every context owns a unique temporary directory that is removed on disposal.
    /// </summary>
    public sealed class JavaScriptSharpTestContext : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Active test settings.
        /// </summary>
        public JavaScriptSharpTestSettings Settings { get; }

        /// <summary>
        /// Unique temporary working directory owned by this context.
        /// </summary>
        public string WorkingDirectory { get; }

        #endregion

        #region Private-Members

        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate a context with a fresh temporary working directory.
        /// </summary>
        /// <param name="settings">Test settings; when null the active settings are used.</param>
        public JavaScriptSharpTestContext(JavaScriptSharpTestSettings? settings = null)
        {
            Settings = settings ?? JavaScriptSharpTestSettings.Current;

            WorkingDirectory = Path.Combine(
                Path.GetTempPath(),
                "javascriptsharp-tests",
                Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(WorkingDirectory);
        }

        /// <summary>
        /// Create a context, run the supplied body against it, and dispose it afterward.
        /// </summary>
        /// <param name="body">Work to perform with the context.</param>
        /// <param name="settings">Optional settings override.</param>
        /// <returns>Task.</returns>
        public static async Task RunAsync(Func<JavaScriptSharpTestContext, Task> body, JavaScriptSharpTestSettings? settings = null)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            JavaScriptSharpTestContext context = new JavaScriptSharpTestContext(settings);

            try
            {
                await body(context).ConfigureAwait(false);
            }
            finally
            {
                context.Dispose();
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Write a script file into the working directory.
        /// </summary>
        /// <param name="fileName">Script file name (relative to the working directory).</param>
        /// <param name="contents">Script contents.</param>
        /// <returns>The script file name.</returns>
        public string WriteScript(string fileName, string contents)
        {
            if (String.IsNullOrEmpty(fileName)) throw new ArgumentNullException(nameof(fileName));
            if (contents == null) throw new ArgumentNullException(nameof(contents));

            string fullPath = Path.Combine(WorkingDirectory, fileName);
            File.WriteAllBytes(fullPath, Encoding.UTF8.GetBytes(contents));
            return fileName;
        }

        /// <summary>
        /// Return a path within the working directory without creating it.
        /// </summary>
        /// <param name="relative">Relative path segment.</param>
        /// <returns>Full path.</returns>
        public string PathIn(string relative)
        {
            if (String.IsNullOrEmpty(relative)) throw new ArgumentNullException(nameof(relative));
            return Path.Combine(WorkingDirectory, relative);
        }

        /// <summary>
        /// Build a <see cref="JavaScriptEnvironment"/> that points at the working directory and the
        /// detected Node.js executable.
        /// </summary>
        /// <param name="scriptSubdirectory">Optional script subdirectory; defaults to the working directory.</param>
        /// <param name="packageFile">Optional package file path.</param>
        /// <param name="setJavaScriptExecutable">When true, assigns the detected Node.js executable (requires it to exist).</param>
        /// <param name="setNpmCommand">When true, assigns the detected npm command (requires it to exist).</param>
        /// <returns>Configured environment.</returns>
        public JavaScriptEnvironment BuildEnvironment(
            string? scriptSubdirectory = null,
            string? packageFile = null,
            bool setJavaScriptExecutable = true,
            bool setNpmCommand = false)
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            string scriptPath = String.IsNullOrEmpty(scriptSubdirectory)
                ? WorkingDirectory
                : Path.Combine(WorkingDirectory, scriptSubdirectory);

            Directory.CreateDirectory(scriptPath);
            env.ScriptPath = scriptPath;

            if (setJavaScriptExecutable && !String.IsNullOrWhiteSpace(Settings.JavaScriptExecutable))
                env.JavaScriptExecutable = Settings.JavaScriptExecutable;

            if (setNpmCommand && !String.IsNullOrWhiteSpace(Settings.NpmCommand))
                env.NpmCommand = Settings.NpmCommand;

            if (!String.IsNullOrEmpty(packageFile))
                env.PackageFile = packageFile;

            env.ExecutionMode = ExecutionModeEnum.Filesystem;
            env.QuietPackageInstallation = true;

            return env;
        }

        /// <summary>
        /// Build a <see cref="JavaScriptRunner"/> for the supplied environment with logging tuned for test output.
        /// </summary>
        /// <param name="env">Environment to run against.</param>
        /// <returns>Configured runner.</returns>
        public JavaScriptRunner BuildRunner(JavaScriptEnvironment env)
        {
            if (env == null) throw new ArgumentNullException(nameof(env));

            JavaScriptRunner runner = new JavaScriptRunner(env);

            runner.Logging.ConsoleLogging = Settings.Verbose;
            runner.Logging.LogShellCommands = Settings.Verbose;
            runner.Logging.LogConsoleOutput = Settings.Verbose;
            runner.Logging.LogErrorOutput = Settings.Verbose;

            if (Settings.Verbose && Settings.Logger != null)
            {
                Action<string> logger = Settings.Logger;
                runner.Logging.Logger = (sev, msg) => logger(msg);
            }

            return runner;
        }

        #endregion

        #region IDisposable

        /// <summary>
        /// Remove the working directory and all of its contents.
        /// </summary>
        public void Dispose()
        {
            if (_Disposed) return;
            _Disposed = true;

            try
            {
                if (Directory.Exists(WorkingDirectory))
                    Directory.Delete(WorkingDirectory, true);
            }
            catch (Exception)
            {
                // Best-effort cleanup; ignore residual files locked by the OS.
            }
        }

        #endregion
    }
}
