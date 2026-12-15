namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private const string PackageScript =
            "const sample = require(\"sample-package\");\n" +
            "function process(req) {\n" +
            "    return { value: sample.value };\n" +
            "}\n";

        private static TestSuiteDescriptor BuildPackageSuite(JavaScriptSharpTestSettings settings)
        {
            string suiteId = "JavaScriptPackages";

            return new TestSuiteDescriptor(
                suiteId,
                "Package installation with npm, without network access",
                new[]
                {
                    PackageCase(settings, suiteId, "InstallsPackages", "The first call installs packages, and scripts can use them", TestPackageInstall),
                    PackageCase(settings, suiteId, "InstallsFromLockFile", "Packages are installed from a lock file in the worker execution mode", TestPackageLockFile),
                    PackageCase(settings, suiteId, "InstallationIsIdempotent", "InitializePackages does nothing when node_modules exists", TestPackageIdempotent),
                    PackageCase(settings, suiteId, "NothingToInstall", "A package file without dependencies installs once", TestPackageNothingToInstall),
                    PackageCase(settings, suiteId, "FailureReported", "A package that cannot be installed is reported with the reason", TestPackageFailure),
                    SyncCase(suiteId, "MissingPackageFileThrows", "InitializePackages throws when the package file does not exist", TestPackageFileMissing)
                });
        }

        private static TestCaseDescriptor PackageCase(
            JavaScriptSharpTestSettings settings,
            string suiteId,
            string caseId,
            string displayName,
            Func<CancellationToken, Task> executeAsync)
        {
            if (!settings.HasNode) return SkipCase(suiteId, caseId, displayName, NoNodeReason);
            if (!settings.HasNpm) return SkipCase(suiteId, caseId, displayName, NoNpmReason);
            return new TestCaseDescriptor(suiteId, caseId, displayName, executeAsync);
        }

        private static JavaScriptEnvironment WritePackageProject(JavaScriptSharpTestContext context)
        {
            Directory.CreateDirectory(context.PathIn("sample"));
            context.WriteScript("sample/package.json", "{ \"name\": \"sample-package\", \"version\": \"1.0.0\" }");
            context.WriteScript("sample/index.js", "exports.value = 7;");
            context.WriteScript("package.json", "{ \"dependencies\": { \"sample-package\": \"file:./sample\" } }");
            context.WriteScript("script.js", PackageScript);
            return context.BuildEnvironment(packageFile: context.PathIn("package.json"));
        }

        private static Task TestPackageInstall(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                JavaScriptEnvironment env = WritePackageProject(context);
                AssertEqual(7, ReadInt(context.BuildRunner(env).RunScript("script.js", "{}"), "value"), "value from the package");
                return Task.CompletedTask;
            });
        }

        private static Task TestPackageLockFile(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(async context =>
            {
                JavaScriptEnvironment env = WritePackageProject(context);
                context.BuildRunner(env).InitializePackages();
                AssertTrue(File.Exists(context.PathIn("package-lock.json")), "npm should write a lock file");
                Directory.Move(context.PathIn("node_modules"), context.PathIn("previous_modules"));

                env.ExecutionMode = ExecutionModeEnum.Worker;
                using (JavaScriptRunner runner = context.BuildRunner(env))
                    AssertEqual(7, ReadInt(await runner.RunScriptAsync("script.js", "{}").ConfigureAwait(false), "value"), "value from the package");
            });
        }

        private static Task TestPackageIdempotent(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                JavaScriptEnvironment env = WritePackageProject(context);
                Directory.CreateDirectory(context.PathIn("node_modules"));
                context.BuildRunner(env).InitializePackages();
                AssertFalse(Directory.Exists(context.PathIn("node_modules/sample-package")), "nothing should be installed");
                return Task.CompletedTask;
            });
        }

        private static Task TestPackageNothingToInstall(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                context.WriteScript("package.json", "{ }");
                context.BuildRunner(context.BuildEnvironment(packageFile: context.PathIn("package.json"))).InitializePackages();
                AssertTrue(Directory.Exists(context.PathIn("node_modules")), "node_modules should exist");
                return Task.CompletedTask;
            });
        }

        private static Task TestPackageFailure(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(async context =>
            {
                context.WriteScript("package.json", "{ this is not JSON");
                context.WriteScript("script.js", EchoScript);
                JavaScriptEnvironment env = context.BuildEnvironment(packageFile: context.PathIn("package.json"));
                foreach (bool quiet in new bool[] { true, false })
                {
                    env.QuietPackageInstallation = quiet;
                    AssertThrows<InvalidOperationException>(
                        () => context.BuildRunner(env).RunScript("script.js", "{}"),
                        e => AssertContains(e.Message, "EJSONPARSE", "message"));
                }

                env.ExecutionMode = ExecutionModeEnum.Worker;
                using (JavaScriptRunner runner = context.BuildRunner(env))
                    await AssertThrowsAsync<InvalidOperationException>(() => runner.StartAsync()).ConfigureAwait(false);
            });
        }

        private static void TestPackageFileMissing()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            env.PackageFile = Path.Combine(Path.GetTempPath(), "javascriptsharp-missing-" + Guid.NewGuid().ToString("N"), "package.json");
            JavaScriptRunner runner = new JavaScriptRunner(env);
            runner.Logging.ConsoleLogging = false;
            AssertThrows<FileNotFoundException>(() => runner.InitializePackages());
        }
    }
}
