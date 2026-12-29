using System;
using System.IO;

namespace OniBridge.Plans
{
    /// <summary>Soubory mostu patřící jedné kolonii: %LOCALAPPDATA%\OniBridge\&lt;druh&gt;\&lt;kolonie&gt;.json, mimo save.</summary>
    internal static class ColonyFile
    {
        /// <summary>Cesta k souboru načtené kolonie; GUID zůstává stejný ve všech jejích savech.</summary>
        /// <param name="kind">Podsložka, např. „plans“.</param>
        public static string Path(string kind) => System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OniBridge", kind,
            SaveLoader.Instance.GameInfo.colonyGuid + ".json");

        /// <summary>Zapíše text, null soubor smaže. Chyba zápisu hru nezastaví, jen se zaloguje.</summary>
        public static void Write(string kind, string text)
        {
            try
            {
                string file = Path(kind);
                if (text == null)
                {
                    if (File.Exists(file))
                        File.Delete(file);
                    return;
                }
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
                File.WriteAllText(file, text);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Soubor '{kind}' se nepodařilo uložit: {e.Message}");
            }
        }
    }
}
