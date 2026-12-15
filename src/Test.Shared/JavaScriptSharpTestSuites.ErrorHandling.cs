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
        private const string EndScript =
            "const node = require(\"node:process\");\n" +
            "function process(req) {\n" +
            "    node.exit(req.code);\n" +
            "}\n";

        private const string WaitScript =
            "async function process(req) {\n" +
            "    await new Promise(resolve => setTimeout(resolve, req.ms));\n" +
            "    return true;\n" +
            "}\n";

        private static TestSuiteDescriptor BuildErrorHandlingSuite(JavaScriptSharpTestSettings settings)
        {
            string suiteId = "JavaScriptErrorHandling";

            return new TestSuiteDescriptor(
                suiteId,
                "Errors that are not the script's own: processes that end, time limits, and the setup",
                new[]
                {
                    NodeCase(settings, suiteId, "EndedWithoutResult", "A script that ends its process with exit code 0 gives a failed result", TestEndedWithoutResult),
                    NodeCase(settings, suiteId, "ExitCodeReported", "A process that ends without writing anything gives an error with its exit code", TestExitCodeReported),
                    NodeCase(settings, suiteId, "FinishedAtTheLimit", "A call that finishes as the time limit is reached does not affect the next call", TestFinishedAtTheLimit),
                    NodeCase(settings, suiteId, "ExecutableCannotStart", "An executable that cannot be started throws in both execution modes", TestExecutableCannotStart),
                    NodeCase(settings, suiteId, "MissingDirectory", "A script in a directory that does not exist throws the same exception in both execution modes", TestMissingDirectory),
                    NodeCase(settings, suiteId, "DisposedRunner", "A disposed runner throws in both execution modes", TestDisposedRunner)
                });
        }

        private static Task TestEndedWithoutResult(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("end.js", EndScript);

                foreach (ExecutionModeEnum mode in new ExecutionModeEnum[] { ExecutionModeEnum.Filesystem, ExecutionModeEnum.Worker })
                {
                    env.ExecutionMode = mode;
                    JavaScriptResult result = await runner.RunScriptAsync("end.js", "{\"code\": 0}").ConfigureAwait(false);
                    AssertFalse(result.Success, "success in the execution mode " + mode);
                    AssertEqual(-1, result.Result, "result in the execution mode " + mode);
                    AssertTrue(result.Exception is InvalidOperationException, "exception in the execution mode " + mode);
                    AssertFalse(String.IsNullOrEmpty(result.ErrorOutput), "error output should not be empty in the execution mode " + mode);
                }
            });
        }

        private static Task TestExitCodeReported(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.ExecutionMode = ExecutionModeEnum.Filesystem;
                context.WriteScript("end.js", EndScript);
                JavaScriptResult result = await runner.RunScriptAsync("end.js", "{\"code\": 3}").ConfigureAwait(false);
                AssertFalse(result.Success, "success");
                AssertEqual(3, result.Result, "result");
                AssertContains(result.ErrorOutput, "exit code 3", "error output");
            });
        }

        private static Task TestFinishedAtTheLimit(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.TimeoutMs = 300;
                int waitMs = env.TimeoutMs - 5;
                context.WriteScript("wait.js", WaitScript);
                await runner.StartAsync().ConfigureAwait(false);

                // The wait follows the limit: longer after a call that finished, shorter after one that did not.
                for (int i = 0; i < 60; i++)
                {
                    JavaScriptResult result = await runner.RunScriptAsync("wait.js", "{\"ms\": " + waitMs + "}").ConfigureAwait(false);
                    AssertTrue(result.Success || result.Exception is TimeoutException, "a call near the limit should succeed or time out: " + result.ErrorOutput);
                    waitMs = Math.Max(0, waitMs + (result.Success ? 1 : -1));

                    // Starting a process again can take longer than this limit, so that is accepted.
                    JavaScriptResult next = await runner.RunScriptAsync("wait.js", "{\"ms\": 0}").ConfigureAwait(false);
                    AssertTrue(next.Success || next.Exception is TimeoutException, "the call after one near the limit should not fail: " + next.ErrorOutput + " " + next.Exception?.Message);
                }
            });
        }

        private static Task TestExecutableCannotStart(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("not-a-program.txt", "not a program");
                context.WriteScript("wait.js", WaitScript);
                env.JavaScriptExecutable = context.PathIn("not-a-program.txt");

                foreach (ExecutionModeEnum mode in new ExecutionModeEnum[] { ExecutionModeEnum.Filesystem, ExecutionModeEnum.Worker })
                {
                    env.ExecutionMode = mode;
                    await AssertThrowsAsync<InvalidOperationException>(
                        () => runner.RunScriptAsync("wait.js", "{\"ms\": 0}"),
                        e => AssertContains(e.Message, "not-a-program.txt", "message")).ConfigureAwait(false);
                }
            });
        }

        private static Task TestMissingDirectory(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                foreach (ExecutionModeEnum mode in new ExecutionModeEnum[] { ExecutionModeEnum.Filesystem, ExecutionModeEnum.Worker })
                {
                    env.ExecutionMode = mode;
                    await AssertThrowsAsync<FileNotFoundException>(() => runner.RunScriptAsync("missing/script.js", "{}")).ConfigureAwait(false);
                }
            });
        }

        private static Task TestDisposedRunner(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("wait.js", WaitScript);
                runner.Dispose();

                foreach (ExecutionModeEnum mode in new ExecutionModeEnum[] { ExecutionModeEnum.Filesystem, ExecutionModeEnum.Worker })
                {
                    env.ExecutionMode = mode;
                    await AssertThrowsAsync<ObjectDisposedException>(() => runner.RunScriptAsync("wait.js", "{\"ms\": 0}")).ConfigureAwait(false);
                }
            });
        }
    }
}
