# Plán: BuildAdvisor – fáze 1

Spec: `docs/specs/buildadvisor.md`. Rozhodnuto 2026-11-08: okno přes klávesovou zkratku (bez tlačítka v liště),
texty jen česky. Po každém tasku stop a ukázat výsledek.

## Body napojení (ověřeno dekompilací 2026-11-08, chování ověřit ve spiku)

| Vstupní bod | Parametry / návrat | Na co si dát pozor |
|---|---|---|
| `ElementLoader.elements` (`List<Element>`) | `Element.id` (`SimHashes`), `tag`, `name`, `state`, `IsSolid/IsLiquid/IsGas`, `thermalConductivity`, `specificHeatCapacity`, `lowTemp`, `highTemp` (K), `materialCategory` (`Tag`), `oreTags`, `disabled` | teploty v kelvinech → převod v adaptéru; vynechat `disabled` a prvky jiných DLC |
| `ClusterManager.Instance.activeWorld.worldInventory.GetAmount(Tag, bool includeRelatedWorlds)` | kg | volat až v načtené hře; Spaced Out: počítat aktivní asteroid (`includeRelatedWorlds=false`) |
| `DiscoveredResources.Instance.IsDiscovered(Tag)` | bool | objevené ≠ v zásobě |
| `Db.Get().TechItems.IsTechItemComplete(string id)` | bool | **vrací `true` i pro neznámé ID** (budovy bez výzkumu) → nejdřív ověřit, že budova existuje |
| `Assets.GetBuildingDef(string prefabId)` | `BuildingDef`: `MaterialCategory` (`string[]`), `Mass` (`float[]`), `GetRequiredDlcIds()` | null pro neznámé ID nebo budovu z jiného DLC; formát `MaterialCategory` (např. `Metal`, kombinace?) ověřit |
| YamlDotNet v `Assembly-CSharp-firstpass.dll` (`new DeserializerBuilder().Build().Deserialize<T>`) | deserializace návodu | **plní jen vlastnosti `{ get; set; }`, ne veřejná pole.** Mimo hru na net48 padá (`MissingMethodException StringBuilder.Append(StringBuilder)`, hra má mscorlib z Unity) → **testy Core cílit na `net8.0`**, tam funguje (ověřeno 2026-11-08) |
| `UnityEngine.Input.GetKeyDown` (InputLegacyModule) + `OnGUI` (IMGUIModule) | zkratka a jednoduché okno | ověřit, že Unity 6 build má zapnutý legacy input; kolize se zkratkami hry |
| Okamžik „hra načtena“: `Game.OnSpawn` postfix | – | ověřeno ve hře; komponentu přidat na `Game.Instance.gameObject` |

### Výsledky spiku (task 1, ověřeno ve hře 2026-11-08)

- Legacy `Input` i `OnGUI` v Unity 6 buildu fungují (Ctrl+Shift+B bez kolize).
- `Element.name` obsahuje `<link="X">…</link>` → před zobrazením odstranit značky.
- Kategorie budovy (`Metal`, `RefinedMetal`, `BuildableRaw`, `BuildingGasket`…) se porovnává s `Element.oreTags`
  (`HasTag`), ne s `materialCategory` (keramika: kategorie `BuildableRaw`, tagy navíc `Insulator`, `Plumbable`).
- Pevné látky mají `lowTemp` = 0 K → podmínku „netuhne pod X“ u pevných ignorovat.
- `IsTechItemComplete` pro neznámé ID vrací `true` (potvrzeno) → `Assets.GetBuildingDef(id) == null` = `Unknown`.
- **`WorldInventory` počítá jen věci ve skladech/volně ležící**, ne kapaliny a plyny v buňkách světa a potrubí.
  Rozhodnuto (task 3, varianta A): kapalina/plyn objevený nebo s nenulovou zásobou = „ve světě“, množství se nepočítá.

## Task 1 – Spike: kostra modu a výpis stavu kolonie do logu

- Soubory: `mods/BuildAdvisor/BuildAdvisor.csproj`, `src/Mod.cs`, `mod/mod.yaml`
  (`staticID: Ypsix.BuildAdvisor`), `mod/mod_info.yaml`, `src/Patches/GameLoadPatch.cs`, `src/Spike/` (dočasné),
  přidat do `.sln`. Navíc sonda zkratky Ctrl+Shift+B a IMGUI okna (`SpikeHotkeyProbe`).
- Po načtení hry vypsat do `Player.log`: počet prvků a vlastnosti 3 vzorových (voda, keramika, měď) ve °C,
  zásoby a objevenost těchto prvků, `MaterialCategory`/`Mass` a stav výzkumu u `LiquidConditioner` (aquatuner)
  a `SteamTurbine2`, parse malého YAML přes YamlDotNet ze hry.
- Ověřit: v načtené kolonii jsou v `Player.log` řádky `[BuildAdvisor]` s hodnotami, které odpovídají hře.

## Task 2 – Core: model návodu a načtení

- Soubory: `mods/BuildAdvisor.Core/` (`ModLibOf` nebo přímo vedle DLL, podle výsledku tasku 1),
  `src/Model/Recipe.cs`, `src/RecipeLoader.cs`; `tests/BuildAdvisor.Core.Tests/`.
- Rozhraní:
  - `Recipe { Id, Name, Problem, Principle, List<string> Pitfalls, List<string> Sources, List<RecipeLevel> Levels }`
  - `RecipeLevel { Name, Note, List<BuildingSlot> Buildings, List<MaterialRole> Roles, string[] Schema, Dictionary<string,string> Legend }`
  - `BuildingSlot { BuildingId, Count, RoleId? }`; `MaterialRole { Id, Name, Category, State, Goal, MinHighTempC?, MaxLowTempC?, MinKg }`
    (horní přechod = tání/var, spodní = tuhnutí/kondenzace; klíče v YAML camelCase, neznámý klíč = chyba)
    (`Goal`: `MinConductivity` / `MaxConductivity` / `MaxHeatCapacity` / `None`)
  - `RecipeLoader.LoadAll(string dir) -> (List<Recipe> recipes, List<string> errors)`: vadný soubor = chyba, ne pád.
- Ověřit: `dotnet test tests\BuildAdvisor.Core.Tests` (načtení vzorového návodu, chybějící pole → chyba).

## Task 3 – Core: hodnocení materiálů a úrovní

- Soubory: `src/Model/ColonySnapshot.cs`, `src/RoleResolver.cs`, `src/RecipeEvaluator.cs`, testy.
- Rozhraní:
  - `ElementInfo { Id, Name, Category, State, Conductivity, HeatCapacity, LowTempC, HighTempC, AvailableKg, Discovered }`
  - `ColonySnapshot { IReadOnlyList<ElementInfo> Elements; IReadOnlyDictionary<string,BuildingStatus> Buildings }`
    (`BuildingStatus`: `Unknown` / `NotResearched` / `Available`)
  - `RoleResolver.Rank(MaterialRole, ColonySnapshot) -> List<MaterialChoice>` (splňuje podmínky, seřazeno podle cíle,
    příznak „máš dost“ / „objeveno, ale málo“ / „neobjeveno“).
  - `RecipeEvaluator.Evaluate(Recipe, ColonySnapshot) -> RecipeReport` (pro každou úroveň: budovy, nejlepší materiály,
    seznam toho, co chybí; `HighestSatisfiedLevel`).
- Ověřit: testy na umělém snímku (izolace vybere nejnižší vodivost, chladivo vyřadí vodu kvůli tuhnutí, chybějící
  výzkum posune úroveň).

## Task 4 – Herní adaptér a okno

- Soubory: `src/Colony/SnapshotBuilder.cs` + `RecipeStore.cs` (ne `Game`: kolize s herní třídou) (`static ColonySnapshot Build(IEnumerable<string> buildingIds)`),
  `src/UI/AdvisorWindow.cs` (MonoBehaviour, `Update` = zkratka, `OnGUI` = seznam návodů vlevo, detail vpravo),
  načtení návodů z `mod/recipes/` při startu.
- Zkratka a velikost okna jako konstanty na začátku `AdvisorWindow.cs` (doladí si uživatel).
- Ověřit ve hře: zkratka otevře okno, u testovacího návodu sedí materiály se zásobami v kolonii.

## Task 5 – Obsah: první návod „Čištění vody“ (priorita uživatele), pak „Parní místnost s aquatunerem“

- Každá úroveň s podrobným postupem stavby (`steps`, v okně rozbalovací; přidáno 2026-11-08).
- Pravidlo obsahu: hráč musí vidět konkrétní materiál, ne název role. V `steps` psát `{idRole}` (okno dosadí
  nejlepší dostupný materiál), stavební materiál budovy přes `roleId` (okno: „postav z: Ocel“).
- Každá úroveň má `settings` (stručně „Budova: hodnota“, i „bez nastavení“) a `troubleshooting`
  („příznak → příčina: co udělat“). Hodnoty a chování senzorů ověřovat v kódu (nádrž: zelená POD dolní mezí).
- Schéma s `icons` (znak → ID budovy): znak ikony se nesmí vyskytovat v popiscích schématu (např. „s“ v „kyslík“),
  jinak se z něj stane ikona. Pro ikony raději velká písmena; víceznakové klíče legendy („SB“) zůstávají textem.
- Soubor: `mod/recipes/parni_mistnost.yaml` (2–3 úrovně), zdroje z wiki a komunity vlastními slovy, s odkazy.
- Ověřit ve hře: uživatel projde návod v rozehrané kolonii a potvrdí, že rada dává smysl (postavitelné, správné materiály).

## Task 6 – Obsah: další 2–3 návody

- Sterilizace vody, izolace místnosti, ochrana proti slimelung (podle priorit uživatele).
- Ověřit: všechny se načtou bez chyb, uživatel potvrdí aspoň jeden ve hře.

## Task 7 – Uzavření fáze 1

- Nezávislá revize kódu, `mod/README.md` (nápověda), README repa, projektový `CLAUDE.md` (mapa), `tools/package.ps1`.
- Ověřit: `dotnet build` + `dotnet test` projdou, zip z `package.ps1` obsahuje návody.
