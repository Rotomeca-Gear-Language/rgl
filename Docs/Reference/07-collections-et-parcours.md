# 7. Collections, parcours, extensions et datasets

## 7.1 Les parcours

Trois opérateurs transforment une collection sans boucle `for` (il n'y en a pas dans RGL) :

| Opérateur | Sens |
|---|---|
| `xs \|\|> f` | Applique `f` à chaque élément ; rend le tableau des résultats |
| `xs \|!\|> f` | Pareil, mais propage les échecs d'un guard |
| `xs \|+> départ with f` | Accumule : replie `xs` en une seule valeur |

`f` est une lambda, un gear ou un guard. La lambda d'un parcours prend `(x)` ou `(x, rang)` ; celle d'une accumulation
`(acc, x)` ou `(acc, x, rang)`. Le rang est un `int`.

<!-- test: run -->
```rgl
emit principal(): uint {
    [int] nombres: [1, 2, 3];
    var doubles: nombres ||> (v) => v * 2;            // [2, 4, 6]
    var avecRang: nombres ||> (v, rang) => v + rang;  // [1, 3, 5]
    int total: [1..5] |+> 0 with (acc, v) => acc + v;  // 15

    std.writeLine(doubles);
    std.writeLine(avecRang);
    std.writeLine(total);
    return 0;
}

!train |> principal;
```
```text
[2, 4, 6]
[1, 3, 5]
15
```

- Des parcours consécutifs (`xs ||> f ||> g`) forment **une seule boucle** ; deux déclarations adjacentes
  `a: xs ||> f; b: a ||> g;` sont fondues aussi quand elles n'ont pas d'effet.
- La valeur de départ d'une accumulation doit avoir un type connu : déclarez `int? aucun: null;` ou
  `[int] aucun: [];` avant, puis `xs |+> aucun with …`.
- Dans une accumulation, `done valeur;` **arrête** le parcours avec ce résultat ; un guard comme étape peut appeler
  `done` (arrêt) ou `fail` (échec de l'ensemble).
- Un parcours est une expression : il vit dans une déclaration, un `return`, un argument ou une étape de train
  (`|> ||> f`).
- Une lambda de parcours peut **modifier sur place** le contenu d'une variable `mut` qu'elle capture, et le premier
  paramètre peut être `mut` : `liste ||> (mut p) => …` modifie la liste elle-même.
- Un `||>` sur un guard ignore ses échecs (l'élément est écarté) ; `|!|>` les propage au rail.

### Rails par élément

`xs ||> g !> [signaler]` : le rail s'exécute **pour chaque élément qui échoue** et le parcours continue.

### Recettes d'accumulation

| Je veux… | Dans la std | Écrit à la main |
|---|---|---|
| la somme | `xs.sum()` | `xs \|+> 0 with (acc, x) => acc + x` |
| compter selon un test | `xs.count((x) => x > 3)` | `xs \|+> 0 with (acc, x) => x > 3 ? acc + 1 : acc` |
| au moins un élément | `xs.any(…)` | `xs \|+> false with (acc, x) => { if (x > 8) { done true; } return acc; }` |
| tous les éléments | `xs.all(…)` | `xs \|+> true with (acc, x) => { if (not (x > 0)) { done false; } return acc; }` |
| le premier qui convient | `xs.find(…)` | `T? none: null;` puis `xs \|+> none with …` |
| filtrer | `xs.filter(…)` | `xs \|+> none with (acc, x) => x > 3 ? [...acc, x] : acc` (avec `[int] none: [];`) |

L'accumulateur peut être un mold, mis à jour par `with` :

<!-- test: run -->
```rgl
mold Hero {
    int hp;
    int xp;
}

gear niveau(Hero h, [int] gains): Hero =>
    gains |+> h with (acc, gain) => acc with {xp: acc.xp + gain, hp: acc.hp + 1};

emit principal(): uint {
    Hero h: niveau({hp: 10, xp: 0}, [5, 7]);
    std.writeLine(`{h.hp} {h.xp}`);
    return 0;
}

!train |> principal;
```
```text
12 12
```

## 7.2 Les extensions de la std sur les collections

Les méthodes de tableaux, chaînes, dictionnaires, nombres et dates sont des **extensions** : elles s'appellent comme des
méthodes, sans rien importer.

<!-- test: run -->
```rgl
emit principal(): uint {
    [int] nombres: [5, 3, 1, 4, 2];
    std.writeLine(nombres.filter((v) => v % 2 eq 0));
    std.writeLine(nombres.find((v) => v > 3));
    std.writeLine(nombres.sum());
    std.writeLine(nombres.sorted());
    std.writeLine(nombres.average());
    std.writeLine(nombres.reversed().take(2));
    std.writeLine(nombres.any((v) => v > 4));
    std.writeLine(['a', 'b', 'c'].join('-'));
    return 0;
}

!train |> principal;
```
```text
[4, 2]
5
15
[1, 2, 3, 4, 5]
3.0
[2, 4]
true
a-b-c
```

La liste complète est au chapitre 16 (modules `collections_ext`, `strings_ext`, `stats_ext`, `structures_ext`,
`time_ext`). Les gears **génériques** `map`, `flatMap`, `zip`… sont, eux, dans `Collections` :
`use <Collections> only {map, zip};`.

## 7.3 Définir ses propres extensions

`extend T { … }` ajoute des constantes et des gears à un type, **pour le compilateur seulement** : le C++ ne change
pas, c'est un gear ordinaire.

```rgl
extend Point {
    const Point ORIGINE: {x: 0, y: 0};

    gear pure longueurManhattan(this Point point): int =>
        std.abs(point.x) + std.abs(point.y);
}

Point position: {x: 3, y: 4};
int longueur: position.longueurManhattan();     // v.f(a) est exactement f(v, a)
Point zero: Point.ORIGINE;
```

Règles :

- Le premier paramètre `this Type nom` désigne la valeur et doit être du type étendu ; un gear sans `this` et une
  constante s'appellent sur le **type** (`Point.ORIGINE`, E119 si ce n'est pas un type nommé).
- Une extension s'écrit **dans un fichier `forge: gears` ou `forge: extend`** (E104 dans le `.rgl` d'entrée).
- **Visibilité** : un `forge: extend` s'applique à **tout le programme sans import** (types précis, primitifs,
  collections, génériques) ; dans un `forge: gears`, l'extension d'un type déclaré dans le même fichier suit ce type, celle
  d'un autre type reste locale au fichier.
- Générique : `extend<T: number> [T] { gear pure somme(this [T] v): T … }`.
- `namespace Mon/Espace;` (un par fichier `forge: gears`/`extend`, unique dans le projet : E123) départage deux extensions de
  même nom sur le même type ; on désigne l'une par `v.<Mon/Espace>f()`, ou pour un paquet
  `v.<Mon/Espace@"github.com/alice/json">f()`. Deux extensions de même nom sur le même type sans namespace : E119 à l'appel.
- Un champ lambda d'un mold l'emporte sur une extension du même nom ; les méthodes intégrées des collections (`push`, `add`,
  `has`) aussi.
- Une extension ne peut pas être un gear générique ni un `guard`/`emit` appelé avec `this` ; un `guard` et un `emit` sans
  `this` sont permis (statiques).

Exemple à deux fichiers : `Extensions.forge`

```rgl
forge: extend
description: 'Petites extensions'

namespace Exemple/Extensions;

extend string {
    gear pure exclamer(this string s): string => `{s} !`;
}

extend<T> [T] {
    gear pure second(this [T] v): T => v[1];
}
```

et `main.rgl`

```rgl
use <Console> only {writeLine};

emit principal(): uint {
    string mot: 'bonjour';
    writeLine(mot.exclamer());
    writeLine([3, 1, 2].second());
    return 0;
}

!train |> principal;
```

Sortie : `bonjour !` puis `1`.

## 7.4 Datasets

Un **dataset** est une table de données dont les entrées ont un **nom** et un **identifiant typé**. Un mold n'embarque
plus l'objet, il porte un identifiant de 4 octets.

<!-- test: run -->
```rgl
mold Classe {
    int attaque;
    int defense;
}

dataset Classes of Classe {
    guerrier: {attaque: 50, defense: 40},
    mage: {attaque: 20, defense: 10},
    voleur: {attaque: 35, defense: 15},
}

emit principal(): uint {
    Classes.id choix: Classes.guerrier;
    var fiche: choix.get();
    std.writeLine(`{choix.name()} : {fiche.attaque}/{fiche.defense}`);
    std.writeLine(Classes.length);

    Classes.id? cherche: Classes.find('mage');
    if (cherche not eq null) {
        Classes.id mage: cherche;
        std.writeLine(mage.get().attaque);
    }
    std.writeLine(Classes.find('paladin') eq null);
    return 0;
}

!train |> principal;
```
```text
guerrier : 50/40
3
20
true
```

- `of Classe` : les entrées sont lues comme un mold **déclaré** (vérifié, bornes comprises). `as Classe` : le mold est
  **créé** depuis la première entrée (types simples seulement).
- `from "fichier.json"` : les entrées viennent d'un JSON cherché par son nom dans le projet : un objet dont les clés sont
  les noms des entrées, ou un tableau d'objets avec un champ `id` (chaîne). Un texte du JSON prend le sens du type du
  champ : variante d'enum, identifiant d'une entrée d'un autre dataset. `dataset Classes from "classes.json" of Classe;`
- `Classes.id` est un **type distinct** : on ne le confond pas avec l'identifiant d'un autre dataset. Un identifiant est la
  position de l'entrée.
- Membres : `Classes.nom` (une entrée), `Classes.length`, `Classes.find('nom')` (`Classes.id?`), `Classes.table()` (une copie
  mutable de la table, un `[Classe]`), `Classes.at(position)`, `id.get()`, `id.name()`, `id.get(table)` (lecture dans une table
  mutable, `Classe?`). Un identifiant faussé par un calcul arrête le programme à `get()`.
- Les entrées ne portent pas le nom d'un membre (`id`, `length`, `get`, `find`, `name`, `table`, `at` : E138), sont uniques et au
  moins une.
- **Extension par un autre fichier (mods)** : `extend dataset Classes { paladin: {…}, }` dans un fichier qui importe celui du
  dataset, ou dans un `forge: extend` (chargé d'office) ; les identifiants du jeu de base ne bougent jamais (positionnels,
  ajout seulement).
- Un dataset se déclare dans un `.rgl` ou un fichier `forge: gears` (pas dans un `forge: mold`). Après `import Jeu;` il s'écrit
  `Jeu.Classes`, `Jeu.Classes.id` ; après `import Jeu only {Classes};`, `Classes`.
- `Classes.at(n)` rend l'identifiant de la position `n` : rangez-le dans une variable (`Classes.id i: Classes.at(1);`) avant
  `i.get()` ou `i.name()`.
- Les grosses tables (64 entrées ou plus, valeurs connues) sont écrites en données `constexpr` dans l'exécutable.

L'extension VS Code propose un éditeur de dataset sous forme de tableau (CodeLens « Éditer le dataset »).

## 7.5 Precasts

Un **precast** est une donnée constante résolue à la compilation, dans un fichier `forge: precast` :

```rgl
forge: precast
description: 'Valeurs de départ'

precast Vec2 Zero { x: 0.0, y: 0.0 }
precast {string name, bool debug} Config { name: 'x'; debug: false; }
```

et, dans un autre fichier, `precast Reglages { string nom: 'jeu'; int vies: 3; }`. Après `import Defauts;` on lit
`Defauts.Config.name`.

Trois formes : un mold **importé** avant le nom, un mold **anonyme** écrit, un mold **déclaré par les champs** (un seul precast de
ce genre par fichier, et sans import de mold : E104). Un precast
s'importe, s'exporte et se qualifie comme une constante ; seules des données sont permises (littéraux, constantes, molds,
tableaux, dictionnaires, tuples) : un appel est E121. Un precast que le programme ne lit pas n'est pas écrit dans le C++.
`rgl precast export` les écrit en JSON (`out/precasts.json`, tous, même ceux que rien ne lit).
