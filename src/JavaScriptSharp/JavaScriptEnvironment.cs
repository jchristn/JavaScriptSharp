namespace JavaScriptSharp
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// JavaScript environment.
    /// </summary>
    public class JavaScriptEnvironment
    {
        #region Public-Members

        /// <summary>
        /// Node.js executable.  Provide a full path and filename.
        /// When null (the default), the first node found in the PATH environment variable is used.
        /// </summary>
        public string JavaScriptExecutable
        {
            get
            {
                return _JavaScriptExecutable;
            }
            set
            {
                if (String.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(JavaScriptExecutable));
                value = Path.GetFullPath(value);
                if (!File.Exists(value)) throw new FileNotFoundException("The specified Node.js executable '" + value + "' was not found.");
                _JavaScriptExecutable = value;
            }
        }

        /// <summary>
        /// Command that installs packages.  Provide a full path and filename, or a name to find in the PATH environment variable.
        /// When null (the default), the npm next to the Node.js executable is used if there is one, and npm from the PATH environment variable otherwise.
        /// </summary>
        public string NpmCommand
        {
            get
            {
                return _NpmCommand;
            }
            set
            {
                _NpmCommand = String.IsNullOrEmpty(value) ? null : value;
            }
        }

        /// <summary>
        /// Script path.
        /// </summary>
        public string ScriptPath
        {
            get
            {
                return _ScriptPath;
            }
            set
            {
                if (!String.IsNullOrEmpty(value)) value = Path.GetFullPath(value);
                else value = "";

                _ScriptPath = value;
            }
        }

        /// <summary>
        /// The package.json that lists the packages your scripts need, or null for none.
        /// When it is set and there is no node_modules directory next to it, the first call installs the packages.
        /// Node.js looks for packages in the directory of the script and the directories above it, so use a package.json in one of them.
        /// </summary>
        public string PackageFile
        {
            get
            {
                return _PackageFile;
            }
            set
            {
                _PackageFile = String.IsNullOrEmpty(value) ? null : Path.GetFullPath(value);
            }
        }

        /// <summary>
        /// Boolean indicating whether or not package installation should be quiet.
        /// </summary>
        public bool QuietPackageInstallation { get; set; } = true;

        /// <summary>
        /// Shell command for Windows environments.  Default is cmd.exe.
        /// </summary>
        public string ShellCommandWindows
        {
            get
            {
                return _ShellCommandWindows;
            }
            set
            {
                if (String.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(ShellCommandWindows));
                _ShellCommandWindows = value;
            }
        }

        /// <summary>
        /// Shell command for Linux environments.  Default is bash.
        /// </summary>
        public string ShellCommandLinux
        {
            get
            {
                return _ShellCommandLinux;
            }
            set
            {
                if (String.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(ShellCommandLinux));
                _ShellCommandLinux = value;
            }
        }

        /// <summary>
        /// Shell command for Mac environments.  Default is bash.
        /// </summary>
        public string ShellCommandMac
        {
            get
            {
                return _ShellCommandMac;
            }
            set
            {
                if (String.IsNullOrEmpty(value)) throw new ArgumentNullException(nameof(ShellCommandMac));
                _ShellCommandMac = value;
            }
        }

        /// <summary>
        /// Execution mode.  Default is Filesystem.
        /// </summary>
        public ExecutionModeEnum ExecutionMode { get; set; } = ExecutionModeEnum.Filesystem;

        /// <summary>
        /// Number of Node.js processes to keep running, which is also the number of scripts that can run at the same time.  Further calls wait.
        /// Applies to the Worker execution mode.  Default is 4, minimum is 1, maximum is 256.
        /// </summary>
        public int WorkerCount
        {
            get
            {
                return _WorkerCount;
            }
            set
            {
                if (value < 1 || value > 256) throw new ArgumentOutOfRangeException(nameof(WorkerCount));
                _WorkerCount = value;
            }
        }

        /// <summary>
        /// Maximum time in milliseconds for a call, including the time spent waiting for a free worker.  A script that is still running is stopped, along with its worker.
        /// Applies to the Worker execution mode.  Default is 30000.  Use 0 for no limit.
        /// </summary>
        public int TimeoutMs
        {
            get
            {
                return _TimeoutMs;
            }
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(TimeoutMs));
                _TimeoutMs = value;
            }
        }

        /// <summary>
        /// Boolean indicating whether or not a script is loaded again when its file changes.  Modules used by the script are not checked.
        /// Applies to the Worker execution mode.  Default is true.
        /// </summary>
        public bool ReloadOnChange { get; set; } = true;

        /// <summary>
        /// Environment variables to set for Node.js, in addition to those of the current process.  A null value removes a variable.
        /// Applies to the Worker execution mode.
        /// </summary>
        public Dictionary<string, string> EnvironmentVariables
        {
            get
            {
                return _EnvironmentVariables;
            }
            set
            {
                if (value == null) value = new Dictionary<string, string>();
                _EnvironmentVariables = value;
            }
        }

        /// <summary>
        /// Separator character for path environment variables.
        /// </summary>
        public string PathSeparator
        {
            get
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return ";";
                else return ":";
            }
        }

        /// <summary>
        /// Separator character for directory paths. 
        /// </summary>
        public string DirectorySeparator
        {
            get
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "\\";
                else return "/";
            }
        }

        #endregion

        #region Private-Members

        private string _JavaScriptExecutable = null;
        private string _NpmCommand = null;
        private string _ScriptPath = null;
        private string _PackageFile = null;
        private string _ShellCommandWindows = "cmd.exe";
        private string _ShellCommandLinux = "bash";
        private string _ShellCommandMac = "bash";
        private int _WorkerCount = 4;
        private int _TimeoutMs = 30000;
        private Dictionary<string, string> _EnvironmentVariables = new Dictionary<string, string>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        public JavaScriptEnvironment()
        {

        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Find the Node.js executable in the PATH environment variable.
        /// </summary>
        /// <returns>Full path and filename of the first node found, or null if there is none.</returns>
        public static string FindJavaScriptExecutable()
        {
            string path = Environment.GetEnvironmentVariable("PATH");
            if (String.IsNullOrEmpty(path)) return null;

            string name = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "node.exe" : "node";

            foreach (string directory in path.Split(new char[] { Path.PathSeparator }, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(directory.Trim().Trim('"'), name);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            return null;
        }

        #endregion

        #region Internal-Methods

        internal string ResolveExecutable()
        {
            string executable = _JavaScriptExecutable ?? FindJavaScriptExecutable();
            if (String.IsNullOrEmpty(executable))
                throw new InvalidOperationException("No Node.js executable is configured, and node was not found in the PATH environment variable.");

            return executable;
        }

        internal string ResolveNpmCommand(string executable)
        {
            if (!String.IsNullOrEmpty(_NpmCommand)) return _NpmCommand;

            string name = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "npm.cmd" : "npm";
            string candidate = Path.Combine(Path.GetDirectoryName(executable), name);
            return File.Exists(candidate) ? candidate : name;
        }

        #endregion

        #region Private-Methods

        #endregion
    }
}
