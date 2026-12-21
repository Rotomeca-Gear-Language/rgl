# Composants tiers

Ce qui est livré avec RGL ou compilé dans les programmes qu'il produit, et sous quelle licence.

## Dans les programmes produits

| Composant | Où | Licence |
|---|---|---|
| CTRE (Compile-Time Regular Expressions), v3.11.0, Hana Dusíková | `runtime/third_party/ctre` (inclus par le runtime quand un programme emploie une regex) | Apache-2.0 avec les exceptions LLVM, texte dans `runtime/third_party/ctre/LICENSE` |
| Tables Unicode (normalisation NFC/NFD/NFKC/NFKD) | `runtime/include/rgl/standard/unicode_tables.hpp`, engendrées par `runtime/unicode/generate_tables.py` depuis `UnicodeData.txt` et `CompositionExclusions.txt` du Consortium Unicode | [Licence Unicode v3](https://www.unicode.org/license.txt) : © Unicode, Inc. Les données sont employées telles que publiées. |
| Table de Huffman de HPACK | `runtime/include/rgl/standard/hpack_tables.hpp`, engendrée par `runtime/unicode/generate_hpack.py` depuis la RFC 7541 | Composants de code de la RFC 7541 : licence BSD révisée de l'IETF Trust |
| libc++, libc++abi, libunwind (LLVM) et la runtime de MinGW-w64 (sous Windows) | fournis par Zig lors de l'édition de liens | Apache-2.0 avec les exceptions LLVM ; MinGW-w64 : domaine public et licences permissives (ZPL) |

Les exceptions LLVM dispensent de reproduire ces mentions dans un exécutable produit. Les données Unicode et la table
de la RFC sont de simples données : si tu redistribues les *sources* du runtime, garde leurs mentions.

## Dans l'exécutable `rgl`

| Composant | Licence |
|---|---|
| .NET (exécutable autonome) | MIT, © .NET Foundation et contributeurs ; son `ThirdPartyNotices.txt` est joint aux archives et à l'installateur |
| [Markdig](https://github.com/xoofx/markdig) (la documentation en Markdown) | BSD 2-Clause, © Alexandre Mutel |
| `Rotomeca.Core`, `Rotomeca.Rop`, `Rotomeca.Utils` | ISC, © Rotomeca (déclarée dans chaque paquet NuGet) |
| Design system de la documentation générée (`Docs/Site/assets`) | © Rotomeca |

## Téléchargés, jamais redistribués

`rgl setup` télécharge depuis leurs sites officiels, avec vérification SHA-256 : **Zig** (MIT), **OpenSSL** (Apache-2.0)
et **Doxygen** (GPL-2.0 ; il n'est qu'*exécuté* pour `rgl doc --cpp`, rien de lui n'entre dans un programme ni dans
`rgl`). Ils n'appartiennent pas à ce dépôt ni à ses archives.

Les textes complets sont dans le dossier [licenses/](licenses/README.txt), joint aux archives, aux paquets et à l'installateur.
