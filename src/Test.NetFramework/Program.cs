namespace Test.NetFramework
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using JavaScriptSharp;

    /// <summary>
    /// Checks on .NET Framework, which uses the .NET Standard 2.0 build of the library.  The shared suites need .NET 8, so this
    /// covers what differs on .NET Framework: starting processes, the pipe, time limits, and stopping what a script started.
    /// </summary>
    public static class Program
    {
        private static int _Failed = 0;

        /// <summary>
        /// Main.
        /// </summary>
        /// <returns>The number of failed checks.</returns>
        public static async Task<int> Main()
        {
            string directory = Path.Combine(Path.GetTempPath(), "javascriptsharp " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                File.WriteAllText(Path.Combine(directory, "echo.js"), "function process(req) { console.log('printed'); return req; }");
                File.WriteAllText(Path.Combine(directory, "throw.js"), "function process(req) { throw new Error('on purpose'); }");
                File.WriteAllText(Path.Combine(directory, "hang.js"),
                    "const { spawn } = require('node:child_process');\n"
                    + "function process(req) { const c = spawn(require('node:process').execPath, ['-e', 'setInterval(() => {}, 1000)']); require('node:fs').writeFileSync(req.file, String(c.pid)); while (true) { } }");

                const string input = "{\"text\":\"café \\\" \\\\ 日\"}";

                foreach (ExecutionModeEnum mode in new[] { ExecutionModeEnum.Filesystem, ExecutionModeEnum.Worker })
                {
                    using (JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment { ScriptPath = directory, ExecutionMode = mode, TimeoutMs = 20000, WorkerCount = 2 }))
                    {
                        JavaScriptResult echo = await runner.RunScriptAsync("echo.js", input);
                        Check(mode + ": returns its input", echo.Success && echo.Data == input, echo.Data + echo.ErrorOutput);
                        Check(mode + ": console output", echo.ConsoleOutput.Contains("printed"), echo.ConsoleOutput);

                        JavaScriptResult error = await runner.RunScriptAsync("throw.js", "{}");
                        Check(mode + ": reports an error", !error.Success && error.ErrorOutput.Contains("on purpose"), error.ErrorOutput);
                    }
                }

                using (JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment { ScriptPath = directory, ExecutionMode = ExecutionModeEnum.Worker, WorkerCount = 4 }))
                {
                    JavaScriptResult[] results = await Task.WhenAll(Enumerable.Range(0, 200).Select(i => runner.RunScriptAsync("echo.js", "{\"n\":" + i + "}")));
                    Check("Worker: 200 concurrent calls", results.Select((r, i) => r.Data == "{\"n\":" + i + "}").All(x => x), "mixed results");
                }

                string pidFile = Path.Combine(directory, "pid");
                using (JavaScriptRunner runner = new JavaScriptRunner(new JavaScriptEnvironment { ScriptPath = directory, ExecutionMode = ExecutionModeEnum.Worker, WorkerCount = 1, TimeoutMs = 3000 }))
                {
                    JavaScriptResult hang = await runner.RunScriptAsync("hang.js", "{\"file\":\"" + pidFile.Replace("\\", "\\\\") + "\"}");
                    Check("Worker: time limit", hang.Exception is TimeoutException, hang.ErrorOutput);
                    Check("Worker: stops what the script started", await EndedAsync(Int32.Parse(File.ReadAllText(pidFile))), "still running");
                    Check("Worker: works after a time limit", (await runner.RunScriptAsync("echo.js", "1")).Data == "1", "no result");
                }
            }
            finally
            {
                try { Directory.Delete(directory, true); } catch (IOException) { }
            }

            Console.WriteLine(_Failed == 0 ? "All checks passed." : _Failed + " failed.");
            return _Failed;
        }

        private static async Task<bool> EndedAsync(int processId)
        {
            for (int i = 0; i < 50; i++)
            {
                try
                {
                    using (Process process = Process.GetProcessById(processId))
                        if (process.HasExited) return true;
                }
                catch (ArgumentException)
                {
                    return true;
                }

                await Task.Delay(100);
            }

            return false;
        }

        private static void Check(string name, bool passed, string details)
        {
            Console.WriteLine((passed ? "PASS  " : "FAIL  ") + name + (passed ? "" : ": " + details));
            if (!passed) _Failed++;
        }
    }
}
