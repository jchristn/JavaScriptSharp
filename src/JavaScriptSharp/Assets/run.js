// Runs one script for the Filesystem execution mode.  Arguments: script, input file, output file.

const _process = process;
const [_script, _input, _output] = _process.argv.slice(2);
_process.argv.length = 2;

function _finish(code) {
    // Ends the process even when the script left a timer or a connection open, after its output has been written.
    _process.stdout.write("", () => _process.stderr.write("", () => _process.exit(code)));
}

(async () => {
    const run = await _loadScript(_script, 1);
    const result = await run(JSON.parse(_fs.readFileSync(_input, "utf8")));
    _fs.writeFileSync(_output, _serialize(result));
})().then(
    () => _finish(0),
    (error) => {
        _process.stderr.write(_describe(error) + "\n");
        _finish(1);
    });
