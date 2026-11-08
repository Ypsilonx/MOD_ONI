using BuildAdvisor.UI;
using HarmonyLib;

namespace BuildAdvisor.Patches
{
    /// <summary>
    /// Okamžik „kolonie načtena“: Game.OnSpawn proběhne po načtení savu, kdy už existují
    /// Db, ElementLoader, Assets i ClusterManager.
    /// </summary>
    [HarmonyPatch(typeof(Game), "OnSpawn")]
    public static class GameLoadPatch
    {
        /// <summary>Připojí okno rádce ke hře (zaniká spolu s ní při návratu do menu).</summary>
        /// <param name="__instance">Instance hry.</param>
        public static void Postfix(Game __instance)
        {
            __instance.gameObject.AddOrGet<AdvisorWindow>();
        }
    }
}
