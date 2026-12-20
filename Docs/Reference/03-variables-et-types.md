# 3. Variables, types et valeurs

RGL est **statiquement typé** : chaque valeur a un type connu à la compilation. `var` déduit le type de la valeur
initiale, il ne rend jamais la variable dynamique.

## 3.1 Déclarer

<!-- test: body -->
```rgl
int age: 25;              // type explicite
string nom: 'Alice';
var actif: true;          // déduit : bool
const int MAXIMUM: 100;   // constante

int? absent: null;        // un type nullable doit être écrit
[int] vide: [];           // un tableau vide aussi

std.writeLine(`{nom} {age} {actif} {MAXIMUM}`);
```
```text
Alice 25 true 100
```

- `var x: null;` est **E001** (type impossible à déduire) : écrivez le type.
- Une variable doit avoir une valeur initiale : `int a;` est E006.
- Réaffecter une constante est E005.
- Une valeur entière trop grande pour `int` est un `long` (`var` ne sait pas la deviner : E001, écrivez le type).
- Où déclarer : dans un gear, une lambda ou un bloc. Au **niveau du fichier**, seules les constantes (`const`),
  les gears et le train sont permis (E053 sinon) ; les constantes viennent en tête, avant gears et train (E054).

### Réaffecter, libérer

<!-- test: body -->
```rgl
int compteur: 0;
compteur <- 1;
compteur +<- 2;      // aussi -<-  *<-  /<-
increment compteur;  // et decrement
increment<5> compteur;

var valeur: 42;
undefine valeur;                        // le nom devient inutilisable (E006 si on le relit)
string valeur: 'nouvelle variable';     // redéclarer avertit : W001
std.writeLine(`{compteur} {valeur}`);
```
```text
9 nouvelle variable
```

### Portée

Un bloc `{ … }` ouvre une portée. Un nom est visible **après** sa déclaration. Redéclarer un nom dans le même bloc est
E044 ; masquer un nom d'un bloc englobant, ou un paramètre, avertit (W009). Un nom ne doit pas être aussi celui d'un
gear, mold, enum, ingot ou fichier importé du même fichier (E103).

## 3.2 Types primitifs

| Famille | Types |
|---|---|
| Entiers signés | `byte` (8 bits), `short` (16), `int` (32), `long` (64) |
| Entiers non signés | `ubyte`, `ushort`, `uint`, `ulong` |
| Flottants | `float` (32 bits), `double` (64 bits) |
| Booléen | `bool` |
| Texte | `string` (immuable), `mstring` (modifiable) |
| Symbole | `symbol` : littéral `§nom`, interné, comparé par identité |
| Octets | `bytes` (`[ubyte]`) |
| Temps | `duration`, `datetime` |
| Expression régulière | `regex` |
| Flux de fichier | `FileStream` |
| Rien | `void` |
| Bas niveau (`unsafe`) | `char`, `ptr<T>`, `uptr<T>` |

Bornes : `int.min`, `int.max`, `uint.max`, `long.min`, `ulong.max`, `byte.min`… (pour `float` et `double`,
`min` est la plus petite valeur **finie**, la plus négative).

Les entiers débordent selon la clé `overflow` du manifeste : `"checked"` (défaut) arrête le programme avec
« débordement d'entier » et la position RGL ; `"unchecked"` boucle modulo. Une division ou un reste par zéro
s'arrête toujours ; un décalage hors largeur s'arrête en `checked`.

### Entiers bornés

<!-- test: body -->
```rgl
int<0..100> pourcentage: 75;
std.writeLine(pourcentage);
```
```text
75
```

Une valeur connue hors bornes est E086 à la compilation ; sinon la borne est contrôlée à l'exécution (arrêt ou
échec d'un guard `CastError`). Les bornes peuvent être négatives : `int<-5..5>`. La std fournit `percent`
(entier de 0 à 100).

### Chaînes, symboles, octets

<!-- test: body -->
```rgl
string s: 'bonjour';
std.writeLine(s.length);      // 7 : des caractères Unicode, pas des octets
std.writeLine(s[0]);          // b
std.writeLine(s[-1]);         // r  (index négatif = depuis la fin)
std.writeLine(s + ' !');

symbol a: §pret;
symbol b: §pret;
std.writeLine(a eq b);

bytes octets: 'héé' as bytes;
std.writeLine(octets.length);
```
```text
7
b
r
bonjour !
true
5
```

### Durées et dates

`duration` compte des millisecondes (suffixes `ms`, `s`, `min`, `h`) ; `datetime` est un instant **UTC**
(millisecondes depuis 1970). Il n'y a pas de littéral de date : `std.parseDateTime('2026-10-27T10:30:00Z')`
(`datetime?`), `std.dateTime(2026, 10, 27, 10, 30)` ou `std.now()`.

Opérations : `durée ± durée`, `durée * entier`, `durée / entier`, `durée / durée` (un `long`), `date ± durée`,
`date - date` (une durée), comparaisons. `date + 5` n'existe pas (écrivez `5ms`). `d as long` donne les
millisecondes, `n as datetime` en fait une date. Une date s'écrit en texte en ISO 8601 UTC.

<!-- test: body -->
```rgl
datetime debut: std.dateTime(2026, 10, 27, 10, 30) ?? std.now();   // dateTime rend un datetime?
var plus: debut + 2h;
std.writeLine(plus);
std.writeLine(plus - debut);
```
```text
2026-10-27T12:30:00Z
7200000ms
```

## 3.3 Conversions

| Forme | Sens |
|---|---|
| `x as T` | Conversion autorisée sans échec attendu (élargissement, brand, bornes connues…) |
| `x as? T` | Rend `T?` : `null` si la conversion est impossible |
| `x as! T` | Convertit ou **fait échouer le guard** (`CastError`) ; seulement dans un guard (E060) |

<!-- test: body -->
```rgl
int entier: 42;
double decimal: entier as double;
int? nombre: '123' as? int;
int? mauvais: 'abc' as? int;
int valeur: nombre ?? 0;
std.writeLine(`{decimal} {valeur} {mauvais ?? -1}`);
std.writeLine(3.9 as int);
```
```text
42.0 123 -1
3
```

- Texte vers nombre : seulement `as?` ou `as!` (`as` seul est E085).
- Flottant vers entier : tronque vers zéro, et arrête le programme si la valeur sort de l'intervalle ou vaut NaN.
- Entier vers entier plus étroit : selon `overflow`, `as` contrôle ou tronque ; `as!` contrôle toujours.
- `x as string` écrit la valeur en texte (nombres, dates, enums…).
- `texte as bytes` est toujours possible ; `octets as? string` rend `null` si l'UTF-8 est invalide ; `octets as! string`
  fait échouer le guard.
- Convertir vers le même type avertit (W013).

## 3.4 Mutabilité

`mut` autorise la **modification du contenu** (éléments d'un tableau, champs d'un mold, valeurs d'un dictionnaire),
en profondeur. Seulement sur des tableaux, molds et dictionnaires, écrit devant `var` ou devant le type, jamais sur
une constante. Réaffecter la variable entière reste toujours permis, `mut` ou non.

<!-- test: body -->
```rgl
[int] lectureSeule: [0, 1, 2];
mut [int] modifiable: [0, 1, 2];
modifiable[0] <- 5;                 // lectureSeule[0] <- 5 serait E013

[int] valeurs: [1, 2];
valeurs <- [3, 4];                  // réaffecter la variable est permis

mut var copie: modifiable;          // copie : modifier copie ne touche pas modifiable
copie[1] <- 99;
std.writeLine(modifiable);
std.writeLine(copie);
```
```text
[5, 1, 2]
[5, 99, 2]
```

Toute affectation **copie**, sauf quand la source n'est plus lue ensuite : le compilateur déplace alors la valeur
(`std::move`) de lui-même. `push` et `add` sur une variable **locale** n'exigent pas `mut`.

### Paramètres `mut`

Un paramètre `mut` permet au gear de modifier la variable de l'appelant. Rien ne s'écrit à l'appel, l'éditeur
affiche `mut` en indice. L'argument doit être une variable `mut` du type exact, jamais deux fois dans le même
appel (E102). Un gear avec un paramètre `mut` ne peut pas être `pure` (E122) ni servir de lambda.

<!-- test: run -->
```rgl
gear remplacerPremier(mut [int] valeurs): void {
    valeurs[0] <- 99;
}

emit principal(): uint {
    mut [int] nombres: [1, 2, 3];
    remplacerPremier(nombres);
    std.writeLine(nombres);
    return 0;
}

!train |> principal;
```
```text
[99, 2, 3]
```

### Déplacer : `::` et `<-|`

<!-- test: body -->
```rgl
mut [int] source: [1, 2, 3];
var destination:: source;      // « source » n'est plus utilisable
[int] a: [1, 2, 3];
[int] b: [];
b <-| a;                       // « a » est libérée
std.writeLine(destination);
std.writeLine(b);
```
```text
[1, 2, 3]
[1, 2, 3]
```

Le nom source est libéré dans tous les cas (le relire est E006). Le compilateur déplace réellement la valeur quand il
le peut ; s'il doit copier (constante, paramètre, capture d'une lambda) il avertit W014. Pour garder la source,
utilisez `:` ou `<-`.

## 3.5 Valeurs `null`, voir chapitre 6

`T?` représente « un `T` ou `null` » ; `??`, `?.`, `?°` et le suivi de `x not eq null` sont décrits au chapitre 6.
