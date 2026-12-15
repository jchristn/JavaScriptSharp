namespace JavaScriptSharp
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using HeyShelli;

    /// <summary>
    /// JavaScript runner.
    /// In the Filesystem execution mode, use one instance per call.  In the Worker execution mode, keep one instance, share it between threads, and dispose it to stop its Node.js processes.
    /// </summary>
    public class JavaScriptRunner : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Logging settings.
        /// </summary>
        public LoggingSettings Logging
        {
            get
            {
                return _Logging;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(Logging));
                _Logging = value;
            }
        }

        /// <summary>
        /// JavaScript environment.
        /// </summary>
        public JavaScriptEnvironment JavaScriptEnvironment
        {
            get
            {
                return _JavaScriptEnvironment;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(JavaScriptEnvironment));
                _JavaScriptEnvironment = value;
            }
        }

        /// <summary>
        /// Version of Node.js, for example 24.21.0.  Null until a worker has started.
        /// </summary>
        public string InterpreterVersion
        {
            get
            {
                return _Pool?.InterpreterVersion;
            }
        }

        #endregion

        #region Private-Members

        private LoggingSettings _Logging = new LoggingSettings();
        private JavaScriptEnvironment _JavaScriptEnvironment = new JavaScriptEnvironment();
        private static readonly object _PackagesLock = new object();
        private readonly object _PoolLock = new object();
        private JavaScriptWorkerPool _Pool = null;
        private string _VerifiedExecutable = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        public JavaScriptRunner(JavaScriptEnvironment env)
        {
            if (env == null) throw new ArgumentNullException(nameof(env));

            _JavaScriptEnvironment = env;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Install the packages listed in the package file, unless the node_modules directory next to it exists.
        /// Calling this method is optional: running a script does the same.
        /// </summary>
        /// <exception cref="FileNotFoundException">The package file does not exist.</exception>
        /// <exception cref="InvalidOperationException">The packages could not be installed, or no Node.js executable was found.</exception>
        public void InitializePackages()
        {
            if (String.IsNullOrEmpty(_JavaScriptEnvironment.PackageFile))
            {
                Log(Severity.Debug, "no package file specified");
                return;
            }

            lock (_PackagesLock) InstallPackages();
        }

        /// <summary>
        /// Run a JavaScript script.
        /// </summary>
        /// <param name="scriptFile">Script file.</param>
        /// <param name="inputData">Input data.</param>
        /// <param name="contentType">Content type.</param>
        /// <returns>JavaScriptResult.</returns>
        /// <exception cref="ArgumentNullException">The script file or content type is null or empty.</exception>
        /// <exception cref="FileNotFoundException">The script file does not exist.</exception>
        /// <exception cref="InvalidOperationException">The script file is empty, no Node.js executable was found, it could not be started, or the packages could not be installed.</exception>
        public JavaScriptResult RunScript(string scriptFile, string inputData, string contentType = "application/json")
        {
            if (String.IsNullOrEmpty(scriptFile)) throw new ArgumentNullException(nameof(scriptFile));
            if (String.IsNullOrEmpty(contentType)) throw new ArgumentNullException(nameof(contentType));
            scriptFile = scriptFile.Replace("\\", "/");
            
            if (inputData == null) inputData = "";

            if (_JavaScriptEnvironment.ExecutionMode == ExecutionModeEnum.Worker)
                return RunScriptAsync(scriptFile, inputData, contentType).GetAwaiter().GetResult();

            if (_Disposed) throw new ObjectDisposedException(nameof(JavaScriptRunner));

            #region Process

            switch (_JavaScriptEnvironment.ExecutionMode)
            {
                case ExecutionModeEnum.Filesystem:
                    return RunScriptFile(scriptFile, inputData, contentType);
                default:
                    throw new ArgumentException("Unknown execution mode '" + _JavaScriptEnvironment.ExecutionMode.ToString() + "'.");
            }

            #endregion
        }

        /// <summary>
        /// Run a JavaScript script.
        /// Canceling stops waiting for the result.  A script that has already started runs to its end, or until the time limit in the Worker execution mode.
        /// </summary>
        /// <param name="scriptFile">Script file.</param>
        /// <param name="inputData">Input data.</param>
        /// <param name="contentType">Content type.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>JavaScriptResult.  A script that fails or exceeds the time limit gives a result with Success set to false.</returns>
        /// <exception cref="ArgumentNullException">The script file or content type is null or empty.</exception>
        /// <exception cref="FileNotFoundException">The script file does not exist.</exception>
        /// <exception cref="InvalidOperationException">The script file is empty, no Node.js executable was found, it could not be started, or the packages could not be installed.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public async Task<JavaScriptResult> RunScriptAsync(string scriptFile, string inputData, string contentType = "application/json", CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(scriptFile)) throw new ArgumentNullException(nameof(scriptFile));
            if (String.IsNullOrEmpty(contentType)) throw new ArgumentNullException(nameof(contentType));
            token.ThrowIfCancellationRequested();

            if (_JavaScriptEnvironment.ExecutionMode != ExecutionModeEnum.Worker)
                return await Task.Run(() => RunScript(scriptFile, inputData, contentType), token).WaitAsync(token).ConfigureAwait(false);

            string script = ResolveScript(scriptFile);
            JavaScriptWorkerPool pool = await GetPoolAsync(token).ConfigureAwait(false);
            return await pool.ExecuteAsync(script, inputData ?? "", true, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Start every worker, so that the first calls do not wait for Node.js to start.  Calling this method is optional.
        /// Applies to the Worker execution mode, and does nothing in others.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="InvalidOperationException">No Node.js executable was found, or Node.js could not be started.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public async Task StartAsync(CancellationToken token = default)
        {
            if (_JavaScriptEnvironment.ExecutionMode != ExecutionModeEnum.Worker) return;

            JavaScriptWorkerPool pool = await GetPoolAsync(token).ConfigureAwait(false);
            await pool.StartAsync(token).ConfigureAwait(false);
        }

        /// <summary>
        /// Load a script without calling its process function, to find out whether it can run.  Statements at the top level of the script are executed.
        /// Applies to the Worker execution mode.
        /// </summary>
        /// <param name="scriptFile">Script file.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>JavaScriptResult.  Success is true if the script loaded and defines a process function, and ErrorOutput has the reason if not.</returns>
        /// <exception cref="ArgumentNullException">The script file is null or empty.</exception>
        /// <exception cref="FileNotFoundException">The script file does not exist.</exception>
        /// <exception cref="InvalidOperationException">The execution mode is not Worker, the script file is empty, no Node.js executable was found, it could not be started, or the packages could not be installed.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public async Task<JavaScriptResult> LoadScriptAsync(string scriptFile, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(scriptFile)) throw new ArgumentNullException(nameof(scriptFile));
            if (_JavaScriptEnvironment.ExecutionMode != ExecutionModeEnum.Worker)
                throw new InvalidOperationException("Scripts can only be loaded in the Worker execution mode.");

            string script = ResolveScript(scriptFile);
            JavaScriptWorkerPool pool = await GetPoolAsync(token).ConfigureAwait(false);
            return await pool.ExecuteAsync(script, "", false, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Stop the Node.js processes started in the Worker execution mode.  Scripts that are running are stopped.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        /// <param name="disposing">Disposing.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;

            lock (_PoolLock)
            {
                _Disposed = true;
                if (disposing) _Pool?.Dispose();
            }
        }

        #endregion

        #region Internal-Methods

        internal static string LoadAsset(string name)
        {
            using (Stream stream = typeof(JavaScriptRunner).Assembly.GetManifestResourceStream("JavaScriptSharp." + name))
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd().Replace("\r\n", "\n");
            }
        }

        #endregion

        #region Private-Methods

        private string ResolveScript(string scriptFile)
        {
            string filename = Path.GetFullPath(Path.Combine(_JavaScriptEnvironment.ScriptPath ?? "", scriptFile.Replace("\\", "/")));
            FileInfo info = new FileInfo(filename);
            if (!info.Exists) throw new FileNotFoundException("Could not find script file '" + filename + "'.", filename);
            if (info.Length < 1) throw new InvalidOperationException("No contents found in script file '" + filename + "'.");
            return filename;
        }

        private void VerifyExecutable(string executable)
        {
            if (_VerifiedExecutable == executable) return;
            Compatibility.VerifyExecutable(executable);
            _VerifiedExecutable = executable;
        }

        private async Task<JavaScriptWorkerPool> GetPoolAsync(CancellationToken token)
        {
            JavaScriptWorkerPool pool = _Pool;
            if (pool != null && !_Disposed) return pool;

            // Installing packages takes seconds and blocks, so it does not run on the caller's thread.
            return await Task.Run(() => CreatePool(), token).WaitAsync(token).ConfigureAwait(false);
        }

        private JavaScriptWorkerPool CreatePool()
        {
            lock (_PoolLock)
            {
                if (_Disposed) throw new ObjectDisposedException(nameof(JavaScriptRunner));
                if (_Pool != null) return _Pool;

                string executable = _JavaScriptEnvironment.ResolveExecutable();
                VerifyExecutable(executable);
                InitializePackages();

                _Pool = new JavaScriptWorkerPool(_JavaScriptEnvironment, executable, _Logging);
                return _Pool;
            }
        }

        private void InstallPackages()
        {
            string packageFile = _JavaScriptEnvironment.PackageFile;
            if (!File.Exists(packageFile)) throw new FileNotFoundException("Could not find package file '" + packageFile + "'.", packageFile);

            string directory = Path.GetDirectoryName(packageFile);
            string modules = Path.Combine(directory, "node_modules");

            if (Directory.Exists(modules))
            {
                Log(Severity.Debug, "packages exist at " + modules);
                return;
            }

            Log(Severity.Info, "installing the packages listed in " + packageFile);

            string executable = _JavaScriptEnvironment.ResolveExecutable();
            string npm = _JavaScriptEnvironment.ResolveNpmCommand(executable);
            if (npm.Contains("/") || npm.Contains("\\")) npm = ShellQuote(npm);

            // With a lock file, npm ci installs exactly the versions it lists.
            string install = File.Exists(Path.Combine(directory, "package-lock.json")) ? "ci" : "install";
            string cmd =
                BuildPathCommand(Path.GetDirectoryName(executable))
                + " && " + BuildChangeDirectoryCommand(directory)
                + " && " + npm + " " + install + " --omit=dev --no-audit --no-fund"
                + (_JavaScriptEnvironment.QuietPackageInstallation ? " --loglevel=error" : "");

            StringBuilder output = new StringBuilder();
            Shelli shelli = BuildShell();
            shelli.OutputDataReceived += (string msg) => { if (msg != null) lock (output) output.Append(msg + Environment.NewLine); };
            shelli.ErrorDataReceived += (string msg) => { if (msg != null) lock (output) output.Append(msg + Environment.NewLine); };

            int result = shelli.Go(cmd);
            _Logging.LogShellCommand(cmd, result);

            if (result != 0)
            {
                string reason = "";
                lock (output) reason = output.ToString().Trim();
                Log(Severity.Warn, "unable to install the packages listed in " + packageFile);
                throw new InvalidOperationException(
                    "The packages listed in '" + packageFile + "' could not be installed, exit code " + result + "."
                    + (String.IsNullOrEmpty(reason) ? "" : "  " + reason));
            }

            // npm creates no directory when there is nothing to install.
            Directory.CreateDirectory(modules);
            Log(Severity.Info, "installed packages at " + modules);
        }

        private void Log(Severity sev, string msg)
        {
            if (String.IsNullOrEmpty(msg)) return;
            _Logging.Log(sev, msg);
        }

        private Shelli BuildShell()
        {
            Shelli shelli = new Shelli();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                shelli.WindowsShell = _JavaScriptEnvironment.ShellCommandWindows;
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                shelli.LinuxShell = _JavaScriptEnvironment.ShellCommandLinux;
            }
            else if (
                RuntimeInformation.IsOSPlatform(OSPlatform.Create("FREEBSD"))
                || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                shelli.LinuxShell = _JavaScriptEnvironment.ShellCommandMac;
            }
            else
            {
                throw new PlatformNotSupportedException("Unable to determine operating system.");
            }

            return shelli;
        }

        private string ShellQuote(string path)
        {
            if (String.IsNullOrEmpty(path)) return path;

            path = Path.GetFullPath(path);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "\"" + path + "\"";
            return "'" + path.Replace("'", "'\\''") + "'";
        }

        private string BuildPathCommand(string directory)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "set \"PATH=" + directory + ";%PATH%\"";
            return "export PATH=" + ShellQuote(directory) + ":$PATH";
        }

        private string BuildChangeDirectoryCommand(string directory)
        {
            // On Windows, cd changes the drive only with /d.
            return (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "cd /d " : "cd ") + ShellQuote(directory);
        }

        private JavaScriptResult RunScriptFile(string scriptFile, string inputData, string contentType)
        { 
            #region Initialize-Shell

            Shelli shelli = BuildShell();

            StringBuilder sbOutput = new StringBuilder();
            StringBuilder sbError = new StringBuilder();

            // A null message marks the end of the output, and is not a line of it.
            shelli.OutputDataReceived += (string msg) => { if (msg != null) sbOutput.Append(msg + Environment.NewLine); };
            shelli.ErrorDataReceived += (string msg) => { if (msg != null) sbError.Append(msg + Environment.NewLine); };

            #endregion

            #region Build-Master-Script

            string guid = Guid.NewGuid().ToString();
            _Logging.Log(Severity.Debug, "executing script using GUID " + guid);

            string userScriptFilename = ResolveScript(scriptFile);

            string workingDirectory = Path.GetFullPath(String.IsNullOrEmpty(_JavaScriptEnvironment.ScriptPath) ? "." : _JavaScriptEnvironment.ScriptPath);
            string masterScriptFilename = Path.Combine(workingDirectory, guid + ".cjs");
            string masterScriptInputFilename = Path.Combine(workingDirectory, guid + ".req");
            string masterScriptResultFilename = Path.Combine(workingDirectory, guid + ".resp");

            string executable = _JavaScriptEnvironment.ResolveExecutable();
            VerifyExecutable(executable);
            InitializePackages();

            #endregion

            #region Execute

            // Every command must succeed for the next to run, so the exit code is the script's.
            string cmd =
                BuildPathCommand(Path.GetDirectoryName(executable))
                + " && " + BuildChangeDirectoryCommand(workingDirectory)
                + " && " + ShellQuote(executable) + " " + ShellQuote(masterScriptFilename)
                + " " + ShellQuote(userScriptFilename)
                + " " + ShellQuote(masterScriptInputFilename)
                + " " + ShellQuote(masterScriptResultFilename);

            JavaScriptResult result = new JavaScriptResult();

            try
            {
                // Input is handed over as a file, never as part of the generated source, so its content
                // cannot change what the script does.
                File.WriteAllBytes(masterScriptInputFilename, Encoding.UTF8.GetBytes(inputData));
                File.WriteAllBytes(masterScriptFilename, Encoding.UTF8.GetBytes(LoadAsset("loader.js") + LoadAsset("run.js")));
                _Logging.Log(Severity.Debug, "wrote master script to " + masterScriptFilename);

                _Logging.LogShellCommand(cmd);

                result.Result = shelli.Go(cmd);
                
                if (result.Result == 0) result.Success = true;
                else result.Success = false;

                result.ConsoleOutput = sbOutput.ToString();
                result.ErrorOutput = sbError.ToString();

                if (result.Success && !File.Exists(masterScriptResultFilename))
                {
                    result.Success = false;
                    result.Result = -1;
                    result.Exception = new InvalidOperationException("The process ended before the script returned a value.");
                    if (String.IsNullOrEmpty(result.ErrorOutput)) result.ErrorOutput = result.Exception.Message;
                }
                else if (!result.Success && String.IsNullOrEmpty(result.ErrorOutput))
                {
                    result.ErrorOutput = "The process ended with exit code " + result.Result + ".";
                }

                if (File.Exists(masterScriptResultFilename))
                {
                    _Logging.Log(Severity.Debug, "reading result from " + masterScriptResultFilename);
                    result.Data = File.ReadAllText(masterScriptResultFilename);
                }

                return result;
            }
            catch (Exception e)
            {
                _Logging.Log(Severity.Warn, "exception encountered in script execution: " + Environment.NewLine + e.ToString());

                result.Success = false;
                result.Exception = e;
                result.ConsoleOutput = sbOutput.ToString();
                result.ErrorOutput = sbError.ToString();

                return result;
            }
            finally
            {
                DeleteTemporaryFile(masterScriptFilename);
                DeleteTemporaryFile(masterScriptInputFilename);
                DeleteTemporaryFile(masterScriptResultFilename);
            }

            #endregion
        }

        private void DeleteTemporaryFile(string filename)
        {
            try
            {
                if (File.Exists(filename)) File.Delete(filename);
            }
            catch (IOException e)
            {
                _Logging.Log(Severity.Warn, "unable to delete temporary file " + filename + ": " + e.Message);
            }
        }

        #endregion
    }
}
