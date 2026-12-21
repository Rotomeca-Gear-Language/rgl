# Référence du langage RGL

Documentation complète du langage RGL (V3) et de son compilateur, établie en croisant le code du compilateur, `CLAUDE.md`, le site de documentation et des essais réels (les exemples marqués ont été compilés et exécutés).

| # | Chapitre | Contenu |
|---|---|---|
| 1 | [Prise en main](01-prise-en-main.md) | Installation, commandes `rgl`, `rgl.json`, profils |
| 2 | [Lexique et opérateurs](02-lexique-et-operateurs.md) | Mots-clés, littéraux, opérateurs, précédence |
| 3 | [Variables et types](03-variables-et-types.md) | Déclarations, types, bornes, conversions, `mut`, déplacements |
| 4 | [Gears et contrôle](04-gears-et-controle.md) | Gears, défauts, `params`, surcharges, génériques, lambdas, `if`/`switch`/`match` |
| 5 | [Trains, guards, rails](05-trains-guards-rails.md) | Le flux principal, échecs, boucles, reprises |
| 6 | [Types structurés](06-types-structures.md) | Molds, enums, ingots, nullables, unions, résultats, collections |
| 7 | [Collections et parcours](07-collections-et-parcours.md) | `\|\|>`, `\|+>`, extensions, datasets, precasts |
| 8 | [Entrées-sorties et formats](08-entrees-sorties-et-formats.md) | Console, fichiers, JSON, XML, regex, `spawn` |
| 9 | [Asynchrone](09-asynchrone.md) | `@async`, `await`, `@task`, annulation |
| 10 | [Projets, modules, paquets](10-projets-modules-paquets.md) | Imports, boxes, exports, paquets, scripts |
| 11 | [Sûreté, mémoire, performance](11-surete-memoire-performance.md) | Cycle de vie, mode sûr, arènes, mesure |
| 12 | [C++ et unsafe](12-cpp-et-unsafe.md) | `.rgl.cpp`, `cpp {}`, natifs, descriptors, pointeurs |
| 13 | [Outils, documentation, tests](13-outils-documentation-tests.md) | VS Code, formateur, `///`, tests |
| 14 | [Web : HTTP et Paper](14-web-http-paper.md) | Serveur, client, pages réactives |
| 15 | [Recettes](15-recettes.md) | « Comment faire … ? » |
| 16 | [Référence de la std](16-reference-std.md) | Tous les modules et signatures |
| 17 | [Diagnostics](17-diagnostics.md) | Lire un diagnostic, tous les codes |
| 18 | [Limites et écarts](18-limites-et-ecarts.md) | Pas encore pris en charge, pièges, écarts avec le site |

Les exemples sont dans des blocs `rgl` ; ceux précédés de `<!-- test: … -->` sont des cas testés (`run` : exécuté, sortie comparée au bloc `text` suivant).
