# 6. Molds, enums, ingots, nullables, unions, résultats et collections

## 6.1 Molds

Un **mold** est un type composé de champs, proche d'une structure. Le typage est **structurel** (comme TypeScript) :
une valeur qui a plus de champs que prévu est acceptée (elle ne garde que les champs attendus) ; un champ manquant
doit avoir un défaut (un champ nullable vaut `null`).

<!-- test: run -->
```rgl
mold Point {
    int x;
    int y;
}

mold Position {
    int x;
    int y;
}

mold Personnage {
    ...Position;            // reprend les champs de Position
    string nom;
    int niveau: 1;          // défaut connu à la compilation
}

emit principal(): uint {
    Point p: {x: 10, y: 20};
    mut Point mobile: {x: 10, y: 20};
    mobile.x <- 15;

    Personnage hero: {x: 0, y: 0, nom: 'Aria'};     // niveau vaut 1
    var deplace: p with {x: 99};                    // copie modifiée

    std.writeLine(`{p.x} {mobile.x} {hero.niveau} {deplace.x} {p.x}`);
    std.writeLine(hero);
    return 0;
}

!train |> principal;
```
```text
10 15 1 99 10
{x: 0, y: 0, nom: "Aria", niveau: 1}
```

- Une valeur s'écrit `{champ: valeur}` ; `{x}` abrège `{x: x}` ; `new Point {…}` nomme le type ; `{...p, x: 3}` étale.
- Un type **anonyme** s'écrit `{int x, int y}` ; deux types anonymes de même forme sont le même type, quel que soit
  l'ordre des champs.
- Un mold s'écrit en texte (`{p}`) : `{x: 10, y: 20}`.
- Les défauts sont des constantes connues à la compilation (E072 sinon) ; un nullable sans défaut vaut `null`.
- Un mold ne peut pas se contenir lui-même (E073), sauf à travers un tableau.
- Champ inconnu dans une valeur écrite : E003 ; accès à un champ inexistant : E074 ; modifier un champ d'une variable
  non `mut` : E013.

### `with` : copie avec modifications

`a with {x: 10}` fabrique une copie. Les chemins sont permis : `p with {pos.x: 3, cells[i]: State.J1}` ; les changements
s'appliquent dans l'ordre écrit et leurs valeurs lisent les variables d'**avant** (`p with {hp: p.hp - 1}`).

### Génériques

<!-- test: decl -->
```rgl
mold Paire<T, U> {
    T premier;
    U second;
}

gear pure echanger<T, U>(Paire<T, U> p): Paire<U, T> => {premier: p.second, second: p.premier};
```

### Opérateurs, conversions et index

Un mold déclare dans son corps ses opérateurs : `[pure] Type opérateur(paramètres) { … }` pour
`+ - * / % eq < > bitand bitor bitxor shl shr` (et `-` unaire). `not eq` se déduit de `eq`, `<=` de `<` et `eq`, `>=` de
`>` et `eq`. `<` sans `>` (ou l'inverse) est E010 ; un opérateur doit avoir le mold parmi ses opérandes (E118). Un opérateur
n'est pur que s'il l'écrit.

<!-- test: run -->
```rgl
mold Vec3 {
    double x;
    double y;
    double z;
}

mold Vec2 {
    double x;
    double y;

    pure Vec2 +(Vec2 a, Vec2 b) { return {x: a.x + b.x, y: a.y + b.y}; }
    pure Vec2 *(Vec2 a, double k) { return {x: a.x * k, y: a.y * k}; }
    pure Vec2 -(Vec2 a) { return {x: -a.x, y: -a.y}; }
    Vec3 implicit(Vec2 v) { return {x: v.x, y: v.y, z: 0.0}; }
}

emit principal(): uint {
    Vec2 a: {x: 3.0, y: 4.0};
    Vec2 b: {x: 1.0, y: -2.0};
    Vec2 s: a + b;
    Vec2 d: a * 2.0;
    Vec2 n: -a;
    Vec3 e: a;                         // conversion implicite Vec2 -> Vec3
    std.writeLine(`{s.x},{s.y} {d.x},{d.y} {n.x} {e.z}`);
    return 0;
}

!train |> principal;
```
```text
4.0,2.0 6.0,8.0 -3.0 0.0
```

- Une conversion se déclare **dans le mold de départ** : `TypeArrivée implicit(Mold v) { … }` (le type d'arrivée d'abord,
  puis `implicit` ou `explicit`, puis le paramètre, qui est du mold ; vers le même type : E118). `implicit` s'applique partout où un type est attendu ; `explicit` seulement avec `as`. Elle passe
  avant la conversion structurelle.
- Un mold peut déclarer une lecture d'index `pure T [P i] { … }` (lue par `m[i]`, `this` = le mold) et une écriture
  `mut T [P i] { … }` (`m[i] <- v`, la valeur écrite s'appelle `value`).
- Un mold qui contient une lambda n'a pas d'égalité.

### Erreurs

Un `error` est un mold qui reçoit en plus les champs `message` (« échec » par défaut) et `where` (la position du `fail`).
Tout mold qui possède `string message` et `string where` est une erreur.

```rgl
error NonTrouve {
    string nom;
}
```

### `soa mold`

`soa mold Nom { [T] a; [U] b; }` : chaque champ est un tableau dynamique (une colonne). Les opérateurs `|S|>` et
`||S|>` appellent un gear à chaque rang (la valeur de chaque colonne dans le paramètre du même nom). Voir le
chapitre 11 pour les représentations mémoire.

## 6.2 Enums

<!-- test: run -->
```rgl
enum Element { Feu, Eau, Terre }

enum Code: int { Ok: 200, Absent: 404 }

emit principal(): uint {
    Element e: Element.Feu;
    Code c: Code.Absent;
    std.writeLine(e);
    std.writeLine(c);
    std.writeLine(c eq Code.Ok);
    return 0;
}

!train |> principal;
```
```text
Feu
Absent
false
```

- Un enum s'écrit en texte par le **nom** de la variante. `as` ne le convertit pas en son type sous-jacent (E085).
- Type sous-jacent : n'importe quel primitif ; sans type écrit, le plus petit entier qui numérote les variantes.
- Les valeurs s'écrivent pour **toutes** les variantes ou aucune (E084) ; elles sont uniques et constantes.
- Un `match` ou un `switch` sur un enum doit couvrir toutes les variantes (E082 pour `match`, W012 pour `switch`).
- Un enum vide, une variante en double : E083.

## 6.3 Ingots : des types distincts

Un **ingot** crée un type distinct fondé sur un autre ; il ne se confond avec aucun autre.

<!-- test: run -->
```rgl
ingot UserId: int;

gear pure suivant(UserId id): UserId => UserId(id° + 1);

emit principal(): uint {
    UserId u: UserId(42);
    int brut: u°;                    // ° donne la valeur sous-jacente
    UserId v: suivant(u);
    std.writeLine(`{brut} {v}`);
    return 0;
}

!train |> principal;
```
```text
42 43
```

- Seule une **constante** entre implicitement dans un ingot ; sinon `UserId(valeur)`.
- `u°` sort de l'ingot ; `u °<- 4` y écrit.
- Un calcul entre ingots de même type garde la marque ; mélanger un ingot avec autre chose qu'une constante est E040.
- Un ingot s'écrit en texte comme sa base ; il peut reposer sur n'importe quel type (un mold : ses champs se lisent).
- Un ingot ne peut pas contenir lui-même (E089) ni porter le nom d'un gear.

## 6.4 Nullables

`T?` est « un `T` ou `null` ». Jamais `T??` (E077).

<!-- test: run -->
```rgl
mold Boite {
    int largeur;
}

gear longueur(string? texte): int {
    if (texte eq null) {
        return -1;
    }
    return texte.length as int;          // ici texte est un string : le test est suivi
}

emit principal(): uint {
    string? nom: null;
    int? n: '123' as? int;
    std.writeLine(`{n ?? 0} {nom ?? 'inconnu'} {longueur('abc')} {longueur(null)}`);
    Boite? boite: null;
    std.writeLine(boite?.largeur);       // null : accès sûr à un champ de mold
    return 0;
}

!train |> principal;
```
```text
123 inconnu 3 -1
null
```

- Après `if (x eq null) { return …; }` ou `if (x not eq null) { … }`, `x` s'utilise comme un `T` ; une affectation de `null` ou
  d'un `T?` ré-élargit le type. Utiliser un `T?` sans test est une erreur qui explique comment le tester.
- `a ?? b` : `b` si `a` est `null`. `a ?° b` : `b` si `a` est vide (chaîne, tableau sans élément, mold sans champ).
  W011 quand la gauche n'est jamais nulle/vide.
- `a?.champ` : `null` si `a` est `null`. Il ne lit que les **champs de molds** : `s?.length` sur un `string?` est E074 ;
  écrivez `s ?? ''` ou testez `s eq null`.
- Un nullable est `std::optional` en C++ ; pour les `bool`, enums et entiers bornés dont le compilateur connaît une valeur
  inutilisée, il tient dans la taille du type (pas d'indicateur supplémentaire).

## 6.5 Unions

`int | string` : l'un **ou** l'autre. Pas de `null` dans une union (E078) ; la valeur entre par son type exact
ou par le seul membre qui l'accepte (ambigu : E003).

<!-- test: run -->
```rgl
gear pure decrire(int | string valeur): string => match (valeur) {
    int nombre |> `un nombre : {nombre}`;
    string texte |> `un texte : {texte}`;
};

gear pure partiel(int | string | bool v): string => match (v) {
    int i |> 'entier';
    default reste |> match (reste) { string s |> s; bool b |> 'booléen'; };
};

emit principal(): uint {
    std.writeLine(decrire(42));
    std.writeLine(decrire('RGL'));
    std.writeLine(partiel(true));
    return 0;
}

!train |> principal;
```
```text
un nombre : 42
un texte : RGL
booléen
```

`match` doit couvrir tous les membres (E082) ou avoir un `default` — `default reste |> …` nomme « le reste » de l'union.
Une union dont tous les membres sont des molds ayant un champ permet `v.champ` (typé par le champ ou l'union de ses types).

## 6.6 Résultats `T ! E`

Une réussite `T` ou une erreur `E`, comme `Result` de Rust. On les construit par `ok(v)` et `err(e)` et on les examine
par `match`.

<!-- test: run -->
```rgl
gear pure diviser(int a, int b): int ! string =>
    b eq 0 ? err('division par zéro') : ok(a / b);

gear pure afficher(int ! string r): string => match (r) {
    ok valeur |> `quotient = {valeur}`;
    err raison |> `erreur : {raison}`;
};

emit principal(): uint {
    std.writeLine(afficher(diviser(10, 2)));
    std.writeLine(afficher(diviser(1, 0)));
    std.writeLine(diviser(9, 3) ?? -1);      // ?? donne la valeur ou le repli
    return 0;
}

!train |> principal;
```
```text
quotient = 5
erreur : division par zéro
3
```

Un résultat est une **valeur** qu'on transporte et inspecte ; utilisez un **guard** quand l'échec doit dérouter le
train vers un rail. Un `var` ne peut pas tenir un `ok(…)` seul : le type de l'autre côté est inconnu (E001).
La std ajoute `isOk`, `valueOf`, `errorOf`, `mapOk`, `mapError`, `andThen`, `orElse` (module `Results`).

## 6.7 Tableaux

| Type | Sens |
|---|---|
| `[T]` | Taille variable |
| `[T;N]` | Taille fixe `N` (connue à la compilation) |
| `[T;N..M]` | Taille bornée entre `N` et `M` |
| `[T+]` | Non vide |

<!-- test: run -->
```rgl
emit principal(): uint {
    [int] nombres: [10, 20, 30];
    std.writeLine(`{nombres[0]} {nombres[-1]} {nombres.length}`);

    [int] debut: [1, 2];
    [int] suite: [...debut, 3, 4];        // étalement
    std.writeLine(suite);

    mut [int] pile: [];
    pile.push(1);
    pile.push(2);
    std.writeLine(pile);

    [int; 3] fixe: [1, 2, 3];
    std.writeLine(fixe.length);
    return 0;
}

!train |> principal;
```
```text
10 30 3
[1, 2, 3, 4]
[1, 2]
3
```

- Index négatif = depuis la fin ; `a[i]` hors limites **arrête** le programme (ou fait échouer le guard) : jamais silencieux.
  Un index connu hors limites est E086.
- `.length` est un `uint`. `push(v)` ajoute à la fin (E040 sur `[T;N]` et `[T+]`).
- Un tableau `[mold]` est rangé **en colonnes** (SoA) par le compilateur quand c'est avantageux ; invisible à l'écriture.
- Convertir entre sortes : `as` (sûr vers `[T]`), `as?` (nullable), `as!` (guard).
- Un intervalle : `[1..5]` (bornes incluses), `[1..<5]` (fin exclue), `[0..10 by 2]`, `[10..0]` descend ; entiers seulement.

## 6.8 Dictionnaires

`[K:V]` ; les clés doivent être ordonnables : entier, `bool`, `string`, `symbol`, enum ou ingot de ceux-ci
(E093). Une clé écrite en double est E094. `[:]` est le dictionnaire vide.

<!-- test: run -->
```rgl
emit principal(): uint {
    mut [string:int] scores: ['Alice': 10, 'Bob': 20];
    scores['Alice'] <- 15;
    scores.add('Charlie', 30);

    std.writeLine(scores.has('Alice'));
    std.writeLine(scores.getOr('Inconnu', 0));
    std.writeLine(scores['Bob']);
    std.writeLine(scores.length);
    return 0;
}

!train |> principal;
```
```text
true
0
20
3
```

`d[k]` d'une clé absente s'arrête (ou fait échouer le guard) comme un index ; `getOr` donne un repli. `add` sur une clé
existante s'arrête. Méthodes : `has`, `keys()`, `values()`, `put(k, v)` et `without(k)` (rendent un **nouveau**
dictionnaire), et les extensions de la std (`getOr`, `remove`, `entries`, `merge`, `filter`, `firstKey`…).

## 6.9 Tuples

<!-- test: run -->
```rgl
emit principal(): uint {
    (int, string) resultat: (42, 'réponse');
    (int x, int y) nomme: (3, 4);
    std.writeLine(`{resultat.Item1} {resultat.Item2} {nomme.x} {nomme.y}`);
    return 0;
}

!train |> principal;
```
```text
42 réponse 3 4
```

Les éléments s'appellent `Item1`, `Item2`… ; les noms ne font pas partie du type.
