"use strict";
const path = require("node:path");

/**
 * Conserve le dossier d’origine pour trouver Zig/runtime après la copie privée du serveur.
 * @param {string} subcommand `lsp` (serveur de langage) ou `debug` (serveur de débogage de l’interpréteur).
 */
function serverOptions(compiler, original = compiler, subcommand = "lsp") {
    const launch = compiler.toLowerCase().endsWith(".dll")
        ? { command: "dotnet", args: [compiler, subcommand] }
        : { command: compiler, args: [subcommand] };
    if (original.includes("/") || original.includes("\\")) {
        launch.options = { env: { ...process.env, RGL_COMPILER_DIRECTORY: path.dirname(path.resolve(original)) } };
    }
    return launch;
}

/** Le serveur de débogage : `rgl debug`. Lancé sur place (sans copie) : il ne dure que le temps de la session. */
function debugAdapterOptions(compiler) {
    return serverOptions(compiler, compiler, "debug");
}

module.exports = { serverOptions, debugAdapterOptions };
