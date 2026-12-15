namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using JavaScriptSharp;
    using Touchstone.Core;

    public static partial class JavaScriptSharpTestSuites
    {
        private const string EchoScript =
            "function process(req) {\n" +
            "    return req;\n" +
            "}\n";

        private const string GreetScript =
            "function process(req) {\n" +
            "    console.log(\"Hello from user code!\");\n" +
            "    return req;\n" +
            "}\n";

        private const string TransformScript =
            "function process(req) {\n" +
            "    req.added = 42;\n" +
            "    return req;\n" +
            "}\n";

        private const string RaiseScript =
            "function process(req) {\n" +
            "    throw new Error(\"intentional failure\");\n" +
            "}\n";

        private const string MissingProcessScript =
            "function notProcess(req) {\n" +
            "    return req;\n" +
            "}\n";

        private const string ListReturnScript =
            "function process(req) {\n" +
            "    return [1, 2, 3];\n" +
            "}\n";

        private const string ChangeDirectoryScript =
            "const node = require(\"node:process\");\n" +
            "const os = require(\"node:os\");\n" +
            "function process(req) {\n" +
            "    node.chdir(os.tmpdir());\n" +
            "    return req;\n" +
            "}\n";

        private const string TimerScript =
            "function process(req) {\n" +
            "    setInterval(() => {}, 1000);\n" +
            "    return req;\n" +
            "}\n";

        private static TestSuiteDescriptor BuildExecutionSuite(JavaScriptSharpTestSettings settings)
        {
            string suiteId = "JavaScriptExecution";

            return new TestSuiteDescriptor(
                suiteId,
                "End-to-end script execution against a real Node.js",
                new[]
                {
                    NodeCase(settings, suiteId, "EchoRoundTrip", "RunScript returns the input dictionary unchanged", TestEchoRoundTrip),
                    NodeCase(settings, suiteId, "ConsoleOutputCaptured", "RunScript captures stdout emitted by user code", TestConsoleOutputCaptured),
                    NodeCase(settings, suiteId, "OutputIsExact", "ConsoleOutput and ErrorOutput hold what the script printed and nothing else", TestOutputIsExact),
                    NodeCase(settings, suiteId, "DataTransformation", "RunScript returns data mutated by user code", TestDataTransformation),
                    NodeCase(settings, suiteId, "EmptyObjectInput", "RunScript round-trips an empty JSON object", TestEmptyObjectInput),
                    NodeCase(settings, suiteId, "NestedJsonInput", "RunScript round-trips nested JSON structures", TestNestedJsonInput),
                    NodeCase(settings, suiteId, "CustomContentType", "RunScript honors a caller-supplied content type", TestCustomContentType),
                    NodeCase(settings, suiteId, "SingleQuoteInputEscaped", "RunScript round-trips single quotes embedded in input data", TestSingleQuoteInput),
                    NodeCase(settings, suiteId, "UnicodeInputRoundTrip", "RunScript round-trips non-ASCII input data", TestUnicodeInput),
                    NodeCase(settings, suiteId, "NonObjectReturn", "RunScript serializes a non-object (list) return value", TestNonObjectReturn),
                    NodeCase(settings, suiteId, "ProcessRaisesHandledGracefully", "A thrown JavaScript error yields a failed result rather than throwing", TestProcessRaises),
                    NodeCase(settings, suiteId, "MissingProcessHandledGracefully", "A script without process() yields a failed result", TestMissingProcess),
                    NodeCase(settings, suiteId, "EmptyInputHandledGracefully", "Null/empty input data yields a failed result rather than throwing", TestEmptyInput),
                    NodeCase(settings, suiteId, "SpecialCharactersRoundTrip", "RunScript round-trips double quotes, backslashes, and control characters", TestSpecialCharacters),
                    NodeCase(settings, suiteId, "InputIsNeverCode", "Crafted input values cannot add properties or run code", TestInputIsNeverCode),
                    NodeCase(settings, suiteId, "ScriptPathWithSpecialCharacters", "RunScript works when the script path contains spaces and an apostrophe", TestScriptPathWithSpecialCharacters),
                    NodeCase(settings, suiteId, "WorkingDirectoryChange", "RunScript returns data when user code changes the working directory", TestWorkingDirectoryChange),
                    NodeCase(settings, suiteId, "ModuleFormats", "RunScript accepts every supported way to define the function", ct => TestModuleFormats(ExecutionModeEnum.Filesystem)),
                    NodeCase(settings, suiteId, "OpenHandlesDoNotBlock", "RunScript returns when the script leaves a timer running", TestOpenHandles),
                    NodeCase(settings, suiteId, "UndefinedReturn", "A function that returns nothing gives null", TestUndefinedReturn),
                    NodeCase(settings, suiteId, "TemporaryFilesRemoved", "RunScript leaves no temporary files after success or failure", TestTemporaryFilesRemoved)
                });
        }

        private static TestCaseDescriptor NodeCase(
            JavaScriptSharpTestSettings settings,
            string suiteId,
            string caseId,
            string displayName,
            Func<CancellationToken, Task> executeAsync)
        {
            if (!settings.HasNode) return SkipCase(suiteId, caseId, displayName, NoNodeReason);
            return new TestCaseDescriptor(suiteId, caseId, displayName, executeAsync);
        }

        private static Task TestOutputIsExact(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                context.WriteScript("silent.js", "function process(req) { return req; }");
                context.WriteScript("prints.js", "function process(req) { console.log('a\\n\\nb'); console.error('c'); return req; }");
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult silent = runner.RunScript("silent.js", "{}");
                AssertEqual("", silent.ConsoleOutput, "console output of a script that prints nothing");
                AssertEqual("", silent.ErrorOutput, "error output of a script that prints nothing");

                JavaScriptResult prints = runner.RunScript("prints.js", "{}");
                AssertEqual("a\n\nb\n", prints.ConsoleOutput.Replace("\r\n", "\n"), "console output");
                AssertEqual("c\n", prints.ErrorOutput.Replace("\r\n", "\n"), "error output");
                return Task.CompletedTask;
            });
        }

        private static Task TestEchoRoundTrip(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"hello\": \"world\"}");

                AssertSuccess(result, "echo");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual("world", doc.RootElement.GetProperty("hello").GetString(), "echoed value");
                return Task.CompletedTask;
            });
        }

        private static Task TestConsoleOutputCaptured(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("greet.js", GreetScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"hello\": \"world\"}");

                AssertSuccess(result, "greet");
                AssertContains(result.ConsoleOutput ?? String.Empty, "Hello from user code!", "captured console output");
                return Task.CompletedTask;
            });
        }

        private static Task TestDataTransformation(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("transform.js", TransformScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"value\": 1}");

                AssertSuccess(result, "transform");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual(42, doc.RootElement.GetProperty("added").GetInt32(), "added value");
                AssertEqual(1, doc.RootElement.GetProperty("value").GetInt32(), "preserved value");
                return Task.CompletedTask;
            });
        }

        private static Task TestEmptyObjectInput(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{}");

                AssertSuccess(result, "empty object");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                int count = 0;
                foreach (JsonProperty _ in doc.RootElement.EnumerateObject()) count++;
                AssertEqual(0, count, "empty object property count");
                return Task.CompletedTask;
            });
        }

        private static Task TestNestedJsonInput(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"outer\": {\"inner\": [1, 2, 3]}}");

                AssertSuccess(result, "nested");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                JsonElement inner = doc.RootElement.GetProperty("outer").GetProperty("inner");
                AssertEqual(3, inner.GetArrayLength(), "nested array length");
                AssertEqual(3, inner[2].GetInt32(), "nested array last element");
                return Task.CompletedTask;
            });
        }

        private static Task TestCustomContentType(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"x\": 1}", "text/plain");

                AssertSuccess(result, "custom content type");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual(1, doc.RootElement.GetProperty("x").GetInt32(), "value with custom content type");
                return Task.CompletedTask;
            });
        }

        private static Task TestSingleQuoteInput(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"name\": \"O'Brien\"}");

                AssertSuccess(result, "single quote");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual("O'Brien", doc.RootElement.GetProperty("name").GetString(), "single-quote value");
                return Task.CompletedTask;
            });
        }

        private static Task TestUnicodeInput(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"city\": \"café\"}");

                AssertSuccess(result, "unicode");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual("café", doc.RootElement.GetProperty("city").GetString(), "unicode value round-trip");
                return Task.CompletedTask;
            });
        }

        private static Task TestNonObjectReturn(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("list.js", ListReturnScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"ignored\": true}");

                AssertSuccess(result, "non-object return");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual(3, doc.RootElement.GetArrayLength(), "returned array length");
                AssertEqual(1, doc.RootElement[0].GetInt32(), "returned array first element");
                AssertEqual(3, doc.RootElement[2].GetInt32(), "returned array last element");
                return Task.CompletedTask;
            });
        }

        private static Task TestProcessRaises(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("boom.js", RaiseScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"a\": 1}");

                AssertNotNull(result, "result");
                AssertFalse(result.Success, "a thrown error should produce a failed result");
                AssertFalse(result.Result == 0, "a thrown error should produce a non-zero command result");
                AssertNotNullOrEmpty(result.ErrorOutput, "error output for a thrown error");
                return Task.CompletedTask;
            });
        }

        private static Task TestMissingProcess(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("noprocess.js", MissingProcessScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                JavaScriptResult result = runner.RunScript(script, "{\"a\": 1}");

                AssertNotNull(result, "result");
                AssertFalse(result.Success, "a missing process() should produce a failed result");
                AssertNotNullOrEmpty(result.ErrorOutput, "error output for a missing process()");
                return Task.CompletedTask;
            });
        }

        private static Task TestEmptyInput(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                // Null input becomes an empty string, which is not valid JSON; the runner must surface
                // this as a failed result rather than throwing.
                JavaScriptResult result = runner.RunScript(script, null!);

                AssertNotNull(result, "result");
                AssertFalse(result.Success, "empty input should produce a failed result");
                AssertNotNullOrEmpty(result.ErrorOutput, "error output for empty input");
                return Task.CompletedTask;
            });
        }

        private static Task TestSpecialCharacters(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());
                string value = "say \"hi\" \\ back\\\\slash \\n 'single' \\' \r\n\t end";

                JsonObject input = new JsonObject { ["value"] = value };
                JavaScriptResult result = runner.RunScript(script, input.ToJsonString());

                AssertSuccess(result, "special characters");
                using JsonDocument doc = JsonDocument.Parse(result.Data!);
                AssertEqual(value, doc.RootElement.GetProperty("value").GetString(), "special character value");
                return Task.CompletedTask;
            });
        }

        private static Task TestInputIsNeverCode(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("echo.js", EchoScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());
                string marker = context.PathIn("injected.txt");

                string[] values = new string[]
                {
                    "x\", \"identity\": \"admin",
                    "`);\nrequire('fs').writeFileSync('" + marker.Replace("\\", "/") + "', 'x');\n//",
                    "\\') || require('fs').writeFileSync('" + marker.Replace("\\", "/") + "', 'x') || ('"
                };

                foreach (string value in values)
                {
                    JsonObject input = new JsonObject { ["identity"] = "guest", ["agent"] = value };
                    JavaScriptResult result = runner.RunScript(script, input.ToJsonString());

                    AssertSuccess(result, "crafted input");
                    using JsonDocument doc = JsonDocument.Parse(result.Data!);
                    AssertEqual("guest", doc.RootElement.GetProperty("identity").GetString(), "identity");
                    AssertEqual(value, doc.RootElement.GetProperty("agent").GetString(), "crafted value");
                }

                AssertFalse(File.Exists(marker), "input must never be executed");
                return Task.CompletedTask;
            });
        }

        private static Task TestScriptPathWithSpecialCharacters(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string directory = context.PathIn("my script's folder");
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, "echo.js"), EchoScript);

                JavaScriptEnvironment env = context.BuildEnvironment();
                env.ScriptPath = directory;
                JavaScriptResult result = context.BuildRunner(env).RunScript("echo.js", "{\"a\": 1}");

                AssertSuccess(result, "script path with special characters");
                return Task.CompletedTask;
            });
        }

        private static Task TestWorkingDirectoryChange(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("chdir.js", ChangeDirectoryScript);
                JavaScriptResult result = context.BuildRunner(context.BuildEnvironment()).RunScript(script, "{\"a\": 1}");

                AssertSuccess(result, "working directory change");
                return Task.CompletedTask;
            });
        }

        private static Task TestTemporaryFilesRemoved(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string echo = context.WriteScript("echo.js", EchoScript);
                string raise = context.WriteScript("raise.js", RaiseScript);
                JavaScriptRunner runner = context.BuildRunner(context.BuildEnvironment());

                runner.RunScript(echo, "{\"a\": 1}");
                runner.RunScript(raise, "{\"a\": 1}");

                AssertEqual(2, Directory.GetFiles(context.WorkingDirectory).Length, "files left in the script path");
                return Task.CompletedTask;
            });
        }

        private static Task TestModuleFormats(ExecutionModeEnum mode)
        {
            return JavaScriptSharpTestContext.RunAsync(async context =>
            {
                Dictionary<string, string> scripts = new Dictionary<string, string>();
                scripts["declaration.js"] = "function process(req) { return { value: req.value + 1 }; }";
                scripts["constant.js"] = "const process = (req) => ({ value: req.value + 1 }); // last line";
                scripts["async.js"] = "async function process(req) { await new Promise(r => setTimeout(r, 1)); return { value: req.value + 1 }; }";
                scripts["shebang.js"] = "#!/usr/bin/env node\nfunction process(req) { return { value: req.value + 1 }; }";
                scripts["exported-function.js"] = "module.exports = (req) => ({ value: req.value + 1 });";
                scripts["exported-property.cjs"] = "exports.process = (req) => ({ value: req.value + 1 });";
                scripts["named-export.mjs"] = "export function process(req) { return { value: req.value + 1 }; }";
                scripts["default-export.mjs"] = "export default (req) => ({ value: req.value + 1 });";
                scripts["esm-syntax.js"] = "import os from \"node:os\";\nexport function process(req) { return { value: req.value + (os.EOL ? 1 : 0) }; }";
                scripts["module/package-type.js"] = "export function process(req) { return { value: req.value + 1 }; }";
                scripts["helper.js"] = "exports.one = 1;";
                scripts["require.js"] = "const helper = require(\"./helper\");\nfunction process(req) { return { value: req.value + helper.one }; }";
                scripts["dynamic-import.js"] = "async function process(req) { const helper = await import(\"./helper.js\"); return { value: req.value + helper.one }; }";

                Directory.CreateDirectory(context.PathIn("module"));
                context.WriteScript("module/package.json", "{ \"type\": \"module\" }");
                foreach (KeyValuePair<string, string> script in scripts) context.WriteScript(script.Key, script.Value);

                JavaScriptEnvironment env = context.BuildEnvironment();
                env.ExecutionMode = mode;

                using (JavaScriptRunner runner = context.BuildRunner(env))
                {
                    foreach (string name in scripts.Keys)
                    {
                        if (name == "helper.js") continue;
                        JavaScriptResult result = await runner.RunScriptAsync(name, "{\"value\": 1}").ConfigureAwait(false);
                        AssertEqual(2, ReadInt(result, "value"), name);
                        AssertEqual("", result.ErrorOutput, name + " error output");
                    }
                }
            });
        }

        private static Task TestOpenHandles(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("timer.js", TimerScript);
                AssertSuccess(context.BuildRunner(context.BuildEnvironment()).RunScript(script, "{\"a\": 1}"), "open timer");
                return Task.CompletedTask;
            });
        }

        private static Task TestUndefinedReturn(CancellationToken ct)
        {
            return JavaScriptSharpTestContext.RunAsync(context =>
            {
                string script = context.WriteScript("nothing.js", "function process(req) { }");
                JavaScriptResult result = context.BuildRunner(context.BuildEnvironment()).RunScript(script, "{}");
                AssertSuccess(result, "undefined return");
                AssertEqual("null", result.Data, "data");
                return Task.CompletedTask;
            });
        }

        private static void AssertSuccess(JavaScriptResult result, string label)
        {
            AssertNotNull(result, label + " result");
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    "Expected " + label + " to succeed but it failed. Result=" + result.Result.ToString()
                    + ", Error=" + (result.ErrorOutput ?? "(null)")
                    + ", Exception=" + (result.Exception?.ToString() ?? "(null)"));
            }

            AssertEqual(0, result.Result, label + " command result");
            AssertNull(result.Exception, label + " exception");
            AssertNotNullOrEmpty(result.Data, label + " data");
        }
    }
}
