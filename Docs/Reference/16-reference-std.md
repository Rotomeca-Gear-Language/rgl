# 16. Référence de la bibliothèque standard

Cette référence est **générée** depuis les sources de `std/` (signatures et résumés `///` en français). Elle couvre les modules visibles de l'extérieur ; les noms qui commencent par `_` sont privés.

## Comment utiliser la std

- `std.nom` désigne n'importe quel nom public de la std, à plat : `std.writeLine('x')`, `std.sqrt(2.0)`, `std.PI`.
- `use <Module>;` importe un module par son nom (`use <Math>;` puis `Math.sqrt(…)`), `use <Module> only {a, b as c};` rend des noms visibles tels quels, `use <std>;` toute la std. `import` ne cherche **pas** dans la std.
- Les **extensions** (gears écrits `extend T { … }`) s'appliquent à tout le programme sans import : `[int].sum()`, `string.split(',')`, `datetime.year()`.
- Seuls les gears atteignables sont écrits en C++ : un module non utilisé ne coûte rien.
- Un nom que tu déclares et que `use … only` fournissait déjà masque celui de la std (avertissement W015).
- Les noms d'une signature écrits avec `this` (ex. `gear sum(this [T] v)`) s'appellent comme une méthode : `liste.sum()`.

Les entrées sont rangées par module. Un « mold » est un type structurel ; les champs sont donnés après le tiret long.

### `Async`

*L'asynchrone : attendre plusieurs promesses ensemble* — fichier(s) : `std/Async.forge`

- `gear whenAll<T>([Promise<T>] promises): [T ! AsyncException]`
- `gear timeout<T>(Promise<T> promise, duration limit): Promise<T>` — Rend le résultat de la promesse si elle finit avant la durée, sinon une erreur de genre `Timeout`. La promesse d'origine n'est pas annulée : elle continue en arrière-plan.
- `gear retry<T>(uint attempts, duration delay, () => Promise<T> action): T`

### `Auth`

*Authentification : en-têtes Basic et Bearer, jetons JWT (HS256)* — fichier(s) : `std/Auth.forge`

- `mold BasicCredentials` — Un identifiant et un mot de passe reçus par l'authentification Basic. — champs : `string user`; `string password`
- `gear pure parseBasicAuthorization(string header): BasicCredentials?` — Lit un en-tête `Authorization: Basic …`.
- `gear pure parseBearerAuthorization(string header): string?` — Lit un en-tête `Authorization: Bearer …`.
- `gear pure basicAuthorization(string user, string password): string` — Écrit l'en-tête `Authorization` d'une requête Basic (côté client).
- `gear pure bearerAuthorization(string token): string` — Écrit l'en-tête `Authorization` d'une requête Bearer (côté client).
- `gear pure signJwt(string payload, string secret): string` — Fabrique un jeton JWT signé en HS256 (en-tête `{"alg":"HS256","typ":"JWT"}`).
- `gear verifyJwt(string token, string secret): string?` — Vérifie un jeton JWT HS256 : bonne forme, signature correcte (comparée en temps constant) et, s'il a une revendication `exp`, pas expiré.

### `Cbor`

*CBOR : écrire et lire une valeur de données dans le format binaire de l'IETF* — fichier(s) : `std/Cbor.forge`

- `gear pure toCbor(DataValue value): bytes` — Écrit une valeur de données en CBOR (tailles définies, flottants sur 64 bits). Une valeur de sorte table s'écrit avec ses clés en texte, dans l'ordre.
- `gear pure fromCbor(bytes data): DataValue?` — Lit une valeur de données écrite en CBOR (flottants de 16, 32 et 64 bits). Les tailles indéfinies, les étiquettes, les clés qui ne sont pas du texte et `undefined` (lu comme `null`) ne sont pas tous pris en charge : l'étiquette 0 (date en texte) et l'étiquette 1 (date en secondes) donnent une date, les autres étiquettes sont ignorées (la valeur qu'elles portent est rendue), les tailles indéfinies sont refusées.

### `Child`

*Processus enfants qui restent ouverts : écrire sur leur entrée, lire leurs sorties au fil de l'eau, attendre leur fin ou les arrêter* — fichier(s) : `std/Child.forge`

- `mold ChildProcess` — Un processus enfant lancé par `startChild` : un identifiant qui ne vaut que dans ce programme. Il garde ses trois flux ouverts jusqu'à `releaseChild` : après `childWait` (ou `killChild`), appelle `releaseChild` pour fermer ce qui reste. — champs : `long id`
- `mold ChildChunk` — Ce qu'une lecture d'un flux d'un processus enfant a donné. — champs : `string text`; `bool timedOut`; `bool closed`
- `gear startChild(string program, [string] args): ChildProcess?` — Lance un programme avec ses arguments, ses trois flux ouverts : on lui écrit par `childWrite`, on lit sa sortie par `childRead` ou `childReadLine`. Un programme nommé `rgl` est refusé.
- `gear startChildIn(string cwd, string program, [string] args): ChildProcess?` — Comme `startChild`, dans un dossier de travail donné.
- `gear childWrite(ChildProcess child, string text): bool` — Écrit un texte (en UTF-8) sur l'entrée standard du processus.
- `gear childWriteBytes(ChildProcess child, bytes data): bool` — Écrit des octets sur l'entrée standard du processus.
- `gear closeChildInput(ChildProcess child): void`
- `mold ChildBytes` — Ce qu'une lecture en octets d'un flux d'un processus enfant a donné. — champs : `bytes data`; `bool timedOut`; `bool closed`
- `gear childReadBytes(ChildProcess child, uint limit: 0, uint timeoutMs: 0): ChildBytes` — Lit des octets de la sortie standard du processus, tels quels : pour une sortie binaire (`gzip -c`, une image). Rend dès qu'il y a quelque chose.
- `gear childReadErrorBytes(ChildProcess child, uint limit: 0, uint timeoutMs: 0): ChildBytes` — Comme `childReadBytes`, sur la sortie d'erreur du processus.
- `gear childRead(ChildProcess child, uint timeoutMs: 0): ChildChunk` — Lit ce que le processus a écrit sur sa sortie standard, sans attendre plus qu'il n'en faut : dès qu'il y a quelque chose, c'est rendu. Un caractère coupé entre deux lectures est abîmé ; préfère `childReadLine` pour du texte.
- `gear childReadLine(ChildProcess child, uint timeoutMs: 0): ChildChunk` — Lit une ligne entière de la sortie standard du processus (sans son retour à la ligne) ; à la fin, ce qui reste sans retour à la ligne est rendu comme dernière ligne.
- `gear childReadError(ChildProcess child, uint timeoutMs: 0): ChildChunk` — Comme `childRead`, sur la sortie d'erreur du processus.
- `gear childReadErrorLine(ChildProcess child, uint timeoutMs: 0): ChildChunk` — Comme `childReadLine`, sur la sortie d'erreur du processus.
- `gear childWait(ChildProcess child, uint timeoutMs: 0): int?` — Attend la fin du processus.
- `gear killChild(ChildProcess child): void`
- `gear releaseChild(ChildProcess child): void`

### `Cli`

*Analyse des arguments de la ligne de commande : options longues et courtes, drapeaux, valeurs par défaut, aide générée* — fichier(s) : `std/Cli.forge`

- `mold CliOption` — Une option que le programme reconnaît : un drapeau (`--verbose`) ou une option à valeur (`--port 80`). — champs : `string name`; `string? shortName`; `string description`; `bool takesValue`; `string? defaultValue`; `bool required`
- `mold CliSpec` — Ce qu'un programme accepte sur sa ligne de commande. — champs : `string program`; `string description`; `[CliOption] options`
- `mold CliArguments` — Le résultat de l'analyse : les options données et les arguments qui n'en sont pas. — champs : `[string:string] values`; `[string] positional`
- `gear pure option(string name, string description, string? shortName: null, string? defaultValue: null, bool required: false): CliOption` — Décrit une option à valeur : `option('port', 'Le port', 'p', '8080')`.
- `gear pure flag(string name, string description, string? shortName: null): CliOption` — Décrit un drapeau, une option sans valeur : `flag('verbose', 'Plus de détails', 'v')`.
- `gear pure parseArguments([string] args, CliSpec spec): CliArguments ! ParseError` — Analyse les arguments d'un programme : `--port 80`, `--port=80`, `-p 80`, `-p80`, drapeaux (`--verbose`, `-v`, `-vq`), `--` pour finir les options, le reste est positionnel. Les valeurs par défaut sont appliquées, et une option obligatoire absente est une erreur.
- `gear pure usage(CliSpec spec): string` — Le texte d'aide d'un programme : une ligne d'usage, sa description et une ligne par option, alignées.

**Extensions de `CliArguments`**

- `gear pure has(this CliArguments arguments, string name): bool`
- `gear pure value(this CliArguments arguments, string name): string?`
- `gear pure valueOr(this CliArguments arguments, string name, string fallback): string`
- `gear pure intValue(this CliArguments arguments, string name): int?`
- `gear pure doubleValue(this CliArguments arguments, string name): double?`

### `Collections`

*Aides sur les tableaux : transformer, associer, trier et chercher par clé* — fichier(s) : `std/Collections.forge`

- `ingot index: long` — Un rang dans un tableau, une chaîne ou un type qui déclare l'opérateur `[]`.
- `gear pure map<T, U>([T] array, pure (T) => U transform): [U]` — Transforme chaque élément d'un tableau, dans l'ordre.
- `gear pure flatMap<T, U>([T] array, pure (T) => [U] transform): [U]` — Transforme chaque élément en tableau puis concatène les résultats.
- `gear pure zip<T, U>([T] array, [U] other): [(T, U)]` — Combine les éléments de même rang de deux tableaux.
- `gear pure zipWith<T, U, R>([T] array, [U] other, pure (T, U) => R combine): [R]` — Combine deux tableaux élément par élément avec une fonction, jusqu'à la longueur du plus court.
- `gear pure sortBy<T, K>([T] array, pure (T) => K key): [T]` — Trie un tableau d'après une clé calculée pour chaque élément (tri stable, ordre croissant).
- `gear pure minBy<T, K>([T] array, pure (T) => K key): T?` — L'élément dont la clé est la plus petite (le premier en cas d'égalité).
- `gear pure maxBy<T, K>([T] array, pure (T) => K key): T?` — L'élément dont la clé est la plus grande (le premier en cas d'égalité).
- `gear pure groupBy<T, K>([T] array, pure (T) => K key): [K:[T]]` — Range les éléments par clé : chaque clé donne le tableau de ses éléments, dans leur ordre.
- `gear pure mapValues<K, V, R>([K:V] dictionary, pure (V) => R transform): [K:R]` — Transforme chaque valeur d'un dictionnaire en gardant ses clés.

### `collections_ext`

*collections* — fichier(s) : `std/extentions/collections_ext.forge`


**Extensions de `<T: number> [T]`**

- `gear pure sum(this [T] array): T`
- `gear pure min(this [T] v): T?`
- `gear pure max(this [T] v): T?`

**Extensions de `<T> [T]`**

- `gear pure partition(this [T] array, pure (T) => bool test): ([T] matches, [T] others)`
- `gear pure takeWhile(this [T] array, pure (T) => bool test): [T]`
- `gear pure dropWhile(this [T] array, pure (T) => bool test): [T]`
- `gear pure chunk(this [T] array, uint size): [[T]]`
- `gear pure enumerate(this [T] array): [(index position, T value)]`
- `gear pure sortedWith(this [T] array, pure (T, T) => int compare): [T]`
- `gear sortWith(this mut [T] array, pure (T, T) => int compare): void`
- `gear pure first(this [T] array): T?`
- `gear pure last(this [T] array): T?`
- `gear pure contains(this [T] array, T what): bool`
- `gear pure indexOf(this [T] array, T what): index?`
- `gear pure any(this [T] array, pure (T) => bool test): bool`
- `gear pure all(this [T] array, pure (T) => bool test): bool`
- `gear pure join(this [T] array, string separator: ''): string`
- `gear pure concat(this [T] a, [T] b): [T]`
- `gear pure slice(this [T] v, long start, long stop): [T]`
- `gear reverse(this mut [T] v): void`
- `gear pure isEmpty(this [T] array): bool`
- `gear pure filter(this [T] array, pure (T) => bool test): [T]`
- `gear pure find(this [T] array, pure (T) => bool test): T?`
- `gear pure firstWhere(this [T] array, pure (T) => bool test): T?`
- `gear pure count(this [T] array, pure (T) => bool test): uint`
- `gear pure take(this [T] array, uint n): [T]`
- `gear pure drop(this [T] array, uint n): [T]`
- `gear pure reversed(this [T] array): [T]`
- `gear pure distinct(this [T] array): [T]`

**Extensions de `<T> [[T]]`**

- `gear pure flatten(this [[T]] arrays): [T]`

**Extensions de `<T: number> [T]`**

- `gear pure product(this [T] array): T`
- `gear pure average(this [T] array): double?`
- `gear pure sorted(this [T] array): [T]`

**Extensions de `<K, V> [K:V]`**

- `gear pure isEmpty(this [K:V] dictionary): bool`
- `gear pure getOr(this [K:V] dictionary, K key, V fallback): V`
- `gear pure firstKey(this [K:V] dictionary): K?`
- `gear pure lastKey(this [K:V] dictionary): K?`

**Extensions de `<T> [T]`**

- `gear pop(this mut [T] array): T?`
- `gear removeAt(this mut [T] array, long position): T?`
- `gear insert(this mut [T] array, long position, T value): void`
- `gear clear(this mut [T] array): void`
- `gear pure windowed(this [T] array, uint size): [[T]]`

**Extensions de `<T, U> [(T, U)]`**

- `gear pure unzip(this [(T, U)] pairs): ([T] left, [U] right)`

**Extensions de `<K, V> [K:V]`**

- `gear remove(this mut [K:V] dictionary, K key): bool`
- `gear pure entries(this [K:V] dictionary): [(K key, V value)]`
- `gear pure merge(this [K:V] dictionary, [K:V] other): [K:V]`
- `gear pure filter(this [K:V] dictionary, pure (K, V) => bool test): [K:V]`

### `Color`

*Couleurs RGB et RGBA : construction, lecture hexadécimale et conversions* — fichier(s) : `std/Color.forge`

- `ingot colorUnit: uint<0..255>` — Une composante de couleur : un entier de 0 à 255.
- `mold Color` — Une couleur opaque, par ses trois composantes. — champs : `colorUnit r`; `colorUnit g`; `colorUnit b`
- `mold ColorAlpha` — Une couleur avec sa transparence. — champs : `...Color`; `percent a`

**Extensions de `Color`**

- `const Color BLACK:`
- `const Color WHITE:`
- `const Color RED:`
- `const Color GREEN:`
- `const Color BLUE:`
- `const Color YELLOW:`
- `const Color CYAN:`
- `const Color MAGENTA:`
- `gear pure rgb(uint r, uint g, uint b): Color`
- `gear pure fromHex(string text): Color?`
- `gear pure fromHsl(double hue, double saturation, double lightness): Color`
- `gear pure toHex(this Color c): string`
- `gear pure toHsl(this Color c): (double hue, double saturation, double lightness)`
- `gear pure mix(this Color a, Color b, double amount): Color`
- `gear pure lighten(this Color c, double amount): Color`
- `gear pure darken(this Color c, double amount): Color`
- `gear pure inverted(this Color c): Color`
- `gear pure luminance(this Color c): double`
- `gear pure grayscale(this Color c): Color`

### `Complex`

*Nombres complexes : opérations, module, argument, forme polaire, exponentielle, puissance et racine* — fichier(s) : `std/Complex.forge`

- `mold Complex` — Un nombre complexe `re + im·i`. Les opérateurs `+`, `-`, `*`, `/` et le `-` unaire s'écrivent comme sur des nombres : `a * b + c`. Une division par zéro donne l'infini ou NaN, comme sur les flottants. — champs : `double re`; `double im`; `pure Complex +(Complex a, Complex b) { return {re: a.re + b.re, im: a.im + b.im}; }`; `pure Complex -(Complex a, Complex b) { return {re: a.re - b.re, im: a.im - b.im}; }`; `pure Complex -(Complex a) { return {re: -a.re, im: -a.im}; }`; `pure Complex *(Complex a, Complex b) { return {re: a.re * b.re - a.im * b.im, im: a.re * b.im + a.im * b.re}; }`; `pure Complex /(Complex a, Complex b) {`; `const double denominator: b.re * b.re + b.im * b.im`; `return {re: (a.re * b.re + a.im * b.im) / denominator, im: (a.im * b.re - a.re * b.im) / denominator}`; `}`
- `gear pure complex(double re, double im: 0.0): Complex` — Construit un complexe.
- `gear pure magnitude(Complex z): double` — Le module (la longueur) d'un complexe : `√(re² + im²)`.
- `gear pure phase(Complex z): double` — L'argument (l'angle) d'un complexe, en radians, entre -π et π.
- `gear pure conj(Complex z): Complex` — Le conjugué d'un complexe : même partie réelle, partie imaginaire opposée.
- `gear pure fromPolar(double radius, double angle): Complex` — Le complexe de module et d'angle donnés (forme polaire).
- `gear pure complexExp(Complex z): Complex` — L'exponentielle d'un complexe : `e^(a+bi) = e^a·(cos b + i·sin b)`.
- `gear pure complexPow(Complex z, int n): Complex` — Un complexe élevé à une puissance entière (par multiplications ; une puissance négative est l'inverse).
- `gear pure complexSqrt(Complex z): Complex` — La racine carrée principale d'un complexe (partie réelle positive ou nulle).
- `gear pure complexText(Complex z): string` — Écrit un complexe : `1+2i`, `3-0.5i`, `4` (un réel) ou `2i`.

### `Compression`

*Compression et décompression DEFLATE et gzip* — fichier(s) : `std/Compression.forge`

- `gear pure deflateRaw(bytes data): bytes`
- `gear pure inflateRaw(bytes data): bytes?`
- `gear pure gzipCompress(bytes data): bytes`
- `gear pure gzipDecompress(bytes data): bytes?`

### `Config`

*Lecture de fichiers de configuration : INI, TOML et YAML, en dictionnaire à clés pointées* — fichier(s) : `std/Config.forge`

- `gear pure parseIni(string text): [string:string] ! ParseError` — Lit un texte INI et le range à plat : chaque clé est le chemin de la valeur (`a.b`, `liste[0]`) et chaque valeur son texte.
- `gear pure parseToml(string text): [string:string] ! ParseError` — Lit un texte TOML et le range à plat : chaque clé est le chemin de la valeur (`a.b`, `liste[0]`) et chaque valeur son texte.
- `gear pure parseYaml(string text): [string:string] ! ParseError` — Lit un texte YAML et le range à plat : chaque clé est le chemin de la valeur (`a.b`, `liste[0]`) et chaque valeur son texte.
- `gear pure toIni([string:string] values): string` — Écrit un dictionnaire à clés pointées en INI : la partie avant le dernier point est la section, le reste la clé.

### `Console`

*Entrées et sorties de la console* — fichier(s) : `std/Console.forge`

- `const string ANSI_RESET` — La séquence ANSI qui remet le style par défaut.

### `Crypto`

*Empreintes (SHA-256, SHA-512, SHA-1, MD5, CRC32, HMAC), dérivation de clés (PBKDF2), mots de passe, identifiants (UUID) et octets aléatoires* — fichier(s) : `std/Crypto.forge`

- `gear pure sha256(bytes data): string`
- `gear pure sha256(string text): string` — L'empreinte SHA-256 d'un texte (ses octets UTF-8), en hexadécimal minuscule.
- `gear pure hmacSha256(bytes key, bytes data): string`
- `gear pure sha1(bytes data): string`
- `gear pure md5(bytes data): string`
- `gear pure crc32(bytes data): uint`
- `gear randomBytes(uint count): bytes`
- `gear uuid4(): string`
- `gear pure constantTimeEquals(bytes left, bytes right): bool`
- `gear pure sha512(bytes data): string` — L'empreinte SHA-512 d'octets, en hexadécimal minuscule (128 caractères).
- `gear pure sha512(string text): string` — L'empreinte SHA-512 d'un texte (ses octets UTF-8), en hexadécimal minuscule.
- `gear pure hmacSha512(bytes key, bytes data): string` — Le code d'authentification HMAC-SHA512, en hexadécimal minuscule.
- `gear pure pbkdf2Sha256(bytes password, bytes salt, uint iterations, uint length): bytes` — Dérive une clé d'un mot de passe par PBKDF2-HMAC-SHA256 (RFC 8018).
- `gear pure pbkdf2Sha512(bytes password, bytes salt, uint iterations, uint length): bytes` — Dérive une clé d'un mot de passe par PBKDF2-HMAC-SHA512 (RFC 8018).
- `gear hashPassword(string password, uint iterations: 600000): string` — Prépare un mot de passe à stocker : PBKDF2-HMAC-SHA256, un sel aléatoire neuf, le tout écrit `pbkdf2-sha256$itérations$sel$clé` (sel et clé en hexadécimal).
- `gear pure verifyPassword(string password, string stored): bool` — Vérifie un mot de passe contre le texte rangé par `hashPassword`, en temps constant.
- `gear pure aesGcmSeal(bytes key, bytes nonce, bytes plaintext, bytes aad): bytes?` — Chiffre avec AES-GCM, un chiffrement authentifié : le résultat ne peut être ni lu ni modifié sans la clé. Le nonce se donne : c'est le contrôle fin (le même nonce ne doit JAMAIS servir deux fois avec la même clé) ; pour un usage courant, `aesEncrypt` le tire au hasard.
- `gear pure aesGcmOpen(bytes key, bytes nonce, bytes sealed, bytes aad): bytes?` — Déchiffre avec AES-GCM et vérifie la balise : un texte modifié, une mauvaise clé, un mauvais nonce ou de mauvaises données associées sont refusés.
- `gear aesEncrypt(bytes key, bytes plaintext): bytes?` — Chiffre avec AES-GCM et un nonce tiré au hasard : le résultat est le nonce (12 octets), le texte chiffré puis la balise (16 octets), que `aesDecrypt` relit. Une clé se dérive d'un mot de passe par `pbkdf2Sha256(motDePasse as bytes, sel, 600000, 32)`, ou se tire au hasard par `randomBytes(32)`.
- `gear aesDecrypt(bytes key, bytes packed): bytes?` — Déchiffre ce que `aesEncrypt` a produit.

### `Data`

*Une valeur de données dynamique (null, booléen, entier, flottant, texte, octets, liste, table) : ce que lisent et écrivent les formats binaires* — fichier(s) : `std/Data.forge`

- `enum DataKind` — La sorte d'une valeur de données. — champs : `Null`; `Bool`; `Int`; `Double`; `Text`; `Bytes`; `List`; `Map`; `Date`
- `mold DataValue` — Une valeur de données dynamique, dont la forme n'est connue qu'à l'exécution. Un seul champ est significatif selon `kind` : `flag` pour un booléen, `number` pour un entier, `real` pour un flottant, `text`, `data`, `items` (une liste, ou les valeurs d'une table) et `keys` (les clés d'une table, une par valeur). On les construit par `dataInt`, `dataText`, `dataList`, `dataMap`… — champs : `DataKind kind`; `bool flag`; `long number`; `double real`; `string text`; `bytes data`; `[DataValue] items`; `[string] keys`
- `gear pure dataNull(): DataValue` — La valeur `null`.
- `gear pure dataBool(bool value): DataValue` — Une valeur booléenne.
- `gear pure dataInt(long value): DataValue` — Une valeur entière.
- `gear pure dataDouble(double value): DataValue` — Une valeur flottante.
- `gear pure dataText(string value): DataValue` — Une valeur textuelle.
- `gear pure dataBytes(bytes value): DataValue` — Une valeur d'octets.
- `gear pure dataList([DataValue] items): DataValue` — Une liste de valeurs.
- `gear pure dataMap([string] keys, [DataValue] items): DataValue` — Une table de valeurs à clés textuelles.
- `gear pure dataGet(DataValue table, string key): DataValue?` — La valeur d'une clé d'une table.
- `gear pure dataAt(DataValue list, long index): DataValue?` — Un élément d'une liste.
- `gear pure dataToText(DataValue value): string` — Écrit une valeur de façon lisible, proche du JSON (pour les messages et les tests : les octets s'écrivent en hexadécimal entre `h'…'`, les textes ne sont pas échappés).
- `gear pure dataDate(datetime value): DataValue` — Une date (sorte `Date`) : ses millisecondes depuis 1970 sont dans `number`. Un format sans type date (JSON, MessagePack) l'écrit en texte ISO 8601 ; CBOR l'écrit avec l'étiquette 0.
- `gear pure dataToDate(DataValue value): datetime?` — La date d'une valeur de sorte `Date`, ou d'un texte ISO 8601 (ce que JSON et MessagePack rendent d'une date).

### `DataJson`

*JSON dynamique : lire un texte JSON dont la forme n'est connue qu'à l'exécution en DataValue, et écrire une DataValue en JSON* — fichier(s) : `std/DataJson.forge`

- `gear pure parseDataJson(string text): DataValue?` — Lit un texte JSON dont la forme n'est connue qu'à l'exécution. Un entier sans point ni exposant qui tient dans 64 bits est un `Int`, tout autre nombre un `Double` ; les objets gardent l'ordre de leurs clés ; une date écrite en texte reste un `Text` (voir `dataToDate`). Les textes sont décodés, paires de substituts comprises. Pas de commentaires, pas de virgule finale. L'imbrication est limitée à 40 niveaux (la récursion du programme est limitée) et le texte lu en octets, donc la lecture ne ralentit pas sur un gros texte.
- `gear pure dataToJson(DataValue value): string` — Écrit une valeur de données en JSON compact. Les octets s'écrivent en texte base64, une date en texte ISO 8601 (`2026-10-24T10:30:00Z`), un flottant qui n'est pas un nombre fini (NaN, infini) en `null`.

### `Decimal`

*Nombres décimaux exacts : somme, produit, quotient, comparaison, arrondi, lecture et écriture, sans erreur d'arrondi binaire* — fichier(s) : `std/Decimal.forge`

- `mold Decimal` — Un nombre décimal exact : `units` divisé par dix puissance `scale` (`12.34` est `1234` avec une échelle de 2). Les opérateurs `+ - * /`, le `-` unaire et les comparaisons s'écrivent comme sur des nombres. Les calculs sont faits sur des entiers de 64 bits et s'arrêtent sur un débordement (environ 18 chiffres) ; `/` garde dix chiffres de plus que le plus précis des deux opérandes (pour une autre précision, voir `divide`). — champs : `long units`; `long scale`; `pure Decimal +(Decimal a, Decimal b) {`; `const long scale: a.scale > b.scale ? a.scale : b.scale`; `return {units: a.units * _pow10(scale - a.scale) + b.units * _pow10(scale - b.scale), scale}`; `}`; `pure Decimal -(Decimal a, Decimal b) {`; `const long scale: a.scale > b.scale ? a.scale : b.scale`; `return {units: a.units * _pow10(scale - a.scale) - b.units * _pow10(scale - b.scale), scale}`; `}`; `pure Decimal -(Decimal a) { return {units: -a.units, scale: a.scale}; }`; `pure Decimal *(Decimal a, Decimal b) { return {units: a.units * b.units, scale: a.scale + b.scale}; }`; `pure Decimal /(Decimal a, Decimal b) {`; `const long target: (a.scale > b.scale ? a.scale : b.scale) + 10` …
- `gear pure newDecimal(long units, long scale: 0): Decimal` — Construit un décimal.
- `gear pure parseDecimal(string text): Decimal?` — Lit un décimal écrit `-12.345` (un signe facultatif, des chiffres, une virgule facultative).
- `gear pure decimalText(Decimal value): string` — Écrit un décimal avec tous ses chiffres : `-12.340`.
- `gear pure normalizeDecimal(Decimal value): Decimal` — Le décimal sans ses zéros inutiles à droite : `1.500` devient `1.5`.
- `gear pure roundDecimal(Decimal value, long scale): Decimal` — Arrondit un décimal à un nombre de chiffres après la virgule : la moitié s'arrondit en s'éloignant de zéro (`2.5` donne `3`, `-2.5` donne `-3`).
- `gear pure divide(Decimal a, Decimal b, long scale): Decimal` — Divise avec une précision donnée (arrondi vers zéro).
- `gear pure decimalToDouble(Decimal value): double` — Le décimal sous forme de flottant (peut perdre de la précision).

### `Ed25519`

*Signatures numériques Ed25519 : clé publique, signature et vérification* — fichier(s) : `std/Ed25519.forge`

- `gear ed25519Seed(): bytes` — Une graine aléatoire de 32 octets, la clé secrète d'une signature Ed25519 (à garder secrète).
- `gear pure ed25519PublicKey(bytes seed): bytes?` — La clé publique qui correspond à une graine.
- `gear pure ed25519Sign(bytes seed, bytes message): bytes?` — Signe un message.
- `gear pure ed25519Verify(bytes publicKey, bytes message, bytes signature): bool` — Vérifie la signature d'un message.

### `Environment`

*L'environnement du programme : arguments, variables d'environnement, plateforme, arrêt* — fichier(s) : `std/Environment.forge`

- `gear arguments(): [string]`
- `gear getEnv(string name): string?`
- `gear setEnv(string name, string value): bool`
- `gear environment(): [string:string]` — Toutes les variables d'environnement.
- `gear exit(int code): void`
- `gear pure platform(): string`
- `gear pure architecture(): string`
- `gear pure cpuCount(): uint`

### `Errors`

*Erreurs standard : celles que le compilateur envoie lui-même (Exception, CastError, LoopError) et quelques autres* — fichier(s) : `std/Errors.forge`

- `ingot errorCode: uint` — Le code d'une erreur : 0 quand elle n'en précise pas.
- `ingot typeName: string` — Le nom d'un type, tel qu'il s'écrit dans un cast.

**Extensions de `errorCode`**

- `const errorCode NONE`
- `const errorCode NOT_FOUND`
- `const errorCode INVALID`
- `const errorCode IO`
- `error StandardError` — Base des erreurs usuelles : un code en plus du `message` et du `where` que toute erreur reçoit. — champs : `errorCode code: 0`
- `error Exception` — Ce qu'envoie `fail "texte";`, une division entière par zéro, un index hors limites, un ajout dans un tableau plein…
- `error CastError` — Ce qu'envoie un cast contrôlé (`as!`, borne, conversion de tableau) qui échoue. — champs : `string item`; `typeName target`
- `error LoopError` — Ce qu'envoie une boucle de guard `*<!N>` ou une reprise `^N<!M>` qui atteint sa limite.
- `error NotFound` — Ce qui est cherché n'existe pas. — champs : `...StandardError`; `string item`
- `error ParseError` — Un texte n'a pas pu être lu. — champs : `...StandardError`; `string input`
- `error IoError` — Une entrée ou une sortie a échoué. — champs : `...StandardError`; `string path`
- `error NativeError` — Un appel à du code C++ a lancé une exception. `message` est son `what()`, ou « exception C++ inconnue » quand elle n'en a pas (`throw 42`) ; `where` est la position RGL de l'appel, pas celle du `throw`. — champs : `string callee`
- `enum TaskState` — Où en est une tâche asynchrone (`promesse.state`). L'ordre des variantes est celui du runtime : ne pas le changer. — champs : `Ready`; `Running`; `Suspended`; `Completed`; `Cancelled`
- `enum AsyncKind` — Ce qui est arrivé à une tâche asynchrone qui n'a pas abouti. `Cancelled` est la première variante : le runtime la construit sans connaître le type généré. — champs : `Cancelled`; `Timeout`; `Aborted`; `IoError`
- `error AsyncException` — Ce qu'une promesse (`Promise<T>`) rend quand elle n'a pas abouti : annulée, délai dépassé, interrompue. — champs : `AsyncKind kind`

### `File`

*Lecture et écriture de fichiers* — fichier(s) : `std/File.forge`

- `guard readText(string path): string` — Lit tout un fichier comme un texte UTF-8 strict.
- `guard readBytes(string path): bytes` — Lit tous les octets d'un fichier sans les interpréter.
- `guard writeText(string path, string content): void` — Crée ou remplace un fichier par un texte UTF-8.
- `guard writeBytes(string path, bytes content): void` — Crée ou remplace un fichier par les octets donnés.
- `guard appendText(string path, string content): void` — Ajoute du texte UTF-8 à la fin d'un fichier.
- `gear pure exists(string path): bool`
- `gear removePath(string path, bool recursive: false): bool`
- `gear createDirectory(string path): bool`
- `gear listDirectory(string path): [string]?`
- `gear pure isDirectory(string path): bool`
- `gear pure isFile(string path): bool`
- `gear fileSize(string path): long?`
- `gear modifiedTime(string path): datetime?` — La date de dernière modification d'un fichier ou d'un dossier, en UTC.
- `gear copyFile(string from, string to, bool overwrite: false): bool`
- `gear moveFile(string from, string to): bool`

### `Geometry`

*Formes géométriques : rayons, boîtes, sphères, plans, quaternions* — fichier(s) : `std/Geometry.box/geo.forge`, `std/Geometry.box/matrix.forge`, `std/Geometry.box/shapes2d.forge`, `std/Geometry.box/Vectors.box/PreVec2.forge`, `std/Geometry.box/Vectors.box/PreVec3.forge`, `std/Geometry.box/Vectors.box/Vectors.forge`

- `const double EPSILON` — Seuil de tolérance : sous cette valeur, un rayon est considéré parallèle à un plan et un point est considéré sur un plan.
- `gear pure degToRad(double degrees): double` — Convertit des degrés en radians (raccourci de `toRadians`).
- `gear pure radToDeg(double radians): double` — Convertit des radians en degrés (raccourci de `toDegrees`).
- `mold Plane` — Un plan défini par sa normale et sa distance à l'origine : l'ensemble des points `p` tels que `normal · p = distance`. — champs : `Vector3 normal`; `double distance`

**Extensions de `Plane`**

- `gear pure signedDistance(this Plane plane, Vector3 p): double`
- `gear pure contains(this Plane plane, Vector3 p): bool`
- `mold Ray` — Un rayon : une demi-droite partant d'une origine dans une direction. — champs : `Vector3 origin`; `normalizedVec3 direction`

**Extensions de `Ray`**

- `gear pure pointAt(this Ray ray, double t): Vector3`
- `gear pure intersectPlane(this Ray ray, Plane plane): double?`
- `mold AABB3` — Une boîte alignée sur les axes, définie par ses deux coins opposés. — champs : `Vector3 min`; `Vector3 max`

**Extensions de `AABB3`**

- `gear pure contains(this AABB3 box, Vector3 p): bool`
- `gear pure center(this AABB3 box): Vector3`
- `gear pure size(this AABB3 box): Vector3`
- `gear pure intersects(this AABB3 a, AABB3 b): bool`
- `gear pure merge(this AABB3 a, AABB3 b): AABB3`
- `gear pure closestPoint(this AABB3 box, Vector3 p): Vector3`
- `mold Sphere` — Une sphère définie par son centre et son rayon. — champs : `Vector3 center`; `double radius`

**Extensions de `Sphere`**

- `gear pure contains(this Sphere s, Vector3 p): bool`
- `gear pure intersects(this Sphere a, Sphere b): bool`
- `gear pure intersectsBox(this Sphere s, AABB3 box): bool`
- `mold Quaternion` — Un quaternion `x, y, z, w`, utilisé comme rotation sans verrou de cardan (de longueur 1 pour une rotation). — champs : `double x`; `double y`; `double z`; `double w`; `pure Quaternion *(Quaternion a, Quaternion b) {`; `return {`; `x: a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y`; `y: a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x`; `z: a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w`; `w: a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z`; `}`; `}`; `pure bool eq(Quaternion a, Quaternion b) {`; `return a.x eq b.x and a.y eq b.y and a.z eq b.z and a.w eq b.w` …

**Extensions de `Quaternion`**

- `const Quaternion IDENTITY:`
- `gear pure dot(this Quaternion a, Quaternion b): double`
- `gear pure lengthSquared(this Quaternion q): double`
- `gear pure conjugate(this Quaternion q): Quaternion`
- `mold Matrix3` — Une matrice 3x3, rangée ligne par ligne ; elle représente une transformation affine du plan en coordonnées homogènes. — champs : `[double] values`; `pure Matrix3 *(Matrix3 a, Matrix3 b) {`; `const [double] cells: [0..<9] ||> (i) =>`; `a.values[i / 3 * 3] * b.values[i % 3] + a.values[i / 3 * 3 + 1] * b.values[3 + i % 3] + a.values[i / 3 * 3 + 2] * b.values[6 + i % 3]`; `return {values: cells}`; `}`

**Extensions de `Matrix3`**

- `gear pure identity(): Matrix3`
- `gear pure translation(Vector2 offset): Matrix3`
- `gear pure scaling(Vector2 factors): Matrix3`
- `gear pure rotation(double radians): Matrix3`
- `gear pure transformPoint(this Matrix3 m, Vector2 p): Vector2`
- `gear pure transformDirection(this Matrix3 m, Vector2 d): Vector2`
- `gear pure determinant(this Matrix3 m): double`
- `gear pure transpose(this Matrix3 m): Matrix3`
- `gear pure inverse(this Matrix3 m): Matrix3?`
- `mold Matrix4` — Une matrice 4x4, rangée ligne par ligne ; elle représente une transformation affine ou projective de l'espace en coordonnées homogènes. — champs : `[double] values`; `pure Matrix4 *(Matrix4 a, Matrix4 b) {`; `const [double] cells: [0..<16] ||> (i) =>`; `a.values[i / 4 * 4] * b.values[i % 4] + a.values[i / 4 * 4 + 1] * b.values[4 + i % 4]`; `+ a.values[i / 4 * 4 + 2] * b.values[8 + i % 4] + a.values[i / 4 * 4 + 3] * b.values[12 + i % 4]`; `return {values: cells}`; `}`

**Extensions de `Matrix4`**

- `gear pure identity(): Matrix4`
- `gear pure translation(Vector3 offset): Matrix4`
- `gear pure scaling(Vector3 factors): Matrix4`
- `gear pure rotationX(double radians): Matrix4`
- `gear pure rotationY(double radians): Matrix4`
- `gear pure rotationZ(double radians): Matrix4`
- `gear pure perspective(double fieldOfView, double aspect, double near, double far): Matrix4`
- `gear pure transformPoint(this Matrix4 m, Vector3 p): Vector3`
- `gear pure transformDirection(this Matrix4 m, Vector3 d): Vector3`
- `gear pure transpose(this Matrix4 m): Matrix4`
- `gear pure cofactor(this Matrix4 m, uint row, uint column): double`
- `gear pure determinant(this Matrix4 m): double`
- `gear pure inverse(this Matrix4 m): Matrix4?`
- `mold Rect` — Un rectangle aligné sur les axes. — champs : `double x`; `double y`; `double width`; `double height`
- `mold Circle` — Un cercle plein. — champs : `Vector2 center`; `double radius`
- `mold Segment` — Un segment de droite entre deux points. — champs : `Vector2 a`; `Vector2 b`
- `mold Polygon` — Un polygone simple (sans arête qui se croise), donné par ses sommets dans l'ordre. — champs : `[Vector2] points`

**Extensions de `Rect`**

- `gear pure contains(this Rect r, Vector2 p): bool`
- `gear pure intersects(this Rect a, Rect b): bool`
- `gear pure intersection(this Rect a, Rect b): Rect?`
- `gear pure merge(this Rect a, Rect b): Rect`
- `gear pure center(this Rect r): Vector2`
- `gear pure area(this Rect r): double`
- `gear pure perimeter(this Rect r): double`
- `gear pure translate(this Rect r, Vector2 offset): Rect`

**Extensions de `Circle`**

- `gear pure contains(this Circle c, Vector2 p): bool`
- `gear pure intersects(this Circle a, Circle b): bool`
- `gear pure intersectsRect(this Circle c, Rect r): bool`
- `gear pure area(this Circle c): double`
- `gear pure circumference(this Circle c): double`

**Extensions de `Segment`**

- `gear pure length(this Segment s): double`
- `gear pure midpoint(this Segment s): Vector2`
- `gear pure closestPoint(this Segment s, Vector2 p): Vector2`
- `gear pure distanceTo(this Segment s, Vector2 p): double`
- `gear pure intersection(this Segment s, Segment other): Vector2?`

**Extensions de `Polygon`**

- `gear pure signedArea(this Polygon polygon): double`
- `gear pure area(this Polygon polygon): double`
- `gear pure perimeter(this Polygon polygon): double`
- `gear pure contains(this Polygon polygon, Vector2 p): bool`
- `gear pure bounds(this Polygon polygon): Rect`
- `mold Vector2` — Un vecteur en 2 dimensions, de composantes `x` et `y`. — champs : `double x`; `double y`; `pure Vector2 +(Vector2 a, Vector2 b) { return {x: a.x + b.x, y: a.y + b.y}; }`; `pure Vector2 -(Vector2 a, Vector2 b) { return {x: a.x - b.x, y: a.y - b.y}; }`; `pure Vector2 -(Vector2 v)         { return {x: -v.x, y: -v.y}; }`; `pure Vector2 *(Vector2 v, double k) { return {x: v.x * k, y: v.y * k}; }`; `pure Vector2 *(double k, Vector2 v) { return v * k; }`; `pure bool eq(Vector2 a, Vector2 b) { return a.x eq b.x and a.y eq b.y; }`; `pure bool <(Vector2 a, Vector2 b)  { return a.x < b.x or (a.x eq b.x and a.y < b.y); }`; `pure bool >(Vector2 a, Vector2 b)  { return a.x > b.x or (a.x eq b.x and a.y > b.y); }`; `pure Vector3 implicit(Vector2 v)   { return {x: v.x, y: v.y, z: 0.0}; }`; `pure string explicit(Vector2 v) { return `({v.x}, {v.y})`; }`
- `mold Vector3` — Un vecteur en 3 dimensions : les composantes de `Vector2` plus `z`. — champs : `...Vector2`; `double z`; `pure Vector3 +(Vector3 a, Vector3 b) { return {x: a.x + b.x, y: a.y + b.y, z: a.z + b.z}; }`; `pure Vector3 -(Vector3 a, Vector3 b) { return {x: a.x - b.x, y: a.y - b.y, z: a.z - b.z}; }`; `pure Vector3 -(Vector3 v)         { return {x: -v.x, y: -v.y, z: -v.z}; }`; `pure Vector3 *(Vector3 v, double k) { return {x: v.x * k, y: v.y * k, z: v.z * k}; }`; `pure Vector3 *(double k, Vector3 v) { return v * k; }`; `pure bool eq(Vector3 a, Vector3 b) { return a.x eq b.x and a.y eq b.y and a.z eq b.z; }`; `pure bool <(Vector3 a, Vector3 b)  { return a.x < b.x or (a.x eq b.x and (a.y < b.y or (a.y eq b.y and a.z < b.z))); }`; `pure bool >(Vector3 a, Vector3 b)  { return a.x > b.x or (a.x eq b.x and (a.y > b.y or (a.y eq b.y and a.z > b.z))); }`; `pure string explicit(Vector3 v) { return `({v.x}, {v.y}, {v.z})`; }`

**Extensions de `Vector2`**

- `const Vector2 ZERO`
- `gear pure dot(this Vector2 a, Vector2 b): double`
- `gear pure lengthSquared(this Vector2 self): double`
- `gear pure distanceSquared(this Vector2 a, Vector2 b): double`

**Extensions de `Vector3`**

- `const Vector3 ZERO`
- `gear pure dot(this Vector3 a, Vector3 b): double`
- `gear pure lengthSquared(this Vector3 self): double`
- `gear pure distanceSquared(this Vector3 a, Vector3 b): double`
- `gear pure cross(this Vector3 a, Vector3 b): Vector3`
- `ingot normalizedVec3: Vector3` — Un `Vector3` de longueur 1 ; le type l'indique, mais rien ne le vérifie à la construction.

### `Http`

*Serveur HTTP/1.1 synchrone et routage minimal* — fichier(s) : `std/Http.forge`

- `mold HttpRequest` — Une requête HTTP reçue par un handler. — champs : `string method`; `string target`; `string path`; `string query`; `string headers`; `string body`; `[string:string] queryParameters`; `[string:string] routeParameters`; `[string:string] headerFields`; `[string:string] cookies`
- `mold HttpResponse` — Une réponse HTTP construite par un handler. — champs : `uint status: 200`; `string contentType: 'text/plain; charset=utf-8'`; `string body: ''`; `[string:string]? headers`; `[string]? cookies`
- `mold HttpRoute` — Une route exacte associée à son handler. — champs : `string method`; `string path`; `(HttpRequest) => HttpResponse handler`
- `mold WebSocketMessage` — Un message texte reçu sur une connexion WebSocket. — champs : `HttpRequest request`; `string text`
- `mold WebSocketRoute` — Une route WebSocket associée à son handler de messages. — champs : `string path`; `(HttpRequest) => (string) => string open`
- `mold HttpServer` — Un serveur et ses routes, évaluées dans leur ordre d'ajout. — champs : `[HttpRoute] routes`; `[WebSocketRoute] webSockets`; `[(HttpRequest, (HttpRequest) => HttpResponse) => HttpResponse]? middlewares`; `uint compressFrom: 1024`
- `error HttpError` — Échec de l'ouverture, de l'écoute ou d'une connexion HTTP. — champs : `int code`; `string operation`

**Extensions de `HttpRequest`**

- `gear pure header(this HttpRequest request, string name): string?`
- `gear pure cookie(this HttpRequest request, string name): string?`
- `gear pure basicCredentials(this HttpRequest request): BasicCredentials?`
- `gear pure bearerToken(this HttpRequest request): string?`
- `gear pure multipart(this HttpRequest request): [FormPart]?`
- `gear pure form(this HttpRequest request): [string:string]`
- `gear session(this HttpRequest request, string secret, string name: 'rgl_session'): [string:string]?`

**Extensions de `HttpResponse`**

- `gear pure redirect(string location, uint status: 302): HttpResponse`
- `gear pure noContent(): HttpResponse`
- `gear pure withHeader(this HttpResponse response, string name, string value): HttpResponse`
- `gear pure withCookie(this HttpResponse response, string name, string value, string attributes: 'Path=/; HttpOnly'): HttpResponse`
- `gear withSession(this HttpResponse response, string secret, [string:string] data, uint seconds: 3600, string name: 'rgl_session', string attributes: 'Path=/; HttpOnly; SameSite=Lax'): HttpResponse`
- `gear pure withoutSession(this HttpResponse response, string name: 'rgl_session'): HttpResponse`
- `gear pure text(string body, uint status: 200): HttpResponse`
- `gear pure html(string body, uint status: 200): HttpResponse`
- `gear pure json(string body, uint status: 200): HttpResponse`

**Extensions de `HttpServer`**

- `gear pure create(): HttpServer`
- `gear compress(this mut HttpServer server, uint minimumBytes): void`
- `gear cors(this mut HttpServer server, string origin: '*'): void`
- `gear route(this mut HttpServer server, string method, string path, (HttpRequest) => HttpResponse handler): void`
- `gear get(this mut HttpServer server, string path, (HttpRequest) => HttpResponse handler): void`
- `gear put(this mut HttpServer server, string path, (HttpRequest) => HttpResponse handler): void`
- `gear del(this mut HttpServer server, string path, (HttpRequest) => HttpResponse handler): void`
- `gear patch(this mut HttpServer server, string path, (HttpRequest) => HttpResponse handler): void`
- `gear middleware(this mut HttpServer server, (HttpRequest, (HttpRequest) => HttpResponse) => HttpResponse handler): void`
- `gear post(this mut HttpServer server, string path, (HttpRequest) => HttpResponse handler): void`
- `gear staticFiles(this mut HttpServer server): void`
- `gear staticFiles(this mut HttpServer server, string root): void`
- `gear webSocket(this mut HttpServer server, string path, (WebSocketMessage) => string handler): void`
- `gear webSocketCircuit(this mut HttpServer server, string path, (HttpRequest) => (string) => string open): void`
- `guard listen(this HttpServer server, string address: '127.0.0.1', ushort port: 8080, uint maxRequests: 0, uint workers: 0): void`
- `guard listenTls(this HttpServer server, string certificate, string privateKey, string address: '127.0.0.1', ushort port: 8443, uint maxRequests: 0, uint workers: 0): void`

### `HttpAuth`

*Authentification HTTP : intergiciels Basic, Bearer et JWT prêts à l'emploi* — fichier(s) : `std/HttpAuth.forge`

- `gear pure unauthorized(string scheme: 'Basic', string realm: 'restricted'): HttpResponse` — La réponse 401 qui demande de s'authentifier.
- `gear basicAuth((BasicCredentials) => bool verify, string realm): (HttpRequest, (HttpRequest) => HttpResponse)` — Un intergiciel qui exige une authentification Basic : sans identifiants valides, il répond 401 sans appeler la route. À ajouter par `server.middleware(basicAuth(verify, 'zone'))`.
- `gear bearerAuth((string) => bool verify, string realm): (HttpRequest, (HttpRequest) => HttpResponse)` — Un intergiciel qui exige un jeton Bearer accepté par `verify`.
- `gear jwtAuth(string secret, string realm): (HttpRequest, (HttpRequest) => HttpResponse)` — Un intergiciel qui exige un jeton JWT (HS256) signé avec `secret` et non expiré.
- `gear pure forbidden(): HttpResponse` — La réponse 403 « interdit » : la personne est connue, mais son rôle ne suffit pas.
- `gear denyUnless<T>((HttpRequest) => T? roleOf, [T] allowed): (HttpRequest)` — Un contrôle d'accès par rôle, à brancher sur `@before` (directement, ou par une annotation déclarée : `annotation exigeRole(params [Role] roles) = @before(denyUnless(roleCourant, roles));`). `roleOf` donne le rôle de l'appelant (depuis la session, un jeton JWT, une base…) ou `null` s'il n'est pas identifié : le contrôle répond alors 401 ; si son rôle n'est pas dans `allowed`, 403 ; sinon il rend `null`, et la route s'exécute.

### `HttpClient`

*Client HTTP/HTTPS synchrone : requêtes, redirections et lecture des en-têtes de la réponse* — fichier(s) : `std/HttpClient.forge`

- `mold HttpClient` — Configuration d'un client HTTP synchrone. — champs : `string headers: ''`; `uint timeout: 30000`; `uint maxRedirects: 5`
- `mold HttpClientResponse` — Réponse reçue par le client HTTP. — champs : `uint status`; `string headers`; `string body`

**Extensions de `HttpClientResponse`**

- `gear pure header(this HttpClientResponse response, string name): string?`
- `mold CookieJar` — Un pot à cookies : ce que les serveurs ont demandé de garder, par nom de machine. `sendWithJar` l'envoie avec chaque requête et le met à jour avec chaque réponse (un client qui garde sa session ouverte). Les attributs `Path`, `Domain`, `Secure` et `Expires` ne sont pas lus : un cookie est renvoyé à toute adresse de la même machine ; seul `Max-Age=0` (et un `Expires` dans le passé écrit comme `1970`) le supprime. — champs : `[string:[string:string]] hosts`
- `gear pure newCookieJar(): CookieJar` — Crée un pot à cookies vide.
- `gear pure jarHeader(CookieJar jar, string url): string` — Les cookies à envoyer à une adresse, écrits pour l'en-tête `Cookie`.
- `gear jarStore(mut CookieJar jar, string url, HttpClientResponse response): void` — Range dans le pot les cookies que la réponse a demandé de garder (lignes `Set-Cookie`).

**Extensions de `HttpClient`**

- `gear pure create(): HttpClient`
- `guard send(this HttpClient client, string method, string url, string body: ''): HttpClientResponse`
- `guard get(this HttpClient client, string url): HttpClientResponse`
- `guard post(this HttpClient client, string url, string body): HttpClientResponse`
- `guard sendWithJar(this HttpClient client, mut CookieJar jar, string method, string url, string body: ''): HttpClientResponse`

### `HttpForm`

*Formulaires HTTP : champs `application/x-www-form-urlencoded` et envois de fichiers `multipart/form-data`* — fichier(s) : `std/HttpForm.forge`

- `mold FormPart` — Une partie d'un formulaire `multipart/form-data` : un champ de texte ou un fichier envoyé. — champs : `string name`; `string? fileName`; `string? contentType`; `string content`
- `gear pure parseMultipart(string contentType, string body): [FormPart]?` — Lit un formulaire `multipart/form-data` (champs de texte et fichiers envoyés).
- `gear pure parseForm(string body): [string:string]` — Lit un formulaire `application/x-www-form-urlencoded` (`nom=Ada&age=36`), pourcentages et `+` décodés.

### `HttpLimit`

*Limitation de débit des requêtes HTTP : un intergiciel qui répond 429 au-delà d'un nombre de requêtes par fenêtre de temps* — fichier(s) : `std/HttpLimit.forge`

- `gear pure tooManyRequests(long waitMs): HttpResponse` — La réponse 429 « trop de requêtes », avec l'en-tête `Retry-After` en secondes.
- `gear rateLimit(uint limit, duration window): (HttpRequest, (HttpRequest) => HttpResponse)` — Un intergiciel qui limite le débit par appelant : au-delà de `limit` requêtes dans la fenêtre `window`, il répond 429 sans appeler la route. L'appelant est reconnu par le premier élément de l'en-tête `X-Forwarded-For` (derrière un mandataire de confiance), sinon tous les appelants partagent le même compteur ; pour une autre clé, voir `rateLimitBy`. Les requêtes `OPTIONS` ne comptent pas.
- `gear rateLimitBy(uint limit, duration window, (HttpRequest) => string keyOf): (HttpRequest, (HttpRequest) => HttpResponse)` — Comme `rateLimit`, avec la clé de l'appelant choisie par `keyOf` (une adresse, un utilisateur, une clé d'API…).

### `Logs`

*Journal : niveaux, seuil, écriture dans un fichier et messages typés* — fichier(s) : `std/Logs.forge`

- `ingot logMessage: string` — Un message de journal : un texte d'une autre identité, pour ne pas le confondre avec le nom de l'appelant.
- `enum LogLevel` — La gravité d'un message de journal. — champs : `Trace`; `Debug`; `Info`; `Warning`; `Error`; `Fatal`
- `gear setLogLevel(LogLevel minimum): void` — Règle la gravité minimale des messages : ceux de gravité moindre ne sont ni écrits ni enregistrés.
- `gear setLogFile(string path): bool` — Recopie aussi chaque message dans un fichier, ajouté à sa fin.
- `gear info(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Info` sur la console.
- `gear debug(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Debug` sur la console.
- `gear trace(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Trace` sur la console.
- `gear warning(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Warning` sur la console.
- `gear error(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Error` sur la console.
- `gear fatal(logMessage message, string caller: __CALLER__): void` — Écrit un message de gravité `Fatal` sur la console.

### `Markdown`

*Markdown vers HTML : titres, paragraphes, listes, citations, blocs de code, emphase, code, liens et images, avec le texte échappé* — fichier(s) : `std/Markdown.forge`

- `gear pure markdownToHtml(string text): string` — Convertit du Markdown en HTML : titres `#` à `######`, paragraphes (les lignes se suivent dans le même `p`), listes `-`, `*`, `+` et numérotées, citations `>`, blocs de code entre trois accents graves, règle horizontale, et dans le texte `**gras**`, `*italique*`, `` `code` ``, `[lien](adresse)` et `![image](adresse)`. Tout le texte est échappé (`<`, `>`, `&`) : du HTML écrit dans le Markdown n'est jamais recopié tel quel, et une adresse `javascript:` ne devient pas un lien. Pas de listes imbriquées, de tableaux, de titres soulignés ni de lignes de code indentées.

### `Math`

*Constantes mathématiques de base* — fichier(s) : `std/Math.box/Constants.forge`, `std/Math.box/Extra.forge`, `std/Math.box/Math.forge`

- `const double PI` — Le nombre pi, rapport de la circonférence d'un cercle à son diamètre (environ 3,14159).
- `const double TAU` — Le nombre tau, un tour complet en radians (deux fois pi, environ 6,28318).
- `const double E` — Le nombre d'Euler, base du logarithme népérien (environ 2,71828).
- `const double LN2` — Le logarithme népérien de 2 (environ 0,69315).
- `const double SQRT2` — La racine carrée de 2 (environ 1,41421).
- `gear pure isNaN(double x): bool`
- `gear pure isInfinity(double x): bool`
- `gear pure isFinite(double x): bool`
- `gear pure sinh(double x): double`
- `gear pure cosh(double x): double`
- `gear pure tanh(double x): double`
- `gear pure asinh(double x): double`
- `gear pure exp2(double x): double`
- `gear pure modulo(long a, long b): long`
- `gear pure floorDiv(long a, long b): long`
- `gear pure ceilDiv(long a, long b): long`
- `gear pure bitCount(ulong n): uint`
- `gear pure isPrime(ulong n): bool`
- `gear pure bigAdd(string a, string b): string?`
- `gear pure bigSub(string a, string b): string?`
- `gear pure bigMul(string a, string b): string?`
- `gear pure bigDivMod(string a, string b): [string]?`
- `gear pure bigCompare(string a, string b): int?`
- `gear pure bigPow(string base, uint exponent): string?` — La puissance d'un entier de taille quelconque.
- `gear pure bigFactorial(uint n): string` — La factorielle d'un entier, en décimal et sans débordement.
- `ingot percent: uint<0..100>` — Un pourcentage entier, de 0 à 100 inclus.
- `gear pure abs<T: number>(T i):T` — La valeur absolue d'un nombre.
- `gear pure nAbs<T: number>(T i): T` — L'opposée de la valeur absolue : toujours négative ou nulle.
- `gear pure sign<T: number>(T i): int<-1..1>` — Le signe d'un nombre.
- `gear pure min<T: number>(T a, T b): T` — Le plus petit de deux nombres.
- `gear pure max<T: number>(T a, T b): T` — Le plus grand de deux nombres.
- `gear pure clamp<T: number>(T value, T minVal, T maxVal): T` — Borne une valeur entre un minimum et un maximum ; les deux bornes peuvent être données dans n'importe quel ordre.
- `gear pure lerp<T: number>(T start, T end, double interp): double` — Interpolation linéaire entre deux nombres, sans borner le résultat.
- `gear pure powInt(int base, uint exp): int` — Alias historique de la surcharge entière de `pow`.
- `gear pure pow(int base, uint exp): int`
- `gear pure gcd(int a, int b): int` — Le plus grand commun diviseur de deux entiers (algorithme d'Euclide).
- `gear pure unsignedAbs(int i): uint` — La valeur absolue d'un entier, sans signe : elle existe même pour le plus petit des `int`.
- `gear pure isEven(long n): bool` — Dit si un entier est pair.
- `gear pure isOdd(long n): bool` — Dit si un entier est impair.
- `gear pure toRadians(double degrees): double` — Convertit des degrés en radians.
- `gear pure toDegrees(double radians): double` — Convertit des radians en degrés.
- `gear pure floor(double x): long` — La partie entière d'un nombre, arrondie vers le bas.
- `gear pure ceil(double x): long` — La partie entière d'un nombre, arrondie vers le haut.
- `gear pure trunc(double x): long` — La partie entière d'un nombre, sans la décimale (arrondie vers zéro).
- `gear pure round(double x): long` — L'entier le plus proche d'un nombre ; la moitié monte.
- `gear pure fract(double x): double` — La partie après la virgule, toujours positive ou nulle.
- `gear pure hypot(double a, double b): double`
- `gear pure sqrt(double x): double?`
- `gear pure pow(double base, int exp): double`
- `gear pure pow(double base, double exp): double`
- `gear pure cbrt(double x): double`
- `gear pure approxEqual(double a, double b, double absoluteTolerance: 0.000000000001, double relativeTolerance: 0.000000001): bool` — Compare deux réels avec une tolérance absolue ou relative.
- `gear pure inverseLerp(double start, double end, double value): double` — Calcule la position d'une valeur entre deux bornes, sans la borner.
- `gear pure remap(double value, double fromStart, double fromEnd, double toStart, double toEnd): double` — Transpose linéairement une valeur d'un intervalle vers un autre.
- `gear pure smoothstep(double edge0, double edge1, double x): double` — Calcule une interpolation cubique lissée entre deux bornes.
- `gear pure factorial(uint n): ulong` — La factorielle d'un entier, soit n!.
- `gear pure lcm(int a, int b): int` — Le plus petit commun multiple de deux entiers.
- `gear pure sin(double x): double` — Le sinus d'un angle, calculé par une série de 14 termes après avoir ramené l'angle dans un tour : le résultat est approché.
- `gear pure cos(double x): double` — Le cosinus d'un angle, calculé par une série de 14 termes après avoir ramené l'angle dans un tour : le résultat est approché.
- `gear pure tan(double x): double?` — La tangente d'un angle, quotient du sinus par le cosinus (résultat approché).
- `gear pure exp(double x): double` — L'exponentielle, soit e à la puissance x : la série de x / 256 puis le résultat élevé au carré huit fois (résultat approché).
- `gear pure ln(double x): double?` — Le logarithme népérien (résultat approché : réduction par division par 2 puis série).
- `gear pure log(double x, double base): double?` — Le logarithme de x dans une base donnée, quotient de deux logarithmes népériens (résultat approché).
- `gear pure log2(double x): double?` — Le logarithme en base 2.
- `gear pure log10(double x): double?` — Le logarithme en base 10.
- `gear pure atan(double x): double` — L'arc tangente (résultat approché : réduction de l'argument puis série).
- `gear pure atan2(double y, double x): double` — L'angle du point de coordonnées (x, y) par rapport à l'axe des x.
- `gear pure asin(double x): double?` — L'arc sinus (résultat approché).
- `gear pure acos(double x): double?` — L'arc cosinus (résultat approché).

### `MessagePack`

*MessagePack : écrire et lire une valeur de données dans le format binaire compact* — fichier(s) : `std/MessagePack.forge`

- `gear pure toMessagePack(DataValue value): bytes` — Écrit une valeur de données en MessagePack. Une valeur de sorte table s'écrit avec ses clés en texte, dans l'ordre.
- `gear pure fromMessagePack(bytes data): DataValue?` — Lit une valeur de données écrite en MessagePack. Les types d'extension, les clés qui ne sont pas du texte et les entiers non signés au-delà de 63 bits ne sont pas pris en charge.

### `Net`

*Réseau brut : sockets TCP et UDP bloquants, avec délai. Une prise est un entier ; `null` signale l'échec* — fichier(s) : `std/Net.forge`

- `gear tcpConnect(string host, ushort port, uint timeoutMs: 5000): long?`
- `gear tcpListen(string address: '0.0.0.0', ushort port: 0): long?`
- `gear tcpAccept(long listener, uint timeoutMs: 0): long?`
- `gear udpOpen(string address: '0.0.0.0', ushort port: 0): long?`
- `gear socketSend(long socket, bytes data): long?`
- `gear udpSend(long socket, string host, ushort port, bytes data): long?`
- `gear socketReceive(long socket, uint maxBytes, uint timeoutMs: 0): bytes?`
- `gear udpSender(): string`
- `gear socketPort(long socket): ushort`
- `gear socketClose(long socket): void`
- `gear tcpConnectAsync(string host, ushort port, uint timeoutMs: 5000): Promise<long ! AsyncException>`
- `gear tcpAcceptAsync(long listener, uint timeoutMs: 0): Promise<long ! AsyncException>`
- `gear socketSendAsync(long socket, bytes data): Promise<long ! AsyncException>`
- `gear socketReceiveAsync(long socket, uint maxBytes, uint timeoutMs: 0): Promise<bytes ! AsyncException>`

### `Paper`

*Rendu HTML sûr des fichiers Paper* — fichier(s) : `std/Paper.forge`

- `ingot html: string` — Fragment HTML déjà sûr, inséré sans échappement par Paper.
- `mold DomEvent` — Événement DOM transmis par le runtime navigateur à un handler Paper. — champs : `string type`; `string targetId: ''`; `string value: ''`; `string key: ''`
- `mold PageHead` — La tête d'une page : titre de l'onglet, scripts à charger et variables d'environnement JavaScript. Chaque connexion a la sienne, déclarée implicitement sous le nom `page` dans un fichier Paper qui l'emploie. — champs : `string title: ''`; `string shownTitle: ''`; `string pendingScripts: ''`; `string variables: ''`

**Extensions de `PageHead`**

- `gear script(this mut PageHead page, string url): void`
- `gear env(this mut PageHead page, string name, string value): void`
- `gear env(this mut PageHead page, string name, bool value): void`
- `gear env(this mut PageHead page, string name, long value): void`
- `gear settle(mut PageHead page): void` — Marque tout ce que la tête contient comme déjà envoyé au navigateur.
- `gear headHtml(mut PageHead page): string` — Le HTML initial de la tête : variables d'environnement, titre, puis scripts. Ce qui est écrit est ensuite marqué comme envoyé.
- `gear takeHead(mut PageHead page): string` — Ce qui a changé dans la tête depuis le dernier envoi, comme membre JSON `,"head":{…}` à ajouter à un message ; texte vide sans changement. Ce qui est rendu est ensuite marqué comme envoyé.
- `gear pure escapeHtml(string value): string` — Échappe un texte pour l'insérer dans le contenu d'un élément HTML.
- `gear pure escapeJson(string value): string` — Échappe un texte pour l'insérer dans une chaîne JSON.

### `Path`

*Manipulation portable des chemins de fichiers* — fichier(s) : `std/Path.forge`

- `gear pure join(string left, string right): string`
- `gear pure normalize(string path): string`
- `gear pure isAbsolute(string path): bool`
- `gear pure filename(string path): string`
- `gear pure basename(string path): string`
- `gear pure extension(string path): string`
- `gear pure dirname(string path): string`
- `gear currentDirectory(): string`
- `gear executablePath(): string`
- `gear executableDirectory(): string` — Renvoie le dossier qui contient l'exécutable.
- `gear findFile(string name, string folder: '.'): string?`
- `gear pure relative(string path, string base): string`
- `gear pure changeExtension(string path, string extension): string`

### `Png`

*Images PNG : lire (8 bits, niveaux de gris, RGB, palette, avec alpha, sans entrelacement) et écrire (RGBA 8 bits) en RGBA* — fichier(s) : `std/Png.forge`

- `mold Image` — Une image : sa taille et ses pixels en RGBA, 8 bits par canal, ligne par ligne de haut en bas (4 octets par pixel : rouge, vert, bleu, opacité). — champs : `uint width`; `uint height`; `bytes pixels`
- `gear pure newImage(uint width, uint height): Image` — Crée une image transparente (tous les octets à zéro).
- `gear pure imageFromRgba(uint width, uint height, bytes pixels): Image?` — Crée une image avec des pixels donnés.
- `gear pure pixelAt(Image image, uint x, uint y): bytes?` — Lit un pixel.
- `gear pure encodePng(Image image): bytes` — Écrit une image en PNG (RGBA 8 bits, sans filtre, compressée par deflate).
- `gear pure decodePng(bytes data): Image?` — Lit un fichier PNG. Sont pris en charge : 8 bits par canal, les types de couleur gris, gris et alpha, RGB, RGBA et palette (avec sa transparence), tous les filtres, sans entrelacement. Le reste (autres profondeurs, entrelacement) est refusé.

### `Process`

*Ce que `spawn` renvoie : le résultat d'un processus enfant, ou la raison pour laquelle il n'a pas pu s'exécuter* — fichier(s) : `std/Process.forge`

- `enum SpawnFailure` — Pourquoi un processus enfant n'a pas pu s'exécuter jusqu'au bout. — champs : `ExecNotFound`; `PermissionDenied`; `Timeout`; `IoError`
- `mold ProcessResult` — Ce qu'un processus enfant a fait : son code de sortie et ce qu'il a écrit. — champs : `int exitCode`; `string stdout`; `string stderr`
- `mold SpawnError` — L'échec du lancement d'un processus enfant. — champs : `SpawnFailure kind`; `string message`

### `Random`

*Nombres pseudo-aléatoires : un générateur de Park-Miller, déterministe pour une graine donnée* — fichier(s) : `std/Random.forge`

- `const long MODULUS` — Le modulo du générateur : l'état reste entre 1 et `MODULUS - 1`.
- `const long MULTIPLIER` — Le multiplicateur du générateur : son produit avec l'état tient dans un `long`.
- `gear choice<T>(mut Random random, [T] values): T?` — Choisit uniformément un élément d'un tableau.
- `gear shuffled<T>(mut Random random, [T] values): [T]` — Retourne une copie mélangée uniformément par Fisher-Yates.
- `mold Random` — Un générateur de nombres pseudo-aléatoires (Park-Miller) : la même graine donne toujours la même suite. — champs : `long state`

**Extensions de `Random`**

- `gear pure seed(long value): Random`
- `gear next(this mut Random random): long`
- `gear nextInt(this mut Random random, int min, int max): int`
- `gear nextDouble(this mut Random random): double`
- `gear nextBool(this mut Random random): bool`
- `gear range(int min, int max, long? baseSeed: null): int`
- `gear nextDouble(this mut Random random, double min, double max): double`
- `gear nextGaussian(this mut Random random, double mean: 0.0, double deviation: 1.0): double`
- `gear fromEntropy(): Random`

### `Results`

*Aides pour les résultats `T ! E` et les valeurs nullables `T?`* — fichier(s) : `std/Results.forge`

- `gear pure isOk<T, E>(T ! E result): bool` — Indique si un résultat est une réussite.
- `gear pure valueOf<T, E>(T ! E result): T?` — La valeur d'une réussite.
- `gear pure errorOf<T, E>(T ! E result): E?` — L'erreur d'un échec.
- `gear pure mapOk<T, U, E>(T ! E result, pure (T) => U transform): U ! E` — Transforme la valeur d'une réussite ; une erreur passe telle quelle.
- `gear pure mapError<T, E, F>(T ! E result, pure (E) => F transform): T ! F` — Transforme l'erreur d'un échec ; une réussite passe telle quelle.
- `gear pure andThen<T, U, E>(T ! E result, pure (T) => U ! E next): U ! E` — Enchaîne un calcul qui peut échouer sur la valeur d'une réussite ; une erreur l'arrête.
- `gear pure orElse<T, E>(T ! E result, pure (E) => T recover): T` — La valeur d'une réussite, ou celle que calcule `recover` à partir de l'erreur.
- `gear pure mapNullable<T, U>(T? value, pure (T) => U transform): U?` — Transforme une valeur si elle n'est pas nulle.
- `gear pure flatMapNullable<T, U>(T? value, pure (T) => U? transform): U?` — Enchaîne un calcul qui peut ne rien donner sur une valeur non nulle.
- `gear pure filterNullable<T>(T? value, pure (T) => bool test): T?` — Garde la valeur seulement si elle n'est pas nulle et passe le test.

### `Signals`

*Les signaux du système (Ctrl+C, arrêt demandé…) gardés par le programme au lieu de l'arrêter, et l'observation de fichiers* — fichier(s) : `std/Signals.forge`

- `mold FileChange` — Un changement vu sous un fichier ou un dossier observé. — champs : `string kind`; `string path`
- `gear onSignal(string name): bool`
- `gear takeSignal(): string?` — Rend le signal gardé qui est arrivé, sans attendre.
- `gear waitSignal(uint timeoutMs: 0): string?` — Attend un signal gardé.
- `gear watch(string path, uint timeoutMs: 0): [FileChange]` — Attend qu'un fichier, ou quelque chose sous un dossier, soit créé, modifié ou supprimé, et rend ce qui a changé. L'attente est bloquante : pour ne pas arrêter le reste du programme, lance-la par `task watch(chemin)` depuis un gear `@async`. Les changements sont vus en comparant la taille et la date de modification toutes les 50 millisecondes, sur toutes les plateformes ; un changement plus court que cela peut passer inaperçu.

### `Statistics`

*Aides internes aux statistiques sur des tableaux de nombres* — fichier(s) : `std/Statistics.forge`


### `stats_ext`

*Statistiques* — fichier(s) : `std/extentions/stats_ext.forge`


**Extensions de `<T: number> [T]`**

- `gear pure median(this [T] array): double?`
- `gear pure percentile(this [T] array, double p): double?`
- `gear pure variance(this [T] array, bool sample: false): double?`
- `gear pure standardDeviation(this [T] array, bool sample: false): double?`
- `gear pure range(this [T] array): double?`

### `String`

*Constantes et aides de base sur les chaînes* — fichier(s) : `std/String.forge`

- `const string SPACE` — Une espace.
- `const string END_OF_LINE` — Une fin de ligne.
- `const string TAB` — Une tabulation.
- `gear pure isEmpty(string s): bool` — Indique si un texte est vide.

### `strings_ext`

*Chaînes de caractères* — fichier(s) : `std/extentions/strings_ext.forge`

- `const string LOWER_LETTERS` — Les lettres minuscules ASCII, dans l'ordre, pour passer d'une casse à l'autre.
- `const string UPPER_LETTERS` — Les lettres majuscules ASCII, dans le même ordre que `LOWER_LETTERS`.
- `const string DIGITS` — Les chiffres décimaux.
- `const string PUNCTUATION` — Les signes de ponctuation et symboles ASCII.

**Extensions de `string`**

- `gear pure isEmpty(this string s): bool`
- `gear pure substring(this string s, long start, long stop): string`
- `gear pure indexOf(this string s, string what): long?`
- `gear pure contains(this string s, string what): bool`
- `gear pure lastIndexOf(this string s, string what): long?`
- `gear pure startsWith(this string s, string what): bool`
- `gear pure endsWith(this string s, string what): bool`
- `gear pure repeat(this string s, uint count): string`
- `gear pure reverse(this string s): string`
- `gear pure toUpper(this string s): string`
- `gear pure toLower(this string s): string`
- `gear pure isSpace(this string c): bool`
- `gear pure isDigit(this string c): bool`
- `gear pure isLetter(this string c): bool`
- `gear pure trimStart(this string s): string`
- `gear pure trimEnd(this string s): string`
- `gear pure trim(this string s): string`
- `gear pure isBlank(this string s): bool`
- `gear pure removePrefix(this string s, string prefix): string`
- `gear pure removeSuffix(this string s, string suffix): string`
- `gear pure capitalize(this string s): string`
- `gear pure padStart(this string s, uint size, string fill: ' '): string`
- `gear pure padEnd(this string s, uint size, string fill: ' '): string`
- `gear pure split(this string s, string separator): [string]`
- `gear pure splitOnce(this string s, string separator): (string before, string after, bool found)`
- `gear pure lines(this string s): [string]`
- `gear pure replace(this string s, string what, string by): string`
- `gear pure replaceAll(this string s, string what, string by): string`
- `gear pure toInt(this string s): int?`
- `gear pure toDouble(this string s): double?`

**Extensions de `<T> T`**

- `gear pure toString(this T value): string`

**Extensions de `string`**

- `gear pure isUpper(this string c): bool`
- `gear pure isLower(this string c): bool`
- `gear pure isAlphaNumeric(this string c): bool`
- `gear pure isPunctuation(this string c): bool`
- `gear pure format(this string model, params [string] values): string`

**Extensions de `<T: number> T`**

- `gear pure toFixed(this T value, uint decimals): string`
- `gear pure toRadix(this T value, uint radix): string`
- `gear pure toHex(this T value): string`
- `gear pure toBinary(this T value): string`

### `Structures`

*Piles, files, files à deux bouts, ensembles, files de priorité, tas et caches* — fichier(s) : `std/Structures.forge`

- `mold Stack<T>` — Une pile : le dernier élément ajouté est le premier retiré. — champs : `[T] items`
- `mold Queue<T>` — Une file : le premier élément ajouté est le premier retiré. — champs : `[T] items`; `uint head`
- `mold Set<K>` — Un ensemble : des éléments sans doublon, rangés dans l'ordre de leurs clés. — champs : `[K:bool] items`
- `mold PriorityQueue<T>` — Une file de priorité : l'élément retiré est toujours le plus petit selon la comparaison donnée. — champs : `[T] items`; `(T, T) => int compare`
- `gear pure newStack<T>(): Stack<T>` — Crée une pile vide.
- `gear pure newQueue<T>(): Queue<T>` — Crée une file vide.
- `gear pure newSet<K>(): Set<K>` — Crée un ensemble vide.
- `gear pure newPriorityQueue<T>(pure (T, T) => int compare): PriorityQueue<T>` — Crée une file de priorité vide.
- `mold Deque<T>` — Une file à deux bouts : on ajoute et on retire des deux côtés. Elle est faite de deux piles ; quand l'une se vide, la moitié de l'autre la remplit, donc chaque opération coûte en moyenne un temps constant. — champs : `[T] front`; `uint frontSize`; `[T] back`; `uint backSize`
- `gear pure newDeque<T>(): Deque<T>` — Crée une file à deux bouts vide.
- `mold LruCache<K, V>` — Un cache à éviction du moins récemment utilisé : il garde au plus `capacity` entrées, et quand il est plein, ajouter une nouvelle clé retire celle qui n'a pas servi depuis le plus longtemps. Lire (`get`) ou écrire (`put`) une clé la rend la plus récente. — champs : `uint capacity`; `[K:V] entries`; `[K] order`
- `gear pure newLruCache<K, V>(uint capacity): LruCache<K, V>` — Crée un cache vide.
- `mold Heap<T>` — Un tas binaire : le plus petit élément (selon `compare`) sort en premier, en un temps proportionnel au logarithme de la taille pour `push` et `pop`. À préférer à une `PriorityQueue` quand il y a beaucoup d'éléments. — champs : `[T] items`; `uint count`; `pure (T, T) => int compare`
- `gear pure newHeap<T>(pure (T, T) => int compare): Heap<T>` — Crée un tas vide.

### `structures_ext`

*Opérations sur les piles, files, ensembles et files de priorité* — fichier(s) : `std/extentions/structures_ext.forge`


**Extensions de `<T> Stack<T>`**

- `gear push(this mut Stack<T> stack, T value): void`
- `gear pop(this mut Stack<T> stack): T?`
- `gear pure peek(this Stack<T> stack): T?`
- `gear pure size(this Stack<T> stack): uint`
- `gear pure isEmpty(this Stack<T> stack): bool`

**Extensions de `<T> Queue<T>`**

- `gear enqueue(this mut Queue<T> queue, T value): void`
- `gear dequeue(this mut Queue<T> queue): T?`
- `gear pure peek(this Queue<T> queue): T?`
- `gear pure size(this Queue<T> queue): uint`
- `gear pure isEmpty(this Queue<T> queue): bool`

**Extensions de `<K> Set<K>`**

- `gear add(this mut Set<K> set, K value): bool`
- `gear remove(this mut Set<K> set, K value): bool`
- `gear pure has(this Set<K> set, K value): bool`
- `gear pure size(this Set<K> set): uint`
- `gear pure values(this Set<K> set): [K]`
- `gear pure union(this Set<K> set, Set<K> other): Set<K>`
- `gear pure intersection(this Set<K> set, Set<K> other): Set<K>`
- `gear pure difference(this Set<K> set, Set<K> other): Set<K>`

**Extensions de `<T> PriorityQueue<T>`**

- `gear push(this mut PriorityQueue<T> queue, T value): void`
- `gear pop(this mut PriorityQueue<T> queue): T?`
- `gear pure peek(this PriorityQueue<T> queue): T?`
- `gear pure size(this PriorityQueue<T> queue): uint`
- `gear pure isEmpty(this PriorityQueue<T> queue): bool`

**Extensions de `<T> Deque<T>`**

- `gear pushFront(this mut Deque<T> deque, T value): void`
- `gear pushBack(this mut Deque<T> deque, T value): void`
- `gear popFront(this mut Deque<T> deque): T?`
- `gear popBack(this mut Deque<T> deque): T?`
- `gear pure peekFront(this Deque<T> deque): T?`
- `gear pure peekBack(this Deque<T> deque): T?`
- `gear pure size(this Deque<T> deque): uint`
- `gear pure isEmpty(this Deque<T> deque): bool`
- `gear pure toArray(this Deque<T> deque): [T]`

**Extensions de `<K, V> LruCache<K, V>`**

- `gear put(this mut LruCache<K, V> cache, K key, V value): void`
- `gear get(this mut LruCache<K, V> cache, K key): V?`
- `gear pure peek(this LruCache<K, V> cache, K key): V?`
- `gear pure has(this LruCache<K, V> cache, K key): bool`
- `gear remove(this mut LruCache<K, V> cache, K key): bool`
- `gear pure size(this LruCache<K, V> cache): uint`
- `gear pure keys(this LruCache<K, V> cache): [K]`

**Extensions de `<T> Heap<T>`**

- `gear push(this mut Heap<T> heap, T value): void`
- `gear pop(this mut Heap<T> heap): T?`
- `gear pure peek(this Heap<T> heap): T?`
- `gear pure size(this Heap<T> heap): uint`
- `gear pure isEmpty(this Heap<T> heap): bool`

### `System`

*Valeur de sortie d'un programme : un entier entre 0 et 255* — fichier(s) : `std/System.forge`

- `ingot programValue: uint<0..255>` — Valeur de retour d'un programme : un code de sortie de 0 à 255.

**Extensions de `programValue`**

- `const programValue SUCCESS`
- `const programValue FAILURE`
- `gear pure from(uint<0..255> n): programValue`
- `gear pure fromCode(errorCode code): programValue`

### `Terminal`

*Le terminal : saisie sans écho, lecture d'une touche, taille de la fenêtre, barre de progression et menu à choisir aux flèches* — fichier(s) : `std/Terminal.forge`

- `gear isTerminal(): bool`
- `gear isTerminalOutput(): bool`
- `gear terminalColumns(): int`
- `gear terminalRows(): int`
- `gear enableAnsi(): bool`
- `gear readPassword(string prompt: ''): string` — Écrit une invite puis lit un mot de passe sans écho.
- `gear readKey(uint timeoutMs: 0): string?` — Attend une touche et rend son nom : `up`, `down`, `left`, `right`, `home`, `end`, `pageup`, `pagedown`, `delete`, `enter`, `tab`, `escape`, `backspace`, ou le caractère tapé. Rien n'est écrit à l'écran.
- `gear pure progressBar(long done, long total, uint width: 30): string` — Une barre de progression écrite : `[#####-----] 50%`.
- `gear showProgress(long done, long total, string label: '', uint width: 30): void` — Affiche la progression sur la ligne courante en la réécrivant (retour chariot) ; un saut de ligne final quand le travail est fini.
- `gear chooseMenu(string title, [string] options, int selected: 0): long?` — Propose un choix : sur un terminal, un menu où l'on se déplace aux flèches (`enter` valide, `escape` abandonne, un chiffre de 1 à 9 saute à l'option) ; sans terminal, une liste numérotée dont on tape le numéro sur une ligne.

### `Test`

*Vérifications pour écrire des tests : un échec écrit un rapport sur la sortie d'erreur et arrête le programme avec le code 1* — fichier(s) : `std/Test.forge`

- `gear assertTrue(bool condition, string message: '', string where: __WHERE__): void` — Vérifie qu'une condition est vraie.
- `gear assertFalse(bool condition, string message: '', string where: __WHERE__): void` — Vérifie qu'une condition est fausse.
- `gear assertEqual<T>(T expected, T actual, string message: '', string where: __WHERE__): void` — Vérifie que deux valeurs sont égales.
- `gear assertNotEqual<T>(T unexpected, T actual, string message: '', string where: __WHERE__): void` — Vérifie que deux valeurs sont différentes.
- `gear assertNear(double expected, double actual, double tolerance: 0.000001, string message: '', string where: __WHERE__): void` — Vérifie que deux flottants sont proches.
- `gear assertNull<T>(T? value, string message: '', string where: __WHERE__): void` — Vérifie qu'une valeur est nulle.
- `gear assertNotNull<T>(T? value, string message: '', string where: __WHERE__): void` — Vérifie qu'une valeur n'est pas nulle.
- `gear failTest(string message: '', string where: __WHERE__): void` — Fait échouer le test tout de suite.
- `gear test(string name, () => void body): void` — Exécute un test nommé : écrit son nom, lance le corps, puis `réussi` (un échec d'une vérification arrête le programme avant).
- `gear withFixture<T>(() => T setup, (T) => void body, (T) => void teardown): void` — Un fixture : prépare ce dont le test a besoin (`setup`), lance le test avec lui, puis nettoie (`teardown`).
- `gear benchmark(string name, uint iterations, () => void body): duration` — Mesure le temps d'une action répétée, et l'écrit : `nom : 120 ms pour 1000 itérations`.
- `mold CallLog` — Le journal des appels d'une doublure (mock) : les appels reçus, dans l'ordre, chacun écrit `nom(arguments)`. — champs : `[string] calls`
- `gear pure newCallLog(): CallLog` — Crée un journal d'appels vide.
- `gear recordCall(mut CallLog log, string name, string arguments: ''): void` — Note un appel dans le journal ; la doublure (une lambda qui reçoit le journal par une variable `mut` capturée en place) l'appelle à chaque usage.
- `gear pure callCount(CallLog log, string name): uint` — Le nombre de fois où un nom a été appelé.
- `gear assertCalled(CallLog log, string name, uint times, string where: __WHERE__): void` — Vérifie qu'un nom a été appelé exactement `times` fois.

### `Text`

*Encodages (base64, hexadécimal, URL), points de code, formats de texte (CSV, INI, TOML, YAML)* — fichier(s) : `std/Text.forge`

- `gear pure base64Encode(bytes data): string`
- `gear pure base64Decode(string text): bytes?`
- `gear pure hexEncode(bytes data): string`
- `gear pure hexDecode(string text): bytes?`
- `gear pure urlEncode(string text): string`
- `gear pure urlDecode(string text): string?`
- `gear pure codePoints(string text): [uint]`
- `gear pure fromCodePoint(uint point): string?`
- `gear pure compareText(string left, string right): int`
- `gear pure levenshtein(string left, string right): uint`
- `gear pure parseCsv(string text, string separator): [[string]]`
- `gear pure toCsv([[string]] rows, string separator): string`
- `gear pure splitWords(string text): [string]`
- `gear pure fillTemplate(string text, [string:string] values): string` — Remplit un mini-gabarit : chaque `{{nom}}` (des espaces sont permis dans les accolades, `{{ nom }}`) devient la valeur de ce nom. Un nom inconnu reste écrit tel quel, pour qu'on voie ce qui manque. Les valeurs ne sont pas relues : une valeur qui contient `{{x}}` n'est pas développée.

### `Time`

*L'heure et les dates : l'instant présent, construire et lire une date* — fichier(s) : `std/Time.forge`

- `gear now(): datetime` — L'instant présent, lu sur l'horloge du système, en UTC.
- `gear pure isLeapYear(long year): bool` — Dit si une année est bissextile (calendrier grégorien).
- `gear pure daysInMonth(long year, long month): long` — Le nombre de jours d'un mois.
- `gear pure dateTime(long year, long month, long day, long hour: 0, long minute: 0, long second: 0, long millisecond: 0): datetime?` — Fait une date (UTC) de ses morceaux.
- `gear pure parseDateTime(string text): datetime?` — Lit une date ISO 8601 : `2026-10-24`, `2026-10-24T10:30`, `2026-10-24T10:30:00`, avec `.mmm` et une zone `Z` ou `+02:00` (UTC sans zone).
- `gear pure milliseconds(long count): duration` — Une durée de `count` millisecondes.
- `gear pure seconds(long count): duration` — Une durée de `count` secondes.
- `gear pure minutes(long count): duration` — Une durée de `count` minutes.
- `gear pure hours(long count): duration` — Une durée de `count` heures.
- `gear pure days(long count): duration` — Une durée de `count` jours (de 24 heures).
- `gear pure weeks(long count): duration` — Une durée de `count` semaines.
- `mold Stopwatch` — Un chronomètre : l'instant de son départ sur une horloge monotone, qui ne revient jamais en arrière. — champs : `long start`
- `gear startStopwatch(): Stopwatch` — Démarre un chronomètre.
- `gear elapsed(Stopwatch stopwatch): duration` — Le temps écoulé depuis le départ du chronomètre.
- `gear localOffset(datetime instant): duration` — Le décalage entre l'heure locale du système et UTC à un instant (il change avec l'heure d'été).
- `gear pure parseDateTime(string text, string pattern): datetime?` — Lit une date écrite selon un motif : `yyyy` l'année (quatre chiffres), `yy` (deux chiffres, 2000 à 2099), `MM` le mois, `dd` le jour, `HH` l'heure, `mm` les minutes, `ss` les secondes, `SSS` les millisecondes, écrits avec leurs zéros (`M`, `d`, `H`, `m` et `s` lisent un ou deux chiffres, sans zéro obligatoire) ; tout autre caractère doit se retrouver tel quel dans le texte. C'est le miroir de `format`. Le résultat est en UTC.

### `time_ext`

*Dates et durées* — fichier(s) : `std/extentions/time_ext.forge`


**Extensions de `datetime`**

- `gear pure year(this datetime d): long`
- `gear pure month(this datetime d): long`
- `gear pure day(this datetime d): long`
- `gear pure hour(this datetime d): long`
- `gear pure minute(this datetime d): long`
- `gear pure second(this datetime d): long`
- `gear pure millisecond(this datetime d): long`
- `gear pure dayOfWeek(this datetime d): long`
- `gear pure dayOfYear(this datetime d): long`
- `gear pure startOfDay(this datetime d): datetime`

**Extensions de `duration`**

- `gear pure totalSeconds(this duration d): double`
- `gear pure totalMinutes(this duration d): double`
- `gear pure totalHours(this duration d): double`
- `gear pure totalDays(this duration d): double`
- `gear pure isNegative(this duration d): bool`
- `gear pure abs(this duration d): duration`
- `gear pure toText(this duration d): string`

**Extensions de `datetime`**

- `gear pure addMonths(this datetime d, long months): datetime`
- `gear pure addYears(this datetime d, long years): datetime`
- `gear toLocal(this datetime d): datetime`
- `gear toUtc(this datetime local): datetime`
- `gear pure format(this datetime d, string pattern): string`

### `TimeZone`

*Fuseaux horaires : décalage, heure d'été et conversions, sans rien demander au système* — fichier(s) : `std/TimeZone.forge`

- `mold TimeZone` — Un fuseau horaire : un nom, son décalage hors heure d'été, et la règle de son heure d'été. Les règles sont celles d'aujourd'hui (Europe depuis 1996, États-Unis et Canada depuis 2007, Australie, Nouvelle-Zélande) : une date plus ancienne peut avoir eu un autre décalage. — champs : `string name`; `long offsetMinutes`; `string rule`
- `mold LocalTime` — Un instant vu dans un fuseau : les composantes de la date et de l'heure locales. — champs : `long year`; `long month`; `long day`; `long hour`; `long minute`; `long second`; `long millisecond`; `long dayOfWeek`; `long offsetMinutes`; `bool daylight`; `string zone`
- `gear pure utcZone(): TimeZone` — Le fuseau UTC.
- `gear pure fixedOffset(long minutes): TimeZone?` — Un fuseau à décalage fixe, sans heure d'été.
- `gear pure timeZone(string name): TimeZone?` — Cherche un fuseau par son nom : `UTC`, `Z`, un décalage (`+02:00`, `UTC+2`) ou un nom IANA connu (`Europe/Paris`, la casse est ignorée).
- `gear pure zoneNames(): [string]` — Les noms de fuseaux connus.
- `gear pure utcOffset(TimeZone zone, datetime instant): duration` — Le décalage d'un fuseau avec UTC à un instant donné, heure d'été comprise.
- `gear pure isDaylightSaving(TimeZone zone, datetime instant): bool` — Dit si l'heure d'été est en vigueur dans un fuseau à un instant donné.
- `gear pure localTime(TimeZone zone, datetime instant): LocalTime` — Les composantes de la date et de l'heure locales d'un instant dans un fuseau.
- `gear pure inZone(datetime instant, TimeZone zone): datetime` — L'heure locale d'un instant dans un fuseau, écrite comme une date : les méthodes `year()`, `hour()` et `format(...)` la lisent comme l'heure du mur.
- `gear pure fromZone(TimeZone zone, datetime local): datetime` — L'instant qui correspond à une heure du mur dans un fuseau (l'inverse de `inZone`). Quand l'heure existe deux fois (retour à l'heure d'hiver), la première est choisie ; quand elle n'existe pas (passage à l'heure d'été), elle est décalée d'une heure.
- `gear pure formatIso(datetime instant, TimeZone zone): string` — Écrit un instant en ISO 8601 dans un fuseau : `2026-10-24T12:30:00+02:00` (`Z` à décalage nul, millisecondes si elles ne sont pas nulles).

### `Tls`

*Connexion TLS brute, hors HTTP : se connecter à un serveur chiffré, envoyer et recevoir des octets* — fichier(s) : `std/Tls.forge`

- `gear tlsConnect(string host, ushort port, uint timeoutMs: 5000): long?` — Ouvre une connexion chiffrée en TLS à un serveur, et vérifie son certificat et son nom avec les autorités du système (ou le fichier de `SSL_CERT_FILE`). La connexion se lit et s'écrit ensuite comme une prise, avec `tlsSend` et `tlsReceive`. Comme pour le client HTTPS, OpenSSL est lié au programme seulement s'il utilise cette fonction.
- `gear tlsSend(long connection, bytes data): long?`
- `gear tlsReceive(long connection, uint maxBytes, uint timeoutMs: 0): bytes?`
- `gear tlsClose(long connection): void`

### `Unicode`

*Normalisation Unicode (NFC, NFD, NFKC, NFKD), suppression des accents et comparaison sans accents* — fichier(s) : `std/Unicode.forge`

- `gear pure normalizeNfc(string text): string` — La forme NFC : chaque lettre accentuée est écrite d'un seul caractère (« e » et son accent deviennent « é »). C'est la forme à comparer et à enregistrer.
- `gear pure normalizeNfd(string text): string` — La forme NFD : chaque lettre accentuée est écrite d'une lettre puis de ses accents.
- `gear pure normalizeNfkc(string text): string` — La forme NFKC : comme NFC, et les caractères de compatibilité deviennent leurs équivalents ordinaires (« ﬁ » devient « fi », « ① » devient « 1 », une largeur pleine devient une largeur normale).
- `gear pure normalizeNfkd(string text): string` — La forme NFKD : comme NFD, avec les équivalences de compatibilité de NFKC.
- `gear pure isNfc(string text): bool` — Dit si un texte est déjà en NFC.
- `gear pure stripAccents(string text): string` — Retire les accents d'un texte : « Héros à l'école » devient « Heros a l'ecole ». Les lettres sans équivalent décomposable (« ø », « ß ») restent telles quelles.
- `gear pure equalsIgnoringAccents(string a, string b): bool` — Compare deux textes sans tenir compte des accents ni de la casse : « Éléphant » et « elephant » sont égaux.

### `Web`

*Construction fonctionnelle d'un serveur web* — fichier(s) : `std/Web.forge`

- `gear pure createServer(): HttpServer` — Crée un serveur web vide pour commencer un pipeline de configuration.
- `gear staticFiles(HttpServer server): HttpServer` — Ajoute le dossier `static` de l'exécutable comme fallback, puis transmet le serveur.
- `gear staticFilesFrom(HttpServer server, string root): HttpServer` — Ajoute le dossier choisi comme fallback, puis transmet le serveur.
- `guard listen(HttpServer server): void` — Écoute avec la configuration par défaut et termine le pipeline.
- `guard listenOn(HttpServer server, ushort port): void` — Écoute sur le port donné et termine le pipeline.
- `guard listenWith(HttpServer server, string address, ushort port, uint maxRequests, uint workers): void` — Écoute avec tous les paramètres du transport et termine le pipeline.

### `WebSocket`

*Client WebSocket (ws://) : se connecter, envoyer et recevoir des messages texte ou binaires, répondre aux pings, fermer* — fichier(s) : `std/WebSocket.forge`

- `mold WebSocketClient` — Une connexion WebSocket ouverte, du côté client. À passer à `webSocketSend` et `webSocketReceive` par une variable `mut` : elle garde les octets reçus qui ne forment pas encore un message entier. — champs : `long socket`; `bytes buffer`
- `mold ClientMessage` — Ce que `webSocketReceive` a reçu. — champs : `string kind`; `string text`; `bytes data`; `uint code`
- `gear webSocketConnect(string url, uint timeoutMs: 5000): WebSocketClient?` — Ouvre une connexion WebSocket : se connecte, fait la poignée de main HTTP et vérifie la réponse du serveur. `ws://` et `wss://` (chiffré en TLS, certificat vérifié avec les autorités du système ou `SSL_CERT_FILE`) sont pris en charge.
- `gear webSocketSend(mut WebSocketClient client, string text): bool` — Envoie un message texte.
- `gear webSocketSendBytes(mut WebSocketClient client, bytes data): bool` — Envoie un message binaire.
- `gear webSocketReceive(mut WebSocketClient client, uint timeoutMs: 0): ClientMessage` — Attend le prochain message. Les pings du serveur reçoivent leur pong sans que tu le voies, un message coupé en plusieurs trames est rassemblé, et une fermeture demandée par le serveur reçoit sa réponse avant d'être rendue.
- `gear webSocketClose(mut WebSocketClient client, uint code: 1000): void` — Ferme la connexion : envoie la fermeture avec son code, puis ferme la prise (sans attendre la réponse du serveur).

### `Xml`

*Le nœud d'un document XML, tel que le lisent `xml` et `import xml` et que l'écrit `-> xml`* — fichier(s) : `std/Xml.forge`

- `mold XmlNode` — Un élément XML : sa balise, ses attributs, ses éléments fils et son texte. C'est ce que donne `var n <- xml "a.xml";` pour la racine du document, et ce qu'écrit `n -> xml "b.xml";`. — champs : `string name`; `[string:string] attributes`; `[XmlNode] children`; `string text: ""`
