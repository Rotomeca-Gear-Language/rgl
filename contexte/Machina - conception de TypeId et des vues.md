# Machina : conception de `typeid` et des vues (`is … c`)

Statut : conception à valider, rien n'est codé. Elle complète `Machina - identité et conversions.md` : ce sont les deux ajouts à RGL que cette note appelait avant les interfaces et les hiérarchies ouvertes (étape 7), plus un troisième que la conception a fait apparaître (voir « Ce qui manque encore »).

Les deux ajouts sont **utiles sans les machina** : le premier donne une identité de type comparable, le second évite les copies quand on teste une union. Ils se testent donc seuls, sur les unions, bien avant l'étape 7.

---

## A. `typeid` : l'identité d'un type

### Ce qu'on ajoute

- Un type primitif **`typeid`** (comme `regex`, `duration`, `datetime`) : une poignée opaque vers l'identité d'un type.
- Une fonction connue du binder, **`idOf<T>()`**, reconnue comme `sleep` ou `whenAny` (un gear de ce nom l'emporte). Elle prend exactement un argument de type, rend un `typeid` et est `pure`.

```
typeid a: idOf<Cercle>();
typeid b: idOf<[int]>();
if (a eq idOf<Cercle>()) { … }
a.name() -> console;                 // Fichier.Cercle
```

### Règles

- **Opérations** : `eq`, `not eq`, `.name()` (le nom unique du programme : `Fichier.Cercle`, `Pair<int, string>`). Écrit en texte, un `typeid` donne ce nom. Pas d'ordre, pas de valeur par défaut, aucune conversion (`as` refusé), pas de JSON (E040, comme une lambda). Un `typeid?` et un `[typeid]` sont permis ; une clé de dictionnaire plus tard.
- **Identité nominale** : celle de `_TypeKey` du type résolu. Deux molds de mêmes champs ont des identités différentes ; un ingot n'a pas celle de sa base ; une instance générique (`Pair<int, string>`) a la sienne ; un mold anonyme est identifié par sa forme, comme partout ailleurs.
- **Générique** : `idOf<T>()` dans un gear générique est résolu à chaque instanciation.
- **Constante** : `idOf<A>() eq idOf<B>()` se plie à la compilation (`ConstantFolder`). Un `typeid` n'est pas encore une valeur de `case` (pas de `TypeIdValue` dans le plieur).
- **Aucun `typeid` d'une valeur.** RGL n'a pas de RTTI et n'en aura pas : l'identité d'un objet polymorphe vient de la table que les machina construisent, pas du compilateur.

### Réalisation

- **IR** : `IrTypeId(IrType Target)`, type `PrimitiveKind.TypeId`. Pur, sans effet. Pas de nouveau champ dans `IrProgram`.
- **C++** : même modèle que `symbol` (`symbol.hpp`, `rgl_s_<nom>`). `runtime/include/rgl/standard/type_id.hpp`, en-tête seul, aucun composant : `type_entry { name, size }` et `type_id` = pointeur sur une entrée, comparé par adresse, `constexpr`. L'émetteur range chaque type utilisé dans un dictionnaire `_TypeKey → rgl_t_N` et écrit `inline constexpr rgl::standard::type_entry rgl_t_N{"nom", n};` avant le code, seulement pour ceux que le programme lit. `inline` garde une adresse unique même si le C++ était un jour coupé en unités. `format.hpp` écrit le nom.
- **Interpréteur** (`Interp/`) : une valeur `RglTypeId` égale par clé, sinon `rgl run` lèvera `InterpreterUnsupportedException`. Le test différentiel le couvre.
- **Éditeur** : survol de `typeid` et `idOf` dans `KeywordDocumentation` ; type de `idOf<T>()` dans `TypeOf`.
- **Diagnostic** : **E166** (à confirmer : `E165` est le dernier code de `DiagnosticCodes.cs`) pour `idOf` sans exactement un argument de type, avec une valeur, ou avec `void`.

### Tests

`idOf` de molds de mêmes champs (différents), d'un ingot et de sa base, d'une instance générique (deux instanciations différentes, deux appels identiques), d'un anonyme (même forme, même identité), pliage à la compilation, `.name()`, écriture en texte, E166, `typeid?`, comparaison dans un gear `pure`, différentiel compilé/interprété.

---

## B. Les vues : `is T v` et `is mut T v`

### Ce qu'on ajoute

Une liaison par test de type, qui donne un **accès** à ce que contient une valeur, sans la copier.

```
if (u is Cercle c) { … c.rayon … }              // vue en lecture
if (u is mut Cercle c) { c.rayon <- 2.0; }      // vue modifiable : u doit être modifiable
if (u is Cercle c and c.rayon > 1.0) { … }      // visible à droite d'un and
match (u) { Cercle c |> aire(c); Carre k |> …; default |> 0.0; }
```

Une vue n'est pas une référence du langage : on ne peut ni en déclarer, ni en stocker, ni en passer à `ptr`. C'est un **nom qui désigne un morceau d'un nom existant**, valable dans un bloc précis.

### Où `is` s'applique, dans l'ordre de réalisation

1. **Union** (aujourd'hui, sans machina) : le test est l'étiquette de l'union, la vue est le membre.
2. **Interface et hiérarchie ouverte** (étape 7) : le test est `table.type` contre `idOf<X>()` (et ses ancêtres), la vue est l'objet réel.
3. Un nullable (`t is T v`) : possible plus tard, pas prévu.

Le sujet doit être un **lieu** : variable, paramètre, ou chemin de champs et d'éléments qui en part. Le résultat d'un appel n'en est pas un (E168 : « range-le d'abord dans une variable »).

### Où la vue est visible

Dans le bloc `then`, dans l'opérande droit d'un `and` et dans le corps d'un bras de `match`. Nulle part ailleurs : ni dans le `else`, ni sous `or` ou `not`, ni après le `if` (E168 « liaison non garantie »). Le rétrécissement après une sortie anticipée (`if (not (u is Cercle c)) { return; }`) peut venir plus tard : c'est exactement ce que `NullFacts.WhenFalse` sait déjà faire.

### Ce qu'est la vue

Une constante de type `T` marquée vue, avec sa **racine** (la variable ou le paramètre dont elle dépend) et son mode. Elle se lit comme un lieu : `c.rayon`, `aire(c)` (les molds se passent déjà par `const&`), `c eq autre`, `{c.rayon}`. Tout ce qui la **range** la copie, comme toute affectation en RGL :

- `Cercle copie: c;`, `return c;`, `Boite {forme: c}` copient. Un type `[NoCopy]` ou à cycle de vie est refusé par E136, qui traite déjà une variable, un champ ou un élément comme un lieu : la vue ne s'ajoute qu'à cette liste.
- Elle ne peut **jamais** être déplacée : `::` et `<-|` sur une vue copient avec W014, et `Emit/LastUses.cs` doit l'exclure explicitement (sinon un dernier usage volerait l'objet de la source). C'est un test à écrire.

Comme tout se range par copie, aucune vue ne survit à sa source par construction. Il reste à empêcher que la source **change sous la vue**.

### Règle d'emprunt

RGL n'a pas d'alias : pas de globale mutable, les lambdas captent par copie, un argument `mut` est une variable, jamais deux fois dans un appel (E102). Le seul chemin vers l'objet est donc le nom racine, et la vérification est locale à un gear, par nom, sans analyse d'alias.

- **Vue en lecture** : tant qu'elle est visible, la racine est **gelée**. Sont refusés (E167) : l'affectation de la racine ou d'un chemin qui en part, `push` et `add`, `undefine`, le déplacement, le passage en argument `mut`. Lire la racine reste permis.
- **Vue `mut`** : même gel, plus **exclusivité** : toute mention de la racine est refusée (E167) tant que la vue vit. La racine doit être modifiable : on réutilise `_CheckContentTarget` (E013 sinon). Une vue `mut` peut être passée en argument `mut` d'un gear (`_CheckMutArguments`, qui accepte déjà « une variable `mut` du type exact »).
- **Capture** : une lambda qui n'est pas appliquée sur place (`_LambdaCode`) ne capture pas une vue (E169) : elle copierait un pointeur qui peut pendre. Les lambdas d'étape de parcours, appelées sur place, l'acceptent.

Implémentation : un dictionnaire de vues vivantes dans `Scope` (racine → vue, mode), posé à l'entrée du bloc visible et retiré à la sortie ; consulté par `_CheckContentTarget`, `_BindMutableParameterAssignment`, `_Moved`, `_CheckMutArguments`, `_CheckGrowTarget`, la liaison de `undefine`, et par la lecture d'un nom pour une vue `mut`. Ce sont les mêmes points d'entrée que la 3.6 a déjà centralisés.

### Réalisation

- **AST** : `IsExpression(Subject, Type, Name?, IsMutable)`. La forme sur un type générique (`T is X`, `TypeTestExpression`) reste : le binder tranche selon que le sujet est un nom de variable ou un paramètre de type.
- **Binder** : `NullFacts` devient un type de faits plus général (rétrécissements de nullable **et** liaisons de vues). `_WithNarrowings` ouvre le bloc et y déclare les vues. Le symbole de variable gagne `IsView`, `ViewRoot`, `IsMutableView`.
- **IR** : `IrIs(Subject, Target, View?)`, lu par `IrWalk`, `IrEffects` (sans effet) et `ControlFlow`.
- **C++** : une vue est un pointeur déclaré dans l'initialiseur du `if` (`if (auto* rgl_vw_N = rgl::standard::get_if<i>(&u); rgl_vw_N != nullptr && …)`) et chaque lecture s'écrit `(*rgl_vw_N)`. Ce choix évite toute déclaration dans une condition et fonctionne à droite d'un `and`. Un accès en `const` pour une vue en lecture. Pour une machina, le test est `type_id` et l'objet s'obtient par le transtypage guardé dans le runtime.
- **SoA** : une vue **en lecture** sur un élément d'un `soa_array` lit une copie reconstruite (juste, mais sans économie). Une vue `mut` sur un tel élément n'est **pas encore prise en charge** (il faudrait `_PutBack`).
- **Interpréteur** : à vérifier si ses objets (`RglMold`, `RglUnion`) sont des références .NET : alors une vue est un alias gratuit ; sinon il lui faut un identifiant de place.
- **Éditeur** : la vue est un jeton `variable` + `readonly` (ou non pour `mut`), son survol dit « vue sur `t` ».

### Diagnostics (codes à confirmer)

| Code | Cas |
| --- | --- |
| E167 | racine modifiée, déplacée, étendue, libérée ou utilisée (`mut`) pendant qu'une vue vit |
| E168 | liaison non garantie (else, `or`, `not`, après le `if`) ou sujet qui n'est pas un lieu |
| E169 | vue capturée par une lambda qui peut survivre |
| E013 (existant) | `is mut` sur une racine non modifiable |
| E136 (existant) | copie d'une vue `[NoCopy]` ou à cycle de vie |

### Tests

Vue lue sur union (valeur, champs, argument de gear) ; `and` à droite ; bras de `match` ; gel : chacun des cinq refus ; `is mut` modifie `u` à la sortie ; exclusivité ; copie par `Cercle b: c;` ; `::` d'une vue copie avec W014 ; `[NoCopy]` : lecture permise, copie E136 ; lambda stockée E169, lambda de parcours permise ; différentiel compilé/interprété ; un test d'`LastUses` : le dernier usage d'une vue ne la déplace pas.

---

## Ce qui manque encore : un pointeur à type effacé

La table d'une interface contient des fonctions qui reçoivent « l'objet » sans connaître son type (`aire(obj)`), et le couple objet + table stocke un pointeur vers un objet de type inconnu. RGL n'a rien d'équivalent : `ptr<T>` et `uptr<T>` sont typés, et `Docs/Unsafe.md` ne décrit pas de conversion entre types de pointeurs. À vérifier dans `Binder.Unsafe.cs` ; si elle n'existe pas, l'ajout est petit et reste dans `unsafe` : la conversion `uptr<T> as uptr<byte>` et son inverse, que le code engendré n'appelle qu'après avoir comparé `table.type` (donc dans un gear `@trusted`). Sans elle, ni la table ni `drop` ni `clone` ne s'écrivent en RGL. C'est le **troisième ajout**, à concevoir avec A2.4.

## Alternatives écartées

- **Union « monde clos »** : une interface devient l'union de toutes les machina du programme qui l'implémentent. Pas de pointeur, pas de table, SoA possible. Mais le stockage dépendrait du reste du programme, ce que la spec interdit (« chaque module se compile indépendamment »), et la taille serait celle du plus gros implémenteur. Les hiérarchies `closed` en sont la version explicite, déjà prévue.
- **Rétrécir `t` lui-même** (`if (t is Cercle) { t.rayon }`) comme TypeScript : change le type d'un nom en cours de bloc et casse l'appel virtuel sur `t`. À reconsidérer plus tard.
- **Références de première classe** : trop large, contre le modèle de valeurs de RGL.

## Ordre de réalisation proposé

1. **`typeid` et `idOf`** : le plus petit des deux, sans parseur ni binder complexe. Utile seul (debug, tables écrites à la main).
2. **`is T v` sur union**, vue en lecture, gel, `and`, bras de `match` : sans machina, testable avec ce qui existe.
3. **`is mut`** et l'exclusivité.
4. **Conversion de pointeur effacé** (`unsafe`), avec A2.4.
5. À l'étape 7 des machina : table, `ancestors`, `is` sur interface (le test devient `table.type`).
