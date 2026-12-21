# Politique de versions

Note de design, décidée avec l'utilisateur après un entretien question par question. Elle décrit ce que RGL promet après la première version publique. **Codé : la notation en lettres et la clé `"rgl"` (première tranche). Le reste est dans « À coder ».**

## Notation

`A.a.N` : **majeure** en majuscule, **mineure** en minuscule, **patch** en chiffre.

- Après `z`, les mineures continuent comme les colonnes d'un tableur : `z`, `aa`, `ab`… (la lettre ne force jamais une majeure). Ordre : `z` < `aa` < `ab`.
- Seules la majeure et la mineure comptent pour la compatibilité. Le patch est un détail, mais `rgl --version` l'affiche (reproduire un bug, rapports d'erreur). Les ressources de version de `rgl.exe` demandent des nombres : correspondance interne A→1, a→1.
- Première version publique : **A.a**. La bêta fermée qui la précède s'appelle `A.a-beta.N` : elle ne promet rien et ne compte pas dans la compatibilité.
- **Les paquets gardent des versions numériques** `1.2.0` (tags `v1.2.0`) : rien à recoder dans le résolveur, le lock, l'index. Deux notations, donc aucune confusion entre « ma version de rgl » et « la version de mon paquet ».

## Ce que chaque niveau peut faire

| Niveau | Autorisé | Interdit |
|---|---|---|
| **Majeure** (`A`) | Suppression, changement de sens, tout ce qui casse la compatibilité. | Supprimer sans justification (voir ci-dessous). |
| **Mineure** (`a`) | Ajouts, dépréciations. Les anciennes fonctionnalités restent compatibles. | Supprimer, changer le sens d'un programme valide. |
| **Patch** (`N`) | Corriger des bugs. | Ajouter, modifier, déprécier. |

**Une suppression en majeure doit être justifiée** : faille de sécurité, ou conflit avec un autre élément (nom trop proche, incompréhensible…). Ce n'est pas un droit de nettoyage.

**En mineure on ne fait que déprécier** : `@deprecated` (W061). Un élément déprécié continue de fonctionner jusqu'à la prochaine majeure qui le justifie.

Suppositions retenues (non discutées une à une, à corriger si elles ne conviennent pas) :
- les **codes de diagnostic** (E003, W061…) ne changent jamais de sens, même en majeure, et ne sont jamais réutilisés ; les messages peuvent changer ;
- les nouvelles règles du **mode sûr** (`safe`, `loop: "safe"`) n'arrivent qu'avec une majeure ;
- un mot nouveau n'arrive en mineure que comme mot **contextuel** ; un mot réservé nouveau ne vient qu'avec une majeure ;
- une version `s-` n'est publiée que pour la dernière mineure de chaque majeure supportée.

## Sécurité

Une faille de sécurité ou de soundness se corrige **en patch**, en **gardant le même comportement** autant que possible (l'exemple de PHP : `serialize`/`unserialize` sécurisés sans changer leur usage).

Quand ce n'est pas possible sans changer le comportement, on publie une version intermédiaire **`s-A.a.N`** : « sécurité pour la majeure A et la mineure a », dont le compteur `N` repart de 0.

- Elle est **opt-in, refusée par défaut**.
- Tant qu'un projet ne l'a pas adoptée, le compilateur **avertit** qu'une version `s-` existe pour sa version.
- Elle ne casse donc rien sans que l'utilisateur l'ait choisie, mais la faille reste signalée.

## Support

- La **dernière mineure** de chaque majeure supportée reçoit les patchs et la sécurité. Les mineures étant compatibles, on met simplement à jour.
- La **majeure actuelle** est supportée. La **majeure précédente** l'est **1 an** de plus.
- Il n'y a pas de label « LTS » à part : « supportée » dit la même chose.

## Compatibilité entre majeures

Un projet ou un paquet déclare le compilateur dont il a besoin :

```json
{ "rgl": "A.c" }
```

Majeure et mineure seulement (le patch est un détail). `"rgl": "A.c"` veut dire : « au moins A.c, dans la majeure A ».

Quand un compilateur **B** (majeure plus récente) lit un projet écrit pour **A** (dont la majeure a cassé des choses), il n'essaie pas en silence : il **avertit et propose un choix** :

1. **`rgl migrate`** : réécrit ce qui peut l'être automatiquement, et liste le reste.
2. **Compiler quand même avec le compilateur compatible** : B récupère le compilateur de la version demandée, l'installe et l'utilise, **toujours avec la validation de l'utilisateur**. L'historique de compatibilité, c'est donc l'ensemble des anciens binaires, pas du code de compatibilité dans B (pas d'« éditions » à la Rust).

Les anciens compilateurs viennent des **releases GitHub** du dépôt, avec un fichier d'**empreintes SHA-256** publié ; B télécharge, vérifie l'empreinte, range dans `<cache>/toolchains/A.c/` (compté et vidé par `rgl cache`) et le relance. C'est le principe de `tools/fetch-tools.cs` pour Zig. Pas de signature cryptographique pour l'instant. Le patch résolu est le dernier de la mineure demandée.

Les paquets déclarent leur `"rgl"` de la même façon ; un paquet de la majeure A reste utilisable depuis un projet B tant que B sait le compiler (ou le fait compiler par le compilateur A).

## Ce qui est stable et ce qui ne l'est pas

**Dans la promesse** (cassé seulement par une majeure) : syntaxe et sémantique du langage, std, codes de diagnostic, options de la CLI, formats `rgl.json`, `rgl.lock`, de l'index et du manifeste de paquet.

**Hors promesse, étiquetés « instable »** (peuvent changer en mineure tant qu'ils portent l'étiquette dans la doc, le survol et un avertissement) : **Paper, HTTP, natif/descriptors, `cpp {}`, `unsafe`, WebAssembly, XML (`XmlNode`, `import xml`, `xml<train>`), `soa mold` et les parcours `|S|>` / `||S|>`, Crypto (AES-GCM écrit à la main, non audité)**. Ils entrent dans la promesse quand l'utilisateur les déclare stables. Les fuseaux horaires, eux, sont dans la promesse.

**Jamais promis** : le C++ généré, le runtime C++ et ses en-têtes, l'IR, les requêtes `rgl/…` du serveur de langage.

Les « pas encore pris en charge » restent des erreurs, pas des promesses.

## Plateformes

La 1.0 promet **Windows et Linux** (x86_64), Linux **testé en CI** (`.github/workflows/ci.yml`). macOS est hors 1.0 : il s'ajoute en mineure quand il a un runner de test. Aucune promesse sur Linux tant que la CI n'est pas verte.

## Avant la 1.0 (décidé à la relecture du 2026-12-20)

Rien de tout cela n'est un risque de casse : ce sont des manques qui se voient tout de suite ou dont la politique dépend.

- `@deprecated` sur **toutes** les déclarations (mold, enum, ingot, constante, champ, variante, membre d'extension), pas seulement les gears : la politique ne fait que déprécier en mineure.
- Guard et emit **génériques** (`guard f<T>(…)`).
- Valeurs à **cycle de vie dans les tableaux et les nullables** (`[Handle]`, `Handle?`) ; dictionnaires, unions et résultats après.
- La CI Linux verte, et la correction de ce qu'elle révélera du runtime POSIX.
- Ce qui est listé dans « À coder » ci-dessous.

Tout le reste des « pas encore » est une **addition** : une mineure après la 1.0.

## À coder (rien n'est fait)

- ~~La clé `"rgl"` de `rgl.json` (compilateur et paquets) et la comparaison de versions en lettres.~~ Fait (E166, `RglVersion`).
- ~~`rgl migrate`~~ (fait, sans migration enregistrée tant qu'aucune majeure n'a cassé).
- ~~Le téléchargement, la vérification SHA-256 et le lancement d'un ancien compilateur, avec validation de l'utilisateur.~~ Fait (`--old-compiler` ou choix interactif ; assets `rgl-A.c.N-plateforme.zip` et `SHA256SUMS.txt`).
- ~~L'avertissement « une version `s-` existe pour votre version »~~ (fait : W073, table `SecurityReleases.Known`).
- La publication des releases avec leurs empreintes, à prévoir dès `A.a`.
- ~~Passer `rgl --version` à la notation en lettres~~ (fait : `A.a-beta.1`) ; ~~l'étiquette « instable »~~ (fait : survol, docs, avertissement W072, clé `unstable`).

## Décisions encore ouvertes

Aucune décision bloquante. À préciser quand on codera : la forme exacte de l'avertissement `s-`, ce que `rgl migrate` sait réécrire, et la liste exacte des modules étiquetés instables au moment de la publication.
