namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private static TestSuiteDescriptor BuildRunnerGuardSuite()
        {
            string suiteId = "JavaScriptRunnerGuards";

            return new TestSuiteDescriptor(
                suiteId,
                "JavaScriptRunner construction, property guards, and RunScript argument validation",
                new[]
                {
                    SyncCase(suiteId, "ConstructorNullThrows", "JavaScriptRunner rejects a null environment", TestRunnerConstructorNull),
                    SyncCase(suiteId, "ConstructorDefaults", "JavaScriptRunner exposes the supplied environment and a default logger", TestRunnerConstructorDefaults),
                    SyncCase(suiteId, "LoggingGuard", "JavaScriptRunner.Logging rejects null and round-trips valid values", TestRunnerLoggingGuard),
                    SyncCase(suiteId, "EnvironmentGuard", "JavaScriptRunner.JavaScriptEnvironment rejects null and round-trips valid values", TestRunnerEnvironmentGuard),
                    SyncCase(suiteId, "RunScriptNullScriptFileThrows", "RunScript rejects a null or empty script file", TestRunScriptNullScriptFile),
                    SyncCase(suiteId, "RunScriptNullContentTypeThrows", "RunScript rejects a null or empty content type", TestRunScriptNullContentType),
                    SyncCase(suiteId, "InitializePackagesNoFileIsNoop", "InitializePackages is a no-op without a package file", TestInitializePackagesNoop),
                    Case(suiteId, "RunScriptMissingFileThrows", "RunScript throws when the script file does not exist", ct => TestRunScriptMissingFile()),
                    Case(suiteId, "RunScriptEmptyFileThrows", "RunScript throws when the script file is empty", ct => TestRunScriptEmptyFile())
                });
        }

        private static void TestRunnerConstructorNull()
        {
            AssertThrows<ArgumentNullException>(() => new JavaScriptRunner(null!));
        }

        private static void TestRunnerConstructorDefaults()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            JavaScriptRunner runner = new JavaScriptRunner(env);

            AssertTrue(Object.ReferenceEquals(env, runner.JavaScriptEnvironment), "runner should retain the supplied environment");
            AssertNotNull(runner.Logging, "runner.Logging should be non-null by default");
        }

        private static void TestRunnerLoggingGuard()
        {
            JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment());

            AssertThrows<ArgumentNullException>(() => runner.Logging = null!);

            LoggingSettings logging = new LoggingSettings();
            runner.Logging = logging;
            AssertTrue(Object.ReferenceEquals(logging, runner.Logging), "Logging round-trip");
        }

        private static void TestRunnerEnvironmentGuard()
        {
            JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment());

            AssertThrows<ArgumentNullException>(() => runner.JavaScriptEnvironment = null!);

            JavaScriptEnvironment env = new JavaScriptEnvironment();
            runner.JavaScriptEnvironment = env;
            AssertTrue(Object.ReferenceEquals(env, runner.JavaScriptEnvironment), "JavaScriptEnvironment round-trip");
        }

        private static void TestRunScriptNullScriptFile()
        {
            JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment());

            AssertThrows<ArgumentNullException>(() => runner.RunScript(null!, "{}"));
            AssertThrows<ArgumentNullException>(() => runner.RunScript(String.Empty, "{}"));
        }

        private static void TestRunScriptNullContentType()
        {
            JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment());

            AssertThrows<ArgumentNullException>(() => runner.RunScript("script.js", "{}", null!));
            AssertThrows<ArgumentNullException>(() => runner.RunScript("script.js", "{}", String.Empty));
        }

        private static void TestInitializePackagesNoop()
        {
            JavaScriptEnvironment env = new JavaScriptEnvironment();
            env.PackageFile = null;

            JavaScriptRunner runner = new JavaScriptRunner(env);
            runner.Logging.ConsoleLogging = false;

            // Should return without throwing and without attempting to install anything.
            runner.InitializePackages();
        }

        private static Task TestRunScriptMissingFile()
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                JavaScriptEnvironment env = context.BuildEnvironment(setJavaScriptExecutable: false);
                JavaScriptRunner runner = context.BuildRunner(env);

                AssertThrows<FileNotFoundException>(() => runner.RunScript("does-not-exist.js", "{}"));
                return Task.CompletedTask;
            });
        }

        private static Task TestRunScriptEmptyFile()
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("empty.js", String.Empty);
                JavaScriptEnvironment env = context.BuildEnvironment(setJavaScriptExecutable: false);
                JavaScriptRunner runner = context.BuildRunner(env);

                AssertThrows<InvalidOperationException>(() => runner.RunScript(script, "{}"));
                return Task.CompletedTask;
            });
        }
    }
}
