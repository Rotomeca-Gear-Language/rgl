# 8. Entrées, sorties, fichiers et formats

## 8.1 La console

<!-- test: check -->
```rgl
emit principal(): uint {
    std.write('Nom : ');                  // sans fin de ligne
    string nom: std.readLine();           // lit une ligne ("" en fin d'entrée)
    std.writeLine(`Bonjour {nom}`);       // avec fin de ligne

    'sans retour à la ligne' -> console;  // forme à flèche
    var ligne <- console;                 // lecture d'une ligne
    return 0;
}

!train |> principal;
```

`write`, `writeLine`, `readLine`, `readInt` (un entier ou `null`), `readAll`, `writeError`, `writeErrorLine` et les
constantes ANSI (`ANSI_RED`…, `colorize`) sont dans le module `Console`. `-> console` et `<- console` sont des
primitives du langage : lecture et écriture ne sont **pas** permises dans un gear `pure`, un guard exclu (E066 ; E053 au
niveau du fichier). Une valeur s'écrit en texte comme dans un gabarit (nombres, `bool`, `string`, molds, enums, durées,
dates, tableaux `[1, 2]`, dictionnaires `[k: v]`, tuples `(1, "a")`, `null`) ; les chaînes à l'intérieur d'un tableau,
d'un mold ou d'un tuple s'écrivent entre guillemets.

Sur Windows la console est écrite en UTF-16, redirigée en UTF-8 octet pour octet ; la sortie est tamponnée (16 Ko),
vidée avant une lecture, à la sortie et sur `abort`.

## 8.2 Fichiers : texte et octets (`raw`)

Les lectures et écritures de fichiers sont des opérations de **guard** (E060 ailleurs) ; un échec est une `IoError`
(`message`, `where`, `code` 5, `path`) que prend en charge un rail.

<!-- test: run -->
```rgl
use <Errors> only {Exception};

guard sauver(string chemin): string {
    'Bonjour fichier' -> raw chemin;       // crée ou remplace
    done;
}

guard relire(string chemin): string {
    var texte <- raw chemin;               // UTF-8 strict, BOM retiré
    return texte;
}

emit afficher(string texte): uint {
    std.writeLine(texte);
    return 0;
}

emit echec(Exception e): uint {
    std.writeLine(`Échec : {e.message}`);
    return 1;
}

train 'essai.txt'
    |> sauver !> [echec]
    |> relire !> [echec]
    |> afficher;
```
```text
Bonjour fichier
```

- `var t <- raw chemin;` lit en `string` ; `bytes b <- raw chemin;` lit en octets (c'est le **type écrit** qui décide) ;
  `valeur -> raw chemin;` écrit une `string` ou des `bytes`.
- Le chemin est une `string`, relatif au dossier courant.
- Un `raw` seul reste un nom de variable valable.
- Des gears équivalents existent dans `File` : `readText`, `readBytes`, `writeText`, `writeBytes`, `appendText`, `removePath`,
  `createDirectory`, `listDirectory`, `copyFile`, `moveFile`, et sans erreur : `exists`, `isDirectory`, `isFile`, `fileSize`,
  `modifiedTime`.

## 8.3 JSON

<!-- test: run -->
```rgl
use <Errors> only {Exception};

mold Reglages {
    string nom;
    int port: 8080;
    [string] options;
}

guard sauvegarder(string chemin): string {
    Reglages reglages: {nom: 'demo', port: 9000, options: ['gzip', 'tls']};
    reglages -> json chemin;
    done;
}

guard relire(string chemin): Reglages {
    Reglages lu <- json chemin;
    return lu;
}

emit afficher(Reglages r): uint {
    std.writeLine(`{r.nom} écoute sur le port {r.port} avec {r.options.length} options`);
    return 0;
}

emit echec(Exception e): uint {
    std.writeLine(`Échec : {e.message}`);
    return 1;
}

train 'reglages.json'
    |> sauvegarder !> [echec]
    |> relire !> [echec]
    |> afficher;
```
```text
demo écoute sur le port 9000 avec 2 options
```

Formes de lecture : `Config c <- json 'a.json';`, `var d <- json<Config> 'a.json';`, et un mold anonyme
`var p <- json<{int x, string nom}> 'a.json';` (le seul moyen d'en lire sans type déclaré). Écriture :
`c -> json 'b.json';`, `c -> json<T> 'b.json'` (convertit d'abord en `T`).

Règles de lecture :

- Un champ **absent** prend le défaut du mold (`null` pour un nullable), sinon c'est une erreur ; un champ **en trop** est ignoré.
- Un entier JSON se lit dans un type entier ou flottant ; un nombre à virgule seulement dans un flottant ; une borne
  `int<0..100>` violée, une variante d'enum inconnue, une taille de tableau refusée → `ParseError`.
- Une `ParseError` porte `message` (« $.chemin[1].y : attendu int, reçu une chaîne »), `input` (le chemin de la valeur) et
  `code` 400. Un fichier absent est une `IoError`. Le guard a donc `IoError | ParseError` dans ses erreurs.
- Formes prises en charge : `bool`, nombres, `string`, nullables, molds (nommés ou anonymes), enums (par le nom), ingots
  (leur base), tableaux, dictionnaires à clés `string`, tuples (en tableau). Lambdas et symboles : E040 ; unions et résultats :
  « pas encore pris en charge ».
- Écriture : indentée de deux espaces, champs dans l'ordre du mold, dictionnaires par clés triées, `NaN` et l'infini sont
  une `ParseError`.

Sans fichier : `parseJson<T>(texte)` rend `T ! ParseError` et `toJson(valeur)` rend `string ! ParseError`, sans guard.

<!-- test: run -->
```rgl
emit principal(): uint {
    var r: parseJson<{int x, string nom}>('{"x": 1, "nom": "a"}');
    string texte: match (r) {
        ok v |> `x={v.x}`;
        err e |> `erreur : {e.message}`;
    };
    std.writeLine(texte);
    return 0;
}

!train |> principal;
```
```text
x=1
```

## 8.4 XML

<!-- test: check -->
```rgl
use <Xml> only {XmlNode};

guard copier(string source): string {
    XmlNode n <- xml source;
    n -> xml 'copie.xml';
    done;
}

emit fin(string s): uint { return 0; }

train 'a.xml' |> copier !> [fail] |> fin;
```

`XmlNode` (`std/Xml.forge`) expose `name` (la balise telle qu'écrite, préfixe compris), `attributes` (`[string:string]`),
`children` (`[XmlNode]`) et `text`. Les commentaires, instructions de traitement et l'ordre des attributs ne sont pas
conservés ; une déclaration `DOCTYPE` est refusée ; les espaces de noms ne sont pas résolus. Écriture indentée de deux
espaces, `<?xml version="1.0" encoding="UTF-8"?>` en tête. `xml<train>` fait passer par un train de conversion.

## 8.5 Format personnalisé

`custom<M, train> 'fichier'` est du sucre pour un appel ordinaire : en lecture, `train` reçoit les `bytes` du fichier et rend
un `M` ; en écriture il reçoit `M` et rend des `bytes`.

```rgl
var config <- custom<Config, lireToml> 'a.toml';
config -> custom<Config, versToml> 'a.toml';
```

## 8.6 Données importées à la compilation

```rgl
import json reglages;            // reglages.json lu À LA COMPILATION
import xml mise_en_page;         // mise_en_page.xml
import file "page.html" as page; // contenu UTF-8 exact, en constante string
```

Les fichiers sont cherchés par **leur nom** dans le projet (sous-dossiers compris, dossiers cachés et `exclude` écartés) ;
deux `.json` de même nom sont E107 à l'import. Le type est **déduit du contenu** : un objet dont toutes les clés sont des noms
RGL devient un mold anonyme, sinon un dictionnaire `[string:V]` ; un tableau devient un tableau ; `null` et le tableau vide ne
donnent pas de type (refusés). Là où une constante est permise : le `.rgl` d'entrée et `forge: gears`, `train`, `extend`
(E104 ailleurs). La constante n'est écrite dans le C++ que si le programme la lit. `import [..] file "x" as y;` cherche dans
le projet qui contient la box.

## 8.7 Flux de fichier

<!-- test: check -->
```rgl
guard copierPremiereLigne(string source): string {
    var entree <- file source;                 // lecture
    var sortie <- file<write> 'copie.txt';     // crée ou remplace
    string? ligne: entree.readLine();
    string texte: ligne ?? '';
    sortie.write(texte);
    sortie.close();
    return texte;
}

emit fin(string s): uint { return 0; }

train 'a.txt' |> copierPremiereLigne !> [fail] |> fin;
```

`file chemin` ouvre en lecture, `file<write>` crée ou remplace, `file<append>` écrit à la fin ; le type est `FileStream`.
Opérations (dans un guard, sauf `close`) : `readLine()` → `string?` (`null` en fin de fichier, `\n` ou `\r\n` retiré, UTF-8 strict),
`readBytes(n)` → `bytes`, `write(texte)` ou `write(octets)`, `close()`. Il n'y a pas de `eof` : testez le `null` de `readLine()`.
Une copie (`var g: f;`) partage le même fichier et la même position ; le flux se ferme tout seul quand sa dernière copie
disparaît (fin de bloc, `undefine`) ou tout de suite par `f.close()`. Un flux est refusé en `const` (W016) et ne s'écrit pas en texte.

## 8.8 Expressions régulières

<!-- test: run -->
```rgl
emit principal(): uint {
    regex chiffres: /\d+/g;
    std.writeLine(chiffres.test('RGL 42'));
    std.writeLine(chiffres.find('10 puis 20'));
    regex adresse: /(\w+)@(\w+)/;
    [string]? groupes: adresse.match('ana@exemple');
    std.writeLine(groupes ?? ['aucune']);
    std.writeLine(chiffres.replace('a1b22', '<$0>'));
    return 0;
}

!train |> principal;
```
```text
true
["10", "20"]
["ana@exemple", "ana", "exemple"]
a<1>b<22>
```

| Méthode | Résultat |
|---|---|
| `r.test(s)` | `bool` |
| `r.match(s)` | `[string]?` : le texte trouvé puis chaque groupe (`""` pour un groupe absent), `null` sans occurrence |
| `r.find(s)` | `[string]` : les correspondances (toutes avec `g`, la première sinon) |
| `r.replace(s, par)` | `string` ; `$0` à `$9` et `$$` dans `par` |

Flags : `g` (toutes les occurrences), `i` (casse, ASCII seulement), `m` (`^`/`$` par ligne, `.` ne passe plus les fins de
ligne). Une regex n'existe qu'en **littéral**, vérifié à la compilation (E127) : on ne la construit jamais d'un texte connu à
l'exécution. Elle ne se compare pas (E040), ne s'écrit pas en texte. Le texte est lu en UTF-8 mais `\w`, `\d`, `\s` et `i` ne
connaissent que l'ASCII.

## 8.9 Processus enfants : `spawn`

```rgl
spawn 'make' '-j4';
var r: spawn('timeout=5000,cwd=./build') 'make';
```

`spawn` lance un exécutable, **attend sa fin** et donne un `ProcessResult ! SpawnError` (`use <Process> only {ProcessResult,
SpawnError};` : `exitCode`, `stdout`, `stderr` ; erreur `kind` = `ExecNotFound`, `PermissionDenied`, `Timeout`, `IoError`).

- Chaque élément est une **chaîne** (littéral, gabarit ou variable) ; jamais un drapeau nu.
- Options (chaîne **littérale** `clé=valeur,…`) : `timeout` (ms), `cwd`, `env` (`"A=1,B=2"`), `stdin` (`null`, `none`), `stdout` et
  `stderr` (`pipe`, `inherit`, `null`). Une clé inconnue est E124.
- `spawn` est une instruction ou la valeur d'une déclaration, d'une affectation ou d'un `return` ; jamais un argument ni une étape
  de pipeline (E124). Pas dans un gear `pure` (E066).
- Ignorer le résultat avertit (W060 ; E141 en mode sûr). Un exécutable nommé `rgl` est refusé (E124 / `PermissionDenied`).
- Pour garder un processus ouvert et dialoguer avec lui : `Child` (`startChild`, `childWrite`, `childReadLine`…).

## 8.10 Journaux

Le module `Logs` fournit un gear par niveau — `trace`, `debug`, `info`, `warning`, `error`, `fatal` — qui reçoit
automatiquement le nom de l'appelant grâce à `__CALLER__` ; `setLogLevel(niveau)` filtre, `setLogFile(chemin)` recopie dans un fichier.

## 8.11 Arguments, environnement, temps

<!-- test: check -->
```rgl
gear pure compte([string] a): int => a.length as int;

emit fin(int n): uint {
    std.writeLine(`{n} arguments`);
    return 0;
}

!train([string] args) args |> compte |> fin;
```

`rgl exec main.rgl -- a b` transmet `a` et `b`. `Environment` : `arguments()`, `getEnv`, `setEnv`, `environment()`, `exit(code)`,
`platform()`, `architecture()`, `cpuCount()`. L'instant présent : `std.now()` ou `var t <- clock;`. `Cli` (`parseArguments`,
`usage`) analyse `--option valeur`, `-p 80`, drapeaux groupés. `Path` : `join`, `normalize`, `filename`, `extension`,
`executableDirectory()`… (chapitre 16).
