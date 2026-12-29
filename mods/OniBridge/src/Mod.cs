using HarmonyLib;
using KMod;
using OniBridge.Dispatch;
using UnityEngine;

namespace OniBridge
{
    /// <summary>Vstupní bod modu: založí objekt, který drží HTTP server a frontu na hlavní vlákno.</summary>
    public class OniBridgeMod : UserMod2
    {
        /// <summary>Prefix řádků modu v Player.log.</summary>
        public const string LogPrefix = "[OniBridge]";

        /// <summary>Spustí most hned při načtení modu, ať odpovídá i v hlavním menu.</summary>
        /// <param name="harmony">Instance Harmony, kterou hra pro mod vytvořila.</param>
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            var host = new GameObject("OniBridge");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<BridgeHost>();
            Debug.Log($"{LogPrefix} Mod loaded!");
        }
    }
}
