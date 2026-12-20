# 9. Asynchrone et tâches

Un **seul thread** exécute le code RGL : l'asynchrone sert à ne pas **bloquer pendant une attente**, ce n'est pas du
parallélisme. Pour du travail réellement parallèle, on envoie un calcul sur un pool de threads (`@task`, `task f(x)`).

## 9.1 `@async`, `await`, `sleep`

L'appel d'un gear `@async` **démarre tout de suite** et rend une `Promise<T>` ; `await` l'attend.

<!-- test: run -->
```rgl
@async
gear calculer(int valeur): int {
    await sleep(100ms);
    return valeur * 2;
}

@async
emit principal(): uint {
    var a: calculer(10);
    var b: calculer(20);

    int x: await a ?? 0;
    int y: await b ?? 0;

    std.writeLine(`{x} + {y} = {x + y}`);
    return 0;
}

!train |> principal;
```
```text
20 + 40 = 60
```

Les deux `sleep` se chevauchent : le programme dure environ 100 ms, pas 200.

- `await p` rend `T ! AsyncException` (ou `E?` si la promesse ne rend rien) : d'où le `?? 0`. Un type d'erreur écrit doit avoir
  les champs d'`AsyncException` (`message`, `where`, `kind`).
- `T` et `Promise<T>` valent `Promise<T ! AsyncException>` : le type `Promise<…>` est le seul visible.
- `await` n'est permis que dans un gear async (E128) ; une promesse **jetée** est E129 ; `await` d'une non-promesse est E130 ;
  le résultat d'un `await` ignoré avertit W063.
- `@async` n'existe pas sur un gear `pure` (E018) ; un `guard` async et un paramètre `mut` d'un gear async ne sont « pas
  encore pris en charge » (un gear générique peut être `@async`). Un `emit` peut être `@async` : c'est alors le train d'entrée qui attend.
- Un gear async qui n'attend jamais avertit W053.
- `async` seul est un mot réservé (E070 avec l'aide `@async` / `task`).

## 9.2 Les modes

| Élément | Rôle |
|---|---|
| `@async` | Coroutine pouvant attendre |
| `@fire` | Coroutine **détachée** : gear `void`, appel `void`, personne ne lit son résultat (E017 sinon) |
| `@sync` | Gear bloquant : les opérations asynchrones qu'il appelle sont attendues sur place (W064 si une coroutine l'appelle) |
| `@task` | Gear exécuté **sur le pool de threads** ; son appel rend une promesse |
| `task f(x)` | Envoie l'appel d'un gear **ordinaire** vers le pool |
| `cancel p;` | Annule une promesse ; `p.state` rend un `TaskState` |

Opérations asynchrones reconnues par le compilateur : `sleep(durée)`, `whenAny([promesses])`, `readAsync(chemin)`,
`readBytesAsync(chemin)`, `writeAsync(chemin, texte|octets)`, `spawnAsync(exe, args…)`, `spawnAsyncWith(options, exe, args…)`.
La std ajoute `whenAll`, `timeout(promesse, durée)` et `retry(essais, pause, action)` (module `Async`).

États et erreurs : `TaskState` = `Ready`, `Running`, `Suspended`, `Completed`, `Cancelled` ; `AsyncKind` = `Cancelled`,
`Timeout`, `Aborted`, `IoError`.

Un exemple qui réunit le pool, `whenAll` et l'annulation :

<!-- test: run -->
```rgl
use <Async> only {whenAll};

gear carre(int n): int => n * n;

@async
gear lent(int n): int {
    await sleep(50ms);
    return n + 1;
}

@async
emit principal(): uint {
    var p: task carre(7);                       // sur le pool de threads
    int a: await p ?? 0;

    var r1: lent(1);
    var r2: lent(2);
    var tous: await whenAll([r1, r2]);          // [int ! AsyncException] ! AsyncException
    uint n: match (tous) { ok v |> v.length; err e |> 0; };

    Promise<int> longue: lent(5);
    cancel longue;

    std.writeLine(a);
    std.writeLine(n);
    std.writeLine(`{longue.state}`);
    return 0;
}

!train |> principal;
```
```text
49
2
Cancelled
```

## 9.3 Annulation

`cancel p;` arrête **tout de suite** une tâche suspendue (et ce qu'elle attend) : son résultat devient une erreur de genre
`Cancelled`. Une tâche en cours d'exécution s'arrête à son prochain `await`. Un travail déjà parti sur le pool ne s'interrompt
pas : donnez-lui un délai.

## 9.4 Le pool de threads : `@task`

Un `@task` ou un `task f(x)` s'exécute sur un thread du pool (un par cœur, avec vol de travail). Pour que ce soit sûr :

- le travail ne touche **ni à la boucle d'événements, ni à une promesse, ni à un `FileStream`** : E132 s'il atteint un gear
  qui attend, lance, bloque (`@sync`), ou un autre `@task`/`@fire` ;
- ses arguments et son résultat sont **copiés** (aucun paramètre `mut` ; une lambda non pure est refusée) ;
- une tâche qui en lance une autre n'est pas prise en charge : composez depuis un `@async` avec `task f(x)` et `whenAll`.

`std.whenAll` attend toutes les promesses en gardant l'ordre de leurs résultats.

## 9.5 Ce qui n'est pas ouvert

- `await` dans une lambda ou une étape de parcours/train (une lambda qui attend est un gear `@async` nommé) ;
- `Shared<T>`, `Lock<T>`, canaux : tout est copie ou déplacement ;
- `async f()` à l'appel : écrivez `task f()` ou un gear `@async`.
- En **mode sûr**, un appel qui atteint un `@fire` est refusé (E143) et le résultat ignoré d'un `await` est E141 ;
  dans un `@fire`, le résultat ignoré d'un `await` qui peut échouer est E133.
