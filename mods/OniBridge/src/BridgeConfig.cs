using System;
using System.IO;
using System.Security.Cryptography;

namespace OniBridge
{
    /// <summary>Port a token mostu. Stejné hodnoty si čte MCP server (tools/oni-mcp).</summary>
    internal static class BridgeConfig
    {
        /// <summary>Výchozí port z registru portů, přepíše ho proměnná prostředí ONIBRIDGE_PORT.</summary>
        private const int DefaultPort = 8109;

        /// <summary>Port, na kterém most poslouchá.</summary>
        public static int Port =>
            int.TryParse(Environment.GetEnvironmentVariable("ONIBRIDGE_PORT"), out int port) ? port : DefaultPort;

        /// <summary>Načte token z %LOCALAPPDATA%\OniBridge\token, při prvním spuštění ho vytvoří.</summary>
        public static string LoadOrCreateToken()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OniBridge");
            string file = Path.Combine(dir, "token");
            string token = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
            if (token.Length > 0)
                return token;

            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            token = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            Directory.CreateDirectory(dir);
            File.WriteAllText(file, token);
            return token;
        }
    }
}
