# 17. Diagnostics

## 17.1 Lire un diagnostic

```text
erreur[E003]: valeur de type « string » là où « int » est attendu
 --> main.rgl:2:12
  |
2 |     int n: 'a';
  |            ^^^ de type « string »
  |
  = aide : « n » est déclarée « int »
  = aide : « string » ne se convertit pas en « int »
```

- Le préfixe donne le **niveau** : `erreur[E…]` (la compilation s'arrête après l'étape en cours), `avertissement[W…]`, `info[I…]` (notice).
- ` --> fichier:ligne:colonne` situe le problème ; le soulignement `^` (erreur) ou `~` (avertissement) marque l'étendue, avec une étiquette courte.
- Les lignes `= aide :` proposent une correction.
- Chaque étape (lexer, parseur, binder, émission) ne s'exécute que si la précédente n'a pas d'erreur.
- **Aucune erreur de Clang n'est montrée** : un échec du C++ généré est un « bug du transpileur », avec le journal brut dans `<cache>/projets/<projet>/build.log`. Exceptions : E144 (lecture d'un en-tête natif) et E146 (compilation de ton C++) sont des erreurs de **tes** fichiers.
- Couleurs : désactivées si la sortie est redirigée, avec `NO_COLOR` ou `TERM=dumb`.
- `rgl doc check` ajoute les codes `DOC001` à `DOC012` (commentaires `///`, chapitre 13), qui n'apparaissent que par cette commande.

## 17.2 Tableau des codes

Extrait de `Diagnostics/DiagnosticCodes.cs` (E = erreur, W = avertissement, I = information). Les codes présents dans le compilateur mais qui n'ont pas de ligne ci-dessous n'existent pas.

| Code | Sens |
|---|---|
| E001 | `var` dont le type ne peut pas être déduit de la valeur (`var x: null;`). |
| E002 | Affectation ou `undefine` d'une variable qui n'existe pas. |
| E003 | Valeur d'un type différent de celui de la variable qui la reçoit (déclaration ou affectation). |
| E004 | Type rappelé dans `nom: T <-` différent du type déclaré de la variable. |
| E005 | Affectation d'une constante. |
| E006 | Variable sans valeur : déclarée sans valeur initiale (`int a;`), ou utilisée après `undefine`. |
| E007 | Le cas visé par `goto` n'existe pas dans le switch. |
| E008 | `goto` vers une valeur qu'aucun `case` constant ne porte, dans un switch qui a des `case eval`. |
| E009 | Un opérateur que deux types de l'opération surchargent de la même façon, ou plusieurs définitions qui conviennent. |
| E010 | `<` défini sans `>`, ou `>` sans `<`. |
| E011 | Nom de type primitif (`int`, `string`…) utilisé comme identificateur. |
| E013 | Modification en place du contenu d'une variable qui n'est pas `mut` : `pos.x <- 3.0`. |
| E014 | Ajout (`push`, `add`) dans un tableau ou un dictionnaire reçu en paramètre sans `mut`. |
| E015 | Train d'entrée dont la signature n'est pas `([string] args): uint`. |
| E016 | Fichier `.forge` sans en-tête `forge:`. |
| E017 | `@fire` sur un gear dont le type de retour n'est pas `void` : personne ne lira son résultat. |
| E018 | `@async` ou `@fire` sur un gear `pure` : attendre est un effet. |
| E019 | Un symbole d'une bibliothèque C (fonction, struct, enum) que le code RGL nomme et que les liaisons n'ont pas converti (`rgl check`). |
| E021 | Chaîne, template ou regex non fermé. |
| E022 | Commentaire de bloc `/* … */` non fermé. |
| E023 | Caractère qui ne peut commencer aucun token. |
| E024 | Flottant incomplet : `1.` au lieu de `1.0`. |
| E025 | Littéral `0x`, `0b` ou `0o` sans chiffres. |
| E026 | Identificateur de plus de 255 caractères. |
| E027 | Suffixe inconnu après un nombre (les durées acceptent `ms`, `s`, `min`, `h`). |
| E028 | Octet UTF-8 invalide dans un fichier source. |
| E029 | Fichier source encodé en UTF-16 ou UTF-32 (marque BOM détectée). |
| E030 | Token attendu absent : `;`, `)`, `train`, nom de paramètre… |
| E031 | Étape de pipeline attendue après `|>` ou `!>` : gear, `done`, `fail` ou `$ valeur`. |
| E032 | Expression attendue : littéral, nom, appel ou expression entre parenthèses. |
| E033 | Type attendu : type primitif, nom de type ou `[T]`. |
| E034 | Contenu après le `;` du train : un fichier ne contient qu'un seul train. |
| E035 | Gear appelé mais introuvable. |
| E036 | Fichier d'entrée sans train d'entrée. |
| E037 | Train sans guard non préfixé par `!` (sauf `train |> done;`). |
| E038 | Chemin (train ou rail) qui ne se termine ni par `done`, ni par `fail`, ni par `$ valeur`. |
| E039 | Étape écrite après la terminaison d'un chemin : elle ne serait jamais exécutée. |
| E040 | Types incompatibles : opérandes d'un opérateur, code de sortie qui n'est pas un `uint`, entier trop grand… |
| E041 | Nom utilisé mais déclaré nulle part. |
| E042 | Séquence d'échappement inconnue dans une chaîne (`"\q"`). |
| E044 | Nom déjà déclaré dans le même bloc (et pas libéré par `undefine`). |
| E045 | Accolade de template mal formée : `{` sans `}`, ou `}` seul (une accolade littérale s'écrit `\{` ou `\}`). |
| E046 | Pas de `increment<X>` invalide : X doit être un entier au moins égal à 1, qui tient dans le type de la variable. |
| E047 | Division ou reste entier par un zéro connu à la compilation : le programme s'arrêterait à coup sûr. |
| E048 | `$` hors d'un `case eval` (ou d'un `$ valeur` de fin de train). |
| E049 | `break` ou `goto` hors d'un switch. |
| E050 | La valeur d'un switch modifie une variable : elle doit être pure. |
| E051 | Valeur de `case` (ou cible de `goto`) qui n'est pas connue à la compilation. |
| E052 | Deux `case` de même valeur, ou deux `default`, dans un switch. |
| E053 | Instruction au niveau du fichier (variable, if, switch…) : elle s'écrit dans un gear. |
| E054 | Constante de niveau fichier écrite après un gear ou le train : les constantes viennent en tête. |
| E055 | Deux gears de même nom dans le fichier. |
| E056 | Un gear qui renvoie une valeur peut atteindre la fin de son corps, ou un `return;` sans valeur. |
| E057 | Un gear `pure` appelle un gear qui ne l'est pas. |
| E058 | Appel d'un gear avec un mauvais nombre d'arguments. |
| E059 | `return` hors d'un gear. |
| E060 | `fail`, `done` ou `as!` hors d'un guard : seul un guard peut échouer. |
| E062 | Un guard ou un emit appelé dans une expression : il ne s'appelle que comme étape d'un train. |
| E063 | Un emit au milieu d'un chemin : il termine toujours le train ou le rail. |
| E064 | Train préfixé par `!` alors qu'il appelle un guard. |
| E065 | `done` dans un guard dont le type de retour n'est pas celui de son premier paramètre. |
| E066 | Entrée ou sortie (`-> console`, `<- console`) dans un gear `pure`. |
| E067 | Emit qui termine le train d'entrée avec un type de retour autre que `void` ou `uint`. |
| E068 | `pure` sur un guard ou un emit : seul un gear peut l'être. |
| E069 | Rail `!>` hors d'un train : un gear laisse remonter les erreurs de ses appels. |
| E070 | Mot réservé (`continue`, `for`, `class`…) utilisé comme nom, valeur ou instruction. |
| E071 | Deux champs de même nom dans un mold, un type mold anonyme ou une valeur de mold. |
| E072 | Valeur par défaut d'un champ qui n'est pas connue à la compilation. |
| E073 | Mold qui se contient lui-même, directement ou par d'autres molds (ou par ses spreads). |
| E074 | Champ inconnu dans `valeur.champ`, ou `.` sur une valeur qui n'est pas un mold. |
| E075 | Deux molds de même nom, ou un mold qui prend un nom de type réservé (`Exception`). |
| E076 | Symbole réservé : `++`, `--`, `?:`. |
| E077 | Type nullable mal formé : `T??`, `void?`, le nullable d'un nullable. |
| E078 | Union ou résultat mal formé : `null`, un nullable ou `void` comme membre. |
| E080 | Bras de `match` qui ne correspond pas à la valeur : type absent de l'union, `ok`/`err` sur une union, type sur un résultat. |
| E081 | Deux bras de `match` pour le même cas, ou deux `default`. |
| E082 | `match` sans `default` qui ne couvre pas tous les cas. |
| E083 | Enum mal formé : vide, variante en double, type sous-jacent qui n'est pas un primitif. |
| E084 | Valeurs d'enum : toutes ou aucune selon que le type est écrit, connues à la compilation, du type sous-jacent, sans doublon. |
| E085 | Cast impossible : types sans relation, ou conversion que `as` ne fait pas (texte vers nombre). |
| E086 | Valeur connue à la compilation qui ne tient pas dans le type d'un cast, ou hors des bornes d'un type borné. |
| E087 | Type borné mal formé : type non numérique, borne inconnue à la compilation ou du mauvais type, borne basse au-dessus de la haute. |
| E088 | `°` ou `°<-` sur une valeur qui n'est pas un ingot. |
| E089 | Ingot mal formé : nom déjà pris par un gear, ingot qui repose sur lui-même. |
| E090 | Rail mal placé : sans crochets (`!> [ … ]`), ou après une étape qui n'est pas un appel. |
| E091 | `fail` d'une valeur qui n'est ni un texte ni une erreur (un mold avec `message` et `where`). |
| E092 | Taille de tableau invalide : inconnue à la compilation, trop petite, ou minimum au-dessus du maximum. |
| E093 | Type de clé de dictionnaire sans ordre fiable (flottant, mold…). |
| E094 | Deux clés égales, connues à la compilation, dans un dictionnaire écrit. |
| E095 | Boucle `*` sur autre chose qu'un guard. |
| E096 | Guard bouclé par `*` qui ne renvoie pas le type de sa première entrée : sa valeur ne peut pas y revenir. |
| E097 | Point de reprise `^N` déjà posé dans le train, ou devant autre chose qu'un gear ou un guard à un seul paramètre. |
| E098 | Reprise `^N` vers un point inconnu, ou que le chemin n'a pas encore passé. |
| E099 | Limite de tours ou de reprises nulle, ou trop grande (`*<0>`, `^1<0>`). |
| E100 | Intervalle invalide : borne ou pas qui n'est pas un entier, bornes sans type commun, pas nul, ou pas qui va dans l'autre sens que des bornes connues (`[10..0 by 2]`). |
| E101 | `mut` mal placé : sur une constante, sur un type qui n'est ni un tableau, ni un mold, ni un dictionnaire, sur un paramètre de train, sur un paramètre de lambda hors d'un parcours, ou un gear à paramètre `mut` passé comme une lambda. |
| E102 | Argument d'un paramètre `mut` qui n'est pas une variable `mut` du même type, ou passé deux fois au même appel ; parcours qui modifie sur place autre chose qu'une variable `mut`. |
| E103 | Un nom désigne deux choses dans un fichier : train, gear, mold, enum, ingot, constante ou import partagent un seul espace de noms (`as` renomme un import qui gêne). |
| E104 | Déclaration qui n'est pas à sa place : commune écrite après un train nommé, déclaration qu'un fichier de ce genre ne contient pas, train nommé hors d'un fichier `forge: train`. |
| E105 | Le fichier `.rgl` d'entrée n'a pas d'en-tête. |
| E106 | Genre de fichier inconnu après `forge:`. |
| E107 | Import d'un fichier introuvable, ou ambigu. |
| E108 | Imports circulaires : le graphe des fichiers doit être sans cycle. |
| E109 | `import X only {nom}` d'un nom que le fichier importé ne déclare pas. |
| E110 | Un train appelle un train qui n'est pas écrit au-dessus de lui, ou une déclaration commune appelle un train du fichier. |
| E111 | Un train dont les fins n'ont pas de type commun. |
| E112 | Fichier `forge: train` sans train par défaut, ou bloc de train sans train. |
| E113 | `export {nom}` d'un nom que l'index de la box n'a pas importé. |
| E114 | Un argument générique qui ne respecte pas la contrainte de son paramètre (`number`, `error`, `{TYPE champ}`). |
| E115 | Arguments génériques en trop, ou paramètre générique qu'aucun argument ne permet de déduire. |
| E116 | Argument d'un paramètre de valeur qui n'est pas une valeur connue à la compilation, ou valeur là où un type est attendu (et inversement). |
| E117 | Déclaration générique invalide : nom de paramètre en double, valeur dans un mold, contrainte inconnue. |
| E118 | Opérateur ou conversion mal déclaré : mauvais nombre de paramètres, mold absent des opérandes, type de retour, doublon. |
| E119 | Extension mal déclarée : nom en double, `this` qui n'est pas du type étendu, constante ou gear sans `this` sur un type qui n'est pas nommé. |
| E120 | Paramètre par défaut mal placé ou mal écrit : avant un paramètre obligatoire, `mut`, `this`, dans un train ou un opérateur, valeur spéciale d'un mauvais type. |
| E121 | Precast mal écrit : champ sans valeur dans un precast qui déclare son mold, ou valeur non connue à la compilation. |
| E122 | Gear `pure` avec un paramètre `mut` : modifier l'appelant est un effet. |
| E123 | Namespace mal écrit, en double dans un fichier, ou déjà pris par un autre fichier du projet. |
| E124 | `spawn` mal placé (argument, étape de pipeline), mal écrit (options inconnues, exécutable `rgl`) ou sans la std. |
| E125 | Une annotation inconnue, mal placée ou mal écrite, ou un `@tap` sur un gear qui n'en veut pas. |
| E126 | Durée littérale qui ne tient pas dans 64 bits de millisecondes ou n'est pas un nombre entier de millisecondes (`1.0005s`). |
| E127 | Regex mal écrite : un motif que le moteur ne compile pas, un flag inconnu ou en double, une méthode mal appelée. |
| E128 | `await` hors d'un gear `@async` : il n'y a rien à suspendre. |
| E129 | Une promesse jetée : l'appel d'un gear `@async` écrit comme instruction, sans `await` ni variable qui la garde. |
| E130 | `await` ou `cancel` d'autre chose qu'une promesse. |
| E131 | Un type `Promise<…>` mal écrit, ou un type d'erreur de promesse qui n'a pas les champs d'`AsyncException`. |
| E132 | Un gear `@task` qui partage un état entre threads : un paramètre promesse ou flux de fichier, ou un appel qui attend, lance ou bloque sur la boucle. |
| E133 | Dans un gear `@fire`, le résultat d'un `await` qui peut échouer est ignoré : personne ne lira l'erreur. |
| E134 | Un paramètre `params` mal placé ou mal écrit : pas le dernier, pas un tableau `[T]`, avec `mut`, `this` ou une valeur par défaut, dans un train ou un opérateur. |
| E135 | Le gear de fin d'un mold (`mold Handle -> fermer`) n'existe pas, n'est pas un gear ordinaire sans échec, ou n'a pas la signature `gear fermer(Handle h): void`. |
| E136 | Copie d'une valeur à cycle de vie : elle n'a qu'un propriétaire, elle se déplace (`b:: a`) ou se rend d'un calcul. |
| E137 | Un type à cycle de vie là où il serait copié ou partagé : une constante, un tableau, un nullable, une union, un résultat, une lambda, une tâche. |
| E138 | Un dataset invalide : son mold est inconnu ou ne se déduit pas, une entrée est en double ou porte un nom réservé, il n'a aucune entrée, ou un identifiant est inconnu. |
| E139 | Mode sûr : une erreur qu'un pas d'un train (ou d'un rail) peut envoyer et qu'aucun rail ne traite. |
| E140 | Mode sûr : une reprise `^N<M>` dans un rail, qui s'épuiserait en continuant avec ce qui la suit sans rien dire. |
| E141 | Mode sûr : le résultat ignoré d'un `spawn` ou d'un `await` écrit comme instruction, qui peut être une erreur (un avertissement en mode libre). |
| E142 | Boucles bornées (clé `loop` de `rgl.json` à `"safe"`) : une boucle de guard ou une reprise sans limite, ou un `goto` de switch, qui peut tourner sans fin. |
| E143 | Mode sûr : un pas du train atteint un `@fire`, détaché : ses erreurs et son résultat n'arrivent à aucun rail. |
| E144 | Un en-tête C d'un fichier `forge: native` que Clang ne lit pas : il a une erreur, ou la chaîne de compilation manque. |
| E145 | Un composant écrit en C++ (`guard f(…): T;` et son fichier `.rgl.cpp`) mal déclaré : pas de fichier, pas un guard, un type ou une option qu'il ne prend pas encore en charge. |
| E146 | Le C++ d'un fichier `.rgl.cpp` que Clang refuse : c'est une erreur du fichier de l'utilisateur, pas un bug du transpileur. |
| E147 | Opération mémoire brute refusée : hors d'un gear `unsafe`, ou sur une valeur qui n'est pas un pointeur libérable. |
| E148 | Un tableau doit être empaqueté (`pack`) avant de passer au C++. |
| E149 | Bloc C++ mal formé ou signature native incompatible. |
| E150 | Code natif ou contrat de confiance interdit par le manifeste. |
| E151 | Contrat @trusted invalide ou incohérent. |
| E152 | Plusieurs surcharges d'un gear conviennent aussi bien aux arguments de l'appel. |
| E153 | Un `soa mold` dont un champ n'est pas un tableau dynamique `[T]`, ou un parcours `|S|>` mal formé. |
| E154 | Une arène (`arena { … }`) ou un pool (`ArenaPool.set(…)`) mal utilisé : une attente ou un gear asynchrone dedans, une taille qui n'est pas une constante. |
| E155 | Paquet ou version introuvable, ou téléchargement impossible. |
| E156 | Le contenu d'un paquet n'est pas celui que `rgl.lock` a enregistré (hash différent). |
| E157 | Dépendance mal écrite, manifeste de paquet invalide, archive refusée, `rgl.lock` illisible ou périmé. |
| E158 | Deux versions d'un même paquet sont demandées : une seule vit dans le programme. |
| E159 | Des paquets qui se demandent les uns les autres. |
| E160 | E160 : `import package` d'un nom inconnu, ambigu ou qui n'est pas une dépendance du fichier. |
| E161 | E161 : un paquet lie une bibliothèque précompilée sans que le projet l'autorise (`package-trust.binaries`). |
| E162 | E162 : l'index de découverte est introuvable, illisible ou invalide, ou une entrée du dépôt d'index l'est. |
| E163 | E163 : un nom court (`rgl add json`) n'est pas dans l'index, ou plusieurs paquets le portent. |
| E164 | E164 : un script (gist) refusé : hors index, fichiers non permis, dépendance hors index, `package-trust`. |
| E165 | E165 : un réglage natif invalide (`include`, `define`, `sources`, `libraries`, `libdirs`, `system`) dans `rgl.json` ou un en-tête forge. |
| E166 | La clé `rgl` d'un projet ou d'un paquet est illisible, plus récente que ce compilateur ou d'une autre majeure (voir « Versions du compilateur », chapitre 1). |
| E167 | L'ancien compilateur demandé par un projet n'a pas pu être récupéré, vérifié (SHA-256) ou installé. |
| E168 | Un `@test` mal posé (il faut un gear ordinaire sans paramètre qui renvoie `void`), ou un fichier de test qui écrit son propre train. |
| I001 | Conversion numérique implicite sans perte (`int` vers `double`…) : une notice, rien à corriger. |
| I002 | Mode sûr : le certificat d'un programme accepté, avec les trains vérifiés et les rails qui n'ont pas lu leur erreur. |
| I003 | Une boucle du programme est vectorisée par Clang (`--explain-vectorization`). |
| I004 | Une optimisation du compilateur est appliquée (`--explain-optimizations`). |
| W001 | Redéclaration d'une variable libérée par `undefine`. |
| W002 | `break N` plus profond que le nombre de switch englobants : il sort de tous. |
| W003 | Cas non vide qui ne se termine ni par `break` ni par `goto` : il continue dans le cas suivant. |
| W004 | Rail derrière une étape qui ne peut pas échouer : il ne sera jamais pris. |
| W005 | En-tête sans `description:`. |
| W006 | Fichier source vide : aucune instruction. |
| W007 | Guard qui peut atteindre la fin de son corps : `done` implicite. |
| W008 | `<-` dans une expression, lu comme `< -` : `a<-5` devient `a < -5`. |
| W009 | Variable d'un bloc imbriqué qui masque une variable de même nom d'un bloc englobant. |
| W010 | Gear récursif, directement ou par d'autres gears : sa profondeur est limitée (clé `recursion`). |
| W011 | Coalescence ou accès sûr inutile : la valeur n'est jamais `null` (ou jamais vide, ou toujours vide). |
| W012 | `switch` sur un enum, sans `default`, qui ne couvre pas toutes les variantes. |
| W013 | Cast inutile : la valeur a déjà le type visé. |
| W014 | Déplacement impossible (`::`, `<-|`) : la variable est une constante, un paramètre, une variable capturée par une lambda, ou sa valeur doit être convertie ; elle est copiée, mais le nom source est libéré. |
| W015 | Un nom déclaré par l'utilisateur masque un nom pris dans la std. |
| W016 | Un flux de fichier déclaré `const` : il a un état interne qui change à chaque lecture. |
| W041 | Parcours d'un tableau de molds dont un champ est un tableau : cette colonne n'est pas aplatie. |
| W053 | Un gear `@async` qui ne se suspend jamais : il aurait pu être un gear ordinaire. |
| W060 | Le résultat d'un `spawn` est ignoré : il peut être une erreur. |
| W061 | L'appel d'un gear annoté `@deprecated`. |
| W062 | Un `@tap(before, …)` écrit après un `@tap` qui s'exécute après le gear. |
| W063 | Le résultat d'un `await` est ignoré : il peut être une erreur. |
| W064 | Une coroutine qui appelle un gear `@sync` : il bloque toute la boucle d'événements. |
| W065 | Mode sûr : un handler de rail finit en succès sans avoir lu l'erreur qu'il reçoit ; il se tait en la lisant ou par la métadonnée `[ignoreError]` sur le handler. |
| W066 | Mode sûr : un rail fait échouer le train avec une erreur neuve sans avoir lu celle qu'il a reçue, qui disparaît. |
| W067 | Le cache de RGL prend au moins 2 % du disque : `rgl cache clear` le vide. |
| W068 | Un `uptr` local n'est peut-être pas libéré sur tous les chemins (`free`, `delete`, `undefine` ou transfert à un `ptr`). |
| W069 | Une boucle du programme n'est pas vectorisée par Clang, avec la raison (`--explain-vectorization`). |
| W070 | Une optimisation du compilateur est écartée, avec la raison (`--explain-optimizations`). |
| W071 | `link: dynamic` dans un fichier `forge: descriptor` : l'interface binaire du C++ n'est pas garantie entre deux compilateurs. |
| W072 | Le projet emploie des fonctionnalités instables (Paper, HTTP, natif, `cpp {}`, `unsafe`, XML, `soa mold`, Crypto) : elles peuvent changer dans une version mineure ; `"unstable": true` dans `rgl.json` fait taire l'avertissement. |
| W073 | Une version de sécurité (`s-A.a.N`) existe pour la version de ce compilateur ; elle n'est jamais installée sans que tu l'aies choisie. |
