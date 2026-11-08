using System.Collections.Generic;
using System.IO;
using BuildAdvisor.Core;
using BuildAdvisor.Core.Model;
using Xunit;

namespace BuildAdvisor.Core.Tests
{
    /// <summary>Načtení návodů z YAML: platný návod, chyby obsahu a souborů.</summary>
    public class RecipeLoaderTests
    {
        private const string ValidYaml = @"
id: steam_room
name: Parní místnost
problem: Základna se přehřívá.
principle: Aquatuner přesouvá teplo do páry, turbína ho mění na elektřinu.
pitfalls:
  - Turbína potřebuje páru nad 125 °C.
sources:
  - https://oxygennotincluded.wiki.gg/wiki/Thermo_Aquatuner
levels:
  - name: Chlazení vodou
    note: Nejjednodušší varianta.
    buildings:
      - buildingId: LiquidConditioner
        roleId: tuner
      - buildingId: SteamTurbine2
      - buildingId: InsulationTile
        count: 20
        roleId: insulation
    roles:
      - id: tuner
        name: Materiál aquatuneru
        category: Metal
        goal: None
        minHighTempC: 200
      - id: insulation
        name: Izolace stěn
        category: BuildableRaw
        state: Solid
        goal: MinConductivity
        minHighTempC: 200
        minKg: 2000
      - id: coolant
        name: Chladivo
        state: Liquid
        goal: MaxHeatCapacity
        maxLowTempC: -10
    steps:
      - Vykopej místnost 8×6.
      - Obezdi ji izolačními dlaždicemi.
    settings:
      - 'Termosenzor: zelená pod 80 °C'
    troubleshooting:
      - 'Turbína stojí → pára pod 125 °C → přidej vodu'
    schema:
      - 'IIIII'
      - 'ITTTI'
    legend:
      I: izolace
      T: turbína
";

        [Fact]
        public void Parse_ValidRecipe_LoadsAllFields()
        {
            var errors = new List<string>();
            var r = RecipeLoader.Parse(ValidYaml, "steam.yaml", errors);

            Assert.Empty(errors);
            Assert.Equal("steam_room", r.Id);
            Assert.Equal("Parní místnost", r.Name);
            Assert.Single(r.Pitfalls);
            var level = Assert.Single(r.Levels);
            Assert.Equal(3, level.Buildings.Count);
            Assert.Equal(20, level.Buildings[2].Count);
            Assert.Equal(1, level.Buildings[0].Count);
            Assert.Null(level.Buildings[1].RoleId);

            var insulation = level.Roles[1];
            Assert.Equal(MaterialState.Solid, insulation.State);
            Assert.Equal(RoleGoal.MinConductivity, insulation.Goal);
            Assert.Equal(200f, insulation.MinHighTempC);
            Assert.Null(insulation.MaxLowTempC);
            Assert.Equal(2000f, insulation.MinKg);
            Assert.Equal(-10f, level.Roles[2].MaxLowTempC);
            Assert.Equal(MaterialState.Any, level.Roles[0].State);

            Assert.Equal(new[] { "Vykopej místnost 8×6.", "Obezdi ji izolačními dlaždicemi." }, level.Steps);
            Assert.Equal("Termosenzor: zelená pod 80 °C", Assert.Single(level.Settings));
            Assert.Single(level.Troubleshooting);
            Assert.Equal(2, level.Schema.Count);
            Assert.Equal("izolace", level.Legend["I"]);
        }

        [Fact]
        public void Parse_MissingRequiredFields_ReportsAllAndReturnsNull()
        {
            var errors = new List<string>();
            var r = RecipeLoader.Parse("problem: nic\n", "bad.yaml", errors);

            Assert.Null(r);
            Assert.Contains(errors, e => e.Contains("'id'"));
            Assert.Contains(errors, e => e.Contains("'name'"));
            Assert.Contains(errors, e => e.Contains("'levels'"));
            Assert.All(errors, e => Assert.StartsWith("bad.yaml:", e));
        }

        [Fact]
        public void Parse_UnknownRole_IsError()
        {
            string yaml = "id: x\nname: X\nlevels:\n  - name: L\n    buildings:\n      - buildingId: B\n        roleId: missing\n";
            var errors = new List<string>();

            Assert.Null(RecipeLoader.Parse(yaml, "x.yaml", errors));
            Assert.Contains(errors, e => e.Contains("neznámou roli 'missing'"));
        }

        [Fact]
        public void Parse_UnknownRoleInSteps_IsError()
        {
            string yaml = "id: x\nname: X\nlevels:\n  - name: L\n    steps:\n      - Postav z {nope}.\n";
            var errors = new List<string>();

            Assert.Null(RecipeLoader.Parse(yaml, "x.yaml", errors));
            Assert.Contains(errors, e => e.Contains("neznámou roli '{nope}'"));
        }

        [Fact]
        public void Parse_EmptyListsAndItems_BecomeEmptyNotNull()
        {
            // Prázdný klíč a prázdná položka dají z YAML null; dřív to shodilo Validate i okno.
            string yaml = "id: x\nname: X\npitfalls:\nlevels:\n  - name: L\n    steps:\n    settings:\n      -\n      - nastav\n";
            var errors = new List<string>();

            var r = RecipeLoader.Parse(yaml, "x.yaml", errors);

            Assert.Empty(errors);
            Assert.Empty(r.Pitfalls);
            Assert.Empty(r.Levels[0].Steps);
            Assert.Equal("nastav", Assert.Single(r.Levels[0].Settings));
        }

        [Fact]
        public void Parse_RoleIdWithDash_IsError()
        {
            string yaml = "id: x\nname: X\nlevels:\n  - name: L\n    roles:\n      - id: cool-pipe\n";
            var errors = new List<string>();

            Assert.Null(RecipeLoader.Parse(yaml, "x.yaml", errors));
            Assert.Contains(errors, e => e.Contains("'cool-pipe'"));
        }

        [Fact]
        public void Parse_TypoInKey_IsYamlError()
        {
            // Překlep v klíči nesmí projít potichu – role by pak neměla požadavek.
            string yaml = "id: x\nname: X\nlevels:\n  - name: L\n    roles:\n      - id: r\n        minHighTemp: 200\n";
            var errors = new List<string>();

            Assert.Null(RecipeLoader.Parse(yaml, "x.yaml", errors));
            var error = Assert.Single(errors);
            Assert.Contains("chyba YAML", error);
        }

        [Fact]
        public void LoadAll_SkipsBadFilesAndDuplicateIds()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ba_recipes_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "a.yaml"), ValidYaml);
                File.WriteAllText(Path.Combine(dir, "b.yaml"), ValidYaml);
                File.WriteAllText(Path.Combine(dir, "c.yaml"), "id: [neplatné");
                File.WriteAllText(Path.Combine(dir, "ignored.txt"), "nic");

                var (recipes, errors) = RecipeLoader.LoadAll(dir);

                Assert.Single(recipes);
                Assert.Equal(2, errors.Count);
                Assert.Contains(errors, e => e.StartsWith("b.yaml:") && e.Contains("už existuje"));
                Assert.Contains(errors, e => e.StartsWith("c.yaml:"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
