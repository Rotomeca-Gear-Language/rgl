"use strict";
const assert = require("node:assert/strict");
const { commandLine, title, defaultDefinitions, COMMANDS } = require("../tasks");

// Un compilateur du PATH.
assert.deepEqual(commandLine({ command: "compile" }, "rgl"), { command: "rgl", args: ["compile"] });

// Un .dll se lance avec dotnet.
assert.deepEqual(commandLine({ command: "exec", release: true, file: "main.rgl" }, "C:/outils/rgl.dll"),
    { command: "dotnet", args: ["C:/outils/rgl.dll", "exec", "main.rgl", "--release"] });

// Un dossier de projet : -d. Un fichier l'emporte.
assert.deepEqual(commandLine({ command: "compile", folder: "demo" }, "rgl"), { command: "rgl", args: ["compile", "-d", "demo"] });
assert.deepEqual(commandLine({ command: "compile", folder: "demo", file: "a.rgl" }, "rgl"), { command: "rgl", args: ["compile", "a.rgl"] });

// check n'a pas de profil.
assert.deepEqual(commandLine({ command: "check", release: true }, "rgl"), { command: "rgl", args: ["check"] });

assert.throws(() => commandLine({ command: "inconnue" }, "rgl"), /commande RGL inconnue/);

// test : fichier ou dossier, filtre, profil.
assert.deepEqual(commandLine({ command: "test", file: "a.test.rgl", filter: "somme", release: true }, "rgl"), { command: "rgl", args: ["test", "a.test.rgl", "--filter", "somme", "--release"] });
assert.deepEqual(commandLine({ command: "test", folder: "demo" }, "rgl"), { command: "rgl", args: ["test", "-d", "demo"] });

// format : des chemins, --check, jamais -d ni --release.
assert.deepEqual(commandLine({ command: "format", file: "main.rgl", check: true, release: true }, "rgl"), { command: "rgl", args: ["format", "main.rgl", "--check"] });
assert.deepEqual(commandLine({ command: "format" }, "rgl"), { command: "rgl", args: ["format"] });

// doc : le dossier du projet, pas de profil.
assert.deepEqual(commandLine({ command: "doc", folder: "demo", release: true }, "rgl"), { command: "rgl", args: ["doc", "-d", "demo"] });

assert.equal(title({ command: "exec" }), "Exécuter");
assert.equal(title({ command: "compile", release: true }), "Compiler (release)");
assert.equal(title({ command: "check", release: true }), "Vérifier");

for (const definition of defaultDefinitions()) assert.ok(definition.command in COMMANDS);
assert.equal(defaultDefinitions().length, 6);
assert.equal(title({ command: "test", release: true }), "Tester (release)");
console.log("tasks : ok");
