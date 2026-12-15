namespace JavaScriptSharp
{
    /// <summary>
    /// Execution mode.
    /// </summary>
    public enum ExecutionModeEnum
    {
        /// <summary>
        /// Execute using the filesystem.  Every call starts a shell and a Node.js process.
        /// </summary>
        Filesystem,
        /// <summary>
        /// Execute in Node.js processes that stay running and serve many calls.
        /// </summary>
        Worker
    }
}
