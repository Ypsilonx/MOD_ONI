using System.Linq;
using Newtonsoft.Json.Linq;
using OniBridge.Plans;
using OniBridge.UI;
using UnityEngine;

namespace OniBridge.Queries
{
    /// <summary>Nástroje pro plán stavby ve hře: zobrazit, zjistit postup, schovat, přesunout kameru.</summary>
    internal static class PlanQuery
    {
        /// <summary>show_plan: nahradí zobrazený plán novým a najede kamerou na první krok. Nic nestaví.</summary>
        public static object Show(JObject args)
        {
            var overlay = Overlay();
            overlay.SetPlan(PlanParser.Parse(args, ClusterManager.Instance.activeWorldId));
            overlay.FocusCurrentStep();
            return Describe(overlay.Plan);
        }

        /// <summary>plan_status: na kterém kroku hráč je a co už stojí.</summary>
        public static object Status(JObject args) => Describe(Overlay().Plan);

        /// <summary>clear_plan: odstraní plán z obrazovky.</summary>
        public static object Clear(JObject args)
        {
            Overlay().SetPlan(null);
            return Describe(null);
        }

        /// <summary>focus_camera: přesune pohled na políčko x, y aktivního asteroidu.</summary>
        public static object Focus(JObject args)
        {
            ColonyGuard.Require();
            int x = Args.Int(args, "x"), y = Args.Int(args, "y");
            if (!PlacementRules.IsCellVisible(PlacementRules.ToCell(x, y), ClusterManager.Instance.activeWorldId))
                throw new BridgeException($"Políčko {x},{y} je neodkryté nebo mimo aktivní asteroid.");
            CameraController.Instance.CameraGoTo(new Vector3(x + 0.5f, y + 0.5f), 2f, false);
            return new { x, y };
        }

        /// <summary>Vrstva s plánem v načtené kolonii.</summary>
        private static PlanOverlay Overlay()
        {
            ColonyGuard.Require();
            return PlanOverlay.Current != null
                ? PlanOverlay.Current : throw new BridgeException("Kolonie se ještě načítá, zkus to znovu.");
        }

        /// <summary>Převede plán na odpověď; kroky se číslují od 1.</summary>
        private static object Describe(BuildPlan plan)
        {
            if (plan == null)
                return new { active = false };
            return new
            {
                active = true,
                title = plan.Title,
                current_step = plan.Current + 1,
                steps = plan.Steps.Select((s, i) => new
                {
                    step = i + 1,
                    title = s.Title,
                    done = s.IsDone,
                    items = s.Items.Select(item => new
                    {
                        name = item.Name,
                        x = item.Spots[0].X,
                        y = item.Spots[0].Y,
                        state = item.Action == ItemAction.Mark ? "mark" : item.State.ToString().ToLowerInvariant(),
                        done_count = item.DoneCount,
                        count = item.Spots.Count,
                        reason = item.Reason,
                    }).ToList(),
                }).ToList(), // vyhodnotit hned: JSON se skládá už mimo hlavní vlákno
            };
        }
    }
}
