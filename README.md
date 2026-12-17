# Jaka będzie pogoda?

Serwis prognoz numerycznych oparty na modelach **NCEP GFS/GEFS** i **ECMWF IFS (HRES/ENS)**.
Pliki GRIB dekoduje biblioteka **ecCodes** skompilowana ze źródeł (Linux i Windows) i wywoływana z C# przez
własne wiązania P/Invoke. Usługa REST (ASP.NET Core, .NET 10) udostępnia pola prognostyczne jako JSON,
wartości w punkcie, obrazy PNG w odwzorowaniu Mercatora i kafelki do mapy OpenStreetMap w interfejsie Angular (Leaflet).

| Wymaganie | Realizacja |
|---|---|
| Kompilacja ecCodes na Windows i Linux | [`eccodes/build-linux.sh`](eccodes/build-linux.sh), [`eccodes/build-windows.ps1`](eccodes/build-windows.ps1) (MSVC + CMake + Ninja); oba budują też libaec (kompresja CCSDS w GRIB2 ECMWF). Kontenery: etap `eccodes-build` w [`Dockerfile`](Dockerfile), [`eccodes/Dockerfile.windows`](eccodes/Dockerfile.windows) |
| REST API do odczytu pól | [`src/Weather.Api`](src/Weather.Api) – minimal API + OpenAPI, dokumentacja pod `/api/docs` |
| Obiektowa struktura danych NWP | [`src/Weather.Domain`](src/Weather.Domain) – `DatasetInfo`, `FieldQuery`/`FieldKey`, `LatLonGrid`, `GridField`, `Variable` (`ModelVariable`/`DerivedVariable`), `Ensemble`, `ForecastProduct` |
| Prognozy wiązkowe | GEFS (31 członków) i ECMWF ENS (50 członków): członek, średnia, rozrzut, min, max, prawdopodobieństwo przekroczenia progu |
| Wizualizacja w Mercatorze (PNG) | [`src/Weather.Rendering`](src/Weather.Rendering) – odwzorowanie wg wzorów PROJ (sferyczne EPSG:3857 i elipsoidalne WGS84), własny koder PNG |
| Interfejs webowy z OSM | [`web/`](web) – Angular 22 + Angular Material + Leaflet/OpenStreetMap, kontener nginx |

## Uruchomienie (Docker)

```bash
docker compose up --build
```

* interfejs: <http://localhost:8090>
* API i dokumentacja: <http://localhost:5090/api/docs> (również przez nginx: <http://localhost:8090/api/docs>)
* porty można zmienić: `WEB_PORT=8000 API_PORT=5000 docker compose up`

Pierwsza budowa kompiluje libaec i ecCodes (kilka minut). Testy jednostkowe i integracyjne (z prawdziwym
`libeccodes.so`) uruchamiają się w etapie `build`, a testy interfejsu (Vitest) przy budowie obrazu `web` –
nieprzechodzące testy przerywają budowę obrazu.

Narzędzia ecCodes (np. do podejrzenia pobranych plików z wolumenu `/data`):

```bash
docker compose run --rm eccodes codes_info
docker compose run --rm eccodes sh -c 'grib_ls /data/*.bin'
```

### Kontenery

| Obraz | Zawartość |
|---|---|
| `pogoda/api` | runtime ASP.NET 10 + `/opt/eccodes` (biblioteka, definicje, narzędzia), wolumen `/data` na pliki GRIB |
| `pogoda/web` | nginx: skompilowany interfejs Angular (etap `node:24` → `ng test` + `ng build`) + proxy `/api/` → `api:8080` |
| `pogoda/eccodes` | SDK + ecCodes ze źródeł (profil `tools`) |
| `pogoda/eccodes:windows` | ecCodes skompilowane MSVC w kontenerze Windows (`docker build -f eccodes/Dockerfile.windows .`, wymaga trybu Windows containers) |

## Uruchomienie bez Dockera

**Windows**

```powershell
# jednorazowo: MSVC (obciążenie VCTools) – np. winget install Microsoft.VisualStudio.2022.BuildTools
#   --override "--quiet --wait --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
powershell -ExecutionPolicy Bypass -File eccodes\build-windows.ps1 -Prefix C:\eccodes
$env:Weather__EccodesLibraryPath = "C:\eccodes\bin\eccodes.dll"
dotnet run --project src\Weather.Api        # http://localhost:5081 – API
```

**Linux**

```bash
sudo apt-get install cmake g++ make curl libopenjp2-7-dev
sudo PREFIX=/opt/eccodes eccodes/build-linux.sh
LD_LIBRARY_PATH=/opt/eccodes/lib dotnet run --project src/Weather.Api
```

**Interfejs (Node.js 22.22+/24.15+)**

```bash
cd web
npm ci
npm start              # http://localhost:4200 – ng serve, /api/ przekazywane do http://localhost:5081 (proxy.conf.json)
npm test               # testy Vitest
npm run build          # web/dist/web/browser
```

Profil `launchSettings.json` ustawia `StaticFiles=../../web/dist/web/browser`, więc po `npm run build` API
serwuje również skompilowany interfejs (bez zbudowanego interfejsu ten krok jest pomijany).

### Interfejs (Angular)

Samodzielne komponenty, sygnały, bez Zone.js; komponenty Angular Material (Material 3) z własnym ciemnym motywem
(`src/styles.scss`: cyjan + pomarańcz, czcionka Inter, ikony Material Symbols). Układ: pasek narzędzi z odnośnikami
(PNG, JSON, dokumentacja API), wysuwany panel boczny z wyborem pola, nad mapą karty z osią czasu i legendą;
podkład OSM można przyciemnić (odwrócone barwy kafelków, warstwa prognozy bez zmian). Stan wyboru (model, start, krok, zmienna, produkt wiązki) trzyma
serwis `ForecastState`; komponenty tylko go czytają i wywołują jego metody.

| Plik | Odpowiedzialność |
|---|---|
| `api/weather-api.ts`, `api/models.ts` | Klient REST (HttpClient) i typy odpowiedzi; błędy ProblemDetails → komunikat |
| `forecast/forecast-state.ts` | Stan i reakcja na zmianę pola: sprawdzenie kafelka 0/0/0, adres warstwy, legenda |
| `forecast/forecast-math.ts` | Czyste funkcje: adresy API, identyfikator produktu, bbox widoku, skala legendy |
| `app.html` | Szkielet: `mat-toolbar`, `mat-sidenav`, pasek postępu, mapa z kartami |
| `map/forecast-map.ts` | Mapa Leaflet (podkład OSM + kafelki prognozy), kliknięcie → dymek |
| `map/point-forecast.ts` | Treść dymka: wartość w punkcie, statystyki i rozkład członków wiązki (SVG) |
| `panel/`, `timebar/`, `legend/` | Panel wyboru (`mat-select`, chipy produktów wiązki, `mat-slider`), oś czasu z animacją, legenda |

## Architektura

```
 web (Angular/OSM) ─HTTP──▶ Weather.Api ──▶ ForecastService ──▶ ForecastProduct.ResolveAsync
                              │  FieldRenderer + ColorScaleCatalog        │
                              │  (Weather.Rendering, Mercator → PNG)      ▼
                              │                               IFieldProvider (ForecastFieldProvider)
                              │                                 │ cache RAM (CoalescingCache)
                              │                                 │ zmienne pochodne, wiązki
                              ▼                                 ▼
                         RunCatalog ──▶ IForecastSource: NomadsSource (GFS, GEFS) / EcmwfOpenDataSource (HRES, ENS)
                                                                │ GribRequest (URL, zakres bajtów, przeliczenie jednostek)
                                                                ▼
                                   IGribDownloader (HTTP + cache dyskowy) ──▶ IGribDecoder (ecCodes przez P/Invoke)
```

| Projekt | Odpowiedzialność |
|---|---|
| `Weather.Eccodes` | Wiązania P/Invoke do API C ecCodes (`codes_handle_new_from_message_copy`, `codes_get_*`), podział pliku na komunikaty GRIB, `SafeHandle`. Typ C `long` przez `CLong` (32 bity na Windows, 64 na Linuksie). |
| `Weather.Domain` | Model danych bez zależności zewnętrznych: siatka, pole, zmienne, zbiory, wiązka, statystyki i produkty. |
| `Weather.Rendering` | Odwzorowanie Mercatora, zakresy kafelków XYZ, skale kolorów, renderer pola, koder PNG. |
| `Weather.Data` | Źródła danych (adresy i nazwy parametrów u dostawców), pobieranie z cache, dekodowanie, katalog startów modeli. |
| `Weather.Api` | Punkty końcowe REST, DTO, mapowanie wyjątków na ProblemDetails. |

### Źródła danych

| Id | Zbiór | Siatka | Członkowie | Starty | Kroki | Pobieranie |
|---|---|---|---|---|---|---|
| `gfs` | GFS | 0.25° | 1 | 00/06/12/18 | 0–120 co 1 h, do 384 co 3 h | [NOMADS gribfilter](https://nomads.ncep.noaa.gov/gribfilter.php?ds=gfs_0p25) – serwer wycina pojedyncze pole |
| `gefs` | GEFS | 0.5° | 31 (0 = kontrolny) | 00/06/12/18 | 0–240 co 3 h, do 384 co 6 h | NOMADS gribfilter (`gec00`, `gep01`…`gep30`) |
| `ifs` | ECMWF IFS HRES | 0.25° | 1 | 00/12 | 0–144 co 3 h, do 360 co 6 h | [data.ecmwf.int](https://data.ecmwf.int/forecasts/) – plik `.index` + HTTP Range |
| `ens` | ECMWF IFS ENS | 0.25° | 50 (zaburzone 1–50) | 00/12 | jw. | jw. |

Zmienne: `t2m` (°C), `wind10` (m/s, liczona z `u10`/`v10`), `u10`, `v10`, `msl` (hPa), `t850` (°C),
`gh500` (dam), `tp` – opad od startu prognozy (mm; GFS, IFS, ENS – GEFS udostępnia tylko sumy 3/6-godzinne).

„Start” jest uznawany za dostępny, gdy u dostawcy istnieje plik ostatniego kroku (ostatniego członka).
Pobrane fragmenty GRIB trafiają do pamięci dyskowej (`Weather:CacheDirectory`, usuwane po 48 h),
zdekodowane pola – do pamięci RAM z limitem (`Weather:MemoryCacheMegabytes`).

## REST API

Wszystkie operacje na polu mają wspólny prefiks
`/api/datasets/{dataset}/runs/{run}/steps/{step}/{variable}`, gdzie `run` to `yyyyMMddHH` albo `latest`.

| Metoda i ścieżka | Opis |
|---|---|
| `GET /api/system` | wersja ecCodes (z biblioteki natywnej), .NET, system |
| `GET /api/variables`, `GET /api/variables/{variable}/legend?product=` | zmienne; skala kolorów |
| `GET /api/datasets`, `GET /api/datasets/{dataset}` | zbiory: kroki, członkowie, zmienne |
| `GET /api/datasets/{dataset}/runs` | ostatnie kompletne starty modelu |
| `GET …/{variable}?product=&bbox=&stride=` | wartości pola (JSON); opcjonalny wycinek i co n-ty punkt |
| `GET …/{variable}/point?lat=&lon=&product=` | wartość w punkcie (interpolacja dwuliniowa); dla wiązki też wszyscy członkowie i statystyki |
| `GET …/{variable}/map.png?bbox=&width=&projection=&graticule=&product=` | obraz PNG w Mercatorze; `projection=webmerc` (EPSG:3857, domyślnie) lub `merc` (elipsoida WGS84) |
| `GET …/{variable}/tiles/{z}/{x}/{y}.png?product=` | kafelek XYZ 256×256 do nakładki na OSM |

`product`: `member-N` (domyślnie pierwszy członek), `mean`, `spread`, `min`, `max`, `prob-above-X`, `prob-below-X`.
`bbox`: `zachód,południe,wschód,północ` w stopniach.

Przykłady:

```bash
# temperatura w Krakowie za 24 h wg GFS
curl "http://localhost:8090/api/datasets/gfs/runs/latest/steps/24/t2m/point?lat=50.06&lon=19.94"
# prawdopodobieństwo przymrozku (ECMWF ENS) – obraz Europy w Mercatorze z siatką co 10°
curl -o mroz.png "http://localhost:8090/api/datasets/ens/runs/latest/steps/72/t2m/map.png?bbox=-15,35,40,70&width=1200&graticule=10&product=prob-below-0"
# rozrzut ciśnienia w GEFS nad Polską co 1° (JSON)
curl "http://localhost:8090/api/datasets/gefs/runs/latest/steps/48/msl?bbox=14,49,24.5,55&stride=2&product=spread"
```

Błędy zwracane są jako `application/problem+json`: 400 – niepoprawne parametry, 404 – brak danych
(np. opadu w kroku 0), 502 – błąd komunikacji z dostawcą.

## Odwzorowanie Mercatora

Wg [PROJ](https://proj.org/en/stable/operations/projections/merc.html):

```
x  = k0 · a · (λ − λ0)
y  = k0 · a · ln( tan(π/4 + φ/2) · ((1 − e·sinφ) / (1 + e·sinφ))^(e/2) )
k0 = cos φts / √(1 − e² sin² φts)
```

Odwzorowanie odwrotne dla elipsoidy liczone iteracyjnie. Renderer dla każdego piksela wyznacza (λ, φ)
odwzorowaniem odwrotnym i próbkuje pole, więc ten sam kod rysuje kafelki i obrazy dowolnego obszaru.
Testy porównują wyniki z programem `proj` (np. `+proj=merc +ellps=WGS84`, `+lat_ts=56.5 +ellps=GRS80`).

## SOLID / DRY / KISS

* **S** – każda klasa ma jedno zadanie: źródło zna tylko adresy (`IForecastSource`), pobieranie (`IGribDownloader`),
  dekodowanie (`IGribDecoder`), składanie pól (`ForecastFieldProvider`), rysowanie (`FieldRenderer`).
* **O** – nowa statystyka wiązki = nowa klasa `IEnsembleStatistic`; nowa zmienna pochodna = wpis
  `DerivedVariable`; nowy model = nowa implementacja/konfiguracja `IForecastSource`, bez zmian w reszcie kodu.
* **L** – `MemberProduct` i `StatisticProduct` są wymienne jako `ForecastProduct`; `ModelVariable` i `DerivedVariable` jako `Variable`.
* **I** – małe interfejsy (`IFieldProvider`, `IGribDecoder`, `IGribDownloader`, `IMapProjection`).
* **D** – domena definiuje `IFieldProvider`, warstwa danych go implementuje; zależności wstrzykiwane przez DI, w testach zastępowane atrapami.
* **DRY** – GFS i GEFS to jedna klasa `NomadsSource` z różną konfiguracją (podobnie HRES/ENS); tile i obraz PNG
  używają tego samego renderera; jeden skrypt budowy ecCodes na Linux jest używany natywnie i w Dockerfile.
* **KISS** – bez bazy danych: pliki GRIB w cache dyskowym, pola w RAM; koder PNG to ~100 linii zamiast biblioteki natywnej.

## Testy

```bash
dotnet test            # lokalnie; test integracyjny z ecCodes jest pomijany, gdy brak biblioteki
docker build --target build .   # wszystkie testy, w tym dekodowanie próbki GRIB2 przez libeccodes.so
cd web && npm test     # interfejs: funkcje pomocnicze, ForecastState (HttpTestingController), dymek punktu
```
