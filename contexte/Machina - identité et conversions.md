# Machina : identité et conversions (section à insérer dans la spec v0.1)

Statut : proposition à valider, rien n'est codé. Cette section précise ce que la spec laisse implicite : comment une valeur d'un type interface ou d'une hiérarchie ouverte sait quel est son type réel, et comment on en sort.

## Principe

Une variable dont le type est une interface ou une machina polymorphe ouverte ne contient pas l'objet. Elle contient un **couple** : un pointeur propriétaire vers l'objet réel (construit avec son vrai type) et un pointeur vers la **table** de ce type pour cette interface. Il n'y a donc jamais de slicing : le type déclaré ne décide ni de la taille ni des champs de ce qui est stocké.

L'identité du type réel est dans la table. RGL compile en `-fno-rtti` : on n'utilise ni `typeid` ni `dynamic_cast`.

| Cas | Représentation | Identité du type réel |
| --- | --- | --- |
| Interface, hiérarchie ouverte | couple objet + table | identifiant dans la table |
| Hiérarchie `closed` | union par valeur | étiquette de l'union |
| Générique `where T : I` | monomorphisé | connue à la compilation |
| Machina `final` sans interface | mold en ligne | le type déclaré |

Seules les deux premières lignes ont besoin de la suite.

## Table et descripteur

Chaque machina polymorphe a un **descripteur de type**, constante unique du programme. Chaque couple (machina, interface) a une **table**.

```
mold Cercle__type { string name: 'Fichier.Cercle'; }          // adresse unique = identité
const Cercle__type Cercle__id: {};

mold Forme__table {
    TypeId type;                       // adresse de Cercle__id
    function<double(Forme__obj)> aire; // une entrée par méthode virtuelle
    function<Forme__obj(Forme__obj)> clone;   // absente si [NoCopy]
    function<void(Forme__obj)> drop;          // destructeur
    [InterfaceLink] interfaces;        // autres interfaces implémentées (voir plus bas)
}
const Forme__table Cercle__Forme_table: { type: Cercle__id, aire: Cercle__aire, … };
```

Écriture indicative, comme l'exemple de la spec : le C++ final peut ranger la table autrement. Contraintes :

- L'identifiant est l'**adresse** du descripteur (un `inline constexpr` en C++), pas un entier numéroté : pas de collision entre modules, pas d'ordre de compilation à respecter.
- Le nom unique du programme (`Fichier.Cercle`) sert au débogueur, aux messages d'erreur et à l'écriture en texte.
- La table appartient au type concret : tous les `Forme` qui sont des `Cercle` partagent la même.

## Opérations

### Test : `is`

`t is Cercle` est vrai si le type réel de `t` est `Cercle` **ou une sous-machina de `Cercle`**. Le descripteur porte un pointeur vers son parent et le test remonte la chaîne ; pour une machina `final` la comparaison d'adresse suffit. Un test du type exact (`is exactly`) viendra plus tard si le besoin se présente.

### Test avec liaison : `if (t is Cercle c)`

`c` est une **vue en lecture seule** sur l'objet réel de `t`, sans copie. Tant que `c` est visible, `t` ne peut pas être réaffecté ni déplacé (règle d'emprunt, vérifiée à la compilation, comme le rétrécissement des nullables). Pour modifier l'objet : `if (t is mut Cercle c)`, qui exige `t` déclaré `mut`.

### Conversion : `as?`, `as!`, `as`

| Écriture | Sens | Résultat |
| --- | --- | --- |
| `t as? Cercle` | copie le `Cercle` réel s'il y est | `Cercle?` |
| `t as! Cercle` | idem, échoue sinon (guard seulement) | `Cercle` ou `CastError` |
| `t as MonInterface` | vers une interface **connue** de `t` à la compilation | table du parent, sans test |
| `t as? IAutre` | vers une interface inconnue à la compilation | `IAutre?` |

- `as?` vers une machina **copie** (clone) : le résultat est une valeur ordinaire, indépendante de `t`. Pour ne pas copier, on utilise `is … c`.
- Une machina `[NoCopy]` ou à cycle de vie (A1.1) refuse `as?` et `as!` vers sa valeur ; seul `is … c` (vue) est permis.
- `as` vers une interface parente est une conversion implicite : la table du parent est une entrée de la table de l'enfant, résolue par le compilateur.
- `as?` vers une interface non parente cherche dans `interfaces` de la table (liste d'identifiants d'interface avec leur table) : parcours linéaire, listes courtes. Un `as?` dans une boucle chaude se paie.
- `as` ne peut pas **descendre** vers une machina (jamais implicite).

### `match`

```
match (t) {
    Cercle c  |> print(c.rayon);
    Carre c   |> print(c.cote);
    default   |> print('autre');
}
```

Même forme que le match sur une union : les bras de type, `default` obligatoire sur une hiérarchie ouverte ou une interface. L'exhaustivité n'est vérifiée que sur `closed` (les cas sont connus). Les bras sont testés dans l'ordre écrit.

### Appel d'une méthode

`t.aire()` lit `aire` dans la table et l'appelle avec l'objet. Aucun test d'identité. Une méthode non virtuelle de la machina de base est un appel direct sur la vue de base de l'objet.

### Égalité

`t eq u` sur des types interface est refusé (E040) sauf si l'interface déclare un opérateur `eq`. Il n'y a pas d'égalité par adresse : la sémantique est celle des valeurs, comme ailleurs en RGL. Comparer deux objets réels passe par `is`/`as?` puis `eq` du type concret.

## Copie, déplacement, destruction

- **Copie** (`b: a;`) : appelle `clone` de la table du type réel. Absente pour `[NoCopy]` : la copie est refusée (E136 comme A1.1).
- **Déplacement** (`::`, `<-|`) : ne déplace que le pointeur ; la table suit. Rien n'est cloné.
- **Destruction** : fin de portée, `undefine`, remplacement par affectation appellent `drop` de la table avec l'objet, jamais le destructeur du type déclaré : la taille réelle est celle de l'objet.
- **Valeur nulle** : une variable d'interface n'a pas de valeur par défaut. Elle doit être initialisée, ou s'écrire `MonInterface?` (un nullable de couple : pas de pointeur nul à interpréter par l'utilisateur).

## Modules et compilation

Le programme est transpilé en un seul fichier C++ : l'identité par adresse est donc sûre. Si un jour des unités se compilent séparément, les descripteurs et les tables doivent être des `inline constexpr` pour garder une adresse unique. Une machina d'un module qui n'en importe pas l'interface ne produit pas de table pour elle.

## Diagnostics à prévoir (codes à attribuer)

- test ou conversion impossible : `t is Cercle` quand `Cercle` n'est pas `Forme` ni sous-machina d'une interface de `t` (erreur, avec les types) ;
- bras de `match` jamais atteint ou doublon ;
- `as?` vers une machina `[NoCopy]` ;
- `is … c` : modification de `t` dans la portée de `c`, ou `c` utilisé hors de la branche ;
- `default` manquant sur un `match` d'interface ;
- avertissement : `as?` d'interface à interface dans une boucle.

## Ce que ça demande à RGL (prérequis ajoutés)

1. **Une identité de type stable à l'exécution** : le type primitif `typeid` et `idOf<T>()`. Conçu dans `Machina - conception de TypeId et des vues.md` (partie A).
2. **Les emprunts de lecture** (`is … c`) : les vues, avec gel de la source tant qu'elles sont visibles. Conçues dans la même note (partie B), d'abord sur les unions.
3. **Un `match` de types sur autre chose qu'une union** : couvert par les mêmes faits que `is` (bras de `match` = liaison de vue).
4. **Un pointeur à type effacé** (`uptr<T>` vers `uptr<byte>` et retour, dans `unsafe`) pour la table et le couple objet + table : voir la même note, « Ce qui manque encore ».

Sans ces quatre points, `is`, `as?` et `match` sur interface ne se réécrivent pas en RGL ordinaire : ils violeraient la règle d'or. Ils sont donc à ajouter à RGL avant les interfaces et les hiérarchies ouvertes (étape 7 de la spec). Les hiérarchies `closed` (étape 6) n'en ont besoin d'aucun.

## Décisions (validées)

- `is Cercle` accepte les sous-machina de `Cercle` ; `is exactly` plus tard si besoin.
- La vue de `is … c` est un emprunt vérifié par le compilateur (lecture seule, `is mut` pour modifier), pas une copie.
- La liste des interfaces d'une table se parcourt linéairement ; un tableau trié ne se justifie que si une mesure le demande.
- `as` vers une interface parente est implicite dans un argument de gear.

## Questions encore ouvertes

- Forme exacte de la primitive d'identité de type (`IrTypeId`) et de l'emprunt de lecture côté RGL : à concevoir avant l'étape 7.
