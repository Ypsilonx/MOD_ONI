namespace OniBridge.Queries
{
    /// <summary>Názvy ze hry bez formátovacích značek.</summary>
    internal static class Names
    {
        /// <summary>Odstraní odkazy a barvy (&lt;link&gt;, &lt;color&gt;, &lt;b&gt;…).</summary>
        public static string Clean(string text) =>
            text == null ? null : System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "").Trim();
    }
}
