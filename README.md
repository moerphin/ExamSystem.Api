# ExamSystem

Vizsgarendszer: ASP.NET Core (.NET 10) API + SQLite, és egy build nélküli HTML/Bootstrap frontend.

| Mappa | Tartalom |
|---|---|
| `ExamSystem.Api` | REST API (JWT, EF Core, SQLite) |
| `ExamSystem.WebUI` | Statikus frontend (`index.html` a belépés) |
| `ExamSystem.Tests` | xUnit egység- és integrációs tesztek |
| `e2e` | Böngészős tesztek (Playwright): végigkattintás, böngésző- és felbontásteszt, API-minták és hibás adatok |
| `loadtest` | Terheléses (stressz) teszt: sok diák egyszerre ír vizsgát |
| `database` | Adatbázis: ER-diagram (`adatbazis_er_diagram.png` / `.svg`) és SQL export (`exam_export.sql`) |
| `docs` | Dokumentáció, teszteredmények, bemutató |

## Dokumentáció

| Fájl | Tartalom |
|---|---|
| [docs/Vizsgaremek_dokumentacio.pdf](docs/Vizsgaremek_dokumentacio.pdf) (`.docx`) | Vizsgaremek-dokumentáció: bevezetés, fejlesztői és felhasználói dokumentáció, tesztelés, összefoglalás |
| [docs/ExamSystem_dokumentacio.pdf](docs/ExamSystem_dokumentacio.pdf) (`.docx`) | Részletes felhasználói kézikönyv és technikai leírás (az exe mellé is bekerül) |
| [docs/teszteredmenyek/](docs/teszteredmenyek/) | A tesztek nyers eredményei és összefoglalója |
| [docs/ExamSystem_bemutato.pptx](docs/ExamSystem_bemutato.pptx) | Diasor a gyakorlati bemutatóhoz (előadói jegyzetekkel) |
| [docs/Bemutato_forgatokonyv.md](docs/Bemutato_forgatokonyv.md) | Időbeosztás, élő bemutató lépései, angol összefoglaló és várható kérdések |

Az adatbázis export betöltése: `sqlite3 exam.db < database/exam_export.sql`, majd az `exam.db`-t tedd az `ExamSystem.exe` mellé (demo jelszó: `passw0rd`).

## Hordozható Windows verzió (egyetlen exe)

```powershell
.\publish.ps1            # tesztek + build → dist\win-x64\ExamSystem.exe
.\publish.ps1 -SkipTests # csak build
```

Az `ExamSystem.exe` önálló: nem kell hozzá .NET, és a frontend is benne van. Másold egy tetszőleges, írható mappába (pl. pendrive-ra), és indítsd el:

- a böngésző automatikusan megnyílik a `http://localhost:5293` címen;
- **első indításkor** csak a superadmin fiók létezik: a konzolablak kiírja a generált jelszavát. Jegyezd fel, és belépés után a „Jelszócsere” gombbal változtasd meg. Az osztályokat, tantárgyakat és felhasználókat ezután az Admin oldalon kell létrehozni (kipróbáláshoz: `--Seed:DemoData=true`);
- az adatok az exe mellé kerülnek: `exam.db` (adatbázis) és `jwt.key` (bejelentkezési kulcs). Ezekkel együtt másolható vagy menthető;
- leállítás: zárd be a konzolablakot.

Parancssori kapcsolók (opcionálisak):

| Kapcsoló | Hatás |
|---|---|
| `--urls=http://localhost:8080` | Másik port |
| `--urls=http://0.0.0.0:5293` | Elérhető a helyi hálózatról is (pl. osztályteremben; a Windows tűzfal rákérdez) |
| `--OpenBrowser=false` | Ne nyissa meg a böngészőt |
| `--Seed:DemoData=true` | Demo adatok (osztályok, tantárgyak, tanár, diák, vizsga; jelszó: `passw0rd`) – **csak üres adatbázisnál** |
| `--Seed:SuperAdminPassword=...` | Saját superadmin-jelszó az első indításhoz |
| `--DataDirectory=D:\ExamData` | Az adatok máshol legyenek |
| `--reset-superadmin-password` | Elfelejtett superadmin-jelszó visszaállítása (új jelszót ír ki, majd kilép) |
| `--RateLimit:LoginPerMinute=10` | Sikertelen belépések száma percenként fiókonként és gépenként (a sikeres belépést nem korlátozza) |

A superadmin az Admin oldal **Beállítások** menüjében kikapcsolhatja a diákok önregisztrációját, és válthat iskolai és vállalati megnevezések között (pl. „Osztály” / „Részleg”, „Tanár” / „Oktató”); ez minden felületre hat.

Ugyanezek az exe mellé tett `ExamSystem.settings.json` fájlban is megadhatók, pl. `{ "OpenBrowser": false, "urls": "http://0.0.0.0:5293" }`.

Az exe nincs digitálisan aláírva, ezért első indításkor a Windows SmartScreen figyelmeztethet („További információ” → „Futtatás mindenképp”).

## Első indítás (fejlesztés)

```bash
cd ExamSystem.Api

# 1. JWT aláírókulcs – NINCS a repóban, gépenként egyszer kell beállítani
dotnet user-secrets set "Jwt:Key" "$(openssl rand -base64 48)"
#    (PowerShellben: dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String((1..48|%{Get-Random -Max 256}))))

# 2. Indítás – az adatbázist (exam.db) a migrációk automatikusan létrehozzák
dotnet run --launch-profile http
```

Az API a `http://localhost:5293` címen fut, a Swagger UI: `http://localhost:5293/swagger`.

A frontendhez nyisd meg az `ExamSystem.WebUI/index.html`-t (közvetlenül vagy pl. VS Code Live Serverrel).

### Demo adatok

Fejlesztői környezetben (`Seed:DemoData = true` az `appsettings.Development.json`-ban) a következők jönnek létre:

| Szerepkör | Email | Jelszó |
|---|---|---|
| Superadmin | `superadmin@system.local` | `passw0rd` |
| Tanár (10.A, Matematika) | `teacher@system.local` | `passw0rd` |
| Diák (10.A, Matematika) | `student@system.local` | `passw0rd` |

Valamint 3 osztály, 3 tantárgy és egy egy hétig nyitva lévő matematika vizsga 4 kérdéssel.

Az adatbázis alaphelyzetbe állítása: állítsd le az API-t, töröld az `exam.db*` fájlokat, és indítsd újra.

## Éles beállítások

| Beállítás | Leírás |
|---|---|
| `Jwt__Key` | **Kötelező**, legalább 32 bájt. Nélküle az API el sem indul. |
| `ConnectionStrings__Default` | SQLite kapcsolati szöveg. |
| `Cors__AllowedOrigins__0`, `__1`, … | Engedélyezett frontend originök. Élesben kötelező megadni. |
| `Seed__SuperAdminEmail`, `Seed__SuperAdminPassword` | Az első superadmin adatai. Jelszó nélkül egy véletlen jelszót generál, és kiírja a naplóba. |

## Tesztek

```bash
dotnet test
```

Az integrációs tesztek minden tesztesethez saját, ideiglenes SQLite adatbázist használnak.

### Böngészős végigkattintás (e2e)

Az `e2e` mappában lévő két teszt a gépen lévő Edge-et vezérli (Playwright), és a hordozható exe-n fut:
üres indításból (`first_run_test.py`) és demo adatokkal (`demo_data_test.py`).

```powershell
py -m pip install playwright   # egyszer
.\publish.ps1
.\e2e\run.ps1
```

További tesztek egy külön, demo adatos példányon
(`ExamSystem.exe --urls=http://localhost:5700 --OpenBrowser=false --Seed:DemoData=true --Seed:SuperAdminPassword=passw0rd`):

```powershell
py -m playwright install firefox webkit                     # egyszer
py e2e\responsive_test.py http://localhost:5700             # 4 böngészőmotor × 5 képernyőméret
py e2e\api_samples_test.py http://localhost:5700            # API-minták és 26 hibás-adat eset
py loadtest\load_test.py --base http://localhost:5700 --students 100 --concurrency 100
```

Az eredmények: [docs/teszteredmenyek](docs/teszteredmenyek/).

## Jogosultsági modell (röviden)

- **Diák:** a saját osztályának (elsődleges szervezeti egységének) és a saját tantárgyainak aktív vizsgáit látja és írhatja meg, mindegyiket egyszer. A kérdéseket csak a vizsga megkezdése után látja, a helyes válaszokat soha.
- **Tanár:** azokat a vizsgákat kezeli, amelyeknek az egysége **és** a tantárgya is hozzá van rendelve. Csak a saját egységeibe tartozó (illetve még be nem sorolt) diákokat aktiválhatja és sorolhatja be.
- **Admin:** mindent kezel, kivéve a superadmint és a többi admint. Superadmin szerepkört senki nem adhat ki az API-n keresztül.
- **Jelszó:** a sajátját mindenki módosíthatja, a régi jelszó megadásával. Másét csak magasabb szerepkör állíthatja vissza.

## Pontozás

Beadáskor a feleletválasztós és a rövid válaszos kérdések (ha van megadott helyes válasz) automatikusan pontozódnak, a kis- és nagybetűk, valamint a fölösleges szóközök nem számítanak. A megválaszolatlan kérdés 0 pont. Az esszét a tanár pontozza. Ha minden válasznak van pontja, a kitöltés `graded` állapotba kerül. A vizsga lejárta után a folyamatban lévő kitöltések automatikusan beadódnak.

Ha egy vizsgát már elkezdtek, a kérdései nem módosíthatók, és a vizsga sem törölhető (csak inaktiválható), hogy a meglévő eredmények érvényesek maradjanak.
