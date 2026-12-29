using HarmonyLib;
using OniBridge.UI;

namespace OniBridge.Patches
{
    /// <summary>Po načtení kolonie připojí ke hře vrstvy s plánem a oblastmi; zanikají spolu s ní.</summary>
    [HarmonyPatch(typeof(Game), "OnSpawn")]
    public static class GameLoadPatch
    {
        /// <param name="__instance">Instance hry.</param>
        public static void Postfix(Game __instance)
        {
            __instance.gameObject.AddOrGet<PlanOverlay>();
            __instance.gameObject.AddOrGet<ZoneOverlay>();
        }
    }
}
