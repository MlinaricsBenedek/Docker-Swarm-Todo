# CloudTodo

Egyszerű feladatkezelő Angular 20 frontenddel, ASP.NET Core / EF Core 10 API-val és SQL Server 2022 adatbázissal. A telepítés Docker Swarmban két frontend-, két API- és egy adatbázis-replikát használ.

> Az alkalmazásnak nincs saját felhasználókezelése vagy jogosultságellenőrzése: minden elérő látja és módosíthatja az összes feladatot. Nyilvános Cloudflare Tunnel elé állíts be hozzáférés-védelmet, például Cloudflare Access szabályzatot. Éles adatokat megfelelő mentési és biztonsági terv nélkül ne használj.

## Architektúra

```text
Böngésző
   |
   | HTTPS (opcionális Cloudflare Tunnel)
   v
Frontend: nginx + Angular (2 replika, 8080-as belépési port)
   | /api/ reverse proxy
   v
API: ASP.NET Core (2 replika)
   |
   | overlay hálózat, database:1433
   v
SQL Server (1 replika) --- helyi tartós volume
   ^
   | séma létrehozása/frissítése
Migrációs szolgáltatás (egyszeri lefutás)
```

Az nginx egészségellenőrzése a helyi webkiszolgáló válaszát vizsgálja; nem igazolja az API vagy az adatbázis állapotát.

A rövid projekt- és tesztdokumentáció: [CloudTodo-dokumentacio.pdf](./CloudTodo-dokumentacio.pdf).

## API

| Metódus | Útvonal | Leírás |
| --- | --- | --- |
| GET | `/api/tasks` | Feladatok listája |
| GET | `/api/tasks/{id}` | Egy feladat |
| POST | `/api/tasks` | Létrehozás |
| PUT | `/api/tasks/{id}` | Módosítás, illetve kész állapot beállítása |
| DELETE | `/api/tasks/{id}` | Törlés |

A POST és PUT JSON törzse például: `{"title":"Docker tanulás","description":"Swarm telepítés","isCompleted":false}`. A cím kötelező, legfeljebb 100 karakter, a leírás opcionális és legfeljebb 500 karakter. A POST `201`, a PUT és DELETE `204`, a nem létező feladat `404`, az érvénytelen bemenet `400` státuszt ad. A létrehozás időpontját a szerver UTC-ben állítja be.

## Helyi fejlesztés

Előfeltételek: .NET 10 SDK, Angular 20 által támogatott Node.js (például 22 LTS), npm és egy elérhető SQL Server 2022. Az adatbázis felhasználójának jogosultság kell az adatbázis és a séma létrehozásához. Ne használj éles adatbázist fejlesztéshez.

Az API a `ConnectionStrings__CloudTodo` környezeti változót használja. Állítsd be **helyben**, például a .NET user secrets segítségével vagy a terminál környezeti változójaként; ne ments jelszót a repóba. A connection string tartalmazza a szervert, a `CloudTodo` adatbázist és a megfelelő hitelesítést. Az alábbi példa csak a titokmentes konfiguráció formáját mutatja:

```text
Server=localhost,1433;Database=CloudTodo;User Id=sa;Password=<helyi-jelszó>;Encrypt=True;TrustServerCertificate=True
```

PowerShellben, a már beállított kapcsolattal:

```powershell
dotnet run --project .\backend\CloudTodo.Api -- --migrate
dotnet run --project .\backend\CloudTodo.Api -- --urls http://localhost:8080
```

A migrációt egyszer, az API indítása előtt kell futtatni. Másik terminálban:

```powershell
Set-Location .\frontend
npm.cmd ci
npm.cmd start
```

A fejlesztői szerver alapértelmezésben a `http://localhost:4200` címen érhető el; a `/api` kéréseket a 8080-as porton futó API-hoz továbbítja.

Ellenőrzés:

```powershell
dotnet test .\backend\CloudTodo.Api.Tests\CloudTodo.Api.Tests.csproj
Set-Location .\frontend
npm.cmd run build
```

Az integrációs tesztek SQLite-ot használnak; nem helyettesítik az SQL Serverrel és Swarmmal végzett telepítési próbát.

## Docker Swarm telepítés

Előfeltételek: Linux Docker Swarm manager, SQL Server 2022 konténer futtatására alkalmas Linux node, megfelelő erőforrások, valamint Docker registry több csomópont esetén. Az alábbi parancsok egy manager Linux shelljében futnak. A SQL Server Developer kiadása csak fejlesztési és tesztelési célra használható. A stack image-eit minden érintett node-nak el kell érnie.

1. Építsd fel az image-eket a repó gyökeréből:

   ```sh
   docker build -t cloudtodo-api:1.1 ./backend/CloudTodo.Api
   docker build -t cloudtodo-ui:1.1 ./frontend
   ```

   Egyetlen node helyi próbájához ezek a tagek használhatók. A kiírás szerinti registry-publikáláshoz például GitHub Container Registry használható; a `FELHASZNALO` helyére a kisbetűs GitHub-tulajdonosnév kerüljön:

   ```sh
   export API_IMAGE=ghcr.io/FELHASZNALO/cloudtodo-api:1.1
   export UI_IMAGE=ghcr.io/FELHASZNALO/cloudtodo-ui:1.1
   docker tag cloudtodo-api:1.1 "$API_IMAGE"
   docker tag cloudtodo-ui:1.1 "$UI_IMAGE"
   docker push "$API_IMAGE"
   docker push "$UI_IMAGE"
   ```

   Feltöltés előtt hitelesíts a registrybe a GitHub útmutatója szerint; a tokent ne írd parancssori argumentumba és ne tedd a repóba. A csomagok olvasásához minden érintett node-nak hozzá kell férnie; privát registry esetén használd a `docker stack deploy --with-registry-auth` kapcsolót. A fenti változókat a deployt végző shellben is állítsd be. Az image-tagek ismételt felhasználása helyett új kiadáskor használj új verziót vagy digestet.

   Windows PowerShellben ugyanennek a megfelelője:

   ```powershell
   $owner = "github-felhasznalonev" # kisbetűvel
   docker login ghcr.io -u $owner
   $env:API_IMAGE = "ghcr.io/$owner/cloudtodo-api:1.1"
   $env:UI_IMAGE = "ghcr.io/$owner/cloudtodo-ui:1.1"
   docker tag cloudtodo-api:1.1 $env:API_IMAGE
   docker tag cloudtodo-ui:1.1 $env:UI_IMAGE
   docker push $env:API_IMAGE
   docker push $env:UI_IMAGE
   docker stack deploy --with-registry-auth -c .\stack.yml cloudtodo
   ```

   A GitHub-jelszó helyett a megfelelő jogosultságú személyes hozzáférési tokent a `docker login` jelszókérésére add meg. A `$env:` változók csak az adott PowerShell-folyamatra érvényesek.

   Az alapimage-ek verziózott tageket használnak; az SQL Server image digesttel is rögzített. A tagek önmagukban nem garantálnak megváltoztathatatlan tartalmat.

2. Inicializáld a Swarmot, ha még nem aktív, és jelölj ki **pontosan egy** adatbázis-node-ot:

   ```sh
   docker swarm init
   docker node update --label-add cloudtodo.db=true <adatbazis-node-neve>
   ```

   A helyi volume azon a node-on marad. A címke másik node-ra helyezése nem mozgatja át az adatokat.

3. Hozz létre egy `sql_sa_password` Swarm secretet erős, az SQL Server jelszószabályainak megfelelő jelszóval. Példa Bash-ben, rejtett beolvasással:

   ```bash
   read -rs -p "SQL Server SA jelszó: " SQL_PASSWORD; echo
   printf %s "$SQL_PASSWORD" | docker secret create sql_sa_password -
   unset SQL_PASSWORD
   ```

   A secret a konténerekben fájlként érhető el. A SQL Server induláskor ebből állítja be a jelszót; az API és a migráció ugyanezt olvassa. A példa egyszerűségből `sa` fiókot használ; éles környezetben külön, korlátozott jogosultságú alkalmazásfiók szükséges. Meglévő adatbázisnál a secret cseréje **nem** változtatja meg automatikusan az SQL Serverben tárolt jelszót.

4. Telepítsd a stacket:

   ```sh
   docker stack deploy -c stack.yml cloudtodo
   docker stack services cloudtodo
   docker service logs cloudtodo_migrate
   ```

   A `migrate` szolgáltatás egyetlen példányban alkalmazza az EF migrációkat, és adatbázis-indulási hiba esetén újraindul. Sikeres lefutás után leáll; ezért `0/1` replikaállapota önmagában nem jelent hibát: ellenőrizd a szolgáltatás naplóját és a task kilépési állapotát (`docker service ps --no-trunc cloudtodo_migrate`). Az API indulhat a migráció előtt, így a műveletek a migráció befejezéséig hibázhatnak. Új sémaverzió telepítésekor ne indíts párhuzamos migrációkat; gondoskodj a régi és új API-verziók séma-kompatibilitásáról. Ha változatlan migrációs szolgáltatást kell újra futtatni, használd a `docker service update --force cloudtodo_migrate` parancsot.

5. A frontend a Swarm ingress útvonalán a node-ok 8080-as portján érhető el. Ez a port minden interfészen megjelenhet: tűzfallal korlátozd az elérését a tunnel connectorra vagy a megbízható hálózatra. Az SQL Server portja nincs közzétéve. A frontend nginx `/api/` útvonalon a belső `api:8080` szolgáltatáshoz továbbít.

### Cloudflare Tunnel

Állíts be egy külön futó Cloudflare Tunnel connectort és egy védett publikus hostname-et. A connector a frontend Swarm ingressét érje el, például ugyanazon node-on futva a `http://localhost:8080` címen. A Cloudflare Access szabályzatot és a tunnel hitelesítő adatait a Cloudflare felületén / a connector biztonságos konfigurációjában kezeld; token ne kerüljön a repóba. A connector és a hozzá tartozó Cloudflare erőforrások nem részei a stacknek.

Rövid, kizárólag tesztadatokat tartalmazó bemutatóhoz a telepített `cloudflared` eszközzel Quick Tunnel is használható. A telepítő a [Cloudflare hivatalos útmutatójában](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/) található.

```sh
cloudflared tunnel --url http://localhost:8080
```

A kiírt `https://...trycloudflare.com` cím ideiglenes, nem része a repositorynak, és önmagában **nem biztosít hozzáférés-védelmet**. Csak tesztadatokkal használd, ellenőrizd másik hálózatról, add meg az aktuális címet a beadásban, és a bemutató után állítsd le a tunnelt. A tunnel nem futtatja a stacket: a gépnek és a stacknek közben működnie kell.

### Tárolás, mentés és helyreállítás

A `cloudtodo_sql_data` helyi volume az adatbázis-node-on tartósan őrzi az SQL Server adatait, de nem biztosít node-hibatűrést. Készíts rendszeres SQL Server mentést (`BACKUP DATABASE`) a volume-on kívüli, biztonságos tárolóba, és próbáld ki a `RESTORE DATABASE` helyreállítást. Node-csere előtt állítsd helyre a mentést az új node-on; pusztán a label áthelyezése üres volume-ot eredményezhet. A stack eltávolítása előtt mindig ellenőrizd a mentést; a volume törlése adatvesztést okoz.

### Ellenőrzés és skálázás

Ellenőrizd a migráció naplóját, a szolgáltatások állapotát és a frontend/API CRUD működését. Hozz létre egy feladatot, indítsd újra az adatbázis-szolgáltatást, majd ellenőrizd, hogy a feladat megmaradt. Skálázási példa: `docker service scale cloudtodo_api=3`; az adatbázist ne skálázd több replikára ezzel a helyi volume-os konfigurációval. A Swarm-szolgáltatások alapértelmezett replikaszámait a `stack.yml` tartalmazza.

Rögzíts képernyőképet vagy parancskimenetet mindegyik próbáról:

1. A webes felületen hozz létre egy tesztfeladatot, frissítsd az oldalt, és ellenőrizd a visszaolvasást.
2. `docker service scale cloudtodo_api=3`, majd `docker service ps cloudtodo_api`; a próba után `docker service scale cloudtodo_api=2`.
3. Válassz ki egy `cloudtodo_frontend` taskkonténert a `docker ps` kimenetéből, és állítsd le: `docker stop <konténerazonosító>`. A `docker service ps cloudtodo_frontend` és `docker service ls` mutatja a pótlást és a két futó replikát. Ez nem bizonyít node-szintű hibatűrést.
4. `docker service update --force cloudtodo_database`, majd `docker service ps cloudtodo_database`. Az adatbázis visszaindulása után frissítsd a felületet, és ellenőrizd az 1. pontban létrehozott feladatot. A próba átmeneti kieséssel jár; a volume-ot ne töröld.
5. Nyisd meg az aktuális publikus URL-t egy másik hálózatról, és ellenőrizd a webes felületet és a tesztfeladat visszaolvasását.

Az adatbázis és az API indulására várni kell; hibánál ellenőrizd a szolgáltatások naplóit. A tesztlépések nem helyettesítik a ténylegesen rögzített eredményeket.
