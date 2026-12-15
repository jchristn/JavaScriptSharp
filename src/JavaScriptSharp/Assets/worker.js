// JavaScriptSharp worker.  Runs scripts for JavaScriptSharp in a process that stays running.
//
// Protocol, over the pipe named by the only argument: every message is two frames, and every frame is a 4-byte
// big-endian length followed by that many bytes.  The first frame is a JSON header, the second is the data, passed
// through untouched so that its content can never change the header.  Standard output is not used, because scripts and
// the libraries they use write to it.

const _process = process;
const _captureLimit = 1048576;
const _scripts = new Map();
const _capture = { output: null, error: null };

function _captureStream(stream, name) {
    const write = stream.write.bind(stream);
    stream.write = (chunk, encoding, callback) => {
        if (_capture[name] === null) return write(chunk, encoding, callback);
        if (typeof encoding === "function") callback = encoding;
        if (_capture[name].length < _captureLimit) {
            const text = typeof chunk === "string" ? chunk : Buffer.from(chunk).toString("utf8");
            _capture[name] += text.slice(0, _captureLimit - _capture[name].length);
        }
        if (typeof callback === "function") _process.nextTick(callback);
        return true;
    };
}

async function _getScript(path, reload) {
    const entry = _scripts.get(path);
    if (entry && !reload) return entry.run;

    const info = _fs.statSync(path, { bigint: true });
    const signature = info.mtimeNs + ":" + info.size;
    if (entry && entry.signature === signature) return entry.run;

    _loads += 1;
    const run = await _loadScript(path, _loads);
    _scripts.set(path, { signature, run });
    return run;
}

let _loads = 0;

async function _handle(header, data) {
    let success = false;
    let response = "";

    _capture.output = "";
    _capture.error = "";
    try {
        const run = await _getScript(header.script, header.reload);
        if (header.execute) response = _serialize(await run(JSON.parse(data.toString("utf8"))));
        success = true;
    } catch (error) {
        _process.stderr.write(_describe(error) + "\n");
    }

    const output = _capture.output;
    const error = _capture.error;
    _capture.output = null;
    _capture.error = null;
    _send({ success, output, error }, response);
}

const _socket = require("node:net").connect(_process.argv[1]);
let _chunks = [];
let _received = 0;
let _header = null;

function _send(header, data) {
    const headerBytes = Buffer.from(JSON.stringify(header), "utf8");
    const dataBytes = Buffer.from(data, "utf8");
    const message = Buffer.allocUnsafe(8 + headerBytes.length + dataBytes.length);
    message.writeUInt32BE(headerBytes.length, 0);
    headerBytes.copy(message, 4);
    message.writeUInt32BE(dataBytes.length, 4 + headerBytes.length);
    dataBytes.copy(message, 8 + headerBytes.length);
    _socket.write(message);
}

function _readFrame() {
    if (_received < 4) return null;
    if (_chunks[0].length < 4) _chunks = [Buffer.concat(_chunks)];
    const length = _chunks[0].readUInt32BE(0);
    if (_received < 4 + length) return null;

    const all = _chunks.length === 1 ? _chunks[0] : Buffer.concat(_chunks);
    const rest = all.subarray(4 + length);
    _chunks = rest.length > 0 ? [rest] : [];
    _received = rest.length;
    return all.subarray(4, 4 + length);
}

_captureStream(_process.stdout, "output");
_captureStream(_process.stderr, "error");
_process.argv.length = 1;

_socket.setNoDelay(true);
_socket.on("connect", () => _send({ ready: true, version: _process.versions.node }, ""));
_socket.on("data", (chunk) => {
    _chunks.push(chunk);
    _received += chunk.length;
    for (let frame = _readFrame(); frame !== null; frame = _readFrame()) {
        if (_header === null) {
            _header = JSON.parse(frame.toString("utf8"));
        } else {
            const header = _header;
            _header = null;
            _handle(header, frame);
        }
    }
});

// The parent process closed the connection.
_socket.on("close", () => _process.exit(0));
_socket.on("error", () => _process.exit(0));
