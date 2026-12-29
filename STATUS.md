# Stav projektu

Aktualizováno: 2026-12-29

## Cíl

PyCPU: budova s 32bitovými ribbon porty řízená Python skriptem (`tick()` 5×/s), skripty jako `.py`
vedle savu, editace ve VS Code. Spec: `docs/specs/pycpu.md`.

## Hotovo

- Audit modů, mody jen ze Steamu. Složka modů je od 2026-10-31 skutečná složka v OneDrive,
  build nasazuje přímo tam.
- Skill `oni-mod` (2026-10-31): obecná pravidla a pasti ONI přesunuté z tohoto projektu.
- Repo pro víc modů (`mods/<Mod>/`), společný build s nasazením (`Directory.Build.props/.targets`).
- InfiniteGenerator 1.2.0: hotový, odložený (hra má vlastní DEV generátor).
- **Spike PyCPU úspěšný ve hře:** IronPython běží, limit kroků funguje, tick ~1–5 µs.
  Vyřešené podmínky: knihovny v `lib\`, `PyCPU.dll` bez reference na IronPython, `DllStripper` na Microsoft.Dynamic.
- PyCPU task 1 (budova 3×4, porty, echo) ověřen ve hře; task 2 (script host, sandbox, limit kroků, storage)
  s testy `dotnet test tests\PyCPU.Scripting.Tests` (25 testů).
- PyCPU task 3 (skripty jako `.py` v `save_files\<kolonie>\pycpu\`, přenačtení do 1 s, storage v savu)
  ověřen ve hře včetně limitu kroků (`Thread.Abort` na Unity Mono funguje). Textura: popisky IN/OUT/RUN, „Python“.
- PyCPU task 4a ověřen ve hře: stav a živé IN/OUT v detailu budovy, potvrzení po načtení, tečky PROGRAM/ERROR,
  tlačítka VS Code a Restart, `io.sleep`, `io.tick` (28 testů).
- PyCPU task 4b ověřen ve hře: `cpu_<id>.py` se přejmenuje spolu s CPU,
  knihovna `Klei\OxygenNotIncluded\pycpu_library` (tlačítko „Do knihovny“, výběr v panelu), koš `pycpu\_smazane`.
- PyCPU task 5 přijat (doladí se podle používání): `mod/README.md` (nápověda, kopíruje se jako `NAPOVEDA.md` do `pycpu\`
  při „Upravit ve VS Code“), 3 příklady `mod/examples/priklad_*.py` → knihovna při startu (nepřepisuje), 34 testů.

- Příprava na GitHub (2026-11-02): MIT licence, README s badges, lokální cesty v `Directory.Build.user.props`,
  historie přepsaná bez cest (filter-repo), `tools/package.ps1` → zipy. PyCPU vydáno jako 0.9.0 (pre-release).
- PyCPU 1.0.0 (editor ve hře, vlastní skript pro každé CPU) vydáno 2026-12-29 na GitHubu jako release `v2026.12`.
- Filtr `Player.log` 2026-12-29: `tools/player-log.ps1`, ověřený na skutečném logu a na umělém s výjimkami.

- Kompatibilita s buildem 766861 (hra 2026-12-09, poslední spuštění bylo na 744825) ověřena **staticky** 2026-12-24:
  build bez chyb a varování, testy 34 + 23, reference, cíle patchů a textová ID sedí. Ve hře 2026-12-28: všechny tři mody se načtou, `Player.log` bez výjimek.
  Rizika do budoucna: hra přechází z YamlDotNet na VYaml (BuildAdvisor.Core používá YamlDotNet ze hry),
  `Thread.Abort` v PyCPU nefunguje na CoreCLR (kdyby na něj Unity/Klei přešly).

## Rozpracováno

- **OniBridge** (most hra ⇄ Claude Code přes MCP, spec `docs/specs/onibridge.md`, plán `docs/plans/2026-12-29-onibridge.md`):
  **odložený 2026-12-29 na přání uživatele, použitelný.** Tasky 1 až 6b fungují nad živou hrou: čtení kolonie, mapy, budov,
  sítí a místností, snímek obrazovky, plán po krocích s kontrolou návrhu, oblasti od hráče, zásahy na povolení.
  Neověřené: `set_schedule`, přežití zásahů a oblastí po načtení savu, červené kolize v mapě, klik na panel neprojde do světa.
  Známá vada: přepínač „Claude: smí měnit“ není oranžový, `GUI.backgroundColor` se na tmavém tlačítku ztratí (`PlanOverlay.DrawActionsButton`).
  Kolonie Idyllic Pit: vypnutý hlad, morálka i stres, zapnuté Fast Workers (radit podle `game_settings`). Ve hře je nakreslený
  plán „Koupelna a čistírna“ (8 kroků), nepostavený; před krokem 8 zkontrolovat `networks` liquid a chlór u zásobníku.
- PyCPU podle `docs/plans/2026-10-29-pycpu.md`: task 6 (revize kódu) hotový 2026-12-28, opravy nasazené,
  rekurze a přejmenování ověřené ve hře 2026-12-28. Opraveno: pád při rekurzi (limit 25 úrovní, `PythonBackend.MaxRecursion`) a storage
  obsahujícím sám sebe, storage po chybě skriptu, staré výstupy po Restartu a úpravě, opakování po chybě souboru, data a nan/inf ve storage.
- BuildAdvisor (rádce staveb podle stavu kolonie, plán `docs/plans/2026-11-08-buildadvisor.md`): okno (Ctrl+Shift+B, měnitelná velikost), materiály u budov a v postupu stavby (`{role}`), u každé úrovně nastavení budov a „Když to nefunguje“. 18 návodů v `mod/recipes/` (voda, toalety, parní místnost, kyslík, CO₂, odsolování, slimelung, elektřina, jídlo, chlazení, zdroje vody, morálka, chov zvířat, rafinace kovů, ropa a plast, uzávěry, výzkum, izolace), schémata s ikonami budov ze hry, fakta z kódu hry, čekají na ověření ve hře. Revize kódu 2026-11-08 hotová, opravy nasazené. Klik a kolečko nad oknem blokuje patch (ověřeno ve hře). Úrovně pro mody (Hermetic Airlocks, Airlock Door, Gigawatt Wire); úrovně s neznámou budovou (jiné DLC, chybějící mod) se skryjí. **Pozastaveno 2026-11-08** (uživatel zváží další využití). Nápady na pokračování: kategorie v seznamu návodů, předpočítání textů detailu (výkon, z revize), fáze 2 = most ke Claude Code (spec). Stav výzkumu u budov z modů nemusí sedět (mod nemusí zapsat TechItem). ❌ Fajfky u kroků zamítnuty uživatelem.

- PyCPU editor ve hře (spec → Klíčová rozhodnutí 3), po krocích: (1) okno, psaní, blokování vstupu – ověřeno ve hře 2026-12-28,
  doplněno Tab / Shift+Tab a zavření na Esc; (2) ukládání, konflikt s VS Code, řádek chyby, živé IN/OUT, log, storage – napsáno 2026-12-28,
  ověřeno ve hře včetně opravy poskakování po Tab a barev kódu;
  (2b) Spustit / Pauza / Krok po ticích / Stop a ruční hodnoty vstupů – ověřeno ve hře;
  (3) odsazení po Enteru, Ctrl+Z, záložky Knihovna a Nápověda, záchrana neuloženého textu (`pycpu\_rozepsane`), Esc při psaní,
  zámek kódu mimo Stop/chybu, přejmenování CPU podle skriptu z knihovny –
  ověřeno ve hře 2026-12-28. Revize kódu editoru hotová 2026-12-28, opravy ověřené ve hře 2026-12-28 (uložení do knihovny v tom běhu nemá v souborech stopu). Hotovo, až jde ve hře napsat, uložit a opravit skript bez VS Code
  a žádná klávesa přitom neovlivní hru.

- PyCPU sdílení skriptů zrušeno 2026-12-28 (každé CPU má vlastní, obsazený název dostane číslo, starý save se rozdělí při
  načtení): ověřeno ve hře 2026-12-28, jen rozdělení starého savu při načtení v logu nemá stopu (nejspíš nenastalo).

## Další krok

1. OniBridge (až se k němu uživatel vrátí): opravit barvu přepínače v `mods/OniBridge/src/UI/PlanOverlay.cs`, pak task 6c z plánu (chat ve hře přes skript a `claude -p`), začít ověřením limitů a `stream-json` v dokumentaci.
2. PyCPU: varování „not added to plan screen subcategory“ (BuildingTuning) zatím neřešeno.
3. Po updatu hry spustit `tools/ModCheck` (uložená verze pro porovnání: 766861).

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
