const ms = require("ms");

function process(req) {
    console.log("Hello from user code!");
    return { input: req, oneHour: ms("1h") };
}
