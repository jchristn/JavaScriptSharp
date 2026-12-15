namespace Test.Automated
{
    using System;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.Versioning;
    using System.Threading.Tasks;
    using JavaScriptSharp;
    using Test.Shared;
    using Touchstone.Cli;

    /// <summary>
    /// Console host for the shared Touchstone JavaScriptSharp test suites.
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// Run the shared JavaScriptSharp Touchstone suites.
        /// </summary>
        /// <param name="args">Command-line arguments.</param>
        /// <returns>Exit code returned by the Touchstone console runner.</returns>
        private static async Task<int> Main(string[] args)
        {
            if (ContainsHelpArgument(args))
            {
                PrintUsage();
                return 0;
            }

            JavaScriptSharpTestSettings settings = JavaScriptSharpTestSettings.FromEnvironment();
            string? resultsPath = null;

            if (!ParseArguments(args, settings, out resultsPath))
            {
                PrintUsage();
                return 1;
            }

            if (settings.Verbose)
            {
                settings.Logger = LogMessage;
            }

            JavaScriptSharpTestSettings.Configure(settings);

            PrintConfiguration(settings, resultsPath);

            if (!IsRequestedLibrary())
            {
                Console.WriteLine("This is not the build of the library that LibraryFramework asked for.");
                return 1;
            }

            ConsoleRunnerOptions options = new ConsoleRunnerOptions();
            options.JsonResultsPath = resultsPath;

            return await ConsoleRunner.RunAsync(JavaScriptSharpTestSuites.All, options).ConfigureAwait(false);
        }

        private static string LibraryFramework()
        {
            return typeof(JavaScriptRunner).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "(unknown)";
        }

        private static bool IsRequestedLibrary()
        {
            string? requested = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "LibraryFramework")?.Value;
            if (requested == null) return true;
            return LibraryFramework() == ".NETStandard,Version=v" + requested.Replace("netstandard", "");
        }

        private static bool ParseArguments(string[] args, JavaScriptSharpTestSettings settings, out string? resultsPath)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            resultsPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                string argument = args[i];
                string normalized = argument.ToLowerInvariant();

                if (normalized == "--node")
                {
                    if (!TryReadValue(args, ref i, out string node)) return false;
                    settings.JavaScriptExecutable = node;
                }
                else if (normalized == "--npm")
                {
                    if (!TryReadValue(args, ref i, out string npm)) return false;
                    settings.NpmCommand = npm;
                }
                else if (normalized == "--skip-node")
                {
                    settings.SkipNodeTests = true;
                }
                else if (normalized == "-v" || normalized == "--verbose")
                {
                    settings.Verbose = true;
                }
                else if (normalized == "--results")
                {
                    if (!TryReadValue(args, ref i, out string parsedResultsPath)) return false;
                    resultsPath = parsedResultsPath;
                }
                else
                {
                    Console.WriteLine("Unknown argument: " + argument);
                    return false;
                }
            }

            return true;
        }

        private static bool ContainsHelpArgument(string[] args)
        {
            if (args == null) throw new ArgumentNullException(nameof(args));

            foreach (string argument in args)
            {
                string normalized = argument.ToLowerInvariant();
                if (normalized == "-h" || normalized == "--help" || normalized == "/?")
                    return true;
            }

            return false;
        }

        private static bool TryReadValue(string[] args, ref int index, out string value)
        {
            if (index + 1 >= args.Length)
            {
                value = String.Empty;
                return false;
            }

            index++;
            value = args[index];
            return true;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("Usage: dotnet run --project src/Test.Automated -f net10.0 -- [options]");
            Console.WriteLine("");
            Console.WriteLine("Options:");
            Console.WriteLine("  --node <path>            Full path to the Node.js executable (auto-detected by default)");
            Console.WriteLine("  --npm <path>             Full path to the npm command (auto-detected by default)");
            Console.WriteLine("  --skip-node              Skip all Node.js-dependent integration suites");
            Console.WriteLine("  -v, --verbose            Enable verbose runner logging");
            Console.WriteLine("  --results <path>         Export Touchstone JSON results");
            Console.WriteLine("  -h, --help               Show this help message");
            Console.WriteLine("");
            Console.WriteLine("Environment variables:");
            Console.WriteLine("  JAVASCRIPTSHARP_TEST_NODE, JAVASCRIPTSHARP_TEST_NPM");
            Console.WriteLine("  JAVASCRIPTSHARP_TEST_SKIP_NODE, JAVASCRIPTSHARP_TEST_VERBOSE");
            Console.WriteLine("");
            Console.WriteLine("Examples:");
            Console.WriteLine("  dotnet run --project src/Test.Automated -f net10.0");
            Console.WriteLine("  dotnet run --project src/Test.Automated -f net10.0 -- --node /usr/bin/node --results results.json");
        }

        private static void PrintConfiguration(JavaScriptSharpTestSettings settings, string? resultsPath)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            Console.WriteLine("Configuration:");
            Console.WriteLine("  Library:           " + LibraryFramework());
            Console.WriteLine("  Node.js:           " + (String.IsNullOrWhiteSpace(settings.JavaScriptExecutable) ? "(not found)" : settings.JavaScriptExecutable));
            Console.WriteLine("  npm:               " + (String.IsNullOrWhiteSpace(settings.NpmCommand) ? "(not found)" : settings.NpmCommand));
            Console.WriteLine("  Has Node.js:       " + settings.HasNode.ToString());
            Console.WriteLine("  Has npm:           " + settings.HasNpm.ToString());
            Console.WriteLine("  Skip Node.js:      " + settings.SkipNodeTests.ToString());
            Console.WriteLine("  Verbose:           " + settings.Verbose.ToString());
            Console.WriteLine("  Results Path:      " + (String.IsNullOrWhiteSpace(resultsPath) ? "(none)" : resultsPath));
            Console.WriteLine("");
        }

        private static void LogMessage(string message)
        {
            Console.WriteLine("[LOG] " + message);
        }
    }
}
