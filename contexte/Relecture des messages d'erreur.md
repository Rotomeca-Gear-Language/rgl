# Relecture des messages d'erreur (V1.4)

Relecture des **196 codes** et de leurs **768 sites d'émission** (messages, étiquettes sous le soulignement, lignes `= aide :`). Rien n'a été modifié dans le compilateur : ce document propose, tu valides, puis j'applique. Les codes ne changent pas (politique de versions : un code ne change jamais de sens).

## Méthode

1. Extraction de chaque `DiagnosticCodes.X` du code (message, étiquette, aide).
2. Contrôles automatiques : guillemets « », espaces avant `: ; ? !`, majuscule initiale, point final, apostrophe typographique, double espace, longueur, mots anglais, jargon interne.
3. Relecture à la main, code par code, contre le résumé du code et contre `Docs/Reference/17-diagnostics.md`.

## Verdict général

Le niveau est bon et cohérent : minuscule initiale, pas de point final, guillemets français avec espaces, « tu » pour l'aide, type écrit entre « », une étiquette sous le soulignement dans presque tous les cas. Les alertes automatiques étaient presque toutes des **faux positifs** (majuscule d'une interpolation `{what}`, `forge:` ou `header:` qui sont du code, `...` qui est l'opérateur d'étalement, `\"` de JSON dans du C#, étiquettes lues comme messages). Restent **6 points réels** de texte et **4 points de documentation**.

## A. Messages à corriger

| # | Code | Site | Actuel | Proposé |
|---|------|------|--------|---------|
| 1 | E166 | `Project/RglVersion.cs:116` | « … une majeure peut casser des programmes. « rgl migrate » et le lancement du compilateur de la majeure demandée **ne sont pas encore pris en charge** » — **périmé** : `rgl migrate` et `--old-compiler` existent. Phrase aussi trop longue (≈ 250 caractères). | « {sujet} est écrit pour la majeure {A} (« rgl » : {x}) et ce compilateur est {y} : une majeure peut casser des programmes » ; aide : « `rgl migrate` met un projet à jour ; `--old-compiler` le compile avec le compilateur de sa majeure » |
| 2 | E017 | `Binder.Async.cs:272` | « « f » est @fire : il **renvoie** void, personne ne lira son résultat » — dit le contraire de ce qui est faux (le gear renvoie autre chose que void). | « « f » est @fire : il doit renvoyer void, personne ne lira son résultat » |
| 3 | E149 | `Binder.Cpp.cs:58` | apostrophe typographique : « s**’**écrit » | apostrophe droite : « s'écrit » (le reste du compilateur n'écrit que `'`) |
| 4 | E147 | `Binder.Unsafe.cs:83` | « delete exige l'adresse d'un objet **alloué avec new** » — il n'y a pas de `new` d'allocation en RGL (on écrit `ptr<T> p: valeur;`). | « delete exige un pointeur ptr ou uptr qui possède son objet » |
| 5 | E147 | `Binder.Safe.cs:132` | « atteint du code unsafe **dans un train safe** » — le reste du compilateur dit « mode sûr ». | « atteint du code unsafe, que le mode sûr refuse » |
| 6 | E058 | `Binder.Arena.cs:73`, `Binder.Async.cs:427/504/528`, `Binder.Json.cs:143` | « … pas {n} arguments » — faux pour 0 (« 0 argument ») ; les autres sites E058 écrivent « argument(s) ». | « … pas {n} argument(s) » |

Remarque sans changement de texte : **E147 (`UnsafeRequired`) sert à huit situations différentes** (free sur autre chose qu'un pointeur, adresse empruntée, `delete`, adresse d'un temporaire, cycle de vie, train sûr…) et pas seulement « un gear unsafe est exigé ». Les messages sont justes ; c'est le **nom** et le résumé du code qui sont trop étroits. Proposition : garder le code et le nom, élargir son résumé (« Opération mémoire brute refusée : hors d'un gear unsafe, ou sur une valeur qui n'est pas un pointeur libérable »).

## B. Documentation à corriger (aucun message utilisateur)

| # | Où | Problème | Correction |
|---|----|----------|------------|
| 7 | `Diagnostics/DiagnosticCodes.cs` | **E147, E148, E159** n'ont aucun résumé `///`. | Ajouter : E147 « Opération mémoire brute refusée… », E148 « Un tableau doit être empaqueté (`pack`) avant de passer au C++ », E159 « Des paquets qui se demandent les uns les autres ». |
| 8 | `DiagnosticCodes.cs:23-24` | Le résumé de E159 (« Des paquets qui se demandent… ») est resté **au-dessus de E160**, qui a donc deux résumés ; `PackageCycle` (l. 28) est rangé sous E161. | Déplacer la ligne et la constante à leur place. |
| 9 | `Docs/Reference/17-diagnostics.md` | Les lignes **E084, E100, E101, E102, E103, E104, E110, E147, E148, E159, W014** ont une **description vide** (leur résumé est sur plusieurs lignes ou absent). | Remplir à partir des résumés. |
| 10 | `Binder.Statements.cs:598` et ailleurs | rien à signaler | — |

## C. Ce qui a été regardé et laissé tel quel

- **E040** (62 sites) est le code « types incompatibles » : son message dit à chaque fois quels types et pourquoi ; je ne propose pas de le scinder (changerait le sens d'un code).
- **E030** regroupe tous les « X attendu » du parseur : chaque message nomme ce qui manque et l'étiquette dit « manquant ici ».
- Les **étiquettes courtes** (« invalide », « non déduit », « obsolète », « optimisé ») sont des étiquettes sous le soulignement, avec le message complet au-dessus : correct.
- **E155–E168** (paquets, index, versions, tests) : messages longs mais chacun dit la cause et la commande à lancer ; les `rgl.json` écrits en dur au lieu de `ProjectManifest.FileName` (`ManifestEditor.cs`) sont sans conséquence tant que le nom ne change pas.
- 18 sites ne se lisent pas par extraction (message construit par une ternaire ou une liste d'aides : `Binder.Modules.cs:532`, `BuildPipeline.cs:155/172`, `DescriptorCommand.cs`, `SourceGraph.cs`, `CodeActionProvider.cs`…) : relus à la main dans le code, sans remarque.

## D. Suite proposée

Si tu valides A (1 à 6) et B (7 à 9) : j'applique, je mets à jour les tests et goldens qui citent ces textes (`E017`, `E147`, `E166`, `E058`), je relance les tests ciblés et je te présente le commit avant de pousser.
