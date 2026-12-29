using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace OniBridge.Plans
{
    /// <summary>Oblast, kterou hráč ve hře vyznačil a pojmenoval; Claude do ní plánuje.</summary>
    internal sealed class Zone
    {
        public string Name;
        public int WorldId, X, Y, W, H;
    }

    /// <summary>Ukládá oblasti kolonie (podsložka zones).</summary>
    internal static class ZoneStore
    {
        private const string Kind = "zones";

        public static void Save(List<Zone> zones) =>
            ColonyFile.Write(Kind, zones.Count == 0 ? null : JsonConvert.SerializeObject(zones, Formatting.Indented));

        /// <summary>Načte oblasti; nečitelný soubor = žádné, důvod je v logu.</summary>
        public static List<Zone> Load()
        {
            string file = ColonyFile.Path(Kind);
            if (!File.Exists(file))
                return new List<Zone>();
            try
            {
                return JsonConvert.DeserializeObject<List<Zone>>(File.ReadAllText(file)) ?? new List<Zone>();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                Debug.LogWarning($"{OniBridgeMod.LogPrefix} Uložené oblasti nejde načíst: {e.Message}");
                return new List<Zone>();
            }
        }
    }
}
