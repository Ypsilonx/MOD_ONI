# Spec: BuildAdvisor – rádce staveb podle stavu kolonie

## Cíl

Ve hře si ověřit, jestli **teď** dokážu postavit konkrétní technické řešení (chlazení, čištění vody,
parní elektrárna…), **z jakých budov a materiálů** ho postavit a **co mi chybí na lepší verzi**.
Návod se přizpůsobuje aktuálnímu výzkumu a zásobám, s rozvojem základny nabízí vylepšení.
Mod nepokládá stavby jako „ducha“, jen radí.

**Hotovo (fáze 1):** Ve hře otevřu BuildAdvisor, vyberu „Parní místnost s aquatunerem“ a uvidím: budovy
(vyzkoumáno ano/ne), role materiálů s nejlepším dostupným materiálem z kolonie, princip, schéma a pasti,
a k tomu, co chybí na vyšší úroveň.

## Klíčová rozhodnutí

1. **Návod popisuje role, ne konkrétní materiály.** Příklad: „izolace: min. tepelná vodivost, tání > 200 °C“.
   Konkrétní materiál dosadí mod z vlastností prvků ve hře (`ElementLoader`) a ze zásob kolonie.
   Čísla tak nezastarají po updatu hry.
2. **Úrovně návodu.** Každý návod má úrovně 1…n (např. chlazení vodou → polluted water → super chladivo).
   Mod ukáže nejvyšší úroveň, kterou mám splněnou, a pro další úroveň vypíše, co chybí (výzkum, materiál).
3. **Obsah se připravuje předem, ne za běhu hry.** Návody v datových souborech (`mod/recipes/*.yaml`),
   sepsané vlastními slovy z wiki, Redditu a Steam návodů, s odkazem na zdroj (wiki je CC BY-SA, nekopírovat
   doslova). Každý návod před zařazením ověřit ve hře. Za běhu se na internet nesahá.
4. **Logika výběru materiálů mimo hru.** Samostatná assembly `BuildAdvisor.Core` (načtení návodů, hodnocení
   rolí, vyhodnocení úrovní) nad jednoduchým snímkem dat (prvky, zásoby, vyzkoumané budovy). Testuje se
   `dotnet test` bez hry, stejný vzor jako `PyCPU.Scripting`. Herní část jen naplní snímek a zobrazí výsledek.
   Trade-off: o jednu assembly víc, ale hodnocení materiálů je netriviální logika a ve hře se ladí špatně.

## Struktura modulů

```
mods/BuildAdvisor/          herní část: Mod.cs, snímek kolonie (GameSnapshot), UI okno
mods/BuildAdvisor.Core/     modely návodu, načtení YAML, hodnocení rolí, vyhodnocení úrovní
mods/BuildAdvisor/mod/recipes/*.yaml   obsah návodů
tests/BuildAdvisor.Core.Tests/
```

Návod (náčrt formátu): `id`, `název`, `problém`, `princip`, `pasti`, `zdroje`,
`úrovně[]` → `budovy[]` (ID budovy, role materiálu), `role[]` (požadavky: min/max vodivost, měrné teplo,
teplota tání/varu, skupenství, kategorie jako `Metal`), `schéma` (mřížka znaků s legendou).

## Body napojení (ověřit ve spiku)

| Vstupní bod | Co dává | Na co si dát pozor |
|---|---|---|
| `ElementLoader.elements` | vodivost, měrné teplo, `highTemp`/`lowTemp`, skupenství | jednotky (°K, kDTU), čtení až po načtení `Db` |
| `ClusterManager.Instance.activeWorld.worldInventory.GetAmount(tag, …)` | zásoby materiálu | Spaced Out: víc světů, co počítat (aktivní asteroid?) |
| `DiscoveredResources.Instance.IsDiscovered(tag)` | objevené materiály | objevené ≠ dostupné v množství |
| `Db.Get().TechItems` / `BuildingDef` | vyzkoumáno, `MaterialCategory`, `Mass` | přesné API ověřit dekompilací; DLC budovy (`DlcManager`) |
| YAML ve hře (`YamlIO`?) | načtení návodů | ověřit, co hra má; jinak JSON přes Newtonsoft ze hry |

## Mimo rozsah (fáze 1)

Pokládání blueprintů, automatická upozornění podle stavu kolonie (fáze 3), stahování obsahu z internetu.

## Otevřené otázky

- **Vstup do UI:** vlastní okno přes tlačítko v horní liště / klávesovou zkratku, nebo záložka u existující
  obrazovky (Codex?). UI je nejpracnější část. Rozhodnout po spiku.
- **Jazyk textů:** čeština, nebo rovnou angličtina (repo je veřejné) s českým překladem.
- **První návody (3–4):** návrh: parní místnost s aquatunerem, sterilizace vody, izolace místnosti,
  ochrana proti slimelung.
