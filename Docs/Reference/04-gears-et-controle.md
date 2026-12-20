# 4. Gears, conditions et génériques

## 4.1 Les gears

Un **gear** est la fonction de RGL. Les gears se déclarent au premier niveau d'un fichier (jamais dans un autre gear),
dans n'importe quel ordre.

<!-- test: run -->
```rgl
gear additionner(int a, int b): int {
    return a + b;
}

gear pure doubler(int v): int => v * 2;     // forme courte : => expression;

emit principal(): uint {
    std.writeLine(additionner(2, 3));
    std.writeLine(doubler(21));
    return 0;
}

!train |> principal;
```
```text
5
42
```

Une fonction qui ne renvoie rien a le type `void`. Un gear qui n'est pas `void` ne doit **jamais** pouvoir finir sans
`return` (E056).

Les mots qui introduisent une étape de train :

| Mot | Rôle |
|---|---|
| `gear` | Transforme une valeur ; ne peut pas échouer |
| `guard` | Transforme une valeur et **peut échouer** (`fail`, `done`, `as!`, lecture de fichier) |
| `emit` | Étape terminale : rend le code de sortie d'un train |
| `train` | L'enchaînement lui-même (chapitre 5) |

### Gears purs

`gear pure` n'effectue aucune entrée-sortie, n'appelle que des gears `pure` et n'a pas de paramètre `mut` (E122).
Le compilateur le vérifie (E057 sinon, E066 pour une entrée-sortie).

```rgl
gear pure doubler(int valeur): int => valeur * 2;
```

### Paramètres par défaut

La valeur par défaut est une **expression évaluée dans le gear appelé** : elle peut lire les paramètres qui la
précèdent. Un paramètre avec défaut vient après ceux qui n'en ont pas (E120). Quatre valeurs spéciales sont
remplies **chez l'appelant** : `__CALLER__` (nom du gear, du train ou `lambda` qui appelle), `__WHERE__`
(`fichier:ligne:colonne`), `__FILE__`, `__LINE__` (entier).

<!-- test: run -->
```rgl
gear pure saluer(string nom, string prefixe: 'Bonjour'): string => `{prefixe} {nom}`;

gear tracer(string message, string ou: __CALLER__): string => `[{ou}] {message}`;

emit principal(): uint {
    std.writeLine(saluer('Alice'));
    std.writeLine(saluer('Bob', 'Salut'));
    std.writeLine(tracer('démarrage'));
    return 0;
}

!train |> principal;
```
```text
Bonjour Alice
Salut Bob
[principal] démarrage
```

### Paramètres multiples : `params`

`params [T] nom` en dernier paramètre ramasse les arguments en trop dans un tableau. On peut aussi passer
directement un tableau. E134 si `params` n'est pas dernier, pas un tableau dynamique, ou combiné avec `mut`,
`this` ou un défaut.

<!-- test: run -->
```rgl
gear compter(params [int] valeurs): uint => valeurs.length;

emit principal(): uint {
    std.writeLine(compter());
    std.writeLine(compter(1, 2, 3));
    std.writeLine(compter([4, 5]));
    return 0;
}

!train |> principal;
```
```text
0
3
2
```

### Surcharges

Plusieurs gears peuvent porter le même nom si leurs paramètres suffisent à choisir une signature. Le **type de
retour, les noms, `mut` seul et la sorte** (gear/guard/emit) ne distinguent pas deux signatures (E055). Choix
d'une candidate : celles qui acceptent le nombre et les types d'arguments, puis le moins de conversions implicites,
le moins de défauts utilisés, une liste ordinaire avant `params`, une signature non générique avant une générique.
Deux meilleures candidates : E152 — un `as` explicite lève le doute (`f(1 as long)`).

<!-- test: run -->
```rgl
gear pure parse(string text): int? => text as? int;
gear pure parse(int value): string => `{value}`;

emit principal(): uint {
    int? n: parse('42');
    string s: parse(42);
    std.writeLine(`{n ?? 0} {s}`);
    return 0;
}

!train |> principal;
```
```text
42 42
```

### Récursion

Un gear peut s'appeler lui-même. Un cycle d'appels est signalé W010 et protégé par une limite de profondeur
(`"recursion"` du manifeste : 200 par défaut ou `"infinite"`) : au-delà, le programme s'arrête. Un gear dont tous
les appels récursifs sont de la forme `return f(…);` (récursion **terminale**) est écrit comme une boucle : il n'a
alors plus de limite de profondeur.

### Arrêt immédiat : `panic`

`panic 'message';` arrête le programme avec le **code 101**, écrit le message et la position sur la sortie d'erreur
(après avoir vidé la console). Il ne passe par aucun rail et se permet partout, même dans un gear `pure`.

<!-- test: runfail -->
```rgl
gear pure verifier(bool valide): void {
    if (not valide) {
        panic 'Configuration invalide.';
    }
}

emit principal(): uint {
    verifier(false);
    return 0;
}

!train |> principal;
```

## 4.2 Conditions

Une condition est toujours un `bool` : pas de « vrai » implicite pour un entier ou une chaîne.

<!-- test: run -->
```rgl
gear categorie(int age): string {
    if (age < 12) {
        return 'enfant';
    } else if (age < 18) {
        return 'adolescent';
    } else {
        return 'adulte';
    }
}

emit principal(): uint {
    std.writeLine(categorie(30));
    std.writeLine(30 < 18 ? 'mineur' : 'majeur');   // expression conditionnelle
    return 0;
}

!train |> principal;
```
```text
adulte
majeur
```

### `switch`

Les valeurs de `case` sont des **constantes** (E051) uniques (E052). `case 1, 2:` regroupe plusieurs valeurs.
Un cas non vide qui n'en sort pas par `break`, `goto`, `return`, `fail` ou `done` « tombe » dans le suivant et
avertit W003.

<!-- test: run -->
```rgl
gear nom(int niveau): string {
    string r: '';
    switch (niveau) {
        case 1:
            r <- 'débutant';
            break;
        case 2, 3:
            r <- 'intermédiaire';
            break;
        case eval $ > 10:
            r <- 'expert';
            break;
        default:
            r <- 'autre';
            break;
    }
    return r;
}

emit principal(): uint {
    std.writeLine(`{nom(1)} {nom(3)} {nom(50)} {nom(7)}`);
    return 0;
}

!train |> principal;
```
```text
débutant intermédiaire expert autre
```

- `case eval cond:` teste une condition où `$` est la valeur du switch.
- `break` sort du switch ; `break N` sort de N switch imbriqués (W002 si trop profond) ; `break all` sort de tous.
- `goto v` saute vers le cas de valeur `v` (E007 s'il n'existe pas) ; un `goto` peut remonter.
- La valeur d'un switch est **pure** (E050). `switch` marche sur tout type : texte, enum, mold constant…
- Un switch sur un enum qui ne couvre pas toutes les variantes sans `default` avertit W012 ; une variante s'écrit seule
  (`case North:`).

### `match` : sélectionner une valeur

`match` est une expression : chaque bras produit la valeur. Sans `default`, il doit couvrir tous les cas
(variantes d'un enum, `true` et `false`…) : E082 sinon.

<!-- test: run -->
```rgl
enum Element { Feu, Eau, Terre }

gear pure force(Element e): string => match (e) {
    case Element.Feu |> 'brûle';
    case Element.Eau |> 'éteint';
    case Element.Terre |> 'absorbe';
};

gear pure taille(int n): string => match (n) {
    case 1, 2 |> 'petit';
    case eval $ > 10 |> 'grand';
    default |> 'moyen';
};

emit principal(): uint {
    std.writeLine(force(Element.Eau));
    std.writeLine(`{taille(2)} {taille(11)} {taille(5)}`);
    return 0;
}

!train |> principal;
```
```text
éteint
petit grand moyen
```

`match` sert aussi à examiner une **union** et un **résultat** : voir le chapitre 6.

## 4.3 Génériques

Un gear ou un mold générique est un **modèle**, instancié (monomorphisé) pour chaque combinaison d'arguments ; un
générique jamais utilisé n'est pas lié. Seuls `gear` et `mold` sont génériques (pas `guard` ni `emit`).

<!-- test: run -->
```rgl
gear pure identite<T>(T valeur): T => valeur;
gear pure somme<T: number>(T a, T b): T => a + b;

mold Paire<T, U> {
    T premier;
    U second;
}

emit principal(): uint {
    std.writeLine(identite<int>(5));
    std.writeLine(somme(2, 3));
    std.writeLine(somme(1.5, 2.0));
    Paire<int, string> p: {premier: 1, second: 'a'};
    std.writeLine(`{p.premier}{p.second}`);
    return 0;
}

!train |> principal;
```
```text
5
5
3.5
1a
```

- Arguments explicites (`f<int>(x)`) ou déduits des arguments de l'appel.
- Contraintes : `<T: number>`, `<E: error>`, un mold anonyme `<T: {int x}>` (au moins ces champs) → E114 si violée.
- Paramètre **de valeur** : `gear f<int max>(…)` ; il s'écrit toujours à l'appel (E115 sinon).
- `T is X` (types égaux) et `T accept X` (au moins les champs de X) sont des tests **à la compilation** : un `if`
  qui n'en contient que ne lie que la branche prise.
- Au plus 512 instances (E115) ; deux paramètres `number` fixés par des constantes prennent le premier type
  `int`, `long`, `float`, `double` qui les contient.
- Un `Paire<…>` sans arguments est E115, sauf `new Paire {…}` quand les champs permettent de les déduire.

## 4.4 Fonctions comme valeurs : lambdas

Une lambda s'écrit `(int v) => v * 2` ou avec un bloc `(v) => { … }` ; son **type** est `(int) => int` (avec `pure` si
elle est pure : `pure (int) => int`). Elle capture par copie. Un nom de gear peut servir de valeur (`f`).

<!-- test: run -->
```rgl
gear pure appliquer(pure (int) => int f, int x): int => f(x);

emit principal(): uint {
    var doubler: (int v) => v * 2;
    std.writeLine(appliquer(doubler, 21));
    std.writeLine(appliquer((n) => n + 1, 41));
    return 0;
}

!train |> principal;
```
```text
42
42
```

Une lambda ne capture que des variables en lecture ; elle ne peut pas contenir `fail`, `done` (sauf `done valeur;`
d'une accumulation) ni `as!` (E060). Les lambdas dans les parcours : chapitre 7.
