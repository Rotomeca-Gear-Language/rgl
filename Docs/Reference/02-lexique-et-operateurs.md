# 2. Lexique, littéraux et opérateurs

## 2.1 Fichiers source

- UTF-8 strict (un BOM UTF-8 est toléré ; UTF-16 et UTF-32 sont refusés, E029 ; un octet invalide est E028).
- Une instruction se termine par `;`, un bloc s'écrit entre accolades. Les espaces et retours à la ligne n'ont pas de sens.
- Le formateur officiel (`rgl format`) indente de **quatre espaces** et n'a aucun réglage.

## 2.2 Commentaires

```rgl
// Commentaire sur une ligne.

/*
   Commentaire sur plusieurs lignes.
*/

/// Documentation de la déclaration suivante (XML, voir le chapitre 13).
gear exemple(): void {}
```

Exactement trois barres pour la documentation ; `////` reste un commentaire ordinaire.

## 2.3 Identificateurs

Lettres **ASCII**, chiffres et `_`, sans commencer par un chiffre ; 255 caractères au plus (E026). Un nom de
type primitif (`int`, `string`…) ne peut pas servir d'identificateur (E011). La casse compte.

## 2.4 Mots-clés

**Déclarations** : `gear` `pure` `guard` `emit` `unsafe` `train` `mold` `soa` `precast` `ingot` `enum` `descriptor`
`var` `mut` `const` `undefine` `import`

**Contrôle** : `if` `else` `switch` `case` `default` `break` `goto` `match` `return` `fail` `spawn` `await`

**Opérateurs en mots** : `and` `or` `xor` `not` `eq` `is` `as` `new` `delete` `invert` `increment` `decrement`
`post_increment` `post_decrement` `bitand` `bitor` `bitxor` `shl` `shr`

**Littéraux** : `true` `false` `null`

**Types primitifs** : `byte` `ubyte` `short` `ushort` `int` `uint` `long` `ulong` `float` `double` `bool` `string`
`mstring` `symbol` `datetime` `regex` `duration` `bytes` `void` `char` `ptr` `uptr`

Mots **réservés** (toujours une erreur E070, avec ce qu'il faut écrire à la place) : `auto` `class` `friend`
`interface` `override` `private` `protected` `public` `struct` `template` `typedef` `virtual` `try` `catch`
`throw` `for` `while` `do` `continue` `async` `fn` `func` `function` `yield` `contract` `let` `frozen`
`undefined`. Mots présents dans le lexique mais **pas encore pris en charge** : `dyn`, `dyn_enum`, `wrapper`,
`blueprint`.

Mots **contextuels** (ils n'ont un sens qu'à certains endroits ; ailleurs ce sont des noms ordinaires) :
`done` `eval` `all` `by` `with` `ok` `err` `console` `clock` `error` `panic` `extend` `namespace` `export`
`use` `only` `annotation` `params` `implicit` `explicit` `this` `task` `cancel` `raw` `json` `xml` `file`
`custom` `box` `tools` `package` `dataset` `of` `from` `reactive` `param`.

Les symboles `++`, `--` et `?:` sont réservés (E076) : on écrit `increment`, `decrement` et `a ?? b`
ou `c ? x : y`.

## 2.5 Littéraux

| Forme | Exemples | Type |
|---|---|---|
| Entier décimal | `42`, `1_000_000` | `int` (`long` si trop grand, `uint` si le contexte l'attend) |
| Entier en base | `0xFF`, `0b1010`, `0o17` | idem |
| Flottant | `1.5`, `1.5e3`, `3.0` | `double` (s'adapte à `float` si connu) ; `1.` est E024 |
| Booléen | `true`, `false` | `bool` |
| Nul | `null` | pour un type nullable `T?` |
| Chaîne | `'texte'`, `"texte"` | `string` |
| Gabarit | `` `a {x + 1} b` `` | `string` avec interpolation |
| Symbole | `§pret` | `symbol` |
| Durée | `250ms`, `2s`, `1.5s`, `3min`, `1h` | `duration` |
| Regex | `/\d+/gi` | `regex` |
| Tableau | `[1, 2, 3]`, `[...a, 4]` | `[T]` |
| Intervalle | `[1..5]`, `[1..<5]`, `[0..10 by 2]` | `[T]` / `[T;N]` |
| Dictionnaire | `['a': 1, 'b': 2]`, `[:]` | `[K:V]` |
| Tuple | `(1, 'a')`, `(x: 1, y: 2)` | `(T, U)` |
| Mold | `{x: 1, y: 2}`, `new Vec2 {x: 1.0, y: 2.0}` | un mold |

Il n'y a pas de suffixe `f` : `1.5` est converti en `float` quand le contexte l'attend (E027 pour un suffixe inconnu).

### Chaînes

Entre apostrophes **ou** guillemets. Les deux sont des `string` ; `+` les concatène.

| | `'…'` | `"…"` | `` `…` `` |
|---|---|---|---|
| Séquences d'échappement (`\n`, `\t`…) | **non** (texte brut) | oui | oui |
| Interpolation `{expr}` | non | non | oui |

Dans `"…"` et `` `…` `` : `\n \t \r \0 \a \b \f \v \\ \" \' \xHH \u{1F600}` ; dans un gabarit aussi `` \` ``, `\{` et `\}`.
Seul le gabarit (`` `…` ``) peut s'étendre sur plusieurs lignes ; une chaîne entre apostrophes ou guillemets
doit se fermer sur la même ligne (E021).

<!-- test: body -->
```rgl
string brut: 'a\nb';          // reste « a\nb » : pas d'échappement entre apostrophes
string tab: "x\ty\u{e9}";      // tabulation et é
int n: 6;
string t: `n = {n * 7}, accolade : \{`;
std.writeLine(brut);
std.writeLine(tab);
std.writeLine(t);
```
```text
a\nb
x	yé
n = 42, accolade : {
```

`{…}` dans un gabarit accepte n'importe quelle expression (appels, gabarits imbriqués, ternaire). Chaque valeur
interpolée est une `string`, un nombre ou un `bool` (E040 sinon) ; un mold qui possède un `rgl_write`
(donc tout mold sans lambda) s'écrit comme `{nom: "Héros", niveau: 1}`.

`'bonjour'.length` vaut 7 : la longueur compte des **caractères Unicode**, pas des octets ; `s[i]` rend un `string`
d'un caractère et `s[-1]` le dernier.

### Durées

Suffixes `ms`, `s`, `min`, `h` ; une durée est un nombre entier de millisecondes (`1.0005s` est E126).

<!-- test: body -->
```rgl
duration a: 250ms;
duration b: 2s;
duration total: a + b;
std.writeLine(total);
std.writeLine(total / 1s);
```
```text
2250ms
2
```

## 2.6 Opérateurs

### Arithmétique et comparaison

| Opérateur | Sens |
|---|---|
| `+ - * / %` | Arithmétique (`+` concatène aussi des `string`) ; `-x` unaire |
| `eq`, `not eq` | Égalité, différence (jamais `==` ni `!=`) |
| `< > <= >=` | Comparaisons |
| `and or xor not` | Logique (jamais `&&` ni `||`) |
| `bitand bitor bitxor shl shr` | Bit à bit et décalages |
| `invert x` | `not` sur un `bool`, complément bit à bit sur un entier |
| `increment x`, `decrement x` | Modifie une variable ; `increment<5> x` ajoute 5 |
| `post_increment x`, `post_decrement x` | Rend l'ancienne valeur, puis modifie |
| `c ? a : b` | Conditionnelle ; la condition est un `bool` |
| `a ?? b` | `a` s'il n'est pas `null`, sinon `b` |
| `a ?° b` | `a` s'il n'est pas « vide » (chaîne, tableau), sinon `b` |
| `a?.champ` | Accès sûr : `null` si `a` est `null` |
| `x as T`, `x as? T`, `x as! T` | Conversion ; `as?` rend un nullable ; `as!` fait échouer un guard |
| `u°` | Valeur sous-jacente d'un ingot |
| `a is T`, `a accept T` | Tests de types, **à la compilation** (génériques) |

Précédence, du plus lié au moins lié :

| Niveau | Opérateurs |
|---|---|
| 1 | Accès `.`, appels, index `[]`, `°`, `?.` |
| 2 | Préfixes : `-`, `not`, `invert`, `increment`… |
| 3 | `as`, `as?`, `as!` |
| 4 | `* / %` |
| 5 | `+ -` |
| 6 | `shl shr` |
| 7 | `bitand`, puis `bitxor`, puis `bitor` |
| 8 | `< > <= >=` |
| 9 | `eq` (`not eq` se lit `not (a eq b)`) |
| 10 | `and`, puis `xor`, puis `or` |
| 11 | `??`, `?°` (associatifs à droite) |
| 12 | `c ? a : b` (associatif à droite) |
| 13 | Pipelines : `\|>`, `\|\|>`, `\|!\|>`, `\|+>` |

Les opérateurs bit à bit lient **plus fort** que les comparaisons : `a bitand b eq 0` se lit `(a bitand b) eq 0`.

Les conversions numériques implicites ne se font que sans perte (`int` → `long`, `float` → `double`…) avec une
notice I001 ; jamais de signé vers non signé. Une valeur connue à la compilation s'adapte silencieusement :
`code + 2` reste `uint`. Pour le reste, écrivez `as`.

### Affectation

`:` initialise à la déclaration ; `<-` réaffecte. `=` n'existe pas.

| Forme | Sens |
|---|---|
| `int x: 5;` | Déclaration avec initialisation |
| `x <- 6;` | Réaffectation |
| `x +<- 1; x -<- 1; x *<- 2; x /<- 2;` | Affectations composées |
| `u °<- 4;` | Affectation à la valeur sous-jacente d'un ingot |
| `a[i] <- v;`, `p.champ <- v;` | Modification du contenu (la variable doit être `mut`) |
| `var b:: a;` , `b <-\| a;` | Déplacement : `b` reçoit la valeur, `a` est libérée |
| `undefine x;` | Libère le nom `x` |

<!-- test: body -->
```rgl
int x: 5;
x <- 6;
x +<- 4;
x *<- 2;
increment x;
increment<5> x;
std.writeLine(x);

int bits: 0b1100;
std.writeLine((bits bitand 0b0110) eq 4);
std.writeLine(bits shl 2);

string? rien: null;
std.writeLine(rien ?? 'repli');
std.writeLine(x > 20 ? 'grand' : 'petit');
```
```text
26
true
48
repli
grand
```

## 2.7 `$`

`$` est la valeur du `switch` ou du `match` dans un `case eval`, la valeur retournée dans un `@tap after`, et dans
la valeur d'un `@tap before` le premier paramètre. Ailleurs : E048.

## 2.8 Symboles de ponctuation et de flux

| Symbole | Rôle |
|---|---|
| `\|>` | Étape suivante d'un train, argument de pipeline dans une expression |
| `!>` | Rail d'erreur : `étape !> [ … ]` |
| `\|\|>`, `\|!\|>`, `\|+>` | Parcours, parcours strict, accumulation (chapitre 7) |
| `\|S\|>`, `\|\|S\|>` | Parcours de lignes d'un `soa mold` |
| `=>` | Corps court d'un gear ou d'une lambda ; type fonction |
| `->` | Écriture vers un format : `valeur -> console;`, `-> json 'f.json'`. Après un nom de mold : gear de fin |
| `<-` | Réaffectation ; lecture : `var l <- console;` |
| `::`, `<-\|` | Déplacement |
| `...` | Étalement : `[...a, 1]`, `{...pos, x: 3}`, `...Autre;` dans un mold |
| `..`, `..<` | Intervalles |
| `@` | Annotation |
| `^N` | Point de reprise |
| `*`, `*<N>`, `*<!N>` | Boucle d'un guard |
| `§nom` | Littéral de symbole |
| `°` | Sortie d'un ingot |
