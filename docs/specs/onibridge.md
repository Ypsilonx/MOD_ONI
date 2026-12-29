# Spec: OniBridge – živé napojení Claude Code na běžící hru (MCP)

## Cíl

Claude Code si nad běžící hrou sám zjistí stav kolonie, mapy, budov, sítí a cest a poradí konkrétně:
co postavit, kam (pozice), z čeho a proč. Později umí místo ve hře ukázat a po výslovném zapnutí i zasáhnout.

**Hotovo (fáze 1):** Nad načtenou kolonií se zeptám „co mám teď řešit?“, Claude si data vytáhne přes MCP,
pojmenuje skutečný problém a navrhne stavbu s pozicí, kterou hra opravdu dovolí postavit.

## Klíčová rozhodnutí

1. **`Claude Code ⇄ (stdio) MCP server v Pythonu ⇄ (HTTP + JSON, 127.0.0.1) mod ve hře`.**
   MCP dává typované nástroje a obrázky. Zamítnuto: *MCP přímo v modu* (protokol v C# na net48, každá změna
   nástroje = restart hry), *soubory* (hra by vypisovala celou mapu naslepo), *ovládání obrazovky* (pomalé, nepřesné).
   Trade-off: dva procesy místo jednoho. HTTP rozhraní jde použít i bez Claude.
2. **Samostatný mod `OniBridge`**, nezávislý na BuildAdvisoru. Hodí se i k ladění PyCPU a ověřování modů.
3. **Mod vrací fakta, rozbor dělá Claude.** V modu nejsou žádné rady. Kontrolu místa dělají pravidla hry.
4. **Jen odkrytá políčka.** Neodkryté se vrací jako `?`, ať rady neprozrazují mapu.
5. **Fáze 1 do kolonie nezasahuje,** jen čte a kreslí přes obraz. Zásahy jsou až fáze 3, za přepínačem v konfiguraci modu (výchozí vypnuto).
6. **Zabezpečení:** poslouchá jen na 127.0.0.1, každý požadavek nese náhodný token z
   `%LOCALAPPDATA%\OniBridge\token` (vytvoří mod, server si ho přečte). Požadavek s hlavičkou `Origin` se odmítne
   (webová stránka v prohlížeči).
7. **Port 8109** z registru portů (zapsat před prvním použitím), přepíše ho `ONIBRIDGE_PORT`.

## Nástroje

| Fáze | Nástroj | Co vrací / dělá |
|---|---|---|
| 1 | `game_status` | načtená kolonie, cyklus, pauza, asteroidy, build hry, verze modu |
| 1 | `colony_overview` | dupliňáci, zásoby, výzkum, diagnostika hry, aktivní upozornění |
| 1 | `map_region(x, y, w, h, layer)` | výřez mapy: `elements`, `temperature`, `mass`, `reachable`; mřížka znaků + legenda |
| 1 | `list_buildings(filter, region)` | ID, pozice, orientace, materiál, teplota, stav |
| 1 | `networks(kind, region)` | okruhy (výroba, spotřeba, limit, baterie), potrubí (obsah, směr), automatizace |
| 1 | `building_info(id)` | rozměry, porty, spotřeba, materiály, vyzkoumáno |
| 1 | `check_placement(id, x, y, orientation)` | jde postavit ano/ne a důvod od hry |
| 1 | `screenshot` | obrázek aktuálního pohledu |
| 1 | `show_plan`, `plan_status`, `clear_plan`, `focus_camera` | plán stavby po krocích nakreslený přes hru, postup, přesun kamery (přesunuto z fáze 2 dne 2026-12-29) |
| 2 | události | nové upozornění nebo zhoršená diagnostika; Claude je sleduje zvlášť (MCP ho samo neprobudí) |
| 3 | `pause`, `place_building`, `dig`, … | rozsah se domluví po fázi 1 |

Souřadnice jsou všude `x, y` políčka hry, pozice budovy = její kotevní políčko.

## Struktura modulů

```
mods/OniBridge/src/Http/       server, token, směrování požadavků
mods/OniBridge/src/Dispatch/   fronta na hlavní vlákno
mods/OniBridge/src/Queries/    čtení hry, jedna oblast = jeden soubor (Map, Buildings, Networks, Colony, Placement)
tools/oni-mcp/                 MCP server (uv, Python): nástroje, HTTP klient
```

## Body napojení

Existence členů ověřena dekompilací nainstalované hry 2026-12-29, chování ve hře zatím ne.

| Vstupní bod | Co dává | Na co si dát pozor |
|---|---|---|
| `System.Net.HttpListener` (`System.dll` hry) | HTTP server | běží na vlastním vlákně; ve hře zatím nevyzkoušeno → krok 1. Zavřít při ukončení hry |
| `MonoBehaviour.Update` | vyřízení fronty na hlavním vlákně | běží i při pauze hry; limit času na snímek, požadavek má timeout |
| `Application.runInBackground` | běh hry, když je aktivní terminál | v kódu hry se nenastavuje, výchozí hodnotu ověřit; případně zapne mod |
| `Grid.Element/Temperature/Mass/IsVisible/WorldIdx/Objects`, `Grid.XYToCell` | políčka mapy | teploty v K, vracet °C; výřez omezit (návrh max. 64×64) |
| `MinionGroupProber.Get().IsReachable(cell)` | dosažitelnost dupliňáky | platí pro skupinu, ne pro konkrétního dupliňáka |
| `Components.BuildingCompletes`, `.LiveMinionIdentities` | budovy, dupliňáci | jsou tu všechny asteroidy, filtrovat podle světa |
| `Game.Instance.circuitManager`, `.electricalConduitSystem`, `.liquidConduitFlow`, `.gasConduitFlow`, `.logicCircuitSystem` | sítě a jejich obsah | obsah potrubí `GetContents(cell)`, propojení `GetConnections(cell, …)` |
| `ColonyDiagnosticUtility.Instance`, `ColonyDiagnostic.LatestResult` | diagnostika hry | podle světa; první vyhodnocení po načtení se přeskakuje |
| `NotificationManager.Instance.notificationAdded` | upozornění hry | seznam `notifications` je privátní, čte se přes `Traverse`; po updatu hry ověřit |
| `BuildingDef.IsValidBuildLocation` + `IsValidPlaceLocation` (`out fail_reason`) | kontrola místa | hra volá obě a předává `source_go` (náhled stavby). **`null` nepředávat:** `IsAreaClear` z něj čte komponenty a porty. Prefab také ne (nechá v automatizaci zbytky): dočasná instance `BuildingDef.BuildingPreview`, hned zničená. Nekontroluje výzkum ani zásoby |
| Python `mcp` 2.x: `mcp.server.mcpserver.MCPServer`, `Image` | MCP server | `FastMCP` z verze 1 už neexistuje; verzi připnout |
| `claude mcp add` | registrace v Claude Code | projeví se až po restartu; rozsah jen tento projekt |

## Rizika

- **Přesnost návrhů:** celkový rozbor bude spolehlivější než rozmístění na políčko, hlavně u potrubí.
  `check_placement` řekne, že to jde postavit, ne že je to dobrý nápad (teplo, tlak).
- **Zásek hry** při velkém dotazu: limit výřezu a času na snímek.
- **Update hry:** nové napojení přidat do kontroly `tools/ModCheck`.

## Pořadí

1. **Průchod celou cestou:** HTTP server v modu + `game_status` + `check_placement` + MCP server. Rozhodne, jestli návrh drží.
2. Mapa, budovy a kolonie. 3. Sítě a screenshot, zkouška nad skutečným savem. Pak rozhodnutí o fázi 2 a 3.

## Rozhodnuté otázky (2026-12-29)

- **Cizí asteroidy:** vrací se jen aktivní, jiný na vyžádání parametrem.
- **Zveřejnění:** mod se nevydává na GitHub Releases, dokud nebude rozhodnuto o zásazích do hry.
- **Kde se čte chat:** terminál s Claude Code na druhém monitoru. Okno přímo ve hře případně ve fázi 2.
