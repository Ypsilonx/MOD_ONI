using System;
using OniBridge.Http;
using UnityEngine;

namespace OniBridge.Dispatch
{
    /// <summary>Komponenta žijící po celou dobu hry: spustí server a každý snímek vyřizuje dotazy.</summary>
    internal sealed class BridgeHost : MonoBehaviour
    {
        private readonly MainThreadQueue queue = new MainThreadQueue();
        private BridgeServer server;

        /// <summary>Spustí server. Když to nejde (obsazený port), hra běží dál bez mostu.</summary>
        private void Awake()
        {
            // Bez toho by hra stála, když je aktivní jiné okno (terminál), a dotazy by vypršely.
            bool before = Application.runInBackground;
            Application.runInBackground = true;
            try
            {
                server = new BridgeServer(BridgeConfig.Port, BridgeConfig.LoadOrCreateToken(), queue);
                server.Start();
                Debug.Log($"{OniBridgeMod.LogPrefix} Poslouchá na 127.0.0.1:{BridgeConfig.Port} (runInBackground před: {before})");
            }
            catch (Exception e)
            {
                server = null;
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Server se nespustil: {e}");
            }
        }

        private void Update() => queue.Pump();

        /// <summary>Zavře server, jinak by jeho vlákno mohlo držet proces hry.</summary>
        private void OnApplicationQuit() => server?.Stop();
    }
}
