# 13. Outils : éditeur, formateur, documentation, tests

## 13.1 L'extension VS Code (`rotomeca.rgl`)

L'extension du dépôt (`editors/vscode`) lance `rgl lsp`. Elle propose :

- coloration syntaxique **et sémantique** (ingot, mold, enum, gear, extension, paramètre, constante, std, obsolète barré) ;
- **autocomplétion** : noms visibles les plus proches d'abord, membres après `x.` (champs, collections, **extensions
  applicables**), variantes d'enum, champs d'un mold à la création (obligatoires d'abord), noms de fichiers importés, `use <` ;
  **imports automatiques** (la proposition ajoute l'`import` ou le `use`) ; annotations après `@` ; en-tête `forge:` ;
- diagnostics (y compris des fichiers importés), survol (signature, documentation `///`, origine), signature d'appel,
  définition, définition de type, références, renommage, surlignage, repli, sélection étendue, plan du document, symboles
  d'espace de travail, hiérarchie d'appels, liens des imports ;
- **formatage** du document et de la sélection (officiel, sans réglage) ;
- actions rapides : importer un nom inconnu, retirer un import inutilisé, **organiser les imports**, `description: ''`, `forge: gears` ;
- indices en ligne : `mut` devant un argument `mut`, le type déduit d'un `var`, les `await` (« peut se suspendre ») ;
- **éditeur de dataset** en tableau (CodeLens « Éditer le dataset »), valeur de mold suggérée en grisé ;
- pages **`.paper`** : coloration, diagnostics, complétion des composants et layouts, définition ;
- **débogage natif** (F5 : compile en debug puis lance lldb/CodeLLDB ou vsdbg ; points d'arrêt dans le `.rgl` et les pages ;
  noms RGL au lieu des noms C++, valeurs au survol, F11 n'entre pas dans le runtime) ;
- tâches `rgl` (`compile`, `exec`, `check`), détecteur de problèmes `$rgl`, **explorateur de tests** (`*.test.rgl`) ;
- commandes de paquets (`rgl add`, `restore`, `update`, `publish`…), nouveau fichier / box / dossier d'outils.

Réglage : `rgl.compilerPath` (un `.dll` est lancé avec `dotnet`). Le serveur analyse le projet **sans Zig** et sans compiler le C++.

## 13.2 Le formateur

```powershell
rgl format                # les .rgl et .forge du dossier courant
rgl format src main.rgl   # fichiers ou dossiers choisis
rgl format --check        # n'écrit rien, échoue s'il reste des fichiers à mettre en forme
```

Quatre espaces d'indentation, **aucun réglage**. Il travaille sur les jetons et leurs commentaires, vérifie que le résultat
relit les mêmes jetons (sinon il ne change rien), garde le BOM et les fins de ligne, ne touche pas aux `.paper`, refuse les
fichiers qui ne se lisent pas jusqu'au bout. Dossiers cachés, `out` et `node_modules` ignorés.

## 13.3 Documenter : les commentaires `///`

Les commentaires `///` (trois barres exactement) sont de la documentation **XML**, lue hors du compilateur : une
documentation fausse ne fait jamais échouer un build.

```rgl
/// Double un entier.
/// <param name="valeur">Le nombre à doubler.</param>
/// <returns>Le double du nombre.</returns>
/// <attention niveau="important">Aucun contrôle de débordement ici.</attention>
gear pure doubler(int valeur): int => valeur * 2;
```

- Le texte libre au début est le raccourci de `<summary>` (jusqu'à la première balise de section) ; un résumé implicite
  **et** un `<summary>` : DOC008.
- Balises : `summary`, `param`, `returns`, `typeparam`, `example`, `see cref`, `fails type="E"` (propre à RGL, sur un
  guard ou un train), `para`, `code`, `list`… et **vos propres balises**, conservées dans l'export (`doc.custom` en JSON).
- Le bloc doit être collé à la déclaration (une ligne vide ou un `//` le détache) ; il précède `export`/les annotations.
- **Plusieurs langues** : `<lang name="fr">…</lang><lang name="en">…</lang>` à la racine du commentaire ; la langue est
  celle de `CurrentUICulture` de la machine du compilateur (exacte, puis parents `fr-CA` → `fr`, puis `en`, puis le premier bloc).

```rgl
/// <lang name="fr">
/// <summary>Double un nombre.</summary>
/// </lang>
/// <lang name="en">
/// <summary>Doubles a number.</summary>
/// </lang>
gear doubler(int x): int => x * 2;
```

| Commande | Effet |
|---|---|
| `rgl doc check [fichier] [--strict]` | Vérifie les commentaires du projet (jamais ceux de la std) ; `--strict` : un avertissement fait échouer |
| `rgl doc build [fichier]` | Écrit `out/docs/api.json` et `api.xml` (les fichiers du projet) |
| `rgl doc [-d dossier] [--private] [--cpp] [--website url]` | Écrit le site statique dans `out/docs` (voir ci-dessous) ; `--private` décrit aussi ce qui n'est pas visible des autres fichiers ; `--cpp` ajoute la documentation Doxygen du runtime C++ ; `--website` fait rediriger `index.html` vers le site web de RGL |

### Le site de documentation

`rgl doc` écrit `out/docs/` : `index.html` (le `README.md` du projet suivi d'une carte par module, avec la `description:` de son en-tête), une page par
déclaration publique sous `api/<Module>/<Nom>.html`, `api.json`, `api.xml` et `_assets/` (le design system, embarqué dans le compilateur). Le dossier est
réécrit entièrement à chaque passage. Les liens sont relatifs : le site s'ouvre depuis le disque (`file://`), rien n'est téléchargé à la génération
(les polices viennent de la feuille du design system, avec une police système de repli hors ligne).

- Chaque mold, enum, error, ingot, train, guard, gear, emit et constante a sa page ; les champs et les variantes sont dans le tableau de la page de leur
  conteneur. Les gears de même nom d'un module partagent une page, une fiche et une ancre (`#nom-1`, `#nom-2`) par surcharge.
- Un gear public qui renvoie un mold, une enum ou un ingot du même module apparaît aussi dans la section « Création » de la page de ce type.
- Les membres d'un bloc `extend` sont sur la page du type étendu (section « Extensions ») ; si le type n'est pas dans le projet (`int`, `[T]`…), le bloc a
  sa page `extend-<Type>.html`.
- Le Markdown (Markdig) n'accepte aucun HTML brut : tout est échappé. Un nom écrit en code qui désigne un symbole documenté devient un lien. Le code RGL des
  blocs ```` ```rgl ```` et des signatures est coloré à la génération par le lexer du compilateur.
- Les noms qui commencent par `_` et ce qui n'est pas exporté ne sont pas décrits, sauf avec `--private`.
- `--website <url>` (ou la variable d'environnement `RGL_WEBSITE_URL`, l'option l'emporte) : `index.html` redirige vers cette adresse `http(s)://`, l'accueil du site de documentation devient `accueil.html` et le menu reçoit un bouton « Site web » après « Runtime C++ ». Sans elle, rien ne change. La documentation publiée par la CI utilise la variable de dépôt `RGL_WEBSITE_URL` (Settings > Variables), sinon l'adresse par défaut du fichier `ci.yml`.
- `--cpp` lance Doxygen (celui que `rgl setup` installe, ou `RGL_DOXYGEN`, ou celui du PATH) sur les en-têtes du runtime C++ et écrit `out/docs/cpp/` ; le menu du site mène à `cpp/index.html`
  et chaque page de Doxygen a un lien de retour vers l'accueil. Sans Doxygen, la commande échoue avant d'écrire quoi que ce soit.

Contrôles (`DOCxxx`, affichés par `rgl doc check` seulement) : DOC001 XML invalide, DOC002 paramètre inconnu, DOC003 paramètre
non décrit (notice), DOC004 `cref` non résolu, DOC005 `<returns>` sans valeur, DOC006 balise inconnue, DOC007 `typeparam`
inconnu, DOC008 doublon, DOC010 `<fails>` mal placé, DOC011 nom public sans résumé (notice), DOC012 attribut manquant.
**La std est entièrement documentée** et un test le vérifie : toute nouvelle déclaration de la std doit l'être.

## 13.4 Tests

Le module `Test` : `assertTrue`, `assertFalse`, `assertEqual`, `assertNotEqual`, `assertNear`, `assertNull`,
`assertNotNull`, `failTest`, `test(nom, () => { … })`, `withFixture(setup, test, teardown)`, `benchmark(nom, n, action)`
et un journal de doublure (`newCallLog`, `recordCall`, `callCount`, `assertCalled`).

Un échec écrit un rapport avec la position de l'appel sur la sortie d'erreur et arrête le programme avec le code **1** ;
un test réussi sort avec 0. Les fichiers `nom.test.rgl` sont reconnus par l'explorateur de tests de l'extension et
ne sont jamais le fichier d'entrée d'un dossier ; leurs imports se résolvent depuis la racine du projet.

### `@test` et `rgl test`

Un fichier `nom.test.rgl` à la racine du projet contient des gears `@test` : un test est un gear sans paramètre qui renvoie `void`, ni `pure`, ni
générique, ni asynchrone (E168 sinon). Le fichier n'écrit pas de train : `rgl test` le fournit.

```rgl
import Maths only {add};
use <Test> only {assertEqual, assertTrue};

@test
gear additionne_deux_entiers(): void {
    assertEqual(3, add(1, 2));
}

@test
gear zero_est_neutre(): void {
    assertTrue(add(0, 7) eq 7, 'zéro doit être neutre');
}
```

`rgl test [fichier.test.rgl | -d dossier] [--filter texte] [--release]` compile chaque fichier de test, lance chaque test dans son propre processus (un
échec n'arrête donc pas les autres, ni ne partage d'état avec eux) et écrit le rapport :

```text
Maths.test.rgl
  ✓ additionne_deux_entiers (54 ms)
  ✗ zero_est_neutre (8 ms, code 1)
      ÉCHEC (Maths.test.rgl:11:5) : attendu 7, reçu 0 - zéro doit être neutre

2 test(s) : 1 réussi(s), 1 échoué(s).
```

Le code de sortie de la commande est 1 s'il reste un test échoué ou un fichier qui ne compile pas. `--filter` ne lance que les tests dont le nom contient
le texte (sans casse). Un test qui dépasse deux minutes est arrêté. `@test` n'a aucun effet en dehors de `rgl test`.

Le module `Test` permet aussi d'écrire un programme de test seul, avec `test(nom, () => { … })` :

<!-- test: run -->
```rgl
use <Test> only {assertEqual, assertTrue, test};

gear pure doubler(int v): int => v * 2;

emit principal(): uint {
    test('doubler', () => assertEqual(4, doubler(2)));     // (attendu, obtenu)
    test('positif', () => assertTrue(doubler(3) > 0, 'doit être positif'));
    return 0;
}

!train |> principal;
```
```text
- doubler
  réussi
- positif
  réussi
```

## 13.5 Observer le build

`--explain-optimizations`, `--explain-vectorization`, `--count-allocations`, `--emit-cpp`, `--emit-asm`, `rgl cache --size`,
`rgl check` : voir les chapitres 1, 11 et 12.
