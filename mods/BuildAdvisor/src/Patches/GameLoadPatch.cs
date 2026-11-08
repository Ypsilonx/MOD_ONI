using BuildAdvisor.Spike;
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
        /// <summary>Spike: vypíše stav kolonie do logu a připojí sondu zkratky a okna.</summary>
        /// <param name="__instance">Instance hry.</param>
        public static void Postfix(Game __instance)
        {
            SpikeDump.Run("Game.OnSpawn");
            __instance.gameObject.AddOrGet<SpikeHotkeyProbe>();
        }
    }
}
