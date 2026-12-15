# Change Log

## Current Version

v1.1.0

Errors are reported where they happen.  See Error Handling in README.md.

- An executable that cannot be started throws `InvalidOperationException` from calls in both execution modes.  Calls gave a failed result
- A call that finished just as its time limit was reached could make the next call fail in `Worker` mode, because its process had been stopped.  Such a process is now replaced
- A script that ends its process with exit code 0 in `Filesystem` mode gives a failed result.  It gave `Success` `true` without a value
- `ErrorOutput` has the exit code when a process ended without writing anything in `Filesystem` mode
- The exception for packages that cannot be installed has npm's reason, also with `QuietPackageInstallation`
- A script in a directory that does not exist throws `FileNotFoundException` with the path in `Filesystem` mode, as in `Worker` mode
- A disposed runner throws `ObjectDisposedException` in `Filesystem` mode, too
- The package no longer adds `logo.ico` to projects that use it

## Previous Versions

v1.0.1

- The package has builds for .NET Standard 2.0, .NET Standard 2.1, and .NET 10, next to .NET 8, so it also works on .NET Framework 4.8
- `ConsoleOutput` and `ErrorOutput` no longer end with an extra blank line in `Filesystem` mode.  `ErrorOutput` is empty when nothing was written to it
- The `Test` console finds its samples from any directory, and can run your own script, switch execution modes, and time calls

v1.0.0

- Initial release
- Run JavaScript with Node.js 20 or later from .NET 8 or later, from CommonJS scripts and ES modules, with normal or `async` functions
- `Filesystem` execution mode, which starts a process for every call, and `Worker` execution mode, which keeps processes running between calls
- Worker pool, time limits, cancellation, reload of changed scripts, and environment variables in `Worker` mode
- Installation of npm packages from a `package.json`
- Native AOT is supported and tested
