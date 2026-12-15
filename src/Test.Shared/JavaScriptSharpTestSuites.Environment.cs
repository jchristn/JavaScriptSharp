namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private static TestSuiteDescriptor BuildEnvironmentSuite()
        {
            string suiteId = "JavaScriptEnvironment";
            JavaScriptSharpTestSettings settings = JavaScriptSharpTestSettings.Current;

            return new TestSuiteDescriptor(
                suiteId,
                "JavaScriptEnvironment defaults, guard clauses, and path normalization",
                new[]
                {
                    SyncCase(suiteId, "Defaults", "JavaScriptEnvironment exposes the expected defaults", TestEnvironmentDefaults),
                    SyncCase(suiteId, "PlatformSeparators", "PathSeparator and DirectorySeparator match the OS", TestEnvironmentSeparators),
                    SyncCase(suiteId, "JavaScriptExecutableNullOrEmptyThrows", "JavaScriptExecutable rejects null and empty values", TestJavaScriptExecutableNullOrEmpty),
                    SyncCase(suiteId, "JavaScriptExecutableMissingThrows", "JavaScriptExecutable rejects a path that does not exist", TestJavaScriptExecutableMissing),
                    settings.HasNode
                        ? SyncCase(suiteId, "JavaScriptExecutableValid", "JavaScriptExecutable accepts and normalizes a real executable", TestJavaScriptExecutableValid)
                        : SkipCase(suiteId, "JavaScriptExecutableValid", "JavaScriptExecutable accepts and normalizes a real executable", NoNodeReason),
                    SyncCase(suiteId, "NpmCommandNormalization", "NpmCommand accepts a name or a path and normalizes empty values", TestNpmCommandNormalization),
                    SyncCase(suiteId, "ScriptPathNormalization", "ScriptPath normalizes null, empty, and relative values", TestScriptPathNormalization),
                    SyncCase(suiteId, "PackageFileNormalization", "PackageFile normalizes null, empty, and relative values", TestPackageFileNormalization),
                    SyncCase(suiteId, "ShellCommandGuards", "Shell command properties reject null/empty and round-trip valid values", TestShellCommandGuards),
                    SyncCase(suiteId, "FlagAndEnumSetters", "Boolean and enum properties round-trip", TestFlagAndEnumSetters),
                    SyncCase(suiteId, "WorkerSettings", "Worker settings reject values out of range", TestWorkerSettings),
                    SyncCase(suiteId, "FindJavaScriptExecutable", "FindJavaScriptExecutable returns an existing file or null", TestFindJavaScriptExecutable)
                });
        }

        private static void TestEnvironmentDefaults()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            AssertNull(env.JavaScriptExecutable, "default JavaScriptExecutable");
            AssertNull(env.NpmCommand, "default NpmCommand");
            AssertNull(env.ScriptPath, "default ScriptPath");
            AssertNull(env.PackageFile, "default PackageFile");
            AssertEqual("cmd.exe", env.ShellCommandWindows, "default ShellCommandWindows");
            AssertEqual("bash", env.ShellCommandLinux, "default ShellCommandLinux");
            AssertEqual("bash", env.ShellCommandMac, "default ShellCommandMac");
            AssertTrue(env.QuietPackageInstallation, "default QuietPackageInstallation should be true");
            AssertEqual(ExecutionModeEnum.Filesystem.ToString(), env.ExecutionMode.ToString(), "default ExecutionMode");
            AssertEqual(4, env.WorkerCount, "default WorkerCount");
            AssertEqual(30000, env.TimeoutMs, "default TimeoutMs");
            AssertTrue(env.ReloadOnChange, "default ReloadOnChange should be true");
            AssertEqual(0, env.EnvironmentVariables.Count, "default EnvironmentVariables count");
        }

        private static void TestWorkerSettings()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            AssertThrows<ArgumentOutOfRangeException>(() => env.WorkerCount = 0);
            AssertThrows<ArgumentOutOfRangeException>(() => env.WorkerCount = 257);
            AssertThrows<ArgumentOutOfRangeException>(() => env.TimeoutMs = -1);
            env.WorkerCount = 256;
            env.TimeoutMs = 0;
            env.EnvironmentVariables = null!;
            AssertEqual(256, env.WorkerCount, "WorkerCount");
            AssertEqual(0, env.TimeoutMs, "TimeoutMs");
            AssertNotNull(env.EnvironmentVariables, "EnvironmentVariables");
        }

        private static void TestFindJavaScriptExecutable()
        {
            string? found = JavaScriptEnvironment.FindJavaScriptExecutable();
            AssertTrue(found == null || File.Exists(found), "a found executable should exist");
        }

        private static void TestEnvironmentSeparators()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                AssertEqual(";", env.PathSeparator, "Windows PathSeparator");
                AssertEqual("\\", env.DirectorySeparator, "Windows DirectorySeparator");
            }
            else
            {
                AssertEqual(":", env.PathSeparator, "Unix PathSeparator");
                AssertEqual("/", env.DirectorySeparator, "Unix DirectorySeparator");
            }
        }

        private static void TestJavaScriptExecutableNullOrEmpty()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            AssertThrows<ArgumentNullException>(() => env.JavaScriptExecutable = null);
            AssertThrows<ArgumentNullException>(() => env.JavaScriptExecutable = String.Empty);
        }

        private static void TestJavaScriptExecutableMissing()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            string missing = Path.Combine(Path.GetTempPath(), "javascriptsharp-missing-" + Guid.NewGuid().ToString("N") + ".exe");
            AssertThrows<FileNotFoundException>(() => env.JavaScriptExecutable = missing);
        }

        private static void TestJavaScriptExecutableValid()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            string node = JavaScriptSharpTestSettings.Current.JavaScriptExecutable!;
            env.JavaScriptExecutable = node;
            AssertEqual(Path.GetFullPath(node), env.JavaScriptExecutable, "normalized JavaScriptExecutable");
        }

        private static void TestNpmCommandNormalization()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            env.NpmCommand = "pnpm";
            AssertEqual("pnpm", env.NpmCommand, "NpmCommand after a name");

            env.NpmCommand = String.Empty;
            AssertNull(env.NpmCommand, "NpmCommand after empty");
        }

        private static void TestScriptPathNormalization()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            env.ScriptPath = null;
            AssertEqual(String.Empty, env.ScriptPath, "ScriptPath after null");

            env.ScriptPath = String.Empty;
            AssertEqual(String.Empty, env.ScriptPath, "ScriptPath after empty");

            env.ScriptPath = "relative-scripts";
            AssertEqual(Path.GetFullPath("relative-scripts"), env.ScriptPath, "ScriptPath after relative value");
        }

        private static void TestPackageFileNormalization()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            env.PackageFile = null;
            AssertEqual(null, env.PackageFile, "PackageFile after null");

            env.PackageFile = String.Empty;
            AssertEqual(null, env.PackageFile, "PackageFile after empty");

            env.PackageFile = "package.json";
            AssertEqual(Path.GetFullPath("package.json"), env.PackageFile, "PackageFile after relative value");
        }

        private static void TestShellCommandGuards()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            AssertThrows<ArgumentNullException>(() => env.ShellCommandWindows = null);
            AssertThrows<ArgumentNullException>(() => env.ShellCommandWindows = String.Empty);
            AssertThrows<ArgumentNullException>(() => env.ShellCommandLinux = null);
            AssertThrows<ArgumentNullException>(() => env.ShellCommandLinux = String.Empty);
            AssertThrows<ArgumentNullException>(() => env.ShellCommandMac = null);
            AssertThrows<ArgumentNullException>(() => env.ShellCommandMac = String.Empty);

            env.ShellCommandWindows = "powershell.exe";
            env.ShellCommandLinux = "sh";
            env.ShellCommandMac = "zsh";

            AssertEqual("powershell.exe", env.ShellCommandWindows, "ShellCommandWindows round-trip");
            AssertEqual("sh", env.ShellCommandLinux, "ShellCommandLinux round-trip");
            AssertEqual("zsh", env.ShellCommandMac, "ShellCommandMac round-trip");
        }

        private static void TestFlagAndEnumSetters()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();

            env.QuietPackageInstallation = false;
            env.ExecutionMode = ExecutionModeEnum.Filesystem;

            AssertFalse(env.QuietPackageInstallation, "QuietPackageInstallation round-trip");
            AssertEqual(ExecutionModeEnum.Filesystem.ToString(), env.ExecutionMode.ToString(), "ExecutionMode round-trip");
        }
    }
}
