# 18. Limites connues et écarts avec le site

Cette page rassemble ce qui **ne marche pas (encore)**, les pièges rencontrés en vérifiant les exemples, et les endroits où la documentation en ligne (le site) ne correspond pas au compilateur testé (`rgl 0.0.1`, branche `slice-interpreteur-0`). En cas de doute, c'est le compilateur qui a raison.

## 18.1 « Pas encore pris en charge »

Un diagnostic « pas encore pris en charge » (sans code) signale un élément reconnu par le parseur mais pas encore lié. Principaux cas :

- mots réservés pour plus tard : `dyn`, `dyn_enum`, `wrapper`, `blueprint` (aucun effet) ; les blueprints sont différés après la v1 ;
- formats `file` en copie de flux, `json`/`xml` vers un type sans train, `pipe` pour `stdin` de `spawn` ;
- `await` dans une lambda, `||>` ou étape de train (`|> await g`) ; gear asynchrone `guard` ; `@tap` sur gear générique ; `Shared<T>`/`Lock<T>`/canaux ;
- gears génériques dans une extension, guard/emit génériques, opérateurs dans un mold générique ;
- un `T?` en clé de dictionnaire, durées et dates en JSON ou en clé ;
- `@deprecated` ailleurs que sur un gear ; annotations déclarées imbriquées ou d'un autre fichier par nom qualifié ;
- fuseaux : historique des règles ; formatage libre de date ;
- `|S|>` en étape de train, avec lambda ou guard.

## 18.2 Pièges de syntaxe

- Identifiants **ASCII seulement** (E023 pour un accent).
- `'…'` n'a **aucun échappement** et tient sur une ligne ; `"…"` et `` `…` `` décodent `\n`, `\"`, `\{`…, seul le gabarit est multiligne.
- `.length` est un `uint` : `int n: s.length;` est E003, écris `s.length as int`.
- `?.` ne lit que des **champs de mold** ; pas de `nom?.length`.
- Une lambda dont le type n'est pas déduit doit avoir ses paramètres typés (`(HttpRequest r) => …`, E001 sinon).
- Une lambda ne peut pas rendre un mold littéral nu (`=> {x: 1}` est un bloc) : `new Vec {x: 1}`.
- `x as? T ?? y` ne se lit pas comme on l'attend : passe par une constante.
- `c ? a : b |+> …` se lit `(c ? a : b) |+> …`.
- Pas d'arguments nommés (`f(a, b: 1)` est une erreur de syntaxe).
- `float 1.5f` : le suffixe `f` n'existe pas (E027).
- Les mots `invert`, `template`, `long`… sont réservés ; `type`, `byte` ne sont pas des noms de variable sûrs.
- Un enum ne se convertit pas en entier avec `as` (E085) ; `datetime.dateTime(…)` rend un `datetime?`.
- Un gear nommé comme une méthode de collection (`join`, `push`, `add`, `has`) masque celle-ci dans le fichier.
- Un défaut de champ `[T] x: []` est refusé (type vide inconnu) : utilise un champ nullable.
- `Classes.at(1).name()` : range d'abord `Classes.at(1)` dans une variable.
- Un `dataset` se déclare dans le `.rgl` ou un `forge: gears`, pas un `forge: mold`.
- Un seul precast « déclarant son mold » par fichier.
- Un `@tap` est interdit sur un gear `pure` (E125) ; un gear `pure` ne peut pas avoir de paramètre `mut` (E122).
- Après `import X;` l'accès est qualifié (`X.nom`) ; `only {…}` rend les noms nus, sans accès qualifié.

## 18.3 Bug connu : `param` avec valeur par défaut sur tous les paramètres (Paper)

`param string who: 'monde';` (tous les `param` d'une page ont une valeur par défaut) fait échouer la compilation avec `E103 « mount » est déjà exporté` (la page engendre deux `mount` de même nom). Contournement : déclarer `param string who;` sans défaut et donner la valeur au montage (`new Home.Props {who: 'monde'}`).

## 18.4 Écarts avec le site

Le site (`rgl-website-tmp-dockerfile.onrender.com`) reprend le « Guide du langage » du 27 octobre ; le compilateur a évolué depuis. Écarts relevés :

| Sujet | Le site dit | Le compilateur fait |
|---|---|---|
| Conversion de mold | `implicit Vec2(double v)` | `Vec3 implicit(Vec2 v)`, **dans le mold source**, avec un seul paramètre du mold (E118 sinon) |
| `nom?.length` | accepté sur `string?` | E074 : `?.` ne lit que des champs de mold |
| `.length` | entier | `uint` (E003 vers `int`) |
| Multi-fichiers | `use <Console>` obligatoire | `std.xxx` marche partout ; les « introuvable » sont des erreurs en cascade |
| Clé inconnue de `rgl.json` | erreur | simple avertissement |
| `rgl init` | un fichier d'entrée | crée aussi `src/first.forge` |
| `rgl --help` | liste complète | omet `format`, `precast`, `run`, `search`, `index`, `setup` |
| Paper : composants, `param`, layouts, tête `page` | « à faire » | **présents** (chapitre 14) |
| `import` de la std | accepté | E107 : la std s'importe par `use <Nom>;` |
| `declare` | existe | supprimé ; `[mut] Type nom: v;` ou `var` |
| Exceptions | — | `fail`/rails ; un `throw` n'existe pas, la runtime est compilée `-fno-exceptions` (sauf le composant `Native`) |

## 18.5 Fonctionnalités absentes du site

Cette référence documente des éléments que le site ne mentionne pas (ou peu) : `rgl setup`, `rgl run` et l'index de scripts, `rgl search`/`index build`, `rgl check`, `rgl cache`, paquets et `rgl.lock`, `package-trust`, annotations `@before`/annotations déclarées, mode sûr (`safe`, `loop`) étendu, arènes et pool, `soa mold` et `|S|>`, `pack`, blocs `cpp {}`, descriptors et réglages `native`, tables `constexpr`, `import json|xml|file`, interpréteur, profils de build personnalisés, `--explain-optimizations`, `--explain-vectorization`, `--count-allocations`, formateur (`rgl format`), `rgl precast export`.

## 18.6 Ce qui n'a pas été vérifié

- Les chapitres 1 à 15 ont été vérifiés avec le compilateur (blocs marqués exécutés ou vérifiés en `--emit-cpp`, autres comportements essayés à la main) ; la référence de la std (16) et la table des codes (17) sont générées depuis les sources, sans exécution de chaque signature.
- Non essayés : le comportement dans un VS Code réel (débogage, explorateur de tests, décorations), `vsdbg`/gdb, l'exécution sous Linux/macOS, l'accès réseau aux forges (paquets, index), HTTPS/TLS avec un vrai certificat, le navigateur de Paper (WebSocket, `rgl-paper.js`).
