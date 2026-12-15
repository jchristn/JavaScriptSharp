<img src="https://raw.githubusercontent.com/jchristn/JavaScriptSharp/main/assets/logo.png" width="192" height="192" />

# JavaScriptSharp

JavaScriptSharp is a simple library for invoking JavaScript code from C# and retrieving its return value.

Scripts run in [Node.js](https://nodejs.org), so they can use its built-in modules and npm packages.  If you want to evaluate JavaScript expressions inside of your process, without Node.js, use an engine for .NET such as [Jint](https://github.com/sebastienros/jint) instead.

JavaScriptSharp is the counterpart of [PythonSharp](https://github.com/jchristn/PythonSharp), and works the same way.

[![NuGet Version](https://img.shields.io/nuget/v/JavaScriptSharp.svg?style=flat)](https://www.nuget.org/packages/JavaScriptSharp/) [![NuGet](https://img.shields.io/nuget/dt/JavaScriptSharp.svg)](https://www.nuget.org/packages/JavaScriptSharp) 

## Help, Feedback, Contribute

If you have any issues or feedback, please file an issue here in Github. We'd love to have you help by contributing code for new features, optimization to the existing codebase, ideas for future releases, or fixes!

## Requirements

- .NET 8 or later, .NET Framework 4.8, or another platform that supports .NET Standard 2.0 or 2.1
- Node.js 20 or later
- npm, only if JavaScriptSharp should install packages for your scripts

## Example Project

Refer to the ```Test``` project for exercising the library.  This example uses the default execution mode; see [Execution Modes](#execution-modes) for running many calls quickly.

`./myscripts/script.js`:
```javascript
function process(req) {
    console.log("Hello from user code!");
    return req;
}
```

```csharp
using JavaScriptSharp;

// Create the environment object.
JavaScriptEnvironment env = new JavaScriptEnvironment();

// Set the Node.js executable, or skip to use the first node found in PATH.
env.JavaScriptExecutable = "C:\\Program Files\\nodejs\\node.exe";

// Define path to the directory containing your script.
env.ScriptPath = "./myscripts/";

// Specify the package.json file, or skip.  If its packages are not installed, JavaScriptSharp will install them.
env.PackageFile = "./myscripts/package.json";

// Create the script runner.
JavaScriptRunner runner = new JavaScriptRunner(env);
JavaScriptResult result = runner.RunScript("script.js", "{ \"hello\": \"world\" }");
// {
//   "GUID": "[GUID]",                            // Unique identifier for the execution
//   "Success": true,                             // Success or failure
//   "Result": 0,                                 // Result of the shell command to run the script
//   "ConsoleOutput": "[Console messages here]",  // Console output encountered during execution
//   "ErrorOutput": "[Error messages here]",      // Error output encountered during execution
//   "Data": "{ \"hello\": \"world\" }",          // Data returned from the script
//   "Exception": null                            // Exception, if any
// }
```

## User Script Requirements

A script provides one function.  Its input `req` is the JSON you passed to `runner.RunScript`, already parsed, and its return value is converted to JSON.  The function can be `async`.

Any of these work:

| In a CommonJS script (`.js`, `.cjs`) | In an ES module (`.mjs`, or `.js` that uses `import` or `export`) |
|---|---|
| `function process(req) { ... }` | `export function process(req) { ... }` |
| `module.exports = (req) => { ... }` | `export default (req) => { ... }` |
| `exports.process = (req) => { ... }` | |

- In an ES module the function has to be exported
- Node.js has a global object that is also named `process`.  A script that defines `function process` hides it, so get what you need from the module instead: `const { env } = require("node:process");`
- If the function throws, or its promise rejects, `Success` is `false`, `Result` is not zero, and `ErrorOutput` holds the error and its stack
- A function that returns nothing gives `null`

## Execution Modes

| `ExecutionMode` | What happens on each call | Use it for |
|---|---|---|
| `Filesystem` (default) | A shell and a Node.js process start, run the script, and end | Occasional calls, and scripts that should start fresh each time |
| `Worker` | A Node.js process that is already running runs the script | Many calls, concurrent calls, and calls that need a time limit |

On an Apple silicon Mac, a script that returns its input took 36 ms per call in `Filesystem` mode and 0.03 ms in `Worker` mode.  With 32 callers at once, the totals were about 90 and 74,000 calls per second.

### Worker mode

Keep one `JavaScriptRunner`, use it from any number of threads, and dispose it when you are done.

```csharp
using JavaScriptSharp;

JavaScriptEnvironment env = new JavaScriptEnvironment();
env.ScriptPath = "./myscripts/";
env.ExecutionMode = ExecutionModeEnum.Worker;
env.WorkerCount = 4;       // Node.js processes to keep running, and so the number of scripts that can run at once
env.TimeoutMs = 5000;      // limit for each call, including the wait for a free worker

using (JavaScriptRunner runner = new JavaScriptRunner(env))
{
    await runner.StartAsync();                                             // optional: start Node.js now, not on the first call

    JavaScriptResult check = await runner.LoadScriptAsync("script.js");    // optional: find errors before the first call
    if (!check.Success) Console.WriteLine(check.ErrorOutput);

    JavaScriptResult result = await runner.RunScriptAsync("script.js", "{ \"hello\": \"world\" }");
    Console.WriteLine(result.Data);
}
```

The differences from `Filesystem` mode:

- A script is loaded once per worker and stays loaded.  Module-level variables keep their values between calls, but each worker has its own
- A worker runs one call at a time, also when the function is `async`.  Raise `WorkerCount` for scripts that wait for something
- A script is loaded again when its file changes, unless `ReloadOnChange` is `false`.  Modules it uses are not checked
- An error fails the call and keeps the process.  A script that calls `exit`, throws outside of the call (in a timer, for example), or runs past `TimeoutMs` fails the call and gets a new process for the next one.  `Exception` is a `TimeoutException` when the limit was reached
- `ConsoleOutput` and `ErrorOutput` hold up to 1 MB each of what the script printed during the call
- Canceling the token passed to `RunScriptAsync` stops the wait, not the script
- `EnvironmentVariables` sets variables for Node.js, or removes them with a null value

The other settings are read when the workers start.  To change them, dispose the runner and create another.

Scripts run with the permissions of your application.  A worker is a separate process, not a sandbox: run only scripts you trust.

## npm Packages

Set `PackageFile` to a `package.json` in the directory of your script, or in a directory above it.  If there is no `node_modules` directory next to it, the first call installs the packages: with `npm ci` if there is a `package-lock.json`, and with `npm install` otherwise.  Development dependencies are left out.  To install changed packages, delete `node_modules` or run npm yourself.

If the packages are already installed, for example as part of your build, you do not need `PackageFile`.

The npm next to the Node.js executable is used.  Set `NpmCommand` to use another one.

## How Does it Work?

In `Filesystem` mode, JavaScriptSharp uses the [Shelli](https://github.com/jchristn/Shelli) library to invoke shell commands.  Each call is assigned a `Guid` that names three temporary files in the script path:
- `[Guid].cjs`, a wrapper that loads your script and calls its function
- `[Guid].req`, the input data exactly as you passed it to `RunScript`
- `[Guid].resp`, the JSON your function returned

All three are deleted when the call finishes, whether or not the script succeeded.  Your application needs permission to write to the script path.

In `Worker` mode there is no shell and there are no temporary files: input and output travel over a named pipe that only the current user can open.

In both modes input is data and never becomes part of a script or a command, so it is safe to pass values you do not control.

## Error Handling

An error in a script never throws in your application.  It is reported in the `JavaScriptResult`, so check `Success` after each call.  A problem with the setup, such as a missing interpreter or script file, throws.

```csharp
try
{
    JavaScriptResult result = await runner.RunScriptAsync("script.js", json, token: token);

    if (result.Success) Console.WriteLine(result.Data);
    else if (result.Exception is TimeoutException) Console.WriteLine("Too slow: " + result.Exception.Message);
    else Console.WriteLine("Failed: " + result.ErrorOutput);
}
catch (OperationCanceledException)
{
    // The token was canceled.
}
catch (Exception e) when (e is FileNotFoundException || e is InvalidOperationException)
{
    // The setup is wrong: the script file, Node.js, or the packages.
    Console.WriteLine("Setup: " + e.Message);
}
```

### Errors in a script

These give a result with `Success` `false`, `Data` `null` or empty, and `Exception` `null`, in both execution modes.

| The script | `Result` | `ErrorOutput` |
|---|---|---|
| Throws an error, also while it is loaded, or returns a promise that is rejected | 1 | Error and stack trace |
| Has a syntax error | 1 | `SyntaxError`, with file and line |
| Has no function named `process` | 1 | `Error: the script does not define a function named 'process'` |
| Requires or imports a module that cannot be found | 1 | `Error: Cannot find module 'x'`, or `Cannot find package 'x'` for an `import` |
| Returns a value that cannot be converted to JSON | 1 | `TypeError`, for example for a circular structure |
| Gets input that is not valid JSON, or no input | 1 | `SyntaxError`.  Your script does not run |

- An error that nothing catches, such as one thrown in a timer, ends the process and fails the call
- Text in `ErrorOutput` alone is not a failure: what a successful script writes to standard error is there, too
- A script that returns nothing succeeds, with `null` as text in `Data`

### A process that ends, and time limits

| What happens | `Filesystem` mode | `Worker` mode |
|---|---|---|
| The script ends the process, for example with `process.exit()`, or it crashes | `Success` is `false`, and `Result` is the exit code.  With exit code 0, `Result` is -1 and `Exception` is an `InvalidOperationException`, because the script returned no value | `Success` is `false`, `Result` is -1, and `Exception` is an `InvalidOperationException` with the exit code |
| The script runs longer than `TimeoutMs`, 30 seconds by default | No limit: `TimeoutMs` has no effect | The process is stopped.  `Success` is `false`, `Result` is -1, and `Exception` is a `TimeoutException` |
| No worker is free within `TimeoutMs` | Does not apply | The same, with the message `No worker became available within ...` |

In `Worker` mode, a process that ended or was stopped is replaced, and later calls work again.  A call that finishes just as its time limit is reached keeps its result.  Nothing is retried: call again if it is safe to run the script twice.

### Errors in the setup

These throw from the call, or from the property you set.

| Problem | What happens |
|---|---|
| No `node` in PATH, and `JavaScriptExecutable` not set | `InvalidOperationException` |
| `JavaScriptExecutable` is set to a file that does not exist | `FileNotFoundException`, when you set it |
| `JavaScriptExecutable` exists but cannot be started | `InvalidOperationException` |
| `PackageFile` does not exist | `FileNotFoundException` |
| npm cannot install the packages | `InvalidOperationException`, with npm's exit code and output |
| The script file does not exist | `FileNotFoundException` |
| The script file is empty | `InvalidOperationException` |
| The name of the script is null or empty | `ArgumentNullException` |
| The `CancellationToken` is canceled | `OperationCanceledException`.  The script is not stopped |
| The runner was disposed | `ObjectDisposedException` |

Each call tries the installation again until it succeeds.  Call `InitializePackages()` at startup to find out before the first call.

In `Worker` mode, call `StartAsync` and then `LoadScriptAsync` for each script when your application starts, to find most of these problems before the first real call.  `LoadScriptAsync` reports errors in a script the same way as a call, without running `process`.

## Testing

JavaScriptSharp uses [Touchstone](https://www.nuget.org/packages/Touchstone.Core) to define its test cases once and execute them through multiple runners.  The test projects live under `src`:

- **Test.Shared**: the single source of truth.  All test suites (`JavaScriptSharpTestSuites`) are defined here as runner-agnostic Touchstone descriptors
- **Test.Automated**: a console host that executes the shared suites through the Touchstone CLI runner
- **Test.Aot**: the same console host, published as a native AOT binary
- **Test.Xunit** and **Test.Nunit**: execute the shared suites via `dotnet test`
- **Test.NetFramework**: a short list of checks on .NET Framework 4.8, for Windows

```
dotnet run --project src/Test.Automated -f net10.0
dotnet run --project src/Test.Automated -f net10.0 -- --help
dotnet run --project src/Test.Automated -f net10.0 -p:LibraryFramework=netstandard2.0     # test the .NET Standard 2.0 build
```

To try the library by hand, start the `Test` project, an interactive console.  It runs the samples, runs a script of your own in either execution mode, and measures the time of a call:

```
dotnet run --project src/Test -f net10.0
```

Node.js and npm are found in PATH, or set with `--node` and `--npm` (`JAVASCRIPTSHARP_TEST_NODE` and `JAVASCRIPTSHARP_TEST_NPM`).  Tests that need a tool that is missing are skipped.  No test needs network access.

GitHub Actions runs the full suite on Linux, Windows, and macOS for every commit.

## AOT support

Supported.  The library is marked `IsAotCompatible`, and `Test.Aot` runs every test suite as a native binary on Linux, Windows, and macOS.  Node.js itself still has to be installed where your application runs.

## Version History

Please refer to ```CHANGELOG.md``` for version history.
