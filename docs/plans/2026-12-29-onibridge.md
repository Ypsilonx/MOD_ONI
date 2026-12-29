# Plán: OniBridge – čtení hry a plán stavby

Spec: `docs/specs/onibridge.md` (schválen 2026-12-29). Po každém tasku stop a ukázat výsledek.
Do tasku 3 se do kolonie nezasahuje, zásahy přidává až task 4 a 7. Pořadí upraveno 2026-12-29: ukazování ve hře je před mapou, protože hráč souřadnice nevidí. Chat = terminál s Claude Code na druhém monitoru, vlastní okno se nepíše.

## Body napojení

Tabulka je ve specu. Upřesnění pro implementaci:

| Vstupní bod | Parametry / návrat | Na co si dát pozor |
|---|---|---|
| `HttpListener` s prefixem `http://127.0.0.1:<port>/` | `GetContext()` ve vlákně na pozadí | nikdy z něj nesahat na objekty hry ani Unity; `Stop()` v `OnApplicationQuit`, jinak může proces zůstat viset |
| Hlavní vlákno: `MonoBehaviour.Update` na vlastním `DontDestroyOnLoad` objektu | fronta `Func<object>` + čekání s timeoutem | musí žít i v hlavním menu (odpověď „žádná kolonie není načtená“); po timeoutu úlohu z fronty vyřadit |
| `BuildingDef.BuildingPreview` (`GameObject`) | `source_go` pro `IsValidBuildLocation` a `IsValidPlaceLocation` | prefab nestačí: `IsAreaClear` přes `LogicPorts.HackRefreshVisualizers` registruje porty natrvalo. Proto dočasná instance, zničená v témže snímku |
| `Application.runInBackground` | bool | hodnotu při startu zalogovat, pak nastavit `true` |
| `Newtonsoft.Json` ze hry | serializace odpovědí | nepřibalovat; `NaN`/`Infinity` převést na `null` |
| `ScreenCapture` + `ImageConversion` (moduly Unity) | PNG | číst až na konci snímku (`WaitForEndOfFrame`) |
| `claude mcp add -s local oni -- <repo>\tools\oni-mcp\.venv\Scripts\oni-mcp.exe` | registrace | rozsah `local`: cesta nepatří do gitu; po přidání restart Claude Code. Ne přes `uv run`: v ořezaném prostředí klienta přestavěl `.venv` pod běžícím serverem. Po změně závislostí `uv sync` |

**Token:** mod ho při prvním startu sám vytvoří v `%LOCALAPPDATA%\OniBridge\token`, MCP server si ho sám přečte
při každém požadavku. Uživatel nic nekopíruje. Do logu ani do odpovědí se nevypisuje. Obnova = smazat soubor a spustit hru.

## Task 1 – Průchod celou cestou (spike)

- Soubory: `mods/OniBridge/` (`OniBridge.csproj`, `src/Mod.cs`, `src/BridgeConfig.cs`, `src/Http/BridgeServer.cs`,
  `src/Dispatch/MainThreadQueue.cs`, `src/Queries/StatusQuery.cs`, `src/Queries/PlacementQuery.cs`, `mod/*.yaml`),
  `.sln`, `tools/oni-mcp/` (`pyproject.toml`, `src/oni_mcp/server.py`, `client.py`), port 8109 do registru portů.
- Rozhraní:
  - HTTP: `POST /v1/<nástroj>`, tělo = JSON s parametry, hlavička `Authorization: Bearer <token>`;
    odpověď `{ ok, data }` nebo `{ ok: false, error }`. Hlavička `Origin` → 403, špatný token → 401.
  - `MainThreadQueue.Run<T>(Func<T> query, TimeSpan timeout) -> T`
  - MCP: `game_status()`, `check_placement(building_id, x, y, orientation="Neutral")`
- Ověřit: s načtenou kolonií a aktivním terminálem na druhém monitoru vrátí `game_status` správný cyklus
  a `check_placement` se ve třech případech shodne s hrou (volné místo, bez podlahy, obsazeno).

## Task 2 – Plán stavby ve hře (blueprint po krocích)

- Soubory: `src/Plans/` (`BuildPlan`, `PlanParser`, `PlanTracker`), `src/UI/` (`PlanOverlay`, `Painter`), `src/Patches/`,
  `src/Queries/PlanQuery.cs`, `PlacementRules.cs`, `server.py`.
- Rozhraní: `show_plan(title, steps[])` → krok `{ title, text, items[] }`, položka `{ action: build|dig|mark, x, y, building_id,
  orientation, to_x/to_y (řada 1×1), width/height (plocha), note }`; `plan_status()`, `clear_plan()`, `focus_camera(x, y)`.
- Ve hře: obrysy s ikonou a barvou stavu, panel s krokem, po skrytí tlačítko „Zobrazit plán“ vpravo dole, souřadnice nahoře uprostřed. Ctrl+Shift+K plán, Ctrl+Shift+X souřadnice.
- Kolize (`conflict`, červená, s názvem překážky) se odlišují od „čeká na dřívější krok“ (`blocked`) a hlídají se ve všech krocích.
  Plán se při kolizi sám neposouvá, změnu navrhne Claude na vyžádání.
- Uložení: `PlanStore` → `%LOCALAPPDATA%\OniBridge\plans\<colonyGuid>.json` (jen zadání, stav se počítá znovu ze hry).
- Omezení: ikona se neotáčí, překryv položek plánu mezi sebou se nehlídá.
- Ověřit: ukázkový plán se dvěma kroky sedí na políčka při různém zoomu, stav se po zadání a dostavění sám změní,
  klik na panel nic nezadá ve světě, cizí budova v obrysu = kolize, plán se vrátí po vypnutí a zapnutí hry.

## Task 3 – Čtení kolonie

Pořadí změněno 2026-12-29: lidé a výzkum před mapou, pomohou hned se začátkem hry.

- Soubory: `src/Queries/ColonyQuery.cs`, `DuplicantsQuery.cs`, `SchedulesQuery.cs`, `ResearchQuery.cs`, `Names.cs`, `server.py`.
- Rozhraní: `colony_overview()`, `list_duplicants()`, `list_schedules()`, `research_status()`, vše bez parametrů a jen čtení.
- Ověřit: jména, morálka, priority, režim a běžící výzkum odpovídají obrazovkám hry; Claude z toho řekne tři nejdůležitější kroky.

## Task 4 – Nastavení lidí a výzkumu (první zásahy)

- Přepínač „Claude: jen čte / smí měnit“ vpravo dole ve hře, po každém načtení hry vypnutý; bez něj mod zásah odmítne.
- Claude nejdřív vypíše přesný seznam změn, provede je až po souhlasu uživatele. Naučenou dovednost nejde vrátit.
- Rozhraní: `learn_skill`, `set_job_priority`, `set_schedule`, `set_research`; kód v `src/Actions/` (vstupní body: `MinionResume.MasterSkill`,
  `ChoreConsumer.SetPersonalPriority`, `Schedule.SetBlockGroup` / `Assign`, `Research.SetActiveResearch`).
- Ověřit: s vypnutým přepínačem nic neprojde, se zapnutým se změna ukáže na obrazovce hry a přežije uložení a načtení.

## Task 5 – Mapa a budovy

- Soubory: `src/Queries/MapQuery.cs`, `src/Queries/Region.cs` (výřez oříznutý na aktivní asteroid), `BuildingsQuery.cs`, `server.py`.
- Rozhraní: `map_region(x, y, w, h, layer, scale=1)` → `{ x, y, w, h, scale, top_y, rows[], legend }`; `rows[0]` = nejvyšší řádek.
  Vrstvy `elements`, `buildings`, `temperature`, `pressure`, `reachable`. Limit 96×96 znaků, neodkryté = `?`.
  (Hranice asteroidu a pozice tiskárny jsou v `game_status` už od tasku 1.)
- Ověřit: výřez kolem tiskárny odpovídá hře (prvky, teplota ve 3 políčkách) a neodkryté oblasti se nevrací.
- Navíc `list_buildings(filter=None, region=None, limit=100)` a `building_info(building_id)`;
  při oříznutí seznamu vrátit celkový počet.

## Task 6 – Sítě a screenshot

- Soubory: `src/Queries/NetworkKind.cs`, `NetworksQuery.cs`, `src/Queries/ScreenshotQuery.cs`, `server.py`.
- Rozhraní: `networks(kind, region=None)`, `kind` = `power` / `liquid` / `gas` / `solid` / `logic`; `screenshot()` → obrázek.
  Stejné druhy jsou i vrstvy `map_region`. Sousední nespojené kusy vrací jako `touching_not_connected`.
- Ověřit: výroba, spotřeba a limit jednoho okruhu sedí s překryvem ve hře; screenshot je čitelný.

## Task 6b – Oblasti, místnosti a kontrola návrhu

Důvod: první návrh záchodů šel postavit, ale mycí box byl mimo cestu a místnost se neřešila.

- Soubory: `src/UI/ZoneOverlay.cs`, `src/Plans/ZoneStore.cs`, `src/Patches/ZoneInputPatch.cs`, `src/Queries/RoomsQuery.cs`.
- Rozhraní: `list_zones()`, `list_rooms(region=None)`, `room_types()`; `show_plan` má povinné `checks`
  (místo, chůze, místnost, prostředí, mikroby, zásobování), hráč je vidí v panelu plánu.
- Vrstva je po načtení skrytá a pod menu hry se nekreslí.
- Ověřit: vyznačit, pojmenovat a smazat oblast; psaní jména neovládá hru; oblast přežije načtení; `list_rooms` sedí s překryvem.

## Task 6c – Chat ve hře

- Okno ve hře → fronta v modu → skript na pozadí → `claude -p` se vstupem a výstupem `stream-json`, jeden proces na rozhovor.
- Povolené jen nástroje `oni`, žádné soubory ani příkazy. Zásahy dál jen po „ano“ v chatu a se zapnutým přepínačem.
- Odpovědi ve hře 1 až 3 věty (co je hotové, na co si dát pozor, otázka), podrobnosti až na dotaz.
- Předem ověřit v dokumentaci: počítání limitu v tomto režimu, formát `stream-json`, omezení nástrojů.

## Task 7 – Kopání a stavba z plánu

- Zadání kroku plánu na jedno potvrzení (`BuildingDef.TryPlace`, `DigTool.PlaceDig`, priorita). Stejný přepínač jako task 4.
- Před kopáním zkontrolovat okolí (voda, plyn, teplota), proto až po mapě.
- Ověřit: zadaný krok odpovídá plánu a jde ve hře běžně zrušit.

## Task 8 – Zkouška nad skutečným savem a uzavření

- Dotaz „co mám teď řešit?“ a zadání „udělej mi čistírnu vody“ → návrh jako `show_plan`, uživatel ho podle kroků postaví.
- Změřit dobu odpovědi a zásek hry při největším výřezu.
- Napojení přidat do `tools/ModCheck`, `CLAUDE.md` + `STATUS.md` + README modu, nové poznatky do skillu `oni-mod`.
- Jedna nezávislá revize kódu. Pak rozhodnutí o událostech (Claude reaguje na upozornění hry sám).

## Testy

Automaticky jen čistá logika v Pythonu (`client.py`: chyby, vypnutá hra). Napojení na hru se ověřuje ve hře.
