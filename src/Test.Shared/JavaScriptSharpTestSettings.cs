namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Shared configuration for the JavaScriptSharp Touchstone test suites.
    /// Values may be supplied through environment variables and then overridden by the console runner.
    /// Integration suites that require a real JavaScript installation are skipped automatically when no
    /// interpreter can be located.
    /// </summary>
    public sealed class JavaScriptSharpTestSettings
    {
        #region Environment-Variable-Names

        private const string _JavaScriptExecutableEnvironmentVariable = "JAVASCRIPTSHARP_TEST_NODE";
        private const string _NpmCommandEnvironmentVariable = "JAVASCRIPTSHARP_TEST_NPM";
        private const string _SkipNodeTestsEnvironmentVariable = "JAVASCRIPTSHARP_TEST_SKIP_NODE";
        private const string _VerboseEnvironmentVariable = "JAVASCRIPTSHARP_TEST_VERBOSE";

        #endregion

        #region Private-Members

        private static JavaScriptSharpTestSettings _Current = FromEnvironment();

        private string? _JavaScriptExecutable = null;
        private string? _NpmCommand = null;
        private bool _SkipNodeTests = false;
        private bool _Verbose = false;
        private Action<string>? _Logger = null;

        #endregion

        #region Public-Members

        /// <summary>
        /// Active settings instance used by shared test descriptors.
        /// </summary>
        public static JavaScriptSharpTestSettings Current
        {
            get
            {
                return _Current;
            }
        }

        /// <summary>
        /// Full path to the Node.js executable used by integration suites.
        /// When null or not found on disk, Node.js-dependent suites are skipped.
        /// </summary>
        public string? JavaScriptExecutable
        {
            get
            {
                return _JavaScriptExecutable;
            }
            set
            {
                _JavaScriptExecutable = String.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        /// <summary>
        /// Full path to the npm command used by package-installation suites.
        /// When null or not found on disk, package suites are skipped.
        /// </summary>
        public string? NpmCommand
        {
            get
            {
                return _NpmCommand;
            }
            set
            {
                _NpmCommand = String.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        /// <summary>
        /// Forces every Node.js-dependent suite to be skipped even when Node.js is available.
        /// Default value is <c>false</c>.
        /// </summary>
        public bool SkipNodeTests
        {
            get
            {
                return _SkipNodeTests;
            }
            set
            {
                _SkipNodeTests = value;
            }
        }

        /// <summary>
        /// Enables verbose logging from the JavaScriptSharp runner when paired with <see cref="Logger"/>.
        /// Default value is <c>false</c>.
        /// </summary>
        public bool Verbose
        {
            get
            {
                return _Verbose;
            }
            set
            {
                _Verbose = value;
            }
        }

        /// <summary>
        /// Optional logger delegate used for diagnostic tracing.
        /// When null, diagnostic logging is disabled.
        /// </summary>
        public Action<string>? Logger
        {
            get
            {
                return _Logger;
            }
            set
            {
                _Logger = value;
            }
        }

        /// <summary>
        /// Indicates whether Node.js-dependent integration suites should run.
        /// True when Node.js tests are not disabled and the configured interpreter exists on disk.
        /// </summary>
        public bool HasNode
        {
            get
            {
                return !_SkipNodeTests
                    && !String.IsNullOrWhiteSpace(_JavaScriptExecutable)
                    && File.Exists(_JavaScriptExecutable);
            }
        }

        /// <summary>
        /// Indicates whether an npm command was located on disk.
        /// </summary>
        public bool HasNpm
        {
            get
            {
                return !String.IsNullOrWhiteSpace(_NpmCommand) && File.Exists(_NpmCommand);
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with default values.
        /// </summary>
        public JavaScriptSharpTestSettings()
        {
        }

        /// <summary>
        /// Replace the active settings instance used by shared test descriptors.
        /// </summary>
        /// <param name="settings">Settings to use for subsequent suite creation.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="settings"/> is null.</exception>
        public static void Configure(JavaScriptSharpTestSettings settings)
        {
            _Current = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>
        /// Build a settings instance from environment variables, auto-detecting Node.js and npm when not
        /// explicitly supplied.  Missing values fall back to built-in defaults.
        /// </summary>
        /// <returns>Configured test settings.</returns>
        public static JavaScriptSharpTestSettings FromEnvironment()
        {
            JavaScriptSharpTestSettings settings = new JavaScriptSharpTestSettings();

            string? node = Environment.GetEnvironmentVariable(_JavaScriptExecutableEnvironmentVariable);
            settings.JavaScriptExecutable = !String.IsNullOrWhiteSpace(node) ? node : LocateNode();

            string? npm = Environment.GetEnvironmentVariable(_NpmCommandEnvironmentVariable);
            settings.NpmCommand = !String.IsNullOrWhiteSpace(npm) ? npm : LocateNpm();

            string? skipNode = Environment.GetEnvironmentVariable(_SkipNodeTestsEnvironmentVariable);
            if (!String.IsNullOrWhiteSpace(skipNode)) settings.SkipNodeTests = ParseBoolean(skipNode);

            string? verbose = Environment.GetEnvironmentVariable(_VerboseEnvironmentVariable);
            if (!String.IsNullOrWhiteSpace(verbose)) settings.Verbose = ParseBoolean(verbose);

            return settings;
        }

        #endregion

        #region Private-Methods

        private static bool ParseBoolean(string value)
        {
            if (String.Equals(value, "1", StringComparison.OrdinalIgnoreCase)) return true;
            if (String.Equals(value, "0", StringComparison.OrdinalIgnoreCase)) return false;
            if (Boolean.TryParse(value, out bool parsed)) return parsed;

            throw new ArgumentException("Unable to parse boolean value '" + value + "'.", nameof(value));
        }

        private static string? LocateNode()
        {
            string[] candidates = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new[] { "node.exe" }
                : new[] { "node" };

            return LocateOnPath(candidates);
        }

        private static string? LocateNpm()
        {
            string[] candidates = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? new[] { "npm.cmd" }
                : new[] { "npm" };

            return LocateOnPath(candidates);
        }

        private static string? LocateOnPath(string[] candidateFileNames)
        {
            string? pathVariable = Environment.GetEnvironmentVariable("PATH");
            if (String.IsNullOrWhiteSpace(pathVariable)) return null;

            char separator = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? ';' : ':';
            string[] directories = pathVariable.Split(separator, StringSplitOptions.RemoveEmptyEntries);

            foreach (string directory in directories)
            {
                string trimmed = directory.Trim().Trim('"');
                if (String.IsNullOrWhiteSpace(trimmed)) continue;

                foreach (string candidate in candidateFileNames)
                {
                    string fullPath;

                    try
                    {
                        fullPath = Path.Combine(trimmed, candidate);
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }

                    if (File.Exists(fullPath)) return fullPath;
                }
            }

            return null;
        }

        #endregion
    }
}
