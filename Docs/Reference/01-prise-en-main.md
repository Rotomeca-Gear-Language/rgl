# 1. Prise en main

RGL est un langage compilé, statiquement typé. Le compilateur `rgl` (écrit en C#, .NET 10)
transpile le code RGL en C++, puis la chaîne **Zig** (Clang) produit l'exécutable natif. Aucun SDK C++
séparé n'est nécessaire.

## 1.1 Installer

Une release de RGL propose, selon le système :

| Système | Fichier |
|---|---|
| Windows (x64 ou ARM) | `rgl-setup-<version>.exe` (`-arm64` pour ARM) : copie `rgl`, l'ajoute au PATH, installe les dépendances (Zig, OpenSSL, Doxygen) et, si Visual Studio Code est là, l'extension |
| Linux (x64 ou ARM64) | `rgl-<version>-linux-<x64\|arm64>.deb` (Debian, Ubuntu) ou `.rpm` (Fedora, RHEL, openSUSE) ; puis `rgl setup` pour installer Zig dans votre dossier |
| Tout système | `rgl-<version>-<plateforme>.zip` : `rgl` seul, à décompresser où vous voulez ; puis `rgl setup` |

Les licences (le compilateur en EUPL, le runtime et la std en Apache-2.0 avec l'exception LLVM, ce que vous produisez à vous) sont dans
`LICENSING.md` et dans le dossier `licenses/` livré avec chaque installation.

Pour compiler le compilateur vous-même :

| Élément | Rôle | Comment l'obtenir |
|---|---|---|
| SDK .NET 10 | Exécute le compilateur | Installateur Microsoft ou gestionnaire de paquets |
| Zig | Compile le C++ engendré et lie l'exécutable | `rgl setup`, ou `dotnet run fetch-tools.cs` dans `tools/` du dépôt |
| OpenSSL (facultatif) | HTTPS, TLS | Installé par le même script sous Windows x86_64 ; ailleurs, celui du système |
| Doxygen (facultatif) | `rgl doc --cpp` : documentation du runtime C++ | `rgl setup` (Windows et Linux x86_64) ; sinon celui du PATH ou de `RGL_DOXYGEN` |

```powershell
dotnet build -c Release
cd tools
dotnet run fetch-tools.cs          # installe la version de Zig fixée par tools/toolchain.json
dotnet run fetch-tools.cs --force  # réinstalle même si la bonne version est là
```

`rgl setup` fait la même chose depuis le binaire (`--force`, `--add-to-path`, `--no-path`). La version de
Zig vient de `tools/toolchain.json`.

Variables d'environnement utiles :

| Variable | Effet |
|---|---|
| `RGL_ZIG` | Dossier d'un Zig déjà installé, à la place de `tools/zig` |
| `RGL_DOXYGEN` | Chemin d'un Doxygen déjà installé (`rgl doc --cpp`) |
| `RGL_OPENSSL_INCLUDE`, `RGL_OPENSSL_LIB` | Emplacements d'OpenSSL hors des chemins habituels |
| `RGL_INDEX_URL` | Adresse de l'index de découverte (`rgl search`, `rgl add nom`) |
| `NO_COLOR`, `TERM=dumb` | Coupent la couleur des diagnostics (aussi coupée quand la sortie est redirigée) |

## 1.2 Un premier programme

Un programme se termine par un **emit**, l'étape terminale qui renvoie le code de sortie.

<!-- test: run -->
```rgl
emit principal(): uint {
    std.writeLine('Bonjour RGL !');
    return 0;
}

!train |> principal;
```
```text
Bonjour RGL !
```

- `emit` : étape terminale, rend le code de sortie (`uint`).
- `!train` : un train **sans guard** (aucune étape ne peut échouer). Dès qu'une étape peut échouer, on écrit
  `train` et on prévoit un rail (voir le chapitre 5).
- `std.writeLine` : écrit une ligne ; `std.` donne accès à toute la bibliothèque standard.

Le plus petit programme valide est `train |> done;` : il se termine avec le code 0.

Un **train** fait circuler une valeur de gauche à droite : elle devient le premier argument de l'étape suivante.

<!-- test: run -->
```rgl
gear pure doubler(int valeur): int => valeur * 2;

emit afficher(int valeur): uint {
    std.writeLine(valeur);
    return 0;
}

!train 21 |> doubler |> afficher;
```
```text
42
```

## 1.3 Les commandes

```text
rgl <commande> [options]
```

### Compiler et exécuter

| Commande | Effet |
|---|---|
| `rgl compile <fichier.rgl>` | Compile, écrit l'exécutable dans `<projet>/out/debug/` (ou `out/release/`) et affiche « Exécutable écrit dans … » |
| `rgl exec <fichier.rgl>` | Compile puis exécute ; le code de sortie du programme est celui de `rgl` |
| `rgl exec <fichier.rgl> -- a b` | Idem, en transmettant `a` et `b` au programme (paramètre `args` du train d'entrée) |
| `rgl run <script> [-- args]` | **Compile puis exécute** un script de l'index de découverte, figé à une révision |

Options de `compile` et `exec` :

| Option | Effet |
|---|---|
| `-d <dossier>` | Prend le fichier `.rgl` du dossier (un seul `.rgl` à sa racine, hors `*.test.rgl`) |
| `--debug` | Profil par défaut : `-O0 -g`, UBSan, libc++ durci (un index invalide arrête le programme) |
| `--release` | Vitesse d'abord, puis taille (`-O2`, sections retirées, `-s`) |
| `--release=size` | Le plus petit possible (`-Oz`) |
| `--profile <nom>` | Un profil déclaré dans la clé `profiles` de `rgl.json` |
| `--emit-cpp` | S'arrête après la transpilation ; le C++ est dans le cache |
| `--emit-asm` | S'arrête après l'assembleur (optimisations du profil) |
| `--explain-optimizations` | Transpile et dit quelles optimisations ont été faites, ou refusées et pourquoi |
| `--explain-vectorization` | Compile en release et dit quelles boucles Clang vectorise (I003 / W069) |
| `--count-allocations` | Le programme écrit ses allocations et copies profondes en s'arrêtant (dossier `out/<profil>-compteurs`) |
| `--locked` | `rgl.lock` doit déjà être à jour ; il n'est jamais modifié (CI) |
| `--old-compiler` | Pour un projet écrit pour une majeure plus ancienne : compile avec le compilateur de cette majeure, sans poser la question (voir 1.5) |

Les deux profils `debug` et `release` ont chacun leur sous-dossier de sortie ; le cache ne garde que les
fichiers intermédiaires. Un échec de Clang n'est **jamais** une erreur de l'utilisateur : c'est un bug du
transpileur, signalé comme « bug du transpileur » avec le détail dans `build.log` du cache.

### Projet, paquets, outils

| Commande | Effet |
|---|---|
| `rgl init` | Crée `rgl.json`, `main.rgl` (`train \|> done;`) et `src/first.forge` |
| `rgl init --web` | Crée en plus un serveur HTTP, `src/Home.paper` et `static/site.css` |
| `rgl init --package` | Crée un paquet : `rgl.json` (version 0.1.0, licence MIT) et `index.forge` |
| `rgl add <adresse>[@version]` | Ajoute une dépendance (la dernière version sans `@`), la récupère, écrit `rgl.lock` |
| `rgl add <nom-court>` | Cherche le nom dans l'index de découverte |
| `rgl remove`, `restore`, `tree`, `outdated`, `update [adresse]` | Gestion des paquets (chapitre 10) |
| `rgl publish [--dry-run]` | Vérifie le paquet puis crée et pousse le tag `vX.Y.Z` |
| `rgl search [terme]` | Cherche un paquet ou un script dans l'index |
| `rgl index build [dossier] [-o fichier]` | Construit `index.json` (pour le dépôt d'index) |
| `rgl check [fichier.rgl] [--all] [--strict]` | Bilan de l'intégration C++ (E019) |
| `rgl descriptor <en-tête> --class <C> [--name N] [-o f] [-I d]` | Écrit le squelette d'un `forge: descriptor` |
| `rgl precast export [fichier \| -d dossier] [-o fichier]` | Exporte les precasts en JSON (`out/precasts.json`) |
| `rgl format [chemin…] [--check]` | Formate les `.rgl` et `.forge` (le dossier courant par défaut) |
| `rgl doc [-d dossier] [--private] [--cpp]` | Écrit le site de documentation dans `out/docs/` (pages, `api.json`, `api.xml`) ; `--cpp` y ajoute le runtime C++ par Doxygen |
| `rgl doc check [fichier] [--strict]` / `rgl doc build [fichier]` | Vérifie les commentaires `///` / exporte seulement `api.json` et `api.xml` |
| `rgl test [fichier.test.rgl \| -d dossier] [--filter texte]` | Lance les gears `@test` des fichiers `*.test.rgl` (chapitre 13) |
| `rgl migrate [-d dossier]` | Met un projet écrit pour une majeure plus ancienne au niveau de ce compilateur (voir 1.5) |
| `rgl cache --size` / `rgl cache clear` | Taille du cache / vidage |
| `rgl lsp` | Serveur de langage (entrée et sortie standard) |
| `rgl --version`, `rgl --help` | Version (en lettres, `A.a-beta.1`), aide |

Le cache est `%LOCALAPPDATA%\rgl` sous Windows et `~/.cache/rgl` sous Linux ; il contient le C++ engendré, les
objets du runtime, les caches de Zig, les liaisons natives, les paquets récupérés et les gists exécutés.
W067 avertit quand il pèse 2 % du disque ou plus.

## 1.4 Le manifeste `rgl.json`

```json
{
    "name": "mon-projet",
    "version": "1.0.0",
    "rgl": "A.a",
    "overflow": "checked",
    "recursion": 200,
    "exclude": ["out"],
    "assets": ["static"]
}
```

`name`, `version` et `rgl` sont obligatoires. Une clé inconnue est ignorée avec un avertissement.

| Clé | Valeur | Effet |
|---|---|---|
| `name` | texte | Nom du projet et de l'exécutable |
| `version` | texte | Version du projet (pour un paquet : exacte, `1.2.0`) |
| `rgl` | `"A.a"` | Version du langage visée : majeure et mineure seulement (voir 1.5) |
| `icon` | chemin `.ico` ou `.png` | Icône de l'exécutable (Windows) ; une icône par défaut sinon |
| `overflow` | `"checked"` (défaut) ou `"unchecked"` ; ou `{"debug": …, "release": …}` | Débordement des entiers : arrêt, ou arrondi modulaire |
| `recursion` | entier (200 par défaut) ou `"infinite"` | Profondeur de récursion permise ; au-delà le programme s'arrête |
| `exclude` | tableau de chemins | Dossiers ignorés par la recherche de fichiers (`["out"]` par défaut) |
| `assets` | tableau de chemins ou globs | Fichiers copiés sous `out/<profil>/` en gardant leur chemin ; un motif sans fichier fait échouer le build |
| `safe` | booléen | Mode sûr des trains (chapitre 11) |
| `loop` | `"free"` ou `"safe"` | `"safe"` refuse boucles non bornées, reprises sans limite et `goto` (E142) |
| `profiles` | objet | Profils nommés (ci-dessous) |
| `native` | objet | Réglages de compilation et de liaison du C/C++ (chapitre 12) |
| `unstable` | booléen | Assume d'employer des fonctionnalités instables (Paper, HTTP, natif, `cpp {}`, `unsafe`, XML, `soa mold`, Crypto) : W072 se tait |
| `no-trust`, `no-cpp` | booléens | Refusent `@trusted` / tout C++ (blocs `cpp`, `.rgl.cpp`, descriptors) |
| `cpp-trust` | tableau de chemins `.forge` | Fichiers autorisés à utiliser le C++ malgré `no-cpp` |
| `dependencies` | `{"github.com/alice/json": "1.2.0"}` | Paquets ; versions exactes seulement |
| `package-trust` | `{"binaries": […], "cpp": […]}` | Paquets autorisés à livrer des binaires / du C++ |
| `description`, `license` | texte | Pour un paquet |

Un **profil** de build :

```json
{
    "profiles": {
        "rapide": {"extends": "release", "flags": ["-O3"], "link": [], "overflow": "unchecked"}
    }
}
```

`extends` vaut `debug`, `release` ou `size` (défaut `release`) ; `flags` et `link` s'ajoutent à ses options.
Le nom (minuscules, chiffres, `-`, `_`) ne doit pas être celui d'un profil fourni. On l'utilise par
`rgl compile main.rgl --profile rapide`, et le dossier de sortie est `out/rapide`.

## 1.5 Versions du compilateur

Le compilateur et le langage se versionnent en **lettres** : `A.a.N` — **majeure** en majuscule, **mineure** en minuscule, **patch** en chiffre. Après `z`,
les mineures continuent comme les colonnes d'un tableur (`z`, `aa`, `ab`…). La première version publique est `A.a` ; la bêta fermée qui la précède
s'appelle `A.a-beta.N` et ne promet rien.

| Niveau | Ce qu'il peut faire |
|---|---|
| Majeure (`A`) | Supprimer ou changer le sens d'un programme valide, mais seulement pour une raison justifiée (faille, conflit de noms…) |
| Mineure (`a`) | Ajouter, et **déprécier** (`@deprecated`, W061) : un programme valide le reste |
| Patch (`N`) | Corriger des bugs |

La clé `"rgl": "A.a"` de `rgl.json` dit pour quelle majeure et quelle mineure le projet est écrit ; elle est obligatoire (pour un paquet, `rgl publish` l'exige).
Un compilateur accepte les projets de sa majeure dont la mineure est inférieure ou égale à la sienne ; sinon c'est **E166**.

Quand un projet vise une majeure **plus ancienne** que celle du compilateur, `rgl compile` et `rgl exec` proposent : `rgl migrate` (applique les
migrations automatiques de chaque majeure traversée, puis écrit la nouvelle clé), compiler avec le compilateur de cette majeure, ou annuler. Cet ancien
compilateur est téléchargé depuis les releases GitHub, **vérifié par son empreinte SHA-256** (E167 sinon), rangé dans le cache et jamais retéléchargé ;
`--old-compiler` accepte sans poser la question.

Une faille de sécurité se corrige en patch quand on peut garder le comportement. Sinon une version `s-A.a.N` est publiée : elle n'est jamais installée
sans que tu l'aies choisie, et le compilateur avertit (**W073**) tant qu'une telle version existe pour la tienne.

Les fonctionnalités **instables** (Paper, HTTP, natif et descriptors, `cpp {}`, `unsafe`, XML, `soa mold` et `|S|>`, Crypto) sont hors de cette promesse : un projet
qui les emploie reçoit **W072**, que `"unstable": true` fait taire. Les paquets gardent des versions numériques `X.Y.Z`.

## 1.6 Organisation d'un projet

```text
mon-projet/
├── rgl.json
├── rgl.lock            (si des dépendances)
├── main.rgl            (le seul fichier d'entrée, sans en-tête)
├── src/
│   └── Outils.forge    (fichiers importés, trouvés par leur NOM)
├── static/             (assets)
└── out/                (sortie : out/debug, out/release)
```

- Un seul fichier `.rgl` : le point d'entrée. Tout le reste est `.forge`, avec un en-tête `forge: genre`.
- Les `.forge` se trouvent **par leur nom**, jamais par un chemin ; deux `.forge` de même nom dans le projet sont
  l'erreur E107.
- Un fichier `nom.test.rgl` est un test (jamais choisi comme entrée du dossier).

Les modules (imports, boxes, exports) sont au chapitre 10.

## 1.6 Les cinq erreurs que l'on rencontre d'abord

| Symptôme | Cause |
|---|---|
| `E053` instruction au niveau du fichier | Seuls `const`, gears et le train vivent au premier niveau du `.rgl` |
| `std.xxx` introuvable dans un projet à plusieurs fichiers | Ajouter `use <Module> only {xxx};` |
| `E060` à l'écriture d'un `fail` ou d'une lecture de fichier | Ces opérations n'existent que dans un `guard` |
| `E013` sur `v[0] <- 5` | La variable doit être `mut` |
| `E082` sur un `match` | Il doit couvrir tous les cas, ou avoir un `default` |
