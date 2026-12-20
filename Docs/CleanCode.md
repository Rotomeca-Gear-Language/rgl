# Guide de style : du code RGL propre

Ce guide dit comment écrire du RGL lisible, sûr et facile à faire évoluer. Il traduit
pour RGL les principes classiques (SOLID, Clean Code, Clean Architecture, KISS, loi de
Déméter), en tenant compte de ce qu'est le langage : pas de classe, pas d'héritage,
pas d'exception, des données, des pipelines et des erreurs qui sont des valeurs.

Ce sont des recommandations, pas des erreurs du compilateur. Celles qui peuvent être
vérifiées par un outil sont marquées **(vérifiable)** : elles sont de bonnes candidates
pour un futur `rgl lint`.

## Le principe directeur

> Le train raconte l'histoire. Les gears font le travail. Les effets restent aux bords.

Si tu hésites entre deux écritures, choisis celle où l'on voit le plus vite **ce qui se
passe**, **ce qui peut échouer** et **ce qui a un effet**.

## 1. L'architecture

### 1.1 Le train orchestre, il ne calcule pas

Un train se lit comme une phrase : lire, valider, calculer, écrire. Chaque étape est un
gear ou un guard **nommé**, pas un bloc de logique écrit en ligne.

```text
(schéma)  lire |> valider |> calculer |> écrire
```

À éviter : un train dont les étapes sont des lambdas de plusieurs lignes. Donne-leur un
nom.

### 1.2 L'emit est un bord, pas un cerveau

Un `emit` termine le train et fait l'effet final : écrire une sortie, renvoyer un code.
Il ne contient pas la logique métier.

- Mauvais : un `emit` qui lit, décide, boucle et écrit.
- Bon : un `emit` de quelques lignes, qui reçoit une valeur déjà calculée et l'écrit.

**(vérifiable)** Avertir quand un `emit` contient un `if`, un parcours ou plus de N
instructions.

### 1.3 Noyau pur, coquille à effets

Le calcul est en `gear pure`. Les lectures, écritures, `spawn`, le réseau et le temps
(`<- clock`) restent dans quelques guards et emits aux extrémités. Un gear pur se teste
sans rien préparer et se réutilise partout.

```rgl
gear pure moyenne([double] valeurs): double { … }
```

### 1.4 Un gear fait une seule chose

- Son nom est un verbe qui dit ce qu'il fait (`calculerTotal`, `lireConfig`).
- Il est court : si tu dois le commenter par paragraphes, découpe-le.
- Il a peu de paramètres (trois ou quatre au plus). Au-delà, regroupe-les dans un mold,
  ou utilise `params` et les valeurs par défaut.
- Il ne prend pas de paramètre booléen « drapeau » qui change son comportement : écris
  deux gears.

**(vérifiable)** Nombre de paramètres, longueur d'un gear, profondeur d'imbrication,
paramètre booléen.

## 2. Les données

### 2.1 Des types qui disent la vérité

| À éviter | À préférer |
|---|---|
| un tuple `(int, string, bool)` anonyme | un `mold` nommé |
| une chaîne ou un entier « magique » pour un état | un `enum` |
| un `int` pour un identifiant | un `ingot` (`UserId` ≠ `OrderId`) |
| une plage vérifiée à la main | un type borné `int<0..100>` |
| une valeur sentinelle (`-1`, `""`) | `T?` ou `T ! E` |
| plusieurs variables liées | un seul mold |

Rends les états invalides impossibles à écrire plutôt que de les vérifier à l'exécution.

### 2.2 Pas de valeur magique

Les nombres et les textes fixes ont un nom : constante, `precast`, `dataset` ou
`import json`. Le même texte écrit à deux endroits est un défaut.

### 2.3 `const` d'abord, `mut` en dernier recours

- Déclare en `const` tout ce qui ne change pas.
- Préfère un gear qui **renvoie** une nouvelle valeur à un gear qui modifie son argument.
- Un paramètre `mut` est une exception à justifier : l'appelant ne voit rien au point
  d'appel (l'éditeur affiche `mut`), donc l'effet doit être évident dans le nom.

## 3. Les erreurs

### 3.1 Une erreur est une valeur, jamais avalée

- Une opération qui peut échouer est un `guard`. Ses erreurs sont dans son type.
- Chaque rail **traite** l'erreur ou la propage par `|> fail`. Un rail qui finit en
  succès sans avoir lu son erreur est suspect (W065).
- Écris des erreurs précises : `error NonTrouve { string chemin; }` plutôt que
  `fail "erreur"` partout.
- Évite `fail;` sans message dans du code qui sera lu par d'autres.

### 3.2 Le mode sûr par défaut

Active `"safe": true` dans `rgl.json` pour tout nouveau projet. Il refuse les erreurs
cachées (E139 à E143) et délivre un certificat (I002).

## 4. Le style

### 4.1 Pipeline plutôt que variables intermédiaires

- Enchaîne avec `|>` plutôt que de nommer chaque résultat intermédiaire sans raison.
- Utilise `||>` et `|+>` plutôt que des boucles écrites à la main.
- Évite `goto`, et surtout `switch` combiné avec `goto` : un parcours ou un `match`
  dit mieux ce que tu veux.

### 4.2 Pas de chaînes d'accès longues (loi de Déméter)

`a?.b?.c?.d` couple ton code à la forme interne de trois molds. Cache-la derrière un
gear ou une extension (`gear pure villeDe(Client c): string?`).

**(vérifiable)** Avertir à partir de N accès consécutifs.

### 4.3 Le transversal par annotation

Journaux, authentification, contrôles préalables : `@tap`, `@before` ou une annotation
déclarée (`annotation exigeRole(…) = @before(…);`). La logique métier ne les contient
pas.

### 4.4 Noms

- Gears et variables en `camelCase`, types (mold, enum, ingot, error) en `PascalCase`.
- Un nom qui commence par `_` est privé à sa std ou à son fichier : ne le fais pas
  circuler.
- Pas d'abréviation que seul l'auteur comprend.

## 5. L'organisation

### 5.1 Un fichier, un rôle

| Genre | Contenu |
|---|---|
| `forge: mold` | molds, enums, ingots : **pas de logique** |
| `forge: gears` | les gears d'un même sujet |
| `forge: train` | l'orchestration |
| `forge: extend` | les méthodes d'un type, avec un `namespace` |
| `forge: precast` | les données fixes |

### 5.2 Une API minimale

- Dès qu'un fichier écrit un `export`, seuls les noms exportés sont visibles. Exporte
  le strict nécessaire.
- Une `box` n'expose que ce que dit son `index.forge`. Utilise-la pour cacher un
  module entier.
- Préfère `import X only {a, b}` à `import X` quand tu n'utilises que deux noms.

### 5.3 `extend` pour les méthodes d'un type

Une opération qui « appartient » à un type s'écrit en `extend`, pour s'appeler
`v.f(a)`. Évite les gears globaux fourre-tout. Garde les contraintes génériques
minimales : `<T: {int x}>` plutôt que le mold complet.

### 5.4 Le natif est isolé

Un bloc `cpp`, un `unsafe` ou un descriptor reste **petit**, derrière un gear
`@trusted` dont la signature est sûre. Il n'est jamais mélangé à la logique métier.
Un composant natif n'a qu'un rôle : traduire, pas décider.

## 6. L'hygiène

- **Documentation** : un `///` sur tout nom public. Vérifie avec
  `rgl doc check --strict`.
- **Format** : `rgl format` n'a aucun réglage. Lance-le, ne discute pas du style.
- **Tests** : un fichier `*.test.rgl` par module qui contient de la logique. Un gear
  pur se teste sans mise en place.
- **Avertissements** : un avertissement n'est pas du bruit. Corrige-le, ou documente
  pourquoi tu l'ignores.

## 7. Les anti-patterns

- L'`emit` « dieu » qui lit, décide, boucle et écrit.
- Les gears de plus de 30 lignes ou de plus de quatre paramètres.
- `mut` partout, ou un `mut` dont le nom ne dit pas qu'il modifie.
- Un état représenté par une chaîne ou un booléen.
- Un rail vide, ou qui cache l'erreur reçue.
- `fail;` sans message dans du code de production.
- Des blocs `cpp` dispersés dans la logique.
- Une chaîne `a?.b?.c?.d` répétée à plusieurs endroits.
- Un fichier `forge: mold` qui contient de la logique.
- Un nom public sans documentation.

## 8. KISS appliqué au langage lui-même

RGL a beaucoup d'opérateurs et de formes (`|>`, `||>`, `|!|>`, `|+>`, `|S|>`, `!>`,
`<-|`, `::`, `°`…). Chacun se justifie, mais leur nombre coûte cher à apprendre.

**Règle** : tout ajout de syntaxe doit prouver qu'il ne se réécrit pas proprement avec
l'existant. Sinon il va dans la std, sous la forme d'un gear ou d'une extension.

## 9. Ce qu'on ne copie pas des autres langages

- **L'héritage et les interfaces nominales** : le duck typing et les contraintes
  structurelles couvrent le besoin avec moins de cérémonie.
- **Les conteneurs d'injection de dépendances** : passer un gear ou une lambda suffit.
- **Les patterns objet** (Strategy, Command, Observer) quand une lambda ou un pipeline
  les remplace.
- **Les exceptions** : l'échec est une valeur, visible dans le type.

## Idées d'outillage (`rgl lint`, pas encore fait)

| Règle | Principe |
|---|---|
| `emit` contenant `if`, parcours ou plus de N instructions | 1.2 |
| gear trop long, trop de paramètres, paramètre booléen | 1.4 |
| gear non pur qui renvoie une valeur et modifie un `mut` | séparation commande/requête |
| chaîne d'accès de plus de N éléments | 4.2 |
| règles de couche dans `rgl.json` (« `domain` n'importe pas `adapters` ») | architecture |
| `forge: mold` qui contient autre chose que des types | 5.1 |
| noms publics sans `///` | 6 |
