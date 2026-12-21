// L'explorateur de tests : chaque fichier `nom.test.rgl` du projet est un test. « Exécuter » lance `rgl test` dessus (compilation en debug comprise) :
// chaque gear `@test` du fichier devient un test fils, réussi ou échoué ; un échec garde son rapport (« ÉCHEC (fichier:ligne:colonne) : raison », ou l'erreur
// de compilation) posé sur sa ligne.
// « Déboguer » passe par la session de débogage RGL.

const path = require("path");
const { spawn } = require("child_process");
const vscode = require("vscode");
const { findProject } = require("./debug");
const { testName, runCommand, parseReport, readFailure } = require("./testing");

const PATTERN = "**/*.test.rgl";
const EXCLUDE = "**/{out,node_modules,.git}/**";

/** Lance un test ; rend son code de sortie et tout ce qu'il a écrit. */
function execute(file, compiler, cwd, token, onOutput, filter) {
    const { command, args } = runCommand(file, compiler, filter);
    return new Promise(resolve => {
        let output = "";
        const child = spawn(command, args, { cwd, env: { ...process.env, NO_COLOR: "1" } });
        const take = chunk => {
            const text = chunk.toString();
            output += text;
            onOutput(text);
        };
        child.stdout.on("data", take);
        child.stderr.on("data", take);
        child.on("error", error => resolve({ code: -1, output: `impossible de lancer le compilateur : ${error.message}` }));
        child.on("close", code => resolve({ code: code ?? -1, output }));
        token.onCancellationRequested(() => child.kill());
    });
}

/** @param {vscode.ExtensionContext} context @param {() => string} compilerPath */
function registerTests(context, compilerPath) {
    const controller = vscode.tests.createTestController("rgl", "RGL");
    context.subscriptions.push(controller);

    const upsert = uri => {
        if (uri.scheme !== "file") return;
        const id = uri.toString();
        if (!controller.items.get(id)) {
            const item = controller.createTestItem(id, testName(uri.fsPath), uri);
            item.canResolveChildren = false;
            controller.items.add(item);
        }
    };
    const discover = async () => {
        for (const uri of await vscode.workspace.findFiles(PATTERN, EXCLUDE)) upsert(uri);
    };
    controller.resolveHandler = async item => {
        if (!item) await discover();
    };
    controller.refreshHandler = async () => {
        controller.items.replace([]);
        await discover();
    };

    const watcher = vscode.workspace.createFileSystemWatcher(PATTERN);
    watcher.onDidCreate(upsert);
    watcher.onDidDelete(uri => controller.items.delete(uri.toString()));
    context.subscriptions.push(watcher);

    const selected = request => {
        const all = [];
        (request.include ?? [...controller.items].map(([, item]) => item)).forEach(item => all.push(item));
        const excluded = new Set((request.exclude ?? []).map(item => item.id));
        return all.filter(item => !excluded.has(item.id));
    };

    controller.createRunProfile("Exécuter", vscode.TestRunProfileKind.Run, async (request, token) => {
        const run = controller.createTestRun(request);
        for (const item of selected(request)) {
            if (token.isCancellationRequested) break;
            // Un test fils (un gear `@test`) se relance seul par son nom ; le fichier relance tous les siens.
            const parent = item.parent ?? item;
            const file = parent.uri.fsPath;
            const filter = item.parent ? item.label : undefined;
            const root = findProject(file)?.root ?? path.dirname(file);
            run.started(item);
            const started = Date.now();
            const { code, output } = await execute(file, compilerPath(), root, token, text => run.appendOutput(text.replace(/\r?\n/g, "\r\n"), undefined, item), filter);
            const duration = Date.now() - started;
            if (token.isCancellationRequested) {
                run.skipped(item);
                continue;
            }

            const results = parseReport(output);
            const failureMessage = (text, where) => {
                const message = new vscode.TestMessage(text);
                if (where?.file && where.line) {
                    const target = path.isAbsolute(where.file) ? where.file : path.resolve(root, where.file);
                    message.location = new vscode.Location(vscode.Uri.file(target), new vscode.Position(where.line - 1, Math.max(0, (where.column ?? 1) - 1)));
                }
                return message;
            };

            if (results.length === 0) {
                // Aucun résultat : le fichier n'a pas compilé, ou n'a pas de @test.
                if (code === 0) run.passed(item, duration);
                else {
                    const failure = readFailure(output);
                    run.failed(item, failureMessage(failure.message, failure), duration);
                }
                continue;
            }

            if (!item.parent) {
                item.children.replace(results.map(result => item.children.get(result.name) ?? controller.createTestItem(`${item.id}#${result.name}`, result.name, item.uri)));
            }
            for (const result of results) {
                const child = item.parent ? (item.label === result.name ? item : undefined) : item.children.get(result.name);
                if (!child) continue;
                if (result.passed) run.passed(child);
                else {
                    const failure = readFailure(result.details);
                    run.failed(child, failureMessage(result.details || failure.message, failure));
                }
            }
            if (!item.parent) {
                if (results.every(result => result.passed) && code === 0) run.passed(item, duration);
                else run.failed(item, new vscode.TestMessage("des tests ont échoué"), duration);
            }
        }
        run.end();
    }, true);

    controller.createRunProfile("Déboguer", vscode.TestRunProfileKind.Debug, async (request, token) => {
        const run = controller.createTestRun(request);
        for (const item of selected(request)) {
            if (token.isCancellationRequested) break;
            run.started(item);
            const folder = vscode.workspace.getWorkspaceFolder(item.uri);
            const launched = await vscode.debug.startDebugging(folder, { type: "rgl", request: "launch", name: `Test ${item.label}`, file: item.uri.fsPath });
            if (launched) run.appendOutput(`Session de débogage lancée pour ${item.label}.\r\n`, undefined, item);
            run.skipped(item);
        }
        run.end();
    }, false);

    void discover();
}

module.exports = { registerTests };
