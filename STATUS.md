# Stav projektu

Aktualizováno: 2026-12-29

## Cíl

PyCPU: budova s 32bitovými ribbon porty řízená Python skriptem (`tick()` 5×/s), skripty jako `.py`
vedle savu, editace ve VS Code. Spec: `docs/specs/pycpu.md`.

## Hotovo

- Repo pro víc modů se společným buildem a nasazením, skill `oni-mod`, MIT licence, `tools/package.ps1` (zipy pro GitHub).
- InfiniteGenerator: hotový, odložený (hra má vlastní DEV generátor).
- **PyCPU 1.0.0** vydáno 2026-12-29 (release `v2026.12`): všech 6 tasků plánu i editor ve hře, revize kódu hotové,
  ověřeno ve hře. Bez stopy v logu zůstalo jen uložení do knihovny z editoru a rozdělení sdíleného skriptu při načtení starého savu.
- PyCPU a InfiniteGenerator: varování „not added to plan screen subcategory“ opravené, ověřeno ve hře 2026-12-29.
  Opravné vydání **PyCPU 1.0.1 + InfiniteGenerator 1.2.1** připravené: zipy v `dist/`, zbývá push a release na GitHubu.
- `tools/player-log.ps1`: filtr `Player.log`.
- Kompatibilita s buildem 766861 ověřená staticky (2026-12-24) i ve hře (2026-12-28).
  Rizika do budoucna: hra přechází z YamlDotNet na VYaml (BuildAdvisor.Core používá YamlDotNet ze hry),
  `Thread.Abort` v PyCPU nefunguje na CoreCLR (kdyby na něj Unity/Klei přešly).

## Rozpracováno

- **OniBridge** (most hra ⇄ Claude Code přes MCP, spec `docs/specs/onibridge.md`, plán `docs/plans/2026-12-29-onibridge.md`):
  **odložený 2026-12-29 na přání uživatele, použitelný.** Tasky 1 až 6b fungují nad živou hrou.
  Neověřené: konec bez `ObjectDisposedException` v logu při ukončení hry (opraveno 2026-12-29, `BridgeServer.AcceptLoop`), `set_schedule`, přežití zásahů a oblastí po načtení savu, červené kolize v mapě, klik na panel neprojde do světa.
  Přepínač „Claude: smí měnit“: oranžová barva opravená 2026-12-29 (`OverlayStyles.SolidButton`), ve hře zatím neověřeno.
  Kolonie Idyllic Pit: vypnutý hlad, morálka i stres, zapnuté Fast Workers (radit podle `game_settings`). Ve hře je nakreslený
  plán „Koupelna a čistírna“ (8 kroků), nepostavený; před krokem 8 zkontrolovat `networks` liquid a chlór u zásobníku.
- **BuildAdvisor** (rádce staveb, plán `docs/plans/2026-11-08-buildadvisor.md`): **pozastavený 2026-11-08** (uživatel zváží další využití).
  Okno (Ctrl+Shift+B) a 18 návodů v `mod/recipes/` hotové, revize kódu nasazená; fakta v návodech čekají na ověření ve hře.
  Stav výzkumu u budov z modů nemusí sedět (mod nemusí zapsat TechItem).
  Nápady: kategorie v seznamu návodů, předpočítání textů detailu (výkon), fáze 2 = most ke Claude Code.
  ❌ Fajfky u kroků zamítnuty uživatelem.

## Další krok

1. OniBridge (až se k němu uživatel vrátí): ověřit ve hře oranžový přepínač a ukončení bez výjimky v logu, pak task 6c z plánu (chat ve hře přes skript a `claude -p`), začít ověřením limitů a `stream-json` v dokumentaci.
2. Po updatu hry spustit `tools/ModCheck` (uložená verze pro porovnání: 766861).

## Otevřené otázky / slepé uličky

Obecné slepé uličky ONI (junction v OneDrive, `GetTypes` na knihovnách, `BigInteger`, průhledné textury,
lokální kopie cizích modů…) jsou ve skillu `oni-mod` → Pasti. Tady jen projektové:

- Atribut jen pro čtení na složkách `mods\Steam\<id>` (2026-10-31: 1 z 12 složek, žádný soubor): nastavuje ho
  nejspíš OneDrive, ne hra. Blokuje jen smazání složky (aktualizace modu). Rozhodnuto: řešit ručně `attrib -R /S /D`,
  až nastane. ❌ Mod na opravu zamítnut: aktualizace modů proběhne při startu dřív, než by jeho kód běžel.
- ❌ Limit kroků výjimkou z trace funkce: `try/except` ve skriptu ji spolkne a IronPython pak trace vypne
  (smyčka běží dál). Řešeno `Thread.CurrentThread.Abort` + `ResetAbort` v `PythonBackend.RunLimited`.
- ❌ Limit rekurze 50 a víc: výjimka při rozbalování spotřebuje >10 kB zásobníku na úroveň a proces spadne (512 kB, .NET Framework).
- PyCPU: limit kroků nehlídá dlouhé vestavěné operace (`sum(range(…))`), rozhodnuto jen popsat v nápovědě.
- ❌ OniBridge: `check_placement` neznamená dobrý návrh. První plán záchodů šel postavit, ale umyvadlo bylo mimo cestu a místnost
  chyběla. Proto povinné `checks` v `show_plan`. `plan_status` nepozná nespojené dráty a trubky, to hlídá `networks`.
- ❌ OniBridge chat ve hře: psaní do okna terminálu skriptem (bere hře fokus) a „channels“ (zkušební, vývojářský přepínač).
- ❌ Reflexe na `Generator.wattageRating` / `animSpeed`: v Unity 6 verzi hry neexistují.
