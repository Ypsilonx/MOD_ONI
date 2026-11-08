using System.Collections.Generic;
using BuildAdvisor.Core;
using BuildAdvisor.Core.Model;
using Xunit;

namespace BuildAdvisor.Core.Tests
{
    /// <summary>Výběr materiálů pro role a vyhodnocení úrovní na umělém snímku kolonie.</summary>
    public class EvaluatorTests
    {
        // Hodnoty podle hry (spike 2026-11-08 a wiki), zaokrouhlené.
        private static ElementInfo Solid(string id, float k, float meltC, float kg, bool discovered = true, params string[] tags) =>
            new ElementInfo
            {
                Id = id, Name = id, State = MaterialState.Solid, Conductivity = k, HeatCapacity = 0.8f,
                LowTempC = -273.15f, HighTempC = meltC, AvailableKg = kg, Discovered = discovered,
                Tags = new HashSet<string>(tags),
            };

        private static ElementInfo Liquid(string id, float shc, float freezeC, float boilC, bool discovered) =>
            new ElementInfo
            {
                Id = id, Name = id, State = MaterialState.Liquid, Conductivity = 0.6f, HeatCapacity = shc,
                LowTempC = freezeC, HighTempC = boilC, Discovered = discovered,
                Tags = new HashSet<string> { "Liquid" },
            };

        private static ColonySnapshot Snapshot(params ElementInfo[] elements) =>
            new ColonySnapshot { Elements = elements };

        private static readonly MaterialRole Insulation = new MaterialRole
        {
            Id = "ins", Name = "Izolace", Category = "BuildableRaw", State = MaterialState.Solid,
            Goal = RoleGoal.MinConductivity, MinHighTempC = 200, MinKg = 1000,
        };

        private static readonly MaterialRole Coolant = new MaterialRole
        {
            Id = "cool", Name = "Chladivo", State = MaterialState.Liquid, Goal = RoleGoal.MaxHeatCapacity, MaxLowTempC = -10,
        };

        [Fact]
        public void Insulation_PicksLowestConductivityInStock()
        {
            var snap = Snapshot(
                Solid("Granite", 3.39f, 668, 5000, true, "BuildableRaw"),
                Solid("Ceramic", 0.62f, 1850, 3000, true, "BuildableRaw"),
                Solid("Copper", 60f, 1084, 9000, true, "RefinedMetal"));

            var r = RoleResolver.Evaluate(Insulation, snap);

            Assert.Equal("Ceramic", r.Best.Element.Id);
            Assert.Equal(2, r.Candidates.Count); // měď nemá kategorii BuildableRaw
            Assert.Null(r.BetterOption);
        }

        [Fact]
        public void NotEnoughStock_FallsBackAndOffersBetterOption()
        {
            var snap = Snapshot(
                Solid("Granite", 3.39f, 668, 5000, true, "BuildableRaw"),
                Solid("Ceramic", 0.62f, 1850, 200, true, "BuildableRaw"),
                Solid("Insulite", 0.00001f, 3622, 0, false, "BuildableRaw"));

            var r = RoleResolver.Evaluate(Insulation, snap);

            Assert.Equal("Granite", r.Best.Element.Id);
            Assert.Equal("Insulite", r.BetterOption.Element.Id);
            Assert.Equal(Availability.NotEnough, r.Candidates.Find(c => c.Element.Id == "Ceramic").Availability);
        }

        [Fact]
        public void MeltingPointBelowLimit_IsExcluded()
        {
            var snap = Snapshot(Solid("Wax", 0.1f, 50, 5000, true, "BuildableRaw"));

            var r = RoleResolver.Evaluate(Insulation, snap);

            Assert.Null(r.Best);
            Assert.Empty(r.Candidates);
        }

        [Fact]
        public void Coolant_ExcludesWaterBecauseItFreezes()
        {
            var snap = Snapshot(
                Liquid("Water", 4.179f, -0.65f, 99.35f, true),
                Liquid("DirtyWater", 4.179f, -20.65f, 119.35f, true),
                Liquid("SuperCoolant", 8.44f, -271.15f, 436.85f, false));

            var r = RoleResolver.Evaluate(Coolant, snap);

            Assert.Equal("DirtyWater", r.Best.Element.Id);
            Assert.Equal(Availability.InWorld, r.Best.Availability);
            Assert.Equal("SuperCoolant", r.BetterOption.Element.Id);
            Assert.DoesNotContain(r.Candidates, c => c.Element.Id == "Water");
        }

        [Fact]
        public void AquatunerMetal_PicksHighestOverheatModifier()
        {
            var role = new MaterialRole { Id = "m", Name = "Kov", Category = "Metal", Goal = RoleGoal.MaxOverheat, MinKg = 1200 };
            var iron = Solid("IronOre", 4f, 1535, 5000, true, "Metal");
            var steel = Solid("Steel", 54f, 2427, 2000, true, "Metal", "RefinedMetal");
            steel.OverheatModC = 200;
            var thermium = Solid("TempConductorSolid", 220f, 2677, 0, false, "Metal");
            thermium.OverheatModC = 900;

            var r = RoleResolver.Evaluate(role, Snapshot(iron, steel, thermium));

            Assert.Equal("Steel", r.Best.Element.Id);
            Assert.Equal("TempConductorSolid", r.BetterOption.Element.Id);
        }

        [Fact]
        public void SolidIgnoresLowTempCondition()
        {
            var role = new MaterialRole { Id = "r", Name = "R", State = MaterialState.Any, MaxLowTempC = -10 };
            var snap = Snapshot(Solid("Ceramic", 0.62f, 1850, 100, true, "BuildableRaw"));

            Assert.NotNull(RoleResolver.Evaluate(role, snap).Best);
        }

        [Fact]
        public void Evaluate_ReportsMissingResearchAndHighestSatisfiedLevel()
        {
            var recipe = new Recipe
            {
                Id = "x", Name = "X",
                Levels =
                {
                    new RecipeLevel { Name = "Základ", Buildings = { new BuildingSlot { BuildingId = "Pump" } } },
                    new RecipeLevel
                    {
                        Name = "Lepší",
                        Buildings = { new BuildingSlot { BuildingId = "Tuner" }, new BuildingSlot { BuildingId = "Nope" } },
                        Roles = { Coolant },
                    },
                },
            };
            var snap = new ColonySnapshot
            {
                Elements = new[] { Liquid("SuperCoolant", 8.44f, -271.15f, 436.85f, false) },
                Buildings = new Dictionary<string, BuildingInfo>
                {
                    ["Pump"] = new BuildingInfo { Name = "Čerpadlo", Status = BuildingStatus.Available },
                    ["Tuner"] = new BuildingInfo { Name = "Aquatuner", Status = BuildingStatus.NotResearched },
                },
            };

            var report = RecipeEvaluator.Evaluate(recipe, snap);

            Assert.Equal(0, report.HighestSatisfiedLevel);
            var missing = report.Levels[1].Missing;
            Assert.Equal(3, missing.Count);
            Assert.Contains("Budova Aquatuner: není vyzkoumaná", missing);
            Assert.Contains(missing, m => m.StartsWith("Budova Nope: hra ji nezná"));
            Assert.Contains("Chladivo: nejbližší je SuperCoolant (zatím neobjeveno)", missing);
        }

        [Fact]
        public void Evaluate_StepsUseConcreteMaterialAndBuildingLabel()
        {
            var metal = new MaterialRole { Id = "metal", Name = "interní název", Category = "Metal", Goal = RoleGoal.MaxOverheat };
            var recipe = new Recipe
            {
                Id = "x", Name = "X",
                Levels =
                {
                    new RecipeLevel
                    {
                        Name = "L",
                        Buildings = { new BuildingSlot { BuildingId = "Tuner", RoleId = "metal" } },
                        Roles = { metal, Coolant },
                        Steps = { "Postav aquatuner z {metal}.", "Napusť {cool}." },
                        Settings = { "Aquatuner z {metal}: nic" },
                    },
                },
            };
            var steel = Solid("Steel", 54f, 2427, 2000, true, "Metal");
            var snap = new ColonySnapshot
            {
                Elements = new[] { steel, Liquid("SuperCoolant", 8.44f, -271.15f, 436.85f, false) },
                Buildings = new Dictionary<string, BuildingInfo>
                {
                    ["Tuner"] = new BuildingInfo { Name = "Aquatuner", Status = BuildingStatus.Available },
                },
            };

            var level = RecipeEvaluator.Evaluate(recipe, snap).Levels[0];

            Assert.Equal(new[] { "Postav aquatuner z Steel.", "Napusť SuperCoolant (zatím nemáš)." }, level.Steps);
            Assert.Equal("Aquatuner z Steel: nic", Assert.Single(level.Settings));
            Assert.Equal("Materiál na Aquatuner", RecipeEvaluator.RoleLabel(metal, level));
            Assert.Equal("Chladivo", RecipeEvaluator.RoleLabel(Coolant, level));
        }

        [Fact]
        public void Evaluate_NotEnoughStockMessage()
        {
            var recipe = new Recipe
            {
                Id = "x", Name = "X",
                Levels = { new RecipeLevel { Name = "L", Roles = { Insulation } } },
            };
            var snap = Snapshot(Solid("Ceramic", 0.62f, 1850, 200, true, "BuildableRaw"));

            var report = RecipeEvaluator.Evaluate(recipe, snap);

            Assert.Equal(-1, report.HighestSatisfiedLevel);
            Assert.Equal("Izolace: nejbližší je Ceramic (máš jen 200 kg z 1000 kg)", Assert.Single(report.Levels[0].Missing));
        }

        [Fact]
        public void Evaluate_NoMinKgAndNoStock_SaysNoStockWithoutAmounts()
        {
            var role = new MaterialRole { Id = "r", Name = "Ruda", Category = "Metal", State = MaterialState.Solid };
            var recipe = new Recipe { Id = "x", Name = "X", Levels = { new RecipeLevel { Name = "L", Roles = { role } } } };
            var snap = Snapshot(Solid("Copper", 60f, 1084, 0, true, "Metal"));

            var report = RecipeEvaluator.Evaluate(recipe, snap);

            Assert.Equal("Ruda: nejbližší je Copper (nemáš ho ve skladu)", Assert.Single(report.Levels[0].Missing));
        }
    }
}
