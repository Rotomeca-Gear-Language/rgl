# 12. Intégration C et C++, `unsafe`, pointeurs

> ⚠ **Instable** : cette fonctionnalité est hors de la promesse de compatibilité et peut changer dans une version mineure (voir `contexte/Politique de versions.md`). Un programme qui l'emploie avertit (W072) tant que `rgl.json` n'écrit pas `"unstable": true`.

RGL est transpilé en C++ : il sait aussi **appeler** du C et du C++ existants. Les frontières de confiance sont explicites
et vérifiées. Le programme RGL est compilé **sans exceptions** (`-fno-exceptions -fno-rtti`) ; tout code C++ à la main
vit dans une unité séparée compilée **avec** les exceptions.

Un échec de Clang sur le C++ **généré** n'est jamais une erreur de l'utilisateur (« bug du transpileur »). Les seules erreurs
de Clang qui vous atteignent concernent **vos** fichiers : un en-tête C illisible (E144) ou une unité `.rgl.cpp` / source qui
ne compile pas (E146).

## 12.1 Un guard écrit en C++ (`.rgl.cpp`)

Un `guard` **sans corps** dans un fichier `forge: gears` est implémenté par `nom.rgl.cpp`, dans le même dossier, au nom
exact du gear (un gear par fichier).

`Calcul.forge` :

```rgl
forge: gears
description: "Calcul natif"

guard doubler(int n): int;
```

`doubler.rgl.cpp` :

```cpp
namespace rgl_native {
std::int32_t doubler(std::int32_t n) { return n * 2; }
}
```

- Une exception C++ devient une `std.NativeError` (`message`, `where` = la position RGL de l'appel, `callee`) que les rails
  traitent ; `throw 42` donne « exception C++ inconnue ».
- Types permis à la frontière : entiers, flottants, `bool`, `string` (et `void` en retour), molds, tableaux, enums, ingots.
  Correspondances : `int` ↔ `std::int32_t`, `long` ↔ `std::int64_t`, `string` ↔ `rgl::standard::string`.
- Le fichier utilisateur inclut lui-même ce qu'il utilise (`<string>`, `<stdexcept>`) ; les types du runtime sont disponibles.
- E145 : déclaration invalide (un `gear`/`emit` sans corps, générique, paramètre `mut`/`params`/`this`/défaut, composant en
  double, fichier `.rgl.cpp` absent). E146 : le C++ ne compile pas (les huit premières lignes de Clang sont montrées).
- Un **train** peut aussi s'écrire en C++ : dans `forge: train`, `train(int n): int;` avec `Fichier.rgl.cpp` et la fonction
  `rgl_native::Fichier` ; pour un train nommé `train doubler { train(int n): int; }` : `doubler.rgl.cpp`.

## 12.2 Blocs `cpp { … }`

Un bloc `cpp` contient du C++ source, extrait dans une unité séparée et appelé depuis RGL. Il s'écrit dans un gear `unsafe`
ou dans une fonction annotée `@trusted`.

```rgl
@trusted
gear pure racine(double x): double? {
    if (x < 0.0) { return null; }
    return cpp {
        #include <cmath>
        double rgl(double x) { return std::sqrt(x); }
    }(double x: x): double;
}
```

Forme complète : `cpp { int rgl(int a, int b) { … } }(int a: expressionA, int b: expressionB): int`.

- Une **seule** fonction `rgl` doit avoir la signature annoncée (`noexcept` permis). Les expressions RGL s'évaluent une
  fois, dans l'ordre écrit ; seules les valeurs passées franchissent la frontière.
- Alias fournis dans chaque bloc : `rgl_arg_NOM` et `rgl_return` (`rgl_return rgl(rgl_arg_x x) { return x; }`).
- Les composites sont reçus par référence constante ; les pointeurs par adresse brute ; les types fonction compatibles
  passent comme callbacks synchrones. Les `#include` sont globaux à l'unité.
- Une exception C++ non rattrapée **arrête le programme** (pas de `NativeError` implicite).
- `@trusted` (alias `@trust`) est un **contrat** : vous affirmez que le bloc se comporte comme annoncé ; la propagation
  d'`unsafe` s'arrête à cette frontière (le mode sûr continue de refuser `@fire`). `pure` est orthogonal.
  La std elle-même s'en sert (`std.sqrt`).
- Politique du manifeste : `no-trust` refuse `@trusted` ; `no-cpp` refuse tout C++ ; `cpp-trust` liste les `.forge`
  autorisés malgré `no-cpp` (E150, E151, E149 pour un bloc mal formé).
- Un bloc qui inclut l'en-tête d'un composant du runtime (`console`, `file`, `process`, `net`…) le fait lier.

## 12.3 Bibliothèques C : `forge: native`

`forge: native` lie une bibliothèque C par son **en-tête** : Clang lit l'arbre du fichier, RGL en tire des gears, molds,
enums et constantes.

```rgl
forge: native
description: "mathématiques en C"
header: "lib/mathx.h"
link: static
library: {windows: "lib/mathx.lib", linux: "lib/libmathx.a"}
```

- Convertis : entiers, `bool`, `float`, `double`, `const char*` (une `string`, copiée), `struct` complets (en `mold`),
  `enum` (en `enum: int` avec les valeurs du C), constantes `#define` qui valent un littéral (entier, flottant, texte).
- Laissés de côté avec une raison : pointeurs, `char*` modifiable, unions, champs de bits, variadiques, macros à paramètres,
  noms réservés de RGL. `rgl check` en fait le bilan et signale chaque emploi d'un symbole non converti (E019).
- Les liaisons sont mises en cache (clé : contenu des en-têtes et de tout ce qu'ils incluent, version de Clang, cible).
- L'en-tête est lu par `zig cc` : E144 si Clang le refuse. `link: dynamic` lie une bibliothèque dynamique (copiée à côté de
  l'exécutable ; l'ABI du C seulement).

### Réglages de compilation et de liaison

Six clés, dans `rgl.json` sous `"native"` ou dans l'en-tête d'un fichier `forge: native`/`descriptor` (répétables) :

| Clé | Effet |
|---|---|
| `include` | Dossiers d'en-têtes (`-I`) |
| `define` | `NOM` ou `NOM=valeur` (`-D`) |
| `sources` | Fichiers `.c`, `.cc`, `.cpp`, `.cxx` à compiler (motifs `*`, `?`, `**`) |
| `libraries` | `.a`, `.lib`, `.dll`, `.so`, `.dylib` |
| `libdirs` | Dossiers de bibliothèques (`-L`) |
| `system` | Bibliothèques système (`-lnom`, écrit sans `-l`) |

Un élément `windows:…`, `linux:…` ou `macos:…` ne vaut que sur cette plateforme. Dans le manifeste les chemins sont relatifs au
manifeste ; dans un en-tête de fichier, au fichier ; **un paquet ne sort pas de son dossier** (E165).

```json
{"native": {"include": "vendor", "define": ["NDEBUG"], "sources": "vendor/**/*.c",
            "libraries": ["windows:vendor/x.dll", "linux:vendor/libx.so"], "system": ["windows:ws2_32"]}}
```

## 12.4 Décrire une classe C++ : `forge: descriptor`

```text
forge: descriptor
description: "Boîte C++"
header: "lib/box.hpp"
link: static

descriptor demo::Box<T> -> Boite<T> {
    constructor(T start) => demo::Box<T>(start);
    field value: T => value;
    add(T n): T => add;
    add(T n, T m): T => add;
}
```

La signature RGL est à gauche de `=>`, le C++ à droite. La valeur RGL est un type **opaque, déplaçable, jamais copiable**
(cycle de vie, E136) dont le destructeur C++ s'appelle tout seul. Chaque constructeur, méthode ou statique est un `guard`
(`NativeError`) ; le constructeur est la statique `Boite.create(…)`, un champ se lit comme une méthode, `field` modifiable a
un setter `set_nom`. Surcharges, génériques de type et champs sont pris en charge ; l'héritage, `wrapper`, les patrons de
fonction non. Un appel ambigu est E145.

`rgl descriptor <en-tête> --class ns::Classe [--name Nom] [-o fichier] [-I dossier]` écrit le **squelette** d'un tel fichier
(classes concrètes, constructeurs publics, méthodes, champs ; ce qui n'est pas représentable est en commentaire avec sa raison).

## 12.5 `unsafe`, `ptr<T>`, `uptr<T>`

Les opérations mémoire se placent dans un gear **`unsafe`**, qui ne peut utiliser ni `done` ni `fail`. Un type pointeur ou une
opération mémoire hors d'un gear `unsafe` (ou `@trusted`) est E147. Ce caractère se propage aux gears et trains
appelants : les appeler reste permis en mode libre, et le mode `safe` refuse ces chemins.

```rgl
unsafe calcul(): int {
    ptr<int> origine: 5;           // alloue directement : pas de « new »
    uptr<int> manuel:: origine;    // transfert vers un pointeur sans libération auto
    ptr<int> final:: manuel;
    *final <- 8;
    return *final;
}
```

| Type | Propriété |
|---|---|
| `ptr<T>` | **Possède** son objet, le libère à la sortie de portée ; move-only (copie : E136) |
| `uptr<T>` | Aucune libération automatique ; une copie crée un alias brut |

- `::` et `<-|` transfèrent dans les deux sens (la source est invalidée, E006 si on la relit).
- `p.free`, `p.free()`, `delete p` et `undefine p` libèrent l'objet et invalident le nom (jamais de double libération).
- `&x` emprunte une variable locale non constante (sans allocation, non libérable) ; `p + n`, `p - n` donnent des adresses
  empruntées ; `eq` compare ; `null` initialise un pointeur vide ; `*p` lit et `*p <- v` écrit.
- `char` est le `char` C++ de la cible (8 bits) ; conversions explicites : `65 as char`, `c as int`.
- **W068** : un `uptr` local qui peut sortir de portée sans libération ni transfert (analyse des branches et sorties).
- Un `unsafe` sans corps dans `forge: gears` est implémenté par `nom.rgl.cpp` (le C++ reçoit un `T*`).
- `pack(tableau)` : copie en tableaux de structures contigus (AoS) un `[mold]` rangé en colonnes, pour le passer à une
  liaison C++ ; E148 si le tableau devait l'être.
- Les objets déjà à cycle de vie ne sont pas encore une cible de pointeur.

Références détaillées dans le dépôt : `Docs/NativeInterop.md`, `Docs/InlineCpp.md`, `Docs/Unsafe.md`.
