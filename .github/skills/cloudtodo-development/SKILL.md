---
name: cloudtodo-development
description: Útmutató a CloudTodo Angular 20, ASP.NET Core .NET 10 és SQL Server 2022 alkalmazásának, valamint Docker Swarm telepítésének fejlesztéséhez.
---

# CloudTodo fejlesztési útmutató

Használd ezt a skillt a CloudTodo funkcióinak, API-jának, adatbázisának, frontendjének vagy Docker Swarm telepítésének fejlesztésekor. A cél egy egyszerű feladatkezelő és a konténerizált alkalmazások telepítésének, skálázásának és üzemeltetésének bemutatása, nem egy komplex üzleti rendszer.

## Technológiai keretek

- Frontend: Angular 20, éles környezetben nginx konténerrel, a konténeren belül a 80-as porton.
- Backend: ASP.NET Core Web API .NET 10-en, Entity Framework Core-ral, a konténeren belül a 8080-as porton. A tervezett image neve `cloudtodo-api:1.0`.
- Adatbázis: Microsoft SQL Server 2022, `mcr.microsoft.com/mssql/server:2022-latest`, a konténeren belül a 1433-as porton.
- Telepítés: Docker Swarm, két frontend- és két API-replikával, egy SQL Server-replikával és az adatbázishoz csatolt tartós Docker volume-mal.
- Külső elérés: Cloudflare Tunnel a frontend előtt.

A megadott verziókat és a Swarm célkörnyezetet tartsd meg; más megoldásra csak kifejezett kérésre válts.

## Funkcionális követelmények

A felhasználó feladatokat hozhat létre, módosíthat, törölhet, elvégzettnek jelölhet és listázhat. Az API egyetlen feladat lekérdezését is támogassa.

### API-szerződés

| Metódus | Végpont | Művelet |
| --- | --- | --- |
| GET | `/api/tasks` | Összes feladat lekérdezése |
| GET | `/api/tasks/{id}` | Egy feladat lekérdezése |
| POST | `/api/tasks` | Feladat létrehozása |
| PUT | `/api/tasks/{id}` | Feladat módosítása, beleértve a kész állapotot |
| DELETE | `/api/tasks/{id}` | Feladat törlése |

Tartsd összhangban az API és az Angular kliens kérés- és válaszformátumát. Érvényesítsd a bemeneteket, használj megfelelő HTTP-státuszkódokat, és kezeld egyértelműen a nem létező feladatokat és a hibás kéréseket. A kliens az API-hibákat jelenítse meg, ne jelezzen sikert sikertelen művelet esetén.

### Adatmodell

A `Tasks` tábla követelményei:

| Mező | SQL-típus | Követelmény |
| --- | --- | --- |
| `Id` | `INT` | Identity, elsődleges kulcs |
| `Title` | `NVARCHAR(100)` | Kötelező |
| `Description` | `NVARCHAR(500)` | Opcionális |
| `IsCompleted` | `BIT` | Kötelező |
| `CreatedAt` | `DATETIME2` | Kötelező |

Az EF Core modellt és migrációkat igazítsd ehhez a sémához. Az időpontok kezelését következetesen, lehetőleg UTC-ben valósítsd meg. Az adatbázist ne töröld vagy hozd újra létre a normál telepítés részeként.

## Fejlesztési szempontok

1. A módosítás előtt vizsgáld meg a meglévő struktúrát és konvenciókat; csak a kért változtatáshoz szükséges részeket módosítsd.
2. A backendben különítsd el az API-szerződést, az üzleti működést és az EF Core adatkezelést a meglévő projektmintáknak megfelelően. A két API-replika ne támaszkodjon csak lokális memóriában tárolt feladatokra.
3. Az Angular felületen legyen áttekinthető lista, létrehozás, szerkesztés, törlés és kész állapot módosítása. A sikeres műveletek után a megjelenített állapot egyezzen az API adataival.
4. A böngésző nem éri el közvetlenül a Swarm belső szolgáltatásneveit. Használj azonos originű, relatív `/api` útvonalat és nginx reverse proxyt az API szolgáltatás felé, vagy dokumentálj más, ténylegesen működő klienselérést és a szükséges CORS-beállítást.
5. A konfigurációt környezetenként kezeld. Jelszót, kapcsolati karakterláncba foglalt titkot vagy Cloudflare tokent ne tárolj a forráskódban vagy verziókezelt konfigurációban; használj megfelelő titokkezelést, és dokumentáld az átadás módját.
6. A SQL Server maradjon belső hálózaton, és csak akkor tegyél közzé adatbázisportot, ha erre kifejezett szükség van. A Swarmon belüli szolgáltatáskommunikációhoz használj megfelelő hálózatot és szolgáltatásneveket.
7. Tervezd meg az adatbázis készenlétének és az EF migrációk futtatásának kezelését: több API-replika ne hajtson végre egyszerre ellenőrizetlen migrációkat. A telepítés legyen felkészítve az adatbázis lassabb indulására.
8. A volume és a SQL Server elhelyezésénél vedd figyelembe, hogy egy szokásos helyi Docker volume csomópontfüggő. Dokumentáld a szükséges node-kötést vagy a választott megosztott tárolást és a mentési/visszaállítási eljárást.
9. A Swarmhoz ténylegesen használható stackkonfigurációt készíts; ne támaszkodj kizárólag olyan Compose-funkciókra, amelyeket a `docker stack deploy` nem támogat. A replikák számára az image-ek legyenek elérhetők minden érintett csomóponton.
10. A Cloudflare Tunnel a frontendet érje el; a frontend és az API közötti útvonal a tunnelen keresztüli külső eléréskor is működjön. A tunnel hitelesítő adatait biztonságosan kezeld.

## Ellenőrzés és dokumentáció

- Az új vagy javított működést célzott tesztekkel ellenőrizd, különösen a CRUD, a validáció, a nem létező azonosító és a kész állapot módosítása esetén.
- Futtasd a módosított projektrészek rendelkezésre álló build-, teszt- és lintparancsait. Ellenőrizd az API és a kliens szerződésének egyezését.
- Telepítési változtatásnál lehetőség szerint ellenőrizd a stack indulását, a szolgáltatások elérését és replikaszámát, valamint hogy az adat megmarad újraindítás után. Ha nincs Swarm vagy szükséges eszköz, ezt és az elmaradt ellenőrzést jelezd.
- A projekt dokumentációját tartsd összhangban a tényleges megvalósítással: előfeltételek, helyi futtatás, konfiguráció és titkok, migrációk, image-ek, Swarm telepítés, Cloudflare Tunnel, skálázás, tárolás és ellenőrzés.
- A még nem megvalósított elemeket ne tüntesd fel késznek, és ne állíts sikeres ellenőrzést futtatott bizonyíték nélkül.
