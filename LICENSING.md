# Licences de RGL

RGL réunit trois choses, qui n'ont pas la même licence.

| Quoi | Où | Licence |
|---|---|---|
| Le **compilateur** : ses sources, sa construction, ses outils, l'extension Visual Studio Code, la documentation | tout le dépôt sauf ce qui suit | [EUPL 1.2](LICENSE) (`EUPL-1.2`) |
| Le **runtime C++** et la **bibliothèque standard** | `runtime/` (sauf `runtime/third_party/`), `std/` | [Apache-2.0 avec les exceptions LLVM](runtime/LICENSE) (`Apache-2.0 WITH LLVM-exception`) |
| Les composants tiers | `runtime/third_party/ctre` et la liste de [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | leur propre licence |

La répartition est aussi écrite pour les machines dans [REUSE.toml](REUSE.toml).

## Ce que ça veut dire pour toi

- **Le code RGL que tu écris** (`.rgl`, `.forge`, `.paper`) est à toi. RGL n'y met aucune condition.
- **Le programme que produit `rgl`** est à toi aussi : il n'est pas une œuvre dérivée du compilateur. Il contient le
  runtime C++ et la partie de la std qu'il utilise, sous Apache-2.0 avec l'exception LLVM : tu peux le distribuer sous la
  licence de ton choix, y compris propriétaire, **sans** avoir à reproduire la licence d'Apache dans l'exécutable. Il te
  reste à respecter les licences des sources que *tu* utilises (tes paquets, tes bibliothèques C/C++, les données de la
  std : voir les notices tierces).
- **Modifier le compilateur** et distribuer le résultat (ou l'offrir en service réseau) oblige à publier tes
  modifications sous EUPL, ou sous l'une de ses licences compatibles (GPL, AGPL, LGPL, MPL, CeCILL…).
- **Modifier la std ou le runtime** et les distribuer : Apache-2.0 avec l'exception LLVM (garde les mentions de copyright
  et indique tes changements).

Ce document est la position du projet ; ce n'est pas un avis juridique. Le texte des licences fait foi.
