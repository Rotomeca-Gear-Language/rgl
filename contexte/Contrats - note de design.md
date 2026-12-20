# Contrats : `@require`, `@ensure`, `need` — note de design

Statut : **proposition de Claude, à valider** (rien n'est codé). Origine : Rattle d'Anthropic (clauses `requires`/`ensures`, preuves jusqu'à x86). Objectif : une fiabilité que peu de langages offrent, sans prétendre à la preuve formelle.

## Principe : trois niveaux

1. **Statique, coût zéro** : ce que le binder sait déjà (`IsPure`, `Errors`, `IsUnsafe`, bornes, constantes). Violation = erreur de compilation.
2. **Dynamique, réglé par profil** : conditions non connues à la compilation. Même modèle que `overflow` (clé du manifeste, objet par profil).
3. **Prouvé** : hors périmètre (demande des types dépendants). On ne le promet pas : le certificat dit « vérifié », jamais « prouvé ».

## Syntaxe proposée

```
@require(n > 0)
@ensure($ >= 0)
gear f(int n): int { … }

need pure f;          // contrat statique
```

- `@require(cond)` : avant le corps, les paramètres sont lisibles. Se ramène à un `@before` qui échoue (`Binder.Annotations.cs`).
- `@ensure(cond)` : après le corps, `$` est la valeur rendue (comme les taps `after`). Ne modifie jamais la valeur.
- Plusieurs contrats permis, évalués de haut en bas.
- `need pure`, `need cannotFail`, `need noEffect` : contrats statiques sur un gear ou un paramètre lambda. `need pure` existe déjà en pratique (type `pure (T) => R`, E057) : on l'expose.

## Violation

- Dans un guard : échec avec `ContractError` (`message`, `where`, `contract` = le texte du contrat), erreur standard dans `std/Errors.forge`, ajoutée à `GearSymbol.Errors`.
- Dans un gear ordinaire : arrêt du programme avec position, comme un index hors limites.
- Condition connue fausse à la compilation : erreur de compilation (nouveau code E), pas d'exécution.
- Condition connue vraie : le contrat disparaît du C++.

## Profils

`"contracts"` dans `rgl.json` : `"on"` | `"off"` ou `{"debug": "on", "release": "off"}`. Défaut proposé : `on` en debug, `on` en release **tant qu'un banc n'a pas montré de coût** (à mesurer dans `bench/` avant de trancher). Un contrat `off` reste vérifié statiquement.

## Points ouverts (à trancher avant de coder)

1. ~~Mots~~ **Tranché (utilisateur, 2026-12-20) : annotations `@require`/`@ensure`**, pas de mots-clés dans la signature. `need` (contrats statiques) reste à confirmer.
2. **Tranché (2026-12-20) : `old(x)` tout de suite**, avec un avertissement (copie de la valeur d'entrée, coût signalé). La copie n'est faite que si les contrats sont actifs : coupés en release, `old(x)` ne coûte rien.
3. Que peut lire une condition : paramètres, constantes, gears **purs** seulement (proposé : pas d'effet dans un contrat).
4. **Tranché : contrats coupés en release** (actifs en debug). Un contrat décidé à la compilation reste vérifié statiquement.
5. Contrats sur les molds (invariants) : plus tard.
6. **Tranché : refusé en mode `safe`** : les contrats y restent toujours actifs, les couper est une erreur. Le certificat I002 compte les contrats.
7bis. **Tranché : `need pure` / `need cannotFail` plus tard**, slice suivante.
7. Éditeur : complétion, survol (afficher les contrats dans la signature), `///` : `<requires>`/`<ensures>` en documentation.

## Ordre de réalisation proposé

1. `@require` (le plus simple, réutilise `@before`) + `ContractError` + clé `contracts`.
2. `@ensure` (comme un tap `after` qui peut échouer).
3. Résolution statique (condition constante) et `need pure`/`need cannotFail`.
4. Rapport dans le certificat du mode sûr, éditeur, doc.

Chaque étape : tests dans `tests/rgl.Tests/Binding/ContractTests.cs`, golden `Golden/parser/contracts`, un banc avant/après.
