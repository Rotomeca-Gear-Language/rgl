# 11. Sûreté, cycle de vie, mémoire et performance

## 11.1 Cycle de vie des ressources : `mold X -> fermer`

Un mold peut déclarer un **gear de fin**, appelé tout seul quand une valeur du mold termine son cycle de vie : sortie de
portée, `undefine`, remplacement par une affectation, échec d'un guard, fin du train. Pas de `defer` à écrire.

<!-- test: run -->
```rgl
mold Connexion -> fermer {
    string nom;
}

gear fermer(Connexion connexion): void {
    std.writeLine(`Fermeture de {connexion.nom}`);
}

gear travailler(): void {
    Connexion base: {nom: 'base-de-donnees'};
    std.writeLine(`Travail avec {base.nom}`);
}

emit principal(): uint {
    travailler();
    std.writeLine('Retour dans principal');
    return 0;
}

!train |> principal;
```
```text
Travail avec base-de-donnees
Fermeture de base-de-donnees
Retour dans principal
```

Règles :

- Une valeur à cycle de vie est **move-only** : la copier est E136 (`b:: a;` ou `b <-| a;` la déplacent). Le gear de fin
  s'exécute **une seule fois**, chez le nouveau propriétaire.
- Le gear de fin ne peut pas échouer : un gear ordinaire, E135 pour un guard, un emit, un train ou un gear asynchrone ; il reçoit
  la valeur sans `mut`.
- Un mold qui contient un champ à cycle de vie en a un lui-même (ses champs se ferment dans l'ordre inverse).
- `return nom;` d'une variable locale déplace d'elle-même ; un paramètre appartient à l'appelant.
- Pas encore pris en charge (E137) : une constante de ce type, un tableau, dictionnaire, tuple, nullable, union, résultat,
  promesse ou lambda qui en contient une, un mold générique, un argument de `@task`. Un `error` n'en contient pas.
- Ne pas confondre avec `mut`, qui n'a rien à voir avec la fermeture.

## 11.2 Le mode sûr

Deux réglages indépendants de `rgl.json` :

| Réglage | Effet |
|---|---|
| `"safe": true` | Un train ne cache **aucune erreur** |
| `"loop": "safe"` | Refuse les boucles et reprises non bornées et tout `goto` (E142) |

Avec `safe`, le compilateur refuse des programmes que le mode libre accepte (sans changer la syntaxe ni le C++) :

| Code | Cas |
|---|---|
| E139 | Une étape (guard, étape d'un parcours, accumulation) qui peut échouer **sans rail** : « ajoute un rail : `verifier !> [traiter \|> done]` ». Faire échouer le train s'écrit `\|> fail` dans un rail |
| E140 | Une reprise bornée `^N<M>` (sans `!`) dans un rail : son épuisement continuerait en silence |
| E141 | Le résultat ignoré d'un `spawn` ou d'un `await` écrit comme instruction |
| E143 | Un appel qui atteint un `@fire` |
| W065 | Un rail qui finit en succès (`done`, `$ code`, emit) sans **lire** son erreur |
| W066 | Un rail qui fait échouer le train avec une autre erreur sans avoir lu celle qu'il reçoit |

`[ignoreError]` (métadonnée sur le gear qui reçoit l'erreur) supprime W065/W066 quand ignorer est voulu. Quand le programme
est accepté, la notice **I002** donne le « certificat » : trains et rails vérifiés, liste des rails qui n'ont pas lu leur erreur.
`safe` refuse aussi les chemins `unsafe` (voir le chapitre 12).

`loop: "safe"` accepte `g*<N>`, `g*<!N>`, `^N<M>`, `^N<!M>` et refuse `g*`, `^N` seuls et `goto`.

## 11.3 Débordements, récursion, positions

- `overflow` (`checked` par défaut) : une addition, soustraction, multiplication, négation, division, décalage ou
  `increment` entier qui déborde **arrête** le programme (« débordement d'entier » avec la position RGL). `unchecked`
  boucle modulo. Une division par zéro s'arrête toujours.
- `@checked` / `@unchecked` devant un gear règlent le mode de son corps ; `overflow` peut être un objet
  `{"debug": "checked", "release": "unchecked"}`.
- Dans un parcours simple (lambdas sans effet), les vérifications d'une boucle sont **groupées** : un seul test après la
  boucle, ce qui laisse Clang vectoriser.
- La récursion est limitée par `recursion` (200 par défaut) ; la récursion terminale n'a pas de limite (boucle).
- Un accès hors limites, une clé absente, un `as` hors intervalle, un index d'identifiant de dataset faussé arrêtent le
  programme ou font échouer le guard : jamais de comportement silencieux.

## 11.4 Représentation mémoire

Ces choix sont faits par le compilateur ; on les observe avec `--explain-optimizations`.

- **Molds** : les champs du struct C++ sont rangés par alignement décroissant (aucun padding entre champs) ; l'ordre du mold
  reste celui du texte, de l'égalité et des valeurs.
- **`[mold]`** : rangé **en colonnes** (SoA, « structure de tableaux ») quand les parcours n'en lisent pas tous les champs ; un
  champ jamais lu n'a pas de colonne. `[mold;N]` est en colonnes dans l'objet (AoSoA par tableaux de blocs).
  `soa mold` écrit explicitement un mold de tableaux ; `|S|>` appelle un gear par rang (`||S|>` s'arrête à la plus courte).
- **`T?`** : un `bool`, un enum ou un entier borné qui a une valeur inutilisée tient dans sa propre taille ; sinon `std::optional`.
- **Constantes de données** : un tableau de 64 éléments ou plus, ou un dictionnaire de 64 entrées ou plus, dont les valeurs sont
  connues, est écrit en données `constexpr` dans l'exécutable ; seule une boucle de recopie reste au démarrage.
- **Chaînes** : `string` est immuable (22 octets en ligne, sinon un bloc partagé avec compteur) ; sa longueur en caractères
  est mise en cache ; `substring`, `indexOf`, `split`, `replace`… sont linéaires.
- **Copies** : chaque affectation copie, sauf quand la source n'est plus lue (le compilateur déplace). `[...acc, x]` reprend le
  tableau de `acc` quand `acc` n'est plus relu ; l'accumulateur d'un `|+>` est déplacé.
- **Parcours fondus** : `a: xs ||> f; b: a ||> g;` devient une seule boucle sans tableau intermédiaire.

### Arènes et pool

```rgl
arena {                       // arena(64kb) { … } fixe la taille du premier bloc
    var vivants: particules ||> avancer;
    var texte: `{vivants.length} particules`;
    dessiner(vivants, texte);
}                             // l'arène est vidée ici
```

Dans le bloc, tableaux, textes et dictionnaires s'allouent dans une **arène** (un pointeur qu'on avance, libérée d'un coup ;
le premier bloc est réutilisé d'un tour à l'autre). Rien ne sort de l'arène sans être copié : une valeur qui en sort devient une
valeur du tas (copie), donc aucune adresse ne survit à l'arène. E154 : une attente (`await`), un appel `@async`/`@fire`/`@sync`
ou une taille non connue à la compilation dans une arène. `ArenaPool.set(valeur)` évalue la valeur sous un **pool** à listes
libres par classe de taille (jamais rendu au système).

### Profils, mesures

| Outil | Rôle |
|---|---|
| `--release`, `--release=size`, `--profile` | Profils de build (chapitre 1) |
| `--explain-optimizations` | I004 (fait) / W070 (refusé, avec la raison) : fusion, accumulateur déplacé, `[...a]` repris, récursion terminale |
| `--explain-vectorization` | I003 (boucle vectorisée, largeur) / W069 (non vectorisée, pourquoi) |
| `--count-allocations` | Allocations, octets, réallocations, copies profondes écrits en sortie |
| `--emit-cpp`, `--emit-asm` | Voir le code engendré |

Le dépôt a des bancs (`bench/`, `bench/run.ps1`, `bench/compteurs.ps1`) : aucune optimisation n'y est acceptée sans mesure
avant/après.
