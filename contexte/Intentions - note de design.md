# Intentions : `[intent: …]` et `#[…]` — note de design

Statut : **proposition de Claude, décisions de l'utilisateur marquées « tranché »** (2026-12-20). Rien n'est codé. Idée : garder le *pourquoi* d'un choix dans le code, lisible par les humains et par les IA (de plus en plus d'IA écrivent et refactorent le code).

## Syntaxe

- **Devant une déclaration** : les métadonnées existantes `[clé: valeur, clé]` (slice 5.3), inchangées : `[intent: "borne à 3 tentatives, l'API facture chaque appel"]`.
- **Devant n'importe quel élément** : `#[clé: valeur]`, comme `#[…]` de PHP : instruction, étape de train, champ de mold, variante d'enum, paramètre. Nécessaire parce que `[…]` en tête d'instruction est ambigu avec un tableau littéral (le parser ne lit `[…]` comme métadonnées que devant une déclaration ou une annotation).
- Le jeton `#` existe déjà (`TokenKind.Hash`, `SyntaxFacts.cs`), utilisé seulement par `CanEndValue` : aucune syntaxe actuelle n'est cassée. `@@` est écarté (déjà pris par les interpolations des pages Paper).
- Toute clé reste libre et sans effet (`why`, `ticket`, `since`…), sauf celles que le compilateur reconnaît.

## Clés reconnues

**Tranché : `intent` est reconnue par le compilateur.** Sa valeur est un texte, ou une clé de l'intentmap (nom ou numéro). Diagnostics : valeur ni texte ni clé, clé d'intentmap inconnue, `intent` en double sur le même élément.

**Tranché : `by`.** Une intention écrite par une IA porte `by: "ai"`; un humain la valide en retirant `by` ou en écrivant `by: "human"`. L'outil distingue ainsi ce qui a été confirmé.

## Intentmap

Un fichier `forge: intents` : une table clé → texte (clés nommées de préférence, `api.quota`, plutôt que des numéros ; un numéro reste permis comme clé). Plusieurs langues possibles. Le code porte `[intent: api.quota]` au lieu du texte entier. Une intention ne cite pas une autre intention (pour l'instant).

## Outils

1. `rgl intents` : export JSON de toutes les intentions (fichier, ligne, code couvert, `by`, texte résolu depuis l'intentmap).
2. **Péremption** : hash du code couvert gardé par l'outil ; code modifié sans que l'intention le soit → avertissement « intention peut-être périmée ».
3. Éditeur : survol affiche l'intention, complétion des clés de l'intentmap, action rapide « écrire l'intention ».
4. `rgl doc` : peut les inclure dans la documentation générée.
5. Lien avec les contrats (note `Contrats - note de design.md`) : un `@require` peut porter `[intent: …]`.

## À décider avant de coder

1. **Tranché : hash de péremption** dans l'intentmap quand l'intention y renvoie (`[intent: api.quota]`), sinon dans un fichier à part (intention écrite en texte dans le code). Reste ouvert : une clé d'intentmap peut servir à plusieurs endroits, donc le hash est par emploi (fichier + position), pas par clé ; format et nom du fichier à part à fixer (versionné, trié pour limiter les conflits de fusion).
2. **Tranché : étendue.** `#[intent]` couvre l'élément qui suit ; pour plusieurs instructions, un `#[end-intent]` ferme la portée. **Validé par l'utilisateur (2026-12-20)** : l'ouverture d'une portée s'écrit explicitement (`#[intent: …, range]`), fermée par `#[end-intent]` dans le même bloc (erreur si elle manque ou s'il n'y a pas d'ouverture) ; sans `range`, un `#[end-intent]` n'a pas de sens, ce qui évite d'avoir à deviner quel `intent` il ferme.
3. **Tranché : l'intentmap n'est jamais compilée dans le C++**, aucun coût à l'exécution.
4. **Tranché : le formateur et `rgl format`** placent `#[…]` sur sa propre ligne au-dessus de l'élément.

## Ordre proposé

1. Parser : `#[…]` devant tout élément, gardé dans l'AST (`DeclarationNotes` étendu).
2. Reconnaissance de `intent` et `by`, forme de l'intentmap, diagnostics.
3. `rgl intents` (export), puis la péremption.
4. Éditeur, formateur, documentation.

Tests : `tests/rgl.Tests/Binding/IntentTests.cs`, golden `Golden/parser/intents`. Une slice à part, indépendante des contrats.
