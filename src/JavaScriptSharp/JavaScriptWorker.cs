namespace JavaScriptSharp
{
    using System;
    using System.Buffers;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.IO.Pipes;
    using System.Reflection;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// One Node.js process that runs one script at a time.  The pool makes sure that calls do not overlap.
    /// </summary>
    internal sealed class JavaScriptWorker : IDisposable
    {
        #region Public-Members

        internal Guid GUID { get; } = Guid.NewGuid();

        internal bool HasExited
        {
            get
            {
                try
                {
                    return _Stopped || _Process.HasExited;
                }
                catch (InvalidOperationException)
                {
                    return true;
                }
            }
        }

        internal string ErrorOutput
        {
            get
            {
                lock (_ErrorOutput) return _ErrorOutput.ToString();
            }
        }

        #endregion

        #region Private-Members

        private const int _MaxErrorOutput = 65536;
        private static readonly string _Bootstrap = LoadBootstrap();

        private readonly LoggingSettings _Logging;
        private readonly Process _Process = new Process();
        private readonly StringBuilder _ErrorOutput = new StringBuilder();
        private readonly string _PipeName;
        private readonly NamedPipeServerStream _Pipe;
        private volatile bool _Stopped = false;
        private int _Disposed = 0;

        #endregion

        #region Constructors-and-Factories

        internal JavaScriptWorker(JavaScriptEnvironment environment, string executable, LoggingSettings logging)
        {
            _Logging = logging;
            _PipeName = BuildPipeName();
            _Pipe = Compatibility.CreatePipe(_PipeName);

            ProcessStartInfo info = new ProcessStartInfo(executable);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardInput = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = new UTF8Encoding(false);
            info.StandardErrorEncoding = new UTF8Encoding(false);
            info.WorkingDirectory = String.IsNullOrEmpty(environment.ScriptPath) ? Directory.GetCurrentDirectory() : environment.ScriptPath;
            Compatibility.SetArguments(info, "-e", _Bootstrap, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? @"\\.\pipe\" + _PipeName : _PipeName);

            // Commands a script runs also find this Node.js.
            info.Environment["PATH"] = Path.GetDirectoryName(executable) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");

            foreach (KeyValuePair<string, string> variable in environment.EnvironmentVariables)
            {
                if (variable.Value == null) info.Environment.Remove(variable.Key);
                else info.Environment[variable.Key] = variable.Value;
            }

            _Process.StartInfo = info;
        }

        #endregion

        #region Internal-Methods

        internal async Task<string> StartAsync(int timeoutMs)
        {
            try
            {
                _Process.Start();
            }
            catch (Win32Exception e)
            {
                throw new InvalidOperationException("Unable to start '" + _Process.StartInfo.FileName + "': " + e.Message, e);
            }

            // Scripts have no standard input.  Standard output is for scripts, and the pipe is for the protocol.
            _Process.StandardInput.Close();
            _Process.OutputDataReceived += OutputDataReceived;
            _Process.ErrorDataReceived += ErrorDataReceived;
            _Process.BeginOutputReadLine();
            _Process.BeginErrorReadLine();

            string version = null;

            await RunLimitedAsync(async () =>
            {
                await ConnectAsync().ConfigureAwait(false);

                byte[] header = await ReadFrameAsync().ConfigureAwait(false);
                await ReadFrameAsync().ConfigureAwait(false);
                using (JsonDocument document = JsonDocument.Parse(header)) version = document.RootElement.GetProperty("version").GetString();
            }, timeoutMs).ConfigureAwait(false);

            _Logging.Log(Severity.Debug, "started worker process " + _Process.Id + " using Node.js " + version);
            return version;
        }

        internal async Task<JavaScriptResult> ExecuteAsync(string script, string inputData, bool execute, bool reload, int timeoutMs)
        {
            lock (_ErrorOutput) _ErrorOutput.Clear();

            JavaScriptResult result = new JavaScriptResult();

            await RunLimitedAsync(async () =>
            {
                await WriteRequestAsync(script, inputData, execute, reload).ConfigureAwait(false);

                byte[] header = await ReadFrameAsync().ConfigureAwait(false);
                byte[] data = await ReadFrameAsync().ConfigureAwait(false);

                using (JsonDocument document = JsonDocument.Parse(header))
                {
                    result.Success = document.RootElement.GetProperty("success").GetBoolean();
                    result.ConsoleOutput = document.RootElement.GetProperty("output").GetString();
                    result.ErrorOutput = document.RootElement.GetProperty("error").GetString();
                }

                result.Result = result.Success ? 0 : 1;
                if (result.Success && execute) result.Data = Encoding.UTF8.GetString(data);
            }, timeoutMs).ConfigureAwait(false);

            if (_Logging.LogConsoleOutput && !String.IsNullOrEmpty(result.ConsoleOutput)) _Logging.Log(Severity.Debug, "console output: " + result.ConsoleOutput);
            if (_Logging.LogErrorOutput && !String.IsNullOrEmpty(result.ErrorOutput)) _Logging.Log(Severity.Debug, "error output: " + result.ErrorOutput);
            return result;
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _Disposed, 1) == 1) return;
            Kill();
            _Pipe.Dispose();
            _Process.Dispose();
        }

        #endregion

        #region Private-Methods

        private static string LoadBootstrap()
        {
            // A function keeps the names of the bootstrap out of the global scope that scripts see.
            return "(() => {" + JavaScriptRunner.LoadAsset("loader.js") + JavaScriptRunner.LoadAsset("worker.js") + "})();";
        }

        private static string BuildPipeName()
        {
            string name = "javascriptsharp-" + Guid.NewGuid().ToString("N");
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return name;

            // Elsewhere a named pipe is a socket file, and the operating system limits the length of its path.
            string path = Path.Combine(Path.GetTempPath(), name);
            return Encoding.UTF8.GetByteCount(path) <= 100 ? path : "/tmp/" + name;
        }

        private async Task ConnectAsync()
        {
            using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                // A process that ends before it connects would otherwise be waited for until the time limit.
                Task exited = _Process.WaitForExitAsync(stop.Token);
                Task connected = _Pipe.WaitForConnectionAsync(stop.Token);

                if (await Task.WhenAny(connected, exited).ConfigureAwait(false) == exited)
                {
                    stop.Cancel();
                    throw new IOException("The Node.js process ended before it was ready.");
                }

                await connected.ConfigureAwait(false);
                stop.Cancel();
            }
        }

        private async Task RunLimitedAsync(Func<Task> exchange, int timeoutMs)
        {
            // Reading a pipe cannot be canceled on every platform.  Stopping the process ends the read on all of them.
            using (CancellationTokenSource limit = new CancellationTokenSource(timeoutMs))
            using (limit.Token.Register(Kill))
            {
                try
                {
                    await exchange().ConfigureAwait(false);
                }
                catch (Exception e) when (limit.IsCancellationRequested)
                {
                    throw new TimeoutException("The time limit was reached.", e);
                }
                catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is JsonException)
                {
                    throw new InvalidOperationException("The Node.js process ended unexpectedly" + await DescribeExitAsync().ConfigureAwait(false) + ".", e);
                }
            }
        }

        private async Task<string> DescribeExitAsync()
        {
            try
            {
                // Also waits for the remaining error output, which a process the script left behind can hold open.
                using (CancellationTokenSource limit = new CancellationTokenSource(1000))
                    await _Process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            try
            {
                return " with exit code " + _Process.ExitCode;
            }
            catch (InvalidOperationException)
            {
                return "";
            }
        }

        private async Task WriteRequestAsync(string script, string inputData, bool execute, bool reload)
        {
            byte[] header = null;

            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
                {
                    writer.WriteStartObject();
                    writer.WriteString("script", script);
                    writer.WriteBoolean("execute", execute);
                    writer.WriteBoolean("reload", reload);
                    writer.WriteEndObject();
                }

                header = stream.ToArray();
            }

            int dataLength = Encoding.UTF8.GetByteCount(inputData);
            byte[] message = ArrayPool<byte>.Shared.Rent(checked(8 + header.Length + dataLength));

            try
            {
                BinaryPrimitives.WriteInt32BigEndian(message, header.Length);
                header.CopyTo(message, 4);
                int offset = 4 + header.Length;
                BinaryPrimitives.WriteInt32BigEndian(message.AsSpan(offset), dataLength);
                Encoding.UTF8.GetBytes(inputData, 0, inputData.Length, message, offset + 4);

                await _Pipe.WriteAsync(message, 0, offset + 4 + dataLength).ConfigureAwait(false);
                await _Pipe.FlushAsync().ConfigureAwait(false);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(message, true);
            }
        }

        private async Task<byte[]> ReadFrameAsync()
        {
            byte[] length = new byte[4];
            await Compatibility.ReadFullyAsync(_Pipe, length).ConfigureAwait(false);
            int count = BinaryPrimitives.ReadInt32BigEndian(length);
            if (count < 0) throw new IOException("The Node.js process sent a message that is too large.");

            byte[] data = new byte[count];
            await Compatibility.ReadFullyAsync(_Pipe, data).ConfigureAwait(false);
            return data;
        }

        private void OutputDataReceived(object sender, DataReceivedEventArgs e)
        {
            if (e.Data != null && _Logging.LogConsoleOutput) _Logging.Log(Severity.Debug, "process output: " + e.Data);
        }

        private void ErrorDataReceived(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;

            lock (_ErrorOutput)
            {
                if (_ErrorOutput.Length < _MaxErrorOutput) _ErrorOutput.Append(e.Data).Append(Environment.NewLine);
            }

            if (_Logging.LogErrorOutput) _Logging.Log(Severity.Debug, "process output: " + e.Data);
        }

        private void Kill()
        {
            // The time limit can be reached just as a call finishes.  The call keeps its result, and the process is not used again.
            _Stopped = true;

            try
            {
                if (!_Process.HasExited) Compatibility.KillTree(_Process);
            }
            catch (Exception e) when (e is InvalidOperationException || e is Win32Exception || e is NotSupportedException || e is AggregateException || e is TargetInvocationException)
            {
                // Already gone, or never started.
            }
        }

        #endregion
    }
}
