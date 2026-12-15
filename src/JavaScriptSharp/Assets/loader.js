// JavaScriptSharp script loader.  Finds the process function of a script.
//
// A script is a CommonJS or ES module.  In CommonJS the function can be a plain "function process(req)", which is not
// exported by itself, so scripts are compiled here with one added call at the end that hands it over.

const _fs = require("node:fs");
const _path = require("node:path");
const _module = require("node:module");
const _url = require("node:url");
const _vm = require("node:vm");
const _util = require("node:util");
const _register = Symbol.for("javascriptsharp");

function _findProcess(declared, exported) {
    if (typeof declared === "function") return declared;
    for (const candidate of [exported, exported && exported.process, exported && exported.default, exported && exported.default && exported.default.process])
        if (typeof candidate === "function") return candidate;
    throw new Error("the script does not define a function named 'process'");
}

function _isEsModule(path) {
    const extension = _path.extname(path).toLowerCase();
    if (extension === ".mjs") return true;
    if (extension === ".cjs") return false;

    // The nearest package.json decides, as it does in Node.js.
    for (let directory = _path.dirname(path); ; directory = _path.dirname(directory)) {
        const filename = _path.join(directory, "package.json");
        if (_fs.existsSync(filename)) return JSON.parse(_fs.readFileSync(filename, "utf8")).type === "module";
        if (directory === _path.dirname(directory)) return false;
    }
}

function _parses(source) {
    try {
        new _vm.Script(_module.wrap(source));
        return true;
    } catch (error) {
        return false;
    }
}

async function _loadEsModule(path, version) {
    const url = _url.pathToFileURL(path);
    if (version > 1) url.searchParams.set("version", String(version));
    return _findProcess(undefined, await import(url.href));
}

async function _loadScript(path, version) {
    if (_isEsModule(path)) return _loadEsModule(path, version);

    // A first line that names an interpreter is valid in a file, but not in a function.
    const source = _fs.readFileSync(path, "utf8").replace(/^﻿/, "").replace(/^#!/, "//");

    // Without a package.json, a .js file can still be an ES module.  Node.js tells from its syntax, and so do we.
    if (/^\s*(import|export)\b/m.test(source) && !_parses(source)) return _loadEsModule(path, version);

    const module = new _module(path, null);
    module.filename = path;
    module.paths = _module._nodeModulePaths(_path.dirname(path));
    let declared;

    globalThis[_register] = (value) => { declared = value; };
    try {
        module._compile(
            source + "\n;globalThis[Symbol.for(\"javascriptsharp\")](typeof process === \"function\" ? process : undefined);",
            path,
            "commonjs");
        module.loaded = true;
    } finally {
        delete globalThis[_register];
    }

    return _findProcess(declared, module.exports);
}

function _serialize(value) {
    const text = JSON.stringify(value);
    return text === undefined ? "null" : text;
}

function _describe(error) {
    return error instanceof Error && error.stack ? _util.inspect(error) : "Error: the script threw " + _util.inspect(error);
}
