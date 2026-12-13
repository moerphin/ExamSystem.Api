# Teszteredmények

A részletes értékelés a [Vizsgaremek_dokumentacio.pdf](../Vizsgaremek_dokumentacio.pdf) 4. fejezetében található. Ez a mappa a mérések nyers eredményeit tartalmazza.

Tesztkörnyezet: Windows 11 Pro, AMD Ryzen 7 5800X, 32 GB RAM, NVMe SSD. A szerver minden mérésnél a hordozható `ExamSystem.exe` volt (Production mód, demo adatokkal).

| Teszt | Eszköz / szkript | Eredmény | Nyers eredmény |
|---|---|---|---|
| Egység- és integrációs tesztek | xUnit (`dotnet test`) | **77 / 77 sikeres** | [xunit_eredmenyek.trx](xunit_eredmenyek.trx) |
| Böngészős végigkattintás (üres indítás + demo adatok) | Playwright, Edge (`e2e/run.ps1`) | **39 / 39 lépés sikeres** | [e2e_bongeszos_teszt.txt](e2e_bongeszos_teszt.txt) |
| Böngésző- és felbontásteszt (4 motor × 5 méret × 8 oldal) | `e2e/responsive_test.py` | **160 / 160 rendben** (a javítás előtt 136/160) | [bongeszo_felbontas_teszt.txt](bongeszo_felbontas_teszt.txt) |
| Hibás adatok (26 eset) és API-minták | `e2e/api_samples_test.py` | **26 / 26 a várt hibakóddal**, egyszer sem volt 500-as válasz | [api_mintak_es_hibas_adatok.json](api_mintak_es_hibas_adatok.json) |
| Sok adat (333 felhasználó, 200 kitöltés) | mérőszkript | minden lekérdezés ≤ 14 ms | [bigdata.json](bigdata.json) |
| Stresszteszt: 30 / 100 / 200 egyidejű diák | `loadtest/load_test.py` | **0 hiba**, ~120 kérés/s | [load_30.json](load_30.json), [load_100.json](load_100.json), [load_200.json](load_200.json) |
| Statikus elemzés | `dotnet build`, .NET kódelemzők | 0 figyelmeztetés (alap); a szigorú szint 100 figyelmeztetését egyenként értékeltük | dokumentáció 4.2 |

A `bongeszo_felbontas_teszt.txt` és az `e2e_bongeszos_teszt.txt` végén a „Böngésző-konzol hibák” sorok a szándékosan hibás belépési kísérletek (inaktív fiók, rossz jelszó) várt hibaüzenetei, nem programhibák.

## Stresszteszt összefoglaló

| Egyidejű diák | Teljes idő | Kérés | Kérés/s | Válaszmentés medián / p95 | Sikeres | Hiba |
|---|---|---|---|---|---|---|
| 30 | 4,7 s | 660 | 141 | 38 / 209 ms | 30/30 | 0 |
| 100 | 18,4 s | 2200 | 119 | 245 / 2794 ms | 100/100 | 0 |
| 200 | 37,6 s | 4400 | 117 | 1690 / 4069 ms | 200/200 | 0 |

## Újrafuttatás

```powershell
dotnet test ExamSystem.slnx                     # egység- és integrációs tesztek
.\publish.ps1 -SkipTests; .\e2e\run.ps1          # böngészős tesztek (py -m pip install playwright)

# a többihez egy külön, demo adatos példány kell:
ExamSystem.exe --urls=http://localhost:5700 --OpenBrowser=false --Seed:DemoData=true --Seed:SuperAdminPassword=passw0rd
py e2e\responsive_test.py http://localhost:5700        # py -m playwright install firefox webkit
py e2e\api_samples_test.py http://localhost:5700
py loadtest\load_test.py --base http://localhost:5700 --students 100 --concurrency 100
```
