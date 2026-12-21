"use strict";
// Les tests RGL dans l'explorateur de tests. Un test est un fichier `nom.test.rgl` : il se lance par `rgl test nom.test.rgl` (un processus par gear `@test`) et
// le rapport donne une ligne « ✓ nom » ou « ✗ nom » par test. Les vérifications de la std (`Test`) écrivent « ÉCHEC (fichier:ligne:colonne) : raison » ;
// ce fichier lit ces rapports. Il ne dépend pas de VS Code.

const path = require("path");
const { commandLine } = require("./tasks");

const TEST_SUFFIX = ".test.rgl";

/** Vrai pour un fichier de test. */
function isTestFile(file) {
    return file.toLowerCase().endsWith(TEST_SUFFIX);
}

/** Le nom d'un test : le fichier sans son suffixe. */
function testName(file) {
    return path.basename(file).slice(0, -TEST_SUFFIX.length);
}

/** La ligne de commande qui lance les `@test` d'un fichier de test en debug (`filter` : un seul test, par son nom). */
function runCommand(file, compiler, filter) {
    return commandLine({ command: "test", file, filter }, compiler);
}

/**
 * Les résultats que `rgl test` écrit : « ✓ nom (12 ms) » ou « ✗ nom (12 ms, code 1) » suivi des lignes indentées de sa sortie.
 * @param {string} output La sortie de `rgl test`.
 * @returns {{ name: string, passed: boolean, details: string }[]}
 */
function parseReport(output) {
    const text = output.replace(/\x1b\[[0-9;]*m/g, "");
    const results = [];
    for (const line of text.split(/\r?\n/)) {
        const head = /^\s+([✓✗]) (.+?) \(\d+ ms(?:, code -?\d+)?\)\s*$/u.exec(line);
        if (head) {
            results.push({ name: head[2], passed: head[1] === "✓", details: "" });
        } else if (results.length > 0 && /^\s{6}\S/.test(line) && !results[results.length - 1].passed) {
            const last = results[results.length - 1];
            last.details += (last.details ? "\n" : "") + line.trim();
        }
    }
    return results;
}

/**
 * Ce qu'une exécution dit de son échec : le dernier rapport « ÉCHEC (…) » de la sortie, sinon la première erreur de compilation (`error[E003] : … --> chemin:ligne:colonne`).
 * @param {string} output La sortie d'erreur et la sortie standard.
 * @returns {{ message: string, file?: string, line?: number, column?: number }}
 */
function readFailure(output) {
    const text = output.replace(/\x1b\[[0-9;]*m/g, "");
    const lines = text.split(/\r?\n/);

    for (let i = lines.length - 1; i >= 0; i--) {
        const found = /^ÉCHEC \((.+):(\d+):(\d+)\) : (.*)$/.exec(lines[i]);
        if (found) return { message: found[4], file: found[1], line: Number(found[2]), column: Number(found[3]) };
    }

    for (let i = 0; i < lines.length; i++) {
        const header = /^(?:error|erreur)(?:\[(\w+)\])?\s*:\s*(.*)$/i.exec(lines[i]);
        if (!header) continue;
        const where = /^\s*-->\s*(.+):(\d+):(\d+)\s*$/.exec(lines[i + 1] ?? "");
        const code = header[1] ? `[${header[1]}] ` : "";
        return where
            ? { message: code + header[2], file: where[1], line: Number(where[2]), column: Number(where[3]) }
            : { message: code + header[2] };
    }

    const tail = lines.filter(l => l.trim().length > 0).slice(-5).join("\n");
    return { message: tail.length > 0 ? tail : "le test a échoué sans rien écrire" };
}

module.exports = { TEST_SUFFIX, isTestFile, testName, runCommand, parseReport, readFailure };
