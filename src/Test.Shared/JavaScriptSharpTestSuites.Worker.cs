namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private const string CounterScript =
            "const node = require(\"node:process\");\n" +
            "let count = 0;\n" +
            "function process(req) {\n" +
            "    count += 1;\n" +
            "    return { count, pid: node.pid };\n" +
            "}\n";

        private const string PidScript =
            "const node = require(\"node:process\");\n" +
            "async function process(req) {\n" +
            "    if (req.action === \"raise\") throw new Error(\"intentional failure\");\n" +
            "    if (req.action === \"exit\") node.exit(3);\n" +
            "    if (req.action === \"loop\") while (true) { }\n" +
            "    if (req.action === \"hang\") await new Promise(() => setInterval(() => { }, 1000));\n" +
            "    if (req.action === \"sleep\") await new Promise(resolve => setTimeout(resolve, req.seconds * 1000));\n" +
            "    if (req.action === \"unhandled\") { setTimeout(() => { throw new Error(\"thrown in a timer\"); }, 1); await new Promise(resolve => setTimeout(resolve, 5000)); }\n" +
            "    return { pid: node.pid };\n" +
            "}\n";

        private const string NoisyScript =
            "const fs = require(\"node:fs\");\n" +
            "function process(req) {\n" +
            "    console.log(\"printed \" + req.name);\n" +
            "    console.error(\"to stderr \" + req.name);\n" +
            "    fs.writeSync(1, \"raw descriptor output\\n\");\n" +
            "    return { input: fs.readFileSync(0, \"utf8\") };\n" +
            "}\n";

        private const string EnvironmentScript =
            "const { env } = require(\"node:process\");\n" +
            "function process(req) {\n" +
            "    return { value: env.JAVASCRIPTSHARP_SAMPLE, removed: env.JAVASCRIPTSHARP_REMOVED ?? null };\n" +
            "}\n";

        private static TestSuiteDescriptor BuildWorkerSuite(JavaScriptSharpTestSettings settings)
        {
            string suiteId = "JavaScriptWorker";

            return new TestSuiteDescriptor(
                suiteId,
                "Worker execution mode against a real Node.js",
                new[]
                {
                    NodeCase(settings, suiteId, "EchoRoundTrip", "A worker returns the input dictionary unchanged", TestWorkerEcho),
                    NodeCase(settings, suiteId, "SynchronousCall", "RunScript uses the worker execution mode", TestWorkerSync),
                    NodeCase(settings, suiteId, "InputIsNeverCode", "Special characters and crafted values pass through a worker unchanged", TestWorkerCrafted),
                    NodeCase(settings, suiteId, "LargeInput", "A worker handles input and output larger than a pipe buffer", TestWorkerLarge),
                    NodeCase(settings, suiteId, "ProcessReused", "Calls share one process and the script keeps its state", TestWorkerReused),
                    NodeCase(settings, suiteId, "OutputCaptured", "Printed, logged, and raw output never disturbs a worker, and print output is captured per call", TestWorkerOutput),
                    NodeCase(settings, suiteId, "ExceptionHandled", "A thrown error fails the call and keeps the process", TestWorkerException),
                    NodeCase(settings, suiteId, "InvalidInputHandled", "Input that is not JSON fails the call", TestWorkerInvalid),
                    NodeCase(settings, suiteId, "CrashRecovered", "A process that ends is reported with its exit code and replaced", TestWorkerCrash),
                    NodeCase(settings, suiteId, "TimeoutStopsScript", "A script over the time limit is stopped and its worker replaced", TestWorkerTimeout),
                    NodeCase(settings, suiteId, "CancellationKeepsWorker", "Canceling stops waiting and keeps the process", TestWorkerCancel),
                    NodeCase(settings, suiteId, "BusyPoolTimesOut", "The time limit includes the time spent waiting for a free worker", TestWorkerBusy),
                    NodeCase(settings, suiteId, "CallsRunInParallel", "WorkerCount calls run at the same time", TestWorkerParallel),
                    NodeCase(settings, suiteId, "ManyConcurrentCalls", "More calls than workers all finish with their own result", TestWorkerMany),
                    NodeCase(settings, suiteId, "ReloadOnChange", "A changed script is loaded again unless ReloadOnChange is false", TestWorkerReload),
                    NodeCase(settings, suiteId, "LoadScript", "LoadScriptAsync reports scripts that cannot run without calling process", TestWorkerLoad),
                    NodeCase(settings, suiteId, "HelperModules", "A script can import modules next to it", TestWorkerHelper),
                    NodeCase(settings, suiteId, "EnvironmentVariables", "EnvironmentVariables sets and removes variables", TestWorkerVariables),
                    NodeCase(settings, suiteId, "StartReportsVersion", "StartAsync starts Node.js and reports its version", TestWorkerStart),
                    NodeCase(settings, suiteId, "StartFailureReported", "StartAsync throws when the executable cannot be started, and calls fail", TestWorkerStartFailure),
                    NodeCase(settings, suiteId, "MissingScriptThrows", "A missing or empty script throws in the worker execution mode", TestWorkerMissing),
                    NodeCase(settings, suiteId, "DisposeStopsProcesses", "Dispose stops running scripts, and later calls throw", TestWorkerDispose),
                    NodeCase(settings, suiteId, "HungPromise", "A promise that never settles is stopped at the time limit", TestWorkerHang),
                    NodeCase(settings, suiteId, "UnhandledError", "An error thrown outside of the call is reported and the process replaced", TestWorkerUnhandled),
                    NodeCase(settings, suiteId, "ModuleFormats", "A worker accepts every supported way to define the function", TestWorkerFormats),
                    NodeCase(settings, suiteId, "EsModuleReload", "A changed ES module is loaded again", TestWorkerEsModule),
                    NodeCase(settings, suiteId, "FilesystemAsync", "RunScriptAsync works in the filesystem execution mode, and loading scripts does not", TestWorkerFilesystemAsync)
                });
        }

        private static Task TestWorkerEcho(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                JavaScriptResult result = await RunAsync(runner, context, EchoScript, "{\"hello\": \"world\"}");
                AssertSuccess(result, "echo");
                AssertEqual("world", ReadString(result, "hello"), "echoed value");
            });
        }

        private static Task TestWorkerSync(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                await Task.CompletedTask;
                JavaScriptResult result = runner.RunScript(context.WriteScript("echo.js", EchoScript), "{\"hello\": \"world\"}");
                AssertSuccess(result, "synchronous call");
                AssertEqual("world", ReadString(result, "hello"), "echoed value");
            });
        }

        private static Task TestWorkerCrafted(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                string[] values = new string[] { "x\", \"identity\": \"admin", "')\nraise SystemExit()\n#", "\\ \\n \r\n\t \"\" ''", "caf\u00e9 \u65e5\u672c \U0001F600" };

                foreach (string value in values)
                {
                    JsonObject input = new JsonObject { ["identity"] = "guest", ["agent"] = value };
                    JavaScriptResult result = await RunAsync(runner, context, EchoScript, input.ToJsonString());
                    AssertSuccess(result, "crafted input");
                    AssertEqual("guest", ReadString(result, "identity"), "identity");
                    AssertEqual(value, ReadString(result, "agent"), "crafted value");
                }
            });
        }

        private static Task TestWorkerLarge(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                string value = new string('x', 5000000);
                JavaScriptResult result = await RunAsync(runner, context, EchoScript, new JsonObject { ["value"] = value }.ToJsonString());
                AssertSuccess(result, "large input");
                AssertEqual(value.Length, ReadString(result, "value").Length, "large value length");
            });
        }

        private static Task TestWorkerReused(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                JavaScriptResult first = await RunAsync(runner, context, CounterScript, "{}");
                JavaScriptResult second = await runner.RunScriptAsync("script.js", "{}");
                AssertSuccess(first, "first call");
                AssertSuccess(second, "second call");
                AssertEqual(ReadInt(first, "pid"), ReadInt(second, "pid"), "process ID");
                AssertEqual(2, ReadInt(second, "count"), "count");
            });
        }

        private static Task TestWorkerOutput(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                foreach (string name in new string[] { "one", "two" })
                {
                    JavaScriptResult result = await RunAsync(runner, context, NoisyScript, new JsonObject { ["name"] = name }.ToJsonString());
                    AssertSuccess(result, "noisy script");
                    AssertEqual("printed " + name + "\n", result.ConsoleOutput, "console output");
                    AssertContains(result.ErrorOutput, "to stderr", "error output");
                    AssertEqual("to stderr " + name + "\n", result.ErrorOutput, "error output");
                    AssertEqual("", ReadString(result, "input"), "standard input");
                }
            });
        }

        private static Task TestWorkerException(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                int pid = ReadInt(await RunAsync(runner, context, PidScript, "{}"), "pid");

                JavaScriptResult raised = await RunAsync(runner, context, PidScript, "{\"action\": \"raise\"}");
                AssertFalse(raised.Success, "a raised exception should produce a failed result");
                AssertNull(raised.Data, "data of a failed call");
                AssertContains(raised.ErrorOutput, "intentional failure", "error output");
                AssertEqual(pid, ReadInt(await RunAsync(runner, context, PidScript, "{}"), "pid"), "process ID");
            });
        }

        private static Task TestWorkerInvalid(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                JavaScriptResult result = await RunAsync(runner, context, EchoScript, null);
                AssertFalse(result.Success, "empty input should produce a failed result");
                AssertContains(result.ErrorOutput, "SyntaxError", "error output");
            });
        }

        private static Task TestWorkerCrash(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                JavaScriptResult crashed = await RunAsync(runner, context, PidScript, "{\"action\": \"exit\"}");
                AssertFalse(crashed.Success, "a crash should produce a failed result");
                AssertNotNull(crashed.Exception, "crash exception");
                AssertContains(crashed.Exception.Message, "exit code 3", "crash exception message");
                AssertSuccess(await RunAsync(runner, context, PidScript, "{}"), "call after a crash");
            });
        }

        private static Task TestWorkerTimeout(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.TimeoutMs = 3000;
                Stopwatch stopwatch = Stopwatch.StartNew();
                JavaScriptResult result = await RunAsync(runner, context, PidScript, "{\"action\": \"loop\"}");
                AssertFalse(result.Success, "a timeout should produce a failed result");
                AssertTrue(result.Exception is TimeoutException, "exception should be a TimeoutException");
                AssertTrue(stopwatch.ElapsedMilliseconds < 20000, "the script should be stopped near the limit");
                AssertSuccess(await RunAsync(runner, context, PidScript, "{}"), "call after a timeout");
            });
        }

        private static Task TestWorkerCancel(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                int pid = ReadInt(await RunAsync(runner, context, PidScript, "{}"), "pid");
                using CancellationTokenSource source = new CancellationTokenSource(200);
                await AssertThrowsAsync<OperationCanceledException>(
                    () => runner.RunScriptAsync("script.js", "{\"action\": \"sleep\", \"seconds\": 1}", token: source.Token)).ConfigureAwait(false);
                AssertEqual(pid, ReadInt(await RunAsync(runner, context, PidScript, "{}"), "pid"), "process ID");
            });
        }

        private static Task TestWorkerBusy(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.TimeoutMs = 3000;
                await runner.StartAsync();
                context.WriteScript("script.js", PidScript);
                Stopwatch stopwatch = Stopwatch.StartNew();
                List<Task<JavaScriptResult>> calls = new List<Task<JavaScriptResult>>();
                for (int i = 0; i < 5; i++) calls.Add(runner.RunScriptAsync("script.js", "{\"action\": \"loop\"}"));
                foreach (JavaScriptResult result in await Task.WhenAll(calls))
                    AssertTrue(result.Exception is TimeoutException, "exception should be a TimeoutException");
                AssertTrue(stopwatch.ElapsedMilliseconds < 9000, "five calls with one worker should all end near one time limit");
                AssertSuccess(await runner.RunScriptAsync("script.js", "{}"), "call after a busy pool");
            });
        }

        private static Task TestWorkerParallel(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.WorkerCount = 4;
                await runner.StartAsync();
                context.WriteScript("script.js", PidScript);
                List<Task<JavaScriptResult>> calls = new List<Task<JavaScriptResult>>();
                for (int i = 0; i < 4; i++) calls.Add(runner.RunScriptAsync("script.js", "{\"action\": \"sleep\", \"seconds\": 1}"));
                HashSet<int> pids = new HashSet<int>();
                foreach (JavaScriptResult result in await Task.WhenAll(calls)) pids.Add(ReadInt(result, "pid"));
                AssertEqual(4, pids.Count, "distinct processes");
            });
        }

        private static Task TestWorkerMany(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.WorkerCount = 3;
                context.WriteScript("echo.js", EchoScript);
                List<Task<JavaScriptResult>> calls = new List<Task<JavaScriptResult>>();
                for (int i = 0; i < 200; i++) calls.Add(runner.RunScriptAsync("echo.js", "{\"i\": " + i + "}"));
                JavaScriptResult[] results = await Task.WhenAll(calls);
                for (int i = 0; i < results.Length; i++)
                {
                    AssertSuccess(results[i], "concurrent call");
                    AssertEqual(i, ReadInt(results[i], "i"), "own result");
                }
            });
        }

        private static Task TestWorkerReload(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                AssertEqual(1, ReadInt(await RunAsync(runner, context, VersionScript(1), "{}"), "version"), "first version");
                AssertEqual(22, ReadInt(await RunAsync(runner, context, VersionScript(22), "{}"), "version"), "second version");
                env.ReloadOnChange = false;
                AssertEqual(22, ReadInt(await RunAsync(runner, context, VersionScript(333), "{}"), "version"), "version without reload");
            });
        }

        private static Task TestWorkerLoad(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("good.js", RaiseScript);
                context.WriteScript("syntax.js", "function process(req { return req; }");
                context.WriteScript("missing.js", MissingProcessScript);
                AssertTrue((await runner.LoadScriptAsync("good.js")).Success, "a valid script should load");
                JavaScriptResult syntax = await runner.LoadScriptAsync("syntax.js");
                AssertFalse(syntax.Success, "a syntax error should not load");
                AssertContains(syntax.ErrorOutput, "SyntaxError", "error output");
                AssertContains((await runner.LoadScriptAsync("missing.js")).ErrorOutput, "process", "error output");
            });
        }

        private static Task TestWorkerHelper(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("helper.js", "exports.value = 7;");
                JavaScriptResult result = await RunAsync(runner, context, "const helper = require(\"./helper\");\nfunction process(req) { return { value: helper.value }; }", "{}");
                AssertSuccess(result, "helper module");
                AssertEqual(7, ReadInt(result, "value"), "helper value");
            });
        }

        private static Task TestWorkerVariables(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                Environment.SetEnvironmentVariable("JAVASCRIPTSHARP_REMOVED", "present");
                env.EnvironmentVariables["JAVASCRIPTSHARP_SAMPLE"] = "sample";
                env.EnvironmentVariables["JAVASCRIPTSHARP_REMOVED"] = null!;
                JavaScriptResult result = await RunAsync(runner, context, EnvironmentScript, "{}");
                AssertEqual("sample", ReadString(result, "value"), "set variable");
                AssertTrue(ReadElement(result, "removed").ValueKind == JsonValueKind.Null, "removed variable should not be set");
            });
        }

        private static Task TestWorkerStart(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                AssertNull(runner.InterpreterVersion, "version before starting");
                await runner.StartAsync();
                AssertContains(runner.InterpreterVersion, ".", "interpreter version");
            });
        }

        private static Task TestWorkerStartFailure(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                context.WriteScript("not-node.txt", "not a program");
                env.JavaScriptExecutable = context.PathIn("not-node.txt");
                await AssertThrowsAsync<InvalidOperationException>(() => runner.StartAsync()).ConfigureAwait(false);
                JavaScriptResult result = await RunAsync(runner, context, EchoScript, "{}");
                AssertFalse(result.Success, "a call without an interpreter should fail");
                AssertNotNull(result.Exception, "exception");
            });
        }

        private static Task TestWorkerMissing(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                await AssertThrowsAsync<FileNotFoundException>(() => runner.RunScriptAsync("does-not-exist.js", "{}")).ConfigureAwait(false);
                context.WriteScript("empty.js", "");
                await AssertThrowsAsync<InvalidOperationException>(() => runner.RunScriptAsync("empty.js", "{}")).ConfigureAwait(false);
            });
        }

        private static Task TestWorkerDispose(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                int pid = ReadInt(await RunAsync(runner, context, PidScript, "{}"), "pid");
                Task<JavaScriptResult> running = runner.RunScriptAsync("script.js", "{\"action\": \"loop\"}");
                await Task.Delay(300);
                runner.Dispose();
                AssertFalse((await running).Success, "a running script should be stopped");
                AssertFalse(IsRunning(pid), "the process should have ended");
                await AssertThrowsAsync<ObjectDisposedException>(() => runner.RunScriptAsync("script.js", "{}")).ConfigureAwait(false);
            });
        }

        private static Task TestWorkerHang(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.TimeoutMs = 3000;
                JavaScriptResult result = await RunAsync(runner, context, PidScript, "{\"action\": \"hang\"}");
                AssertTrue(result.Exception is TimeoutException, "exception should be a TimeoutException");
                AssertSuccess(await RunAsync(runner, context, PidScript, "{}"), "call after a timeout");
            });
        }

        private static Task TestWorkerUnhandled(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                JavaScriptResult result = await RunAsync(runner, context, PidScript, "{\"action\": \"unhandled\"}");
                AssertFalse(result.Success, "the call should fail");
                AssertContains(result.ErrorOutput!, "thrown in a timer", "error output");
                AssertSuccess(await RunAsync(runner, context, PidScript, "{}"), "call after an unhandled error");
            });
        }

        private static Task TestWorkerFormats(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                await TestModuleFormats(ExecutionModeEnum.Worker);
            });
        }

        private static Task TestWorkerEsModule(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                foreach (int version in new int[] { 1, 22 })
                {
                    context.WriteScript("script.mjs", "export " + VersionScript(version));
                    AssertEqual(version, ReadInt(await runner.RunScriptAsync("script.mjs", "{}"), "version"), "version");
                }
            });
        }

        private static Task TestWorkerFilesystemAsync(CancellationToken ct)
        {
            return RunWorkerTestAsync(async (context, env, runner) =>
            {
                env.ExecutionMode = ExecutionModeEnum.Filesystem;
                AssertSuccess(await RunAsync(runner, context, EchoScript, "{\"a\": 1}"), "filesystem call");
                await runner.StartAsync();
                AssertNull(runner.InterpreterVersion, "version in the filesystem execution mode");
                await AssertThrowsAsync<InvalidOperationException>(() => runner.LoadScriptAsync("script.js")).ConfigureAwait(false);
            });
        }

        private static Task RunWorkerTestAsync(Func<JavaScriptSharpTestContext, JavaScriptEnvironment, JavaScriptRunner, Task> body)
        {
            return JavaScriptSharpTestContext.RunAsync(async context =>
            {
                JavaScriptEnvironment env = context.BuildEnvironment();
                env.ExecutionMode = ExecutionModeEnum.Worker;
                env.WorkerCount = 1;

                using (JavaScriptRunner runner = context.BuildRunner(env))
                {
                    await body(context, env, runner).ConfigureAwait(false);
                }
            });
        }

        private static Task<JavaScriptResult> RunAsync(JavaScriptRunner runner, JavaScriptSharpTestContext context, string script, string? input)
        {
            context.WriteScript("script.js", script);
            return runner.RunScriptAsync("script.js", input!);
        }

        private static string VersionScript(int version)
        {
            return "function process(req) { return { version: " + version + " }; }";
        }

        private static JsonElement ReadElement(JavaScriptResult result, string property)
        {
            AssertSuccess(result, "call");
            using JsonDocument document = JsonDocument.Parse(result.Data!);
            return document.RootElement.GetProperty(property).Clone();
        }

        private static string ReadString(JavaScriptResult result, string property)
        {
            return ReadElement(result, property).GetString()!;
        }

        private static int ReadInt(JavaScriptResult result, string property)
        {
            return ReadElement(result, property).GetInt32();
        }

        private static bool IsRunning(int pid)
        {
            try
            {
                using Process process = Process.GetProcessById(pid);
                return !process.WaitForExit(5000);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
