namespace Test
{
    using System;
    using GetSomeInput;
    using JavaScriptSharp;

    /// <summary>
    /// Program.
    /// </summary>
    public class Program
    {
        #region Public-Members

        #endregion

        #region Private-Members

        private static bool _RunForever = true;
        private static string? _JavaScriptExecutable = JavaScriptEnvironment.FindJavaScriptExecutable();
        private static bool _QuietPackageInstallation = false;
        private static bool _LogShellCommands = true;
        private static bool _LogConsoleOutput = true;
        private static bool _LogErrorOutput = true;

        #endregion

        #region Entrypoint

        /// <summary>
        /// Main.
        /// </summary>
        /// <param name="args"></param>
        public static void Main(string[] args)
        {
            Welcome();

            while (_RunForever)
            {
                string userInput = Inputty.GetString("Command [?/help]:", null, false);

                switch (userInput)
                {
                    case "?":
                        Menu();
                        break;
                    case "q":
                        _RunForever = false;
                        break;
                    case "c":
                    case "cls":
                        Console.Clear();
                        break;
                    case "sample1":
                        RunSample1();
                        break;
                    case "sample2":
                        RunSample2();
                        break;
                }
            }
        }

        #endregion

        #region Public-Methods

        #endregion

        #region Private-Methods

        private static void Welcome()
        {
            Console.WriteLine("");
            Console.WriteLine("JavaScriptSharp Test Console");
            Console.WriteLine("");
            Console.WriteLine("Set the variable '_JavaScriptExecutable' to use another Node.js");
            Console.WriteLine("");
            Console.WriteLine("Currently using:");
            Console.WriteLine("| Node.js : " + _JavaScriptExecutable);
            Console.WriteLine("");
        }

        private static void Menu()
        {
            Console.WriteLine("");
            Console.WriteLine("Available commands:");
            Console.WriteLine("  ?              Help, this menu");
            Console.WriteLine("  q              Exit the application");
            Console.WriteLine("  cls            Clear the console");
            Console.WriteLine("  sample1        Execute the sample1 application");
            Console.WriteLine("  sample2        Execute the sample2 application");
            Console.WriteLine("");
        }

        private static void EnumerateResult(JavaScriptResult result)
        {
            Console.WriteLine("");
            Console.WriteLine("Result");
            if (result == null)
            {
                Console.WriteLine("(null)");
            }
            else
            {
                Console.WriteLine("| GUID            : " + result.GUID.ToString());
                Console.WriteLine("| Success         : " + result.Success);
                Console.WriteLine("| Command result : " + result.Result);
                Console.WriteLine("| Console output  : " + result.ConsoleOutput);
                Console.WriteLine("| Error output    : " + result.ErrorOutput);
                Console.WriteLine("| Data            : " + result.Data);
                Console.WriteLine("| Exception       : " + (result.Exception != null ? Environment.NewLine + result.Exception.ToString() : "(null)"));
            }

            Console.WriteLine("");
            return;
        }

        private static void Log(Severity sev, string msg)
        {
            Console.WriteLine(msg);
        }

        private static void RunSample1()
        {
            // no packages

            string data = Inputty.GetString("Data:", "{ \"hello\": \"world\" }", false);

            JavaScriptEnvironment env = new JavaScriptEnvironment();
            if (_JavaScriptExecutable != null) env.JavaScriptExecutable = _JavaScriptExecutable;
            env.ScriptPath = "./Sample1/";
            env.ExecutionMode = ExecutionModeEnum.Filesystem;
            env.QuietPackageInstallation = _QuietPackageInstallation;

            JavaScriptRunner runner = new JavaScriptRunner(env);
            runner.Logging.LogShellCommands = _LogShellCommands;
            runner.Logging.LogConsoleOutput = _LogConsoleOutput;
            runner.Logging.LogErrorOutput = _LogErrorOutput;
            // runner.Logging.Logger = Log;

            JavaScriptResult result = runner.RunScript("script.js", data);
            EnumerateResult(result);
        }

        private static void RunSample2()
        {
            // packages

            string data = Inputty.GetString("Data:", "{ \"hello\": \"world\" }", false);

            JavaScriptEnvironment env = new JavaScriptEnvironment();
            if (_JavaScriptExecutable != null) env.JavaScriptExecutable = _JavaScriptExecutable;
            env.PackageFile = "./Sample2/package.json";
            env.ScriptPath = "./Sample2/";
            env.ExecutionMode = ExecutionModeEnum.Filesystem;
            env.QuietPackageInstallation = _QuietPackageInstallation;

            JavaScriptRunner runner = new JavaScriptRunner(env);
            runner.Logging.LogShellCommands = _LogShellCommands;
            runner.Logging.LogConsoleOutput = _LogConsoleOutput;
            runner.Logging.LogErrorOutput = _LogErrorOutput;
            // runner.Logging.Logger = Log;

            JavaScriptResult result = runner.RunScript("script.js", data);
            EnumerateResult(result);
        }

        #endregion
    }
}
