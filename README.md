# CloudTodo

Egyszerű feladatkezelő Angular 20 frontenddel, ASP.NET Core / EF Core 10 API-val és SQL Server 2022 adatbázissal. A telepítés Docker Swarmban két frontend-, két API- és egy adatbázis-replikát használ.

> Az alkalmazásnak nincs saját felhasználókezelése vagy jogosultságellenőrzése: minden elérő látja és módosíthatja az összes feladatot. Nyilvános Cloudflare Tunnel elé állíts be hozzáférés-védelmet, például Cloudflare Access szabályzatot. Éles adatokat megfelelő mentési és biztonsági terv nélkül ne használj.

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
   docker build -t cloudtodo-api:1.0 ./backend/CloudTodo.Api
   docker build -t cloudtodo-ui:1.0 ./frontend
   ```

   Több node esetén tageld és töltsd fel őket egy minden node számára elérhető registrybe, majd állítsd be az `API_IMAGE` és `UI_IMAGE` változókat a teljes image-nevekre. Privát registry esetén szükség lehet a `docker stack deploy --with-registry-auth` kapcsolóra.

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

### Tárolás, mentés és helyreállítás

A `cloudtodo_sql_data` helyi volume az adatbázis-node-on tartósan őrzi az SQL Server adatait, de nem biztosít node-hibatűrést. Készíts rendszeres SQL Server mentést (`BACKUP DATABASE`) a volume-on kívüli, biztonságos tárolóba, és próbáld ki a `RESTORE DATABASE` helyreállítást. Node-csere előtt állítsd helyre a mentést az új node-on; pusztán a label áthelyezése üres volume-ot eredményezhet. A stack eltávolítása előtt mindig ellenőrizd a mentést; a volume törlése adatvesztést okoz.

### Ellenőrzés és skálázás

Ellenőrizd a migráció naplóját, a szolgáltatások állapotát és a frontend/API CRUD működését. Hozz létre egy feladatot, indítsd újra az adatbázis-szolgáltatást, majd ellenőrizd, hogy a feladat megmaradt. Skálázási példa: `docker service scale cloudtodo_api=3`; az adatbázist ne skálázd több replikára ezzel a helyi volume-os konfigurációval. A Swarm-szolgáltatások alapértelmezett replikaszámait a `stack.yml` tartalmazza.
