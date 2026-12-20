# 5. Trains, guards et rails d'erreur

Un **train** fait traverser des étapes à une valeur. Le chemin normal est lisible de gauche à droite ; les échecs
possibles suivent des **rails** séparés. Il n'y a ni exceptions ni `try/catch` dans RGL.

## 5.1 Forme d'un train

```text
[!]train [(paramètres)] valeurDeDépart |> étape |> étape … ;
```

Le fichier `.rgl` contient exactement un train. Sa forme complète :

| Écriture | Sens |
|---|---|
| `train |> étape;` | Train sans valeur de départ |
| `!train 21 |> doubler |> afficher;` | `21` entre dans `doubler`, le résultat dans `afficher` |
| `train([string] args) args |> f |> $ 0;` | Reçoit les arguments de la ligne de commande |
| `!train` | « bang » : aucune étape ne peut échouer (sinon E064) |

Règles :

- La valeur qui sort d'une étape est **le premier argument** de la suivante ; d'autres arguments se passent entre
  parenthèses : `|> ajouter(10)`.
- Une étape est un gear, un guard, un emit, une lambda (`|> (n) => n * 2`), un parcours (`||>`) ou `done`, `fail`,
  `$ valeur`.
- Un train qui appelle un guard s'écrit `train`, jamais `!train` (E064) ; un `train` sans guard est E037.
- Le train d'entrée est de la forme `([string] args): uint` ou sans paramètre (E015 sinon).
- Un chemin se termine par `done` (code 0), `$ code` (code de sortie, un `uint`), `fail`, ou un `emit`.

<!-- test: run -->
```rgl
gear pure ajouter(int a, int b): int => a + b;

emit afficher(int valeur): uint {
    std.writeLine(valeur);
    return 0;
}

!train 1 |> ajouter(10) |> (n) => n * 2 |> afficher;
```
```text
22
```

### Le code de sortie

`$ 3` termine le train avec le code 3 ; `done` avec 0. Un `emit` renvoie son propre `uint`. L'`emit` qui termine le
train d'entrée peut aussi être `void` (code 0). Un ingot de `uint` (comme `programValue` de la std) est accepté
sans `°`.

## 5.2 Guards et échecs

Un **guard** peut échouer. Dans un guard :

| Instruction | Sens |
|---|---|
| `done;` | Succès : renvoie la **valeur reçue** (le premier paramètre) |
| `return v;` | Succès avec la valeur `v` |
| `fail;` | Échec avec une `Exception` « échec » |
| `fail 'texte';` | Échec avec une `Exception` portant ce message |
| `fail valeur;` | Échec avec une valeur d'erreur (un mold `error`, E091 sinon) |

Les opérations qui peuvent échouer (`fail`, `done`, `as!`, lectures et écritures de fichiers, `raw`, `json`…) ne
sont permises que dans un guard : E060 ailleurs. Un guard ne s'appelle que comme **étape de train ou de rail**,
ou depuis un autre guard (E062 sinon) ; dans un guard, une erreur du guard appelé se propage d'elle-même.

Les erreurs sont des molds portant `message` et `where` (la position du `fail`). La std en fournit : `Exception`,
`StandardError`, `CastError`, `LoopError`, `NotFound`, `ParseError`, `IoError`, `AsyncException`,
`NativeError` ; on déclare les siennes par `error` (chapitre 6).

## 5.3 Les rails `!>`

`étape !> [ étapes… ]` prend en charge l'échec de l'étape juste avant. Le contrôle quitte le chemin normal et
traverse les étapes listées, qui reçoivent **l'erreur** comme valeur ; le rail **termine** le train.

<!-- test: runfail -->
```rgl
use <Errors> only {Exception};

guard positif(int valeur): int {
    if (valeur < 0) {
        fail 'La valeur doit être positive ou nulle.';
    }
    done;
}

guard borne(int valeur): int {
    if (valeur > 100) {
        fail `{valeur} dépasse la limite de 100.`;
    }
    done;
}

gear pure doubler(int valeur): int => valeur * 2;

emit afficher(int valeur): uint {
    std.writeLine(`Résultat : {valeur}`);
    return 0;
}

emit signaler(Exception erreur): uint {
    std.writeLine(`Refusé : {erreur.message}`);
    return 1;
}

train 500
    |> positif !> [signaler]
    |> borne !> [signaler]
    |> doubler
    |> afficher;
```
```text
Refusé : 500 dépasse la limite de 100.
```

Avec `train 21` la sortie est `Résultat : 42` ; avec `train -2` le premier guard échoue.

Précisions :

- Un rail reçoit l'**union des erreurs** de son guard. Un handler `signaler(Exception e)` convient si chaque erreur
  de l'union possède au moins les champs d'`Exception` (typage structurel).
- Un guard **sans rail** qui échoue fait échouer le train entier ; il se termine alors avec le code 1.
- Un rail se compose de plusieurs étapes : `!> [journaliser |> fail]`. Un `fail` seul **qui suit une valeur d'erreur**
  renvoie cette erreur (il ne la remplace pas par « échec »).
- Les rails se **nichent** : un guard appelé dans un rail peut porter le sien.
- Un rail sur un gear (ou un guard qui ne peut pas échouer) est inutile : avertissement W004.
- Un rail se pose juste après son étape, entre crochets ; sans crochets, ou après `done`/`fail`/`$`, c'est E090.
- Un guard qui atteint sa fin sans `done` ni `return` reçoit un `done` implicite (W007) si son type de retour est
  celui de son premier paramètre ; E056 sinon.

### Erreurs de plusieurs sortes

<!-- test: runfail -->
```rgl
error TropPetit {
    int valeur;
}

error TropGrand {
    int valeur;
}

guard verifier(int n): int {
    if (n < 0) { fail new TropPetit {message: 'négatif', where: '', valeur: n}; }
    if (n > 9) { fail new TropGrand {message: 'grand', where: '', valeur: n}; }
    done;
}

emit rapporter(TropPetit | TropGrand e): uint {
    std.writeLine(match (e) {
        TropPetit p |> `trop petit : {p.valeur}`;
        TropGrand g |> `trop grand : {g.valeur}`;
    });
    return 1;
}

emit ok(int n): uint {
    std.writeLine(`ok {n}`);
    return 0;
}

train 12 |> verifier !> [rapporter] |> ok;
```
```text
trop grand : 12
```

## 5.4 Boucles et reprises

Un train peut **répéter** un guard ou **revenir** à une étape précédente — jamais vers l'avant.

| Forme | Sens |
|---|---|
| `g*` | Boucle sans limite : on sort par `done` ou `fail` du guard |
| `g*<3>` | Au plus 3 tours ; la dernière valeur continue le train |
| `g*<!3>` | Échoue avec `LoopError` au-delà de 3 tours |
| `^1 g` | Marque l'entrée de l'étape `g` (point de reprise n° 1) |
| `^1` | Retourne au point de reprise 1 (sans limite) |
| `^1<3>` | Au plus 3 retours, puis continue avec ce qui suit |
| `^1<!3>` | Au plus 3 retours, puis échoue avec `LoopError` |

Règles : seul un **guard** boucle (E095), et il doit rendre le type de son premier paramètre (E096) ; un point de
reprise est unique dans le train (E097), précède l'étape qui doit recevoir une valeur, et la reprise ne va jamais
vers l'avant (E098) ; une limite est un entier de 1 à `uint` (E099). `loop: "safe"` dans `rgl.json` refuse les formes
sans limite (E142).

<!-- test: run -->
```rgl
guard incrementer(int v): int {
    if (v >= 5) {
        done;
    }
    return v + 1;
}

emit afficher(int valeur): uint {
    std.writeLine(valeur);
    return 0;
}

train 0 |> incrementer* |> afficher;
```
```text
5
```

## 5.5 Gears, trains et fichiers `forge: train`

Un train peut être **nommé** et appelé comme un gear depuis un autre fichier (`forge: train`, chapitre 10) : ses
paramètres sont typés, son type de retour est le type commun de ses fins, et il devient un guard dès qu'une erreur
n'est traitée par aucun rail. Un train n'appelle que les trains écrits **au-dessus** de lui (E110).

## 5.6 Annotations d'étape

Les annotations se placent avant une déclaration (gear, guard, emit, mold, error, enum, ingot, constante).
La liste est **fermée** : toute autre est E125.

| Annotation | Effet |
|---|---|
| `@deprecated('message')` | Sur un gear : chaque appel avertit (W061) |
| `@tap(…)` | Attache un effet sans changer la valeur |
| `@before(contrôle)` | Contrôle avant le corps ; une réponse non nulle **remplace** le corps |
| `@async`, `@fire`, `@sync`, `@task` | Asynchrone (chapitre 9) |
| `@trusted` | Contrat de confiance autour d'`unsafe` / `cpp` (chapitre 12) |
| `@checked`, `@unchecked` | Mode de débordement du corps d'un gear |
| `[clé, clé: valeur]` | Métadonnées pour les outils, ignorées du compilateur |

`@tap(valeur -> cible)` : `before` s'exécute avant le gear (`$` = premier paramètre), `after` (défaut) après (`$` =
valeur renvoyée) ; les taps s'exécutent de haut en bas ; un tap n'altère jamais la valeur. Un tap a un effet : le
gear ne peut donc pas être `pure` (E125), ni générique, ni avoir de paramètre `mut` ou `this`. `-> console` n'écrit
**pas** de fin de ligne (écrivez `std.writeLine(…)` dans un tap pour en avoir une).

```rgl
@tap(before, `entrée {$}` -> console)
@tap(`sortie {$}` -> console)
gear doubler(int n): int => n * 2;
```

**Annotations déclarées** : `annotation exigeRole(params [Role] roles) = @before(denyUnless(roleCourant, roles));`
puis `@exigeRole(Role.Admin)` devant un gear. Elle est développée à la compilation, ses paramètres se lisent comme
des constantes dans son corps.
