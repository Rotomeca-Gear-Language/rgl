# 14. Web : HTTP et Paper

> ⚠ **Instable** : cette fonctionnalité est hors de la promesse de compatibilité et peut changer dans une version mineure (voir `contexte/Politique de versions.md`). Un programme qui l'emploie avertit (W072) tant que `rgl.json` n'écrit pas `"unstable": true`.

Ce chapitre couvre le serveur et le client HTTP (module `Http`, `HttpClient`, `Web`) et les pages réactives `.paper`. Détails complémentaires : `Docs/Http.md` et `Docs/Paper.md`.

## 14.1 Serveur HTTP

```rgl
use <Http> only {HttpRequest, HttpResponse, HttpServer};

gear salut(HttpRequest request): HttpResponse =>
    HttpResponse.html(`<h1>Bonjour {request.routeParameters['nom']}</h1>`);

gear etat(HttpRequest request): HttpResponse =>
    HttpResponse.json('{"ok":true}').withHeader('X-Demo', 'oui');

guard demarrer(): void {
    mut HttpServer serveur: HttpServer.create();
    serveur.get('/salut/:nom', salut);
    serveur.get('/etat', etat);
    serveur.middleware((HttpRequest request, (HttpRequest) => HttpResponse suite) => suite(request).withHeader("X-Passe", "1"));
    serveur.listen('127.0.0.1', 8080, 0, 0);
}

train
|> demarrer !> [fail]
|> done;
```

Vérifié : `GET /salut/Ada` répond `200` avec `<h1>Bonjour Ada</h1>` et l'en-tête `X-Passe: 1`.

- **Création** : `HttpServer.create()` ; le serveur est une valeur, les routes s'ajoutent sur une variable `mut`.
- **Routes** : `get`, `post`, `put`, `del`, `patch`, ou `route(méthode, chemin, handler)`. `:nom` capture exactement un composant (`request.routeParameters['nom']`). Les routes s'essaient dans l'ordre ; sans correspondance : `404`.
- **Middleware** : `middleware((requête, suite) => réponse)`. Les paramètres de la lambda doivent être **typés** : `(HttpRequest request, (HttpRequest) => HttpResponse suite) => …` (sinon E001).
- **Fichiers statiques** : `staticFiles()` (dossier `static` à côté de l'exécutable) ou `staticFiles(racine)`. Un chemin avec `..` est refusé.
- **CORS** : `cors(origine: '*')`. **Compression** : gzip des réponses textuelles à partir de 1 Kio, `compress(0)` la coupe.
- **Écoute** : `listen(adresse: '127.0.0.1', port: 8080, maxRequests: 0, workers: 0)` — `maxRequests` positif arrête proprement après ce nombre de requêtes (utile en test) ; `0` : sans fin. `listenTls(certificat, clé, adresse, port, …)` pour HTTPS (OpenSSL, voir chapitre 1).
- **WebSocket** : `webSocket('/socket/:room', (WebSocketMessage m) => texte)` (sans état) ou `webSocketCircuit(chemin, (HttpRequest r) => (string) => string)` : la fabrique est appelée après le handshake et la closure rendue garde l'état de la connexion.

`listen` est un guard : une erreur de socket est une `HttpError`.

### Requête

`method`, `target`, `path`, `query`, `headers` (brut), `body`, `queryParameters`, `routeParameters`, plus les aides `header(nom)`, `cookie(nom)`, `basicCredentials()`, `bearerToken()`, `form()`, `multipart()`, `session(secret)`. Le décodage percent-encoding n'est pas fait pour la query.

### Réponse

`HttpResponse.text/html/json(corps, statut: 200)`, `redirect(url, 302)`, `noContent()`, puis `withHeader`, `withCookie(nom, valeur, attributs: 'Path=/; HttpOnly')`, `withSession(secret, données)`, `withoutSession`.

### Authentification

`std/HttpAuth.forge` (intergiciels à passer à `middleware`) : `basicAuth(vérifie, domaine)`, `bearerAuth`, `jwtAuth(secret, domaine)`, `denyUnless(roleOf, rôles)` (retour du `@before` : `401` sans rôle, `403` si le rôle n'est pas permis), `unauthorized`, `forbidden`. `std/Auth.forge` : `signJwt`/`verifyJwt` (HS256), en-têtes Basic et Bearer. `std/HttpForm.forge` : formulaires urlencoded et multipart.

## 14.2 Client HTTP

```rgl
use <HttpClient> only {HttpClient, HttpClientResponse};

guard charger(): string {
    HttpClient client: HttpClient.create();
    HttpClientResponse reponse: client.get('https://example.com/api');
    return reponse.body;
}
```

`HttpClient` a `headers` et `timeout` (30 s). `get`, `post` et `send` rendent un `HttpClientResponse` (`status`, `headers`, `body`). HTTPS vérifie la chaîne et le nom d'hôte ; HTTP/2 est négocié (ALPN) sans changement de code ; les réponses `chunked` sont recomposées. `CookieJar` et `sendWithJar` gardent les cookies entre requêtes. `std/WebSocket.forge` fournit un client `ws://` (pas `wss://`).

Limites : corps de requête 16 Mio, réponse client 4 Mio, handlers synchrones, WebSocket texte sans fragmentation, serveur en HTTP/1.1 seulement, un worker bloquant par connexion (jusqu'à 100 requêtes ou 5 s d'inactivité en keep-alive).

## 14.3 Le module `Web` : un serveur en pipeline

`Web` expose les mêmes opérations comme étapes de train ; chaque étape reçoit le serveur et le rend :

```rgl
use <Web>;
import Home;

train
|> Web.createServer
|> Home.mount('/', new Home.Props {who: 'monde'})
|> Web.staticFiles
|> Web.listen
|> done;
```

`createServer`, `staticFiles`, `staticFilesFrom(racine)`, `listen`, `listenOn(port)`, `listenWith(adresse, port, maxRequests, workers)`.

## 14.4 Paper : pages réactives

Un fichier `NomPage.paper` mêle du HTML et des blocs RGL. Il se trouve **par son nom** dans le projet, comme un `.forge`, et s'importe (`import Home;`). Le compilateur le transforme en module `forge: gears` : tout bloc `@rgl { … }` est du RGL ordinaire ; le reste est le gabarit HTML.

```html
@rgl {
    param string who;
    reactive int count: 0;

    gear load(): void {
        page.title <- 'Accueil';
    }

    gear increase(DomEvent event): void {
        count +<- 1;
    }
}

<h1>Bonjour @@ who @@</h1>
<p>Compteur : @@ count @@</p>
<button @click="increase">+</button>
```

- **Interpolation** : `@@ expression @@`. Le résultat est **échappé** (sûr contre l'injection). Pour du HTML brut : `html(texte)` (ingot `html` de `std/Paper.forge`).
- **État** : `reactive TYPE nom: valeur;` devient un champ de l'état de la page. Un fragment `@@ … @@` est re-rendu (et patché dans le navigateur) quand un état qu'il lit change.
- **Événements** : `@click`, `@input`, `@change`, `@submit`, `@keydown`, `@keyup` = nom d'un gear sans paramètre ou avec `DomEvent`.
- **Paramètres de page** : `param TYPE nom;` (lecture seule, fournis au montage ; plusieurs `param` possibles par ligne).
- **Tête de page** : `page.title <- '…'`, `page.script(url)`, `page.env(nom, valeur)` ; un gear `load()` sans paramètre s'exécute à la création de l'état.
- **Montage** : chaque page exporte `mount(serveur, chemin, Props)` (valeur fixe), `mountWith(serveur, chemin, (HttpRequest r) => Props)` (par requête) et, quand tous les `param` ont une valeur par défaut, `mount(serveur, chemin)`. `Props` est le mold des `param` : `new Home.Props {who: 'monde'}`.
- **Layouts** : `@layout Main;` en tête de page ; `Main.paper` contient un unique `<slot />` où le markup de la page est inséré. Les blocs du layout sont fusionnés avec ceux de la page (un seul état, une seule numérotation ; un même nom des deux côtés est refusé).
- **Composants sans état** : une balise à majuscule, `<Carte titre="x" n=@@ count @@>contenu</Carte>`, instancie `Carte.paper` (macro à la compilation). Ses `param` se substituent dans ses interpolations ; son `<slot />` reçoit le contenu. Un attribut est du texte entre guillemets ou une expression `@@ … @@` (typée contre le `param`).
- **Au navigateur** : le build écrit `rgl-paper.js` (patchs, événements par WebSocket) et `rgl-paper.wasm`. Chaque connexion a sa propre closure et son propre état.

Exemple vérifié (page + layout + composant, `curl /` rend `<h1>Bonjour <!--rgl:f0-->monde<!--rgl:/f0--></h1>`, le composant et le layout fusionnés, la tête `document.title="Accueil"` et le script de connexion WebSocket) :

```html
<!-- src/Main.paper : layout -->
<html><head><title>Site</title></head>
<body><header>Entête</header><slot /></body></html>
```

```html
<!-- src/Carte.paper : composant -->
@rgl {
    param string titre;
    param int n;
}
<div class="carte"><h2>@@ titre @@</h2><p>n = @@ n @@</p><slot /></div>
```

```html
<!-- src/Home.paper -->
@layout Main;
@rgl {
    param string who;
    reactive int count: 0;
    gear load(): void {
        page.title <- 'Accueil';
    }
    gear increase(DomEvent event): void {
        count +<- 1;
    }
}
<h1>Bonjour @@ who @@</h1>
<Carte titre="Compteur" n=@@ count @@>
  <button @click="increase">+</button>
</Carte>
```

`rgl init --web` crée un projet de départ.

### Pièges Paper

- **Un `param` avec valeur par défaut sur tous les paramètres** (`param string who: 'monde';`) fait échouer la compilation de la page avec `E103 « mount » est déjà exporté` dans la version testée : écris `param string who;` et donne la valeur au montage.
- Une lambda ne peut pas rendre un mold littéral nu (`=> {x: 1}` se lit comme un bloc) : utilise `new Home.Props {…}`.
- Un `param` ne se lit que dans les interpolations du composant, pas dans ses gears.
- Un gear d'une page avec état ne peut pas être appelé depuis une interpolation.
- Les paramètres d'une route `/user/:id` ne sont pas transmis au circuit WebSocket de la page.
- Les erreurs de compilation d'un bloc citent le texte engendré, pas la ligne de la page.
