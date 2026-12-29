namespace OniBridge.Queries
{
    /// <summary>Kontrola, že je načtená kolonie.</summary>
    internal static class ColonyGuard
    {
        /// <summary>Je načtená kolonie, na kterou se jde ptát?</summary>
        public static bool IsLoaded =>
            Game.Instance != null && SaveGame.Instance != null && GameClock.Instance != null
            && ClusterManager.Instance?.activeWorld != null;

        /// <summary>Vyhodí srozumitelnou chybu, když kolonie načtená není.</summary>
        public static void Require()
        {
            if (!IsLoaded)
                throw new BridgeException("Není načtená žádná kolonie (hra je v menu nebo se načítá).");
        }
    }
}
