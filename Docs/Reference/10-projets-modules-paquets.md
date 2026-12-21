# 10. Projets, modules et paquets

## 10.1 Fichiers `.rgl` et `.forge`

Un projet a **un** fichier d'entrée `.rgl` (sans en-tête, avec le train) ; tout le reste est `.forge`, avec un en-tête :

```rgl
forge: gears
description: 'Fonctions utilitaires'

export gear pure doubler(int valeur): int => valeur * 2;
```

`description:` manquante avertit (W005). `metadata: {…}` est du JSON ignoré du compilateur.

| Genre | Contenu |
|---|---|
| `forge: gears` | Tout sauf des trains : gears, guards, emits, molds, enums, ingots, constantes, datasets, extensions locales |
| `forge: mold` | Molds, enums, ingots et imports seulement |
| `forge: train` | Gears communs, trains nommés, puis **le train par défaut en dernier** (E112) ; appelable comme un gear |
| `forge: extend` | Extensions et `namespace`, appliquées à **tout** le programme sans import |
| `forge: precast` | Données précalculées (un import de mold au plus, puis des `precast`) |
| `forge: index` | L'`index.forge` d'une box ou d'un paquet : imports et `export` |
| `forge: native` | Liaison d'une bibliothèque C par son en-tête (chapitre 12) |
| `forge: descriptor` | Description d'une classe C++ (chapitre 12) |

Un `forge:` inconnu est E106 ; un `.forge` sans en-tête E016 ; un en-tête dans le `.rgl` E105 ; une déclaration au mauvais
endroit E104 ; deux fichiers `.forge` de même nom dans le projet E107.

## 10.2 Importer

```rgl
import Outils;                                   // Outils.doubler(2)
import Outils only {doubler};                    // doubler(2)
import Outils only {doubler as multiplierParDeux};
import Outils as O;                              // O.doubler(2)
```

- Un fichier se trouve **par son nom** (`Outils.forge`) n'importe où dans le projet, jamais par un chemin ; la casse compte.
- `import X;` donne un accès **qualifié** (`X.nom`, `X.Type`) ; `only {…}` donne les noms **tels quels** et **pas** d'accès qualifié.
- `import X;` d'un fichier de molds : `Geometry.Vec2` en type.
- Un `forge: train` s'appelle comme un gear : `Calcul(5)`.
- Un cycle d'import est E108 ; un nom déjà pris dans le fichier E103.
- Dossiers ignorés par la recherche : cachés, `exclude` de `rgl.json` (`["out"]` par défaut), et `*.box` (opaques).

### Boxes

Un dossier `Nom.box` est **opaque** : ses fichiers ne se voient qu'entre eux ; le monde extérieur n'y accède que par
son `index.forge` (`forge: index`) avec `import box Nom;` ou `import box Nom only {a, b};`. Dans une box, `import X;` ne
voit que la box ; `import [..] X;` cherche dans le projet. L'index réexporte : `export {...Fichier, A};` (tous les noms
exportés d'un fichier) ou `export Fichier;` (le fichier tel quel, noms qualifiés). Les noms de fichiers sont uniques par
portée (box ou projet).

### Dossiers d'outils

`import tools Aides;` charge tous les `.forge` de `Aides.tools/` et donne accès, **à plat**, aux noms de tous : `Aides.unA()`.
`import tools Aides.A;` ne prend que le fichier `A`. Ce sont des dossiers ordinaires : leurs fichiers se trouvent aussi par
un `import` simple. Deux fichiers qui déclarent le même nom : E103.

### Exports

Un fichier qui n'écrit aucun `export` exporte tout son premier niveau. Dès qu'il en écrit un, **seuls les noms exportés**
sont visibles : `export gear f() {…}` devant la déclaration, ou `export {a, b};`. Pas d'alias, pas de `default`. Un nom caché
dans un `only {…}` est E109 ; un `export` d'un nom non déclaré E113. Le train par défaut reste appelable. `export` dans le
`.rgl` d'entrée est E104.

<!-- test: check -->
```rgl
// main.rgl : l'ensemble tient dans un fichier ici ; voir les fichiers de l'exemple ci-dessus pour plusieurs fichiers.
use <Math> only {abs, clamp};

emit principal(): uint {
    std.writeLine(abs(-5));
    std.writeLine(clamp(15, 0, 10));
    return 0;
}

!train |> principal;
```

### Importer des données et des fichiers

`import json reglages;`, `import xml mise_en_page;`, `import file "page.html" as page;` : voir 8.6.

## 10.3 La bibliothèque standard

```rgl
var v: std.abs(-5);                  // accès qualifié, toujours disponible
use <Math> only {abs, clamp};        // import sélectif
use <Http> only {HttpServer};
use <Math> as M;                     // M.abs(-1)
use <std>;                           // toute la std à plat : std.nom
```

- `use <Nom>` désigne le **fichier ou la box** de la std de ce nom. `import` ne cherche **pas** dans la std : un nom de la std
  y est E107 avec « écris use <Nom>; ».
- La std est liée à tout programme ; seuls les gears **atteignables** sont écrits dans le C++.
- Les méthodes (extensions) de chaînes, tableaux, dictionnaires, nombres et dates marchent sans rien importer.
- Un nom que vous déclarez **masque** celui de la std avec W015 ; c'est permis pour `Exception`, `CastError` et `LoopError`.
- `std.xxx` fonctionne dans un projet de plusieurs fichiers ; un message « `std.xxx` introuvable » à côté d'une autre erreur
  est le plus souvent une conséquence de cette autre erreur : corrigez-la d'abord.

## 10.4 Paquets

Rien n'est hébergé : le dépôt Git de l'auteur **est** le registre (GitHub, GitLab, Codeberg). Une dépendance a pour identité
l'adresse `hôte/compte/dépôt` (en minuscules) et une version **exacte** (`1.2.0`, ni intervalle ni préfixe) qui correspond
au tag `v1.2.0`.

```json
{
    "name": "mon-projet",
    "version": "1.0.0",
    "rgl": "A.a",
    "dependencies": {"github.com/alice/json": "1.2.0"}
}
```

| Commande | Effet |
|---|---|
| `rgl add github.com/alice/json[@1.2.0]` | Ajoute, récupère et écrit `rgl.lock` ; signale les paquets qui contiennent du C++ |
| `rgl add json` | Cherche le nom court dans l'index de découverte (E163 s'il n'y est pas) |
| `rgl remove <adresse>` | Retire la dépendance |
| `rgl restore` | Récupère les paquets d'après `rgl.lock` |
| `rgl tree` | Le graphe des dépendances (un paquet déjà développé est marqué `(*)`) |
| `rgl outdated` | Les paquets dont une version plus récente existe |
| `rgl update [adresse]` | Monte les dépendances **directes** à leur dernière version |
| `rgl publish [--dry-run]` | Vérifie le paquet, crée et pousse le tag `vX.Y.Z` |
| `rgl search [terme]` | Cherche dans l'index de découverte |
| `rgl compile --locked` | `rgl.lock` doit être à jour et n'est pas modifié (CI) |

Importer un paquet :

```rgl
import package json;                                   // nom court : le champ "name" de son manifeste
import package json as J only {parse, stringify};
import package "github.com/alice/json" as AliceJson;  // l'adresse, qui doit recevoir un nom
```

Le nom court est cherché parmi les dépendances **du fichier qui importe** (celles du projet, ou celles du paquet pour un
fichier de paquet), jamais transitives. Nom inconnu, ambigu ou hors dépendances : E160. Un paquet est une **box** : il n'expose
que son `index.forge`, et ses `forge: extend` s'appliquent à tout le programme.

**Une seule version par paquet** dans tout le programme : deux demandes différentes sont E158 ; un cycle E159.

### Écrire un paquet

`rgl init --package` crée `rgl.json` (`name` = identifiant RGL, `version` = celle du tag, `description`, `license`, ses propres
`dependencies`) et `index.forge` à la racine. `rgl publish` compile le paquet comme une box, vérifie sa documentation (**un
avertissement DOC bloque la publication**), exige un arbre git propre, un tag libre, puis pousse `vX.Y.Z`.

### Sûreté

- `rgl.lock` enregistre le **SHA-256 de l'arbre extrait** (pas de l'archive) : un contenu différent est E156.
- Un paquet livre des **sources** : ni `.exe`, `.dll`… ni dossiers `.git`, `node_modules`, `out`, `bin`, `obj` ne sont extraits.
- Le C++ d'un paquet (blocs `cpp`, `.rgl.cpp`, descriptors, `forge: native`) et ses binaires de bibliothèques
  (`.dll`, `.so`, `.a`…) exigent une autorisation **du projet** dans `rgl.json` :

```json
{"package-trust": {"cpp": ["github.com/alice/json"], "binaries": ["github.com/alice/json"]}}
```

  Sans elle : E150 (C++) ou E161 (bibliothèque précompilée). Ni le paquet ni ses dépendances ne peuvent s'autoriser eux-mêmes.
- Les adresses d'une page d'index ne sont qu'une aide à la découverte : un projet compile sans elle.

### Scripts de l'index

`rgl run <script> [-- args]` **compile puis exécute** (comme `rgl exec`) un script de l'index de découverte : un gist figé à une
**révision**, qui ne contient que des `.rgl`, des `.forge` et un `rgl.json` (dépendances de l'index seulement). Le compilateur
écrit lui-même son manifeste avec `no-cpp` et `no-trust` : ni C++ ni `@trusted` (E164 sinon).
