# Change Log

## Current Version

v1.0.0

- Initial release
- Run JavaScript with Node.js 20 or later from .NET 8 or later, from CommonJS scripts and ES modules, with normal or `async` functions
- `Filesystem` execution mode, which starts a process for every call, and `Worker` execution mode, which keeps processes running between calls
- Worker pool, time limits, cancellation, reload of changed scripts, and environment variables in `Worker` mode
- Installation of npm packages from a `package.json`
- Native AOT is supported and tested
