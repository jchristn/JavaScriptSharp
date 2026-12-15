# Change Log

## Current Version

v1.0.1

- The package has builds for .NET Standard 2.0, .NET Standard 2.1, and .NET 10, next to .NET 8, so it also works on .NET Framework 4.8
- `ConsoleOutput` and `ErrorOutput` no longer end with an extra blank line in `Filesystem` mode.  `ErrorOutput` is empty when nothing was written to it
- The `Test` console finds its samples from any directory, and can run your own script, switch execution modes, and time calls

## Previous Versions

v1.0.0

- Initial release
- Run JavaScript with Node.js 20 or later from .NET 8 or later, from CommonJS scripts and ES modules, with normal or `async` functions
- `Filesystem` execution mode, which starts a process for every call, and `Worker` execution mode, which keeps processes running between calls
- Worker pool, time limits, cancellation, reload of changed scripts, and environment variables in `Worker` mode
- Installation of npm packages from a `package.json`
- Native AOT is supported and tested
