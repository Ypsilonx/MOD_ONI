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
| `YamlIO.Parse<T>` / YamlDotNet v `Assembly-CSharp-firstpass.dll` | deserializace návodu | `Core` by závisel na DLL hry; jestli to v testech mimo hru nefunguje → fallback JSON přes Newtonsoft |
| `UnityEngine.Input.GetKeyDown` (InputLegacyModule) + `OnGUI` (IMGUIModule) | zkratka a jednoduché okno | ověřit, že Unity 6 build má zapnutý legacy input; kolize se zkratkami hry |
| Okamžik „hra načtena“ (`Game.OnSpawn` postfix?) | – | konkrétní hook vybrat ve spiku |

## Task 1 – Spike: kostra modu a výpis stavu kolonie do logu

- Soubory: `mods/BuildAdvisor/BuildAdvisor.csproj`, `src/Mod.cs`, `src/ModStrings.cs`, `mod/mod.yaml`
  (`staticID: Ypsilonx.BuildAdvisor`), `mod/mod_info.yaml`, `src/Patches/GameLoadPatch.cs`, přidat do `.sln`.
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
  - `BuildingSlot { BuildingId, Count, RoleId? }`; `MaterialRole { Id, Name, Category, State?, Goal, MinMeltC?, MaxFreezeC?, MinBoilC?, MinKg }`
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

- Soubory: `src/Game/SnapshotBuilder.cs` (`static ColonySnapshot Build(IEnumerable<string> buildingIds)`),
  `src/UI/AdvisorWindow.cs` (MonoBehaviour, `Update` = zkratka, `OnGUI` = seznam návodů vlevo, detail vpravo),
  načtení návodů z `mod/recipes/` při startu.
- Zkratka a velikost okna jako konstanty na začátku `AdvisorWindow.cs` (doladí si uživatel).
- Ověřit ve hře: zkratka otevře okno, u testovacího návodu sedí materiály se zásobami v kolonii.

## Task 5 – Obsah: první návod „Parní místnost s aquatunerem“

- Soubor: `mod/recipes/parni_mistnost.yaml` (2–3 úrovně), zdroje z wiki a komunity vlastními slovy, s odkazy.
- Ověřit ve hře: uživatel projde návod v rozehrané kolonii a potvrdí, že rada dává smysl (postavitelné, správné materiály).

## Task 6 – Obsah: další 2–3 návody

- Sterilizace vody, izolace místnosti, ochrana proti slimelung (podle priorit uživatele).
- Ověřit: všechny se načtou bez chyb, uživatel potvrdí aspoň jeden ve hře.

## Task 7 – Uzavření fáze 1

- Nezávislá revize kódu, `mod/README.md` (nápověda), README repa, projektový `CLAUDE.md` (mapa), `tools/package.ps1`.
- Ověřit: `dotnet build` + `dotnet test` projdou, zip z `package.ps1` obsahuje návody.
