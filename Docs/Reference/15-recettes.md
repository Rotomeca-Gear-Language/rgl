# 15. Recettes : « comment faire … ? »

Chaque recette `run` a été exécutée ; la sortie donnée est la sortie réelle. Les chapitres entre parenthèses détaillent le sujet.

## 15.1 Écrire et lire de la sortie (ch. 8)

<!-- test: run -->
```rgl
emit principal(): uint {
    string nom: 'Ada';
    int age: 36;
    std.writeLine(`{nom} a {age} ans`);
    std.write('sans fin de ligne');
    std.writeLine('');
    return 0;
}

!train |> principal;
```
```text
Ada a 36 ans
sans fin de ligne
```

Lire une ligne : `var l <- console;` (dans un guard : lecture d'un fichier, `var t <- raw 'a.txt';`).

## 15.2 Transformer une liste (ch. 7)

<!-- test: run -->
```rgl
emit principal(): uint {
    [int] n: [5, 3, 8, 1];
    std.writeLine(n.sorted());
    std.writeLine(n.filter((x) => x > 2));
    std.writeLine(n.sum());
    std.writeLine(n ||> (x) => x * x);
    std.writeLine(n.any((x) => x > 7));
    return 0;
}

!train |> principal;
```
```text
[1, 3, 5, 8]
[5, 3, 8]
17
[25, 9, 64, 1]
true
```

## 15.3 Gérer une erreur sans exception (ch. 5)

Un guard peut échouer ; le rail reçoit l'erreur et décide.

<!-- test: runfail -->
```rgl
use <Errors> only {Exception};

guard inverser(int n): int {
    if (n eq 0) {
        fail 'division par zéro';
    }
    return 100 / n;
}

emit afficher(int valeur): uint {
    std.writeLine(valeur);
    return 0;
}

emit signaler(Exception e): uint {
    std.writeLine(`erreur : {e.message}`);
    return 1;
}

train 0 |> inverser !> [signaler] |> afficher;
```
```text
erreur : division par zéro
```

Le code de sortie est celui du rail (ici 1).

## 15.4 Structurer des données avec un mold (ch. 6)

<!-- test: run -->
```rgl
mold Point {
    double x;
    double y;
}

gear decaler(Point p, double dx): Point => p with {x: p.x + dx};

emit principal(): uint {
    Point a: {x: 1.0, y: 2.0};
    Point b: decaler(a, 3.5);
    std.writeLine(`{a.x} -> {b.x}`);
    return 0;
}

!train |> principal;
```
```text
1.0 -> 4.5
```

## 15.5 Lire du JSON typé (ch. 8)

Dans un guard : `Config c <- json 'config.json';` (le type du mold dit la forme ; un champ absent prend le défaut du mold, une valeur du mauvais type est une `ParseError`). Écrire : `c -> json 'sortie.json';`. Un JSON connu à la compilation se lit comme constante : `import json settings;` puis `settings.nom`.

## 15.6 Récupérer les arguments de la ligne de commande (ch. 5)

`train(args)` avec un train `([string] args): uint` : `rgl exec main.rgl -- a b c`. Le code de sortie est la valeur de `$ n` ou du `return`.

## 15.7 Tester son code (ch. 13)

Un fichier `nom.test.rgl` n'est jamais pris pour l'entrée du projet ; `std/Test.forge` fournit les assertions. Lance-le avec `rgl exec nom.test.rgl` : le code `0` est un succès, un échec écrit « ÉCHEC (…) » sur la sortie d'erreur.

## 15.8 Faire de l'asynchrone (ch. 9)

`@async gear f(): T` démarre tout de suite et rend une promesse ; `await p` donne `T ! AsyncException`. `whenAll`, `whenAny`, `sleep(durée)`, `cancel p;`. Pour du calcul sur un autre fil : `@task` ou `task f(x)`.

## 15.9 Appeler du C ou du C++ (ch. 12)

- Un en-tête C : `forge: native` + `header:`, puis `import MonLib;`.
- Une classe C++ : `forge: descriptor` (`rgl descriptor en-tête --class ns::Classe` écrit le squelette).
- Un guard écrit en C++ : `guard f(string s): string;` + `f.rgl.cpp` à côté.
- Une expression C++ locale : `cpp { … }(Type nom: valeur): Retour` (autorisation `cpp-trust` hors std).

## 15.10 Publier et réutiliser des paquets (ch. 10)

`rgl init --package`, `rgl publish --dry-run`, puis `rgl publish` (tag Git `vX.Y.Z`) ; côté utilisateur : `rgl add github.com/alice/json@1.2.0`, `import package json;`, `rgl restore`, `rgl tree`.

## 15.11 Servir une page web (ch. 14)

`rgl init --web`, ou à la main : `Web.createServer |> Home.mount('/', props) |> Web.listen`.

## 15.12 Mesurer et alléger (ch. 11)

`rgl compile --release` (vitesse) ou `--release=size` (taille), `--count-allocations`, `--explain-optimizations`, `--explain-vectorization`, `--emit-asm`. Mode strict pour les trains : `"safe": true` dans `rgl.json`.
