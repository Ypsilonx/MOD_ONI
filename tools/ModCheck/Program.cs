using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace ModCheck
{
    /// <summary>
    /// Kontrola kompatibility modů s nainstalovanou verzí hry, bez spuštění hry. Spouštět po každém updatu:
    ///   dotnet run --project tools\ModCheck                     kontrola nasazených modů (vlastních i ze Steamu)
    ///   dotnet run --project tools\ModCheck -- --save-baseline  uloží aktuální verzi hry jako výchozí pro porovnání
    /// Výchozí verzi ukládat, až je ověřené, že v ní mody ve hře fungují. Kontrola pak odliší nové problémy
    /// od starých a ukáže, které patchované metody a enumy se změnily. Je to kopie DLL hry, do gitu nepatří.
    /// Chování ve hře nástroj neověří. Cizí mody bere v hlavní verzi (archived_versions přeskakuje).
    /// </summary>
    internal static class Program
    {
        /// <summary>Argumenty 1–3 (Managed, složka modů, výchozí verze) doplní csproj přes RunArguments.</summary>
        /// <returns>0 = vlastní mody bez problémů, 1 = problém ve vlastním modu, 2 = chybné argumenty.</returns>
        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            if (args.Length < 3 || args.Length > 4 || (args.Length == 4 && args[3] != "--save-baseline"))
            {
                Console.Error.WriteLine("Použití: dotnet run --project tools\\ModCheck [-- --save-baseline]");
                return 2;
            }
            string managed = args[0], mods = args[1], baselineDir = args[2];
            if (!File.Exists(Path.Combine(managed, "Assembly-CSharp.dll")) || !Directory.Exists(mods))
            {
                Console.Error.WriteLine($"Nenalezena hra ({managed}) nebo složka modů ({mods}). Nastav Directory.Build.user.props.");
                return 2;
            }
            if (args.Length == 4)
                return SaveBaseline(managed, baselineDir);

            var own = ModDlls(Path.Combine(mods, "Dev"));
            var foreign = ModDlls(Path.Combine(mods, "Steam"));
            var dirs = own.Concat(foreign).Select(Path.GetDirectoryName).Distinct().ToList();
            var current = new GameVersion(managed, dirs);
            var baseline = File.Exists(Path.Combine(baselineDir, "Assembly-CSharp.dll"))
                ? new GameVersion(baselineDir, dirs) : null;
            Console.WriteLine($"Hra: build {current.Build}, výchozí verze: {baseline?.Build ?? "není (ulož přes --save-baseline)"}");

            var known = current.CollectStrings();
            foreach (string dll in own)
                known.UnionWith(GameVersion.CollectStrings(current.Read(dll), literals: false));
            var foreignStrings = new HashSet<string>();
            foreach (string dll in foreign)
                foreignStrings.UnionWith(GameVersion.CollectStrings(current.Read(dll), literals: true));

            Console.WriteLine("\n=== Vlastní mody");
            int problems = own.Sum(dll => Check(dll, current, baseline,
                module => IdChecker.Check(module, Path.GetDirectoryName(dll), known, foreignStrings)));
            Console.WriteLine("\n=== Mody ze Steamu (starý problém u fungujícího modu bývá nepoužitý kód)");
            foreach (string dll in foreign)
                Check(dll, current, baseline, null);

            Console.WriteLine(problems == 0
                ? "\nVlastní mody: bez problémů. Zbývá ověřit ve hře."
                : $"\nVlastní mody: problémů {problems}.");
            return problems == 0 ? 0 : 1;
        }

        /// <summary>Zkontroluje jednu DLL a vypíše výsledek.</summary>
        /// <param name="checkIds">Kontrola textových ID; null = nekontrolovat (cizí mody).</param>
        /// <returns>Počet problémů v aktuální verzi hry.</returns>
        private static int Check(string dll, GameVersion current, GameVersion baseline,
            Func<ModuleDefinition, IEnumerable<string>> checkIds)
        {
            var module = current.Read(dll);
            var report = ModInspector.Inspect(module);
            if (checkIds != null)
                report.Problems.UnionWith(checkIds(module));
            var before = baseline == null ? null : ModInspector.Inspect(baseline.Read(dll));

            Console.WriteLine($"{(report.Problems.Count == 0 ? "OK  " : "!!  ")}{Path.GetFileName(dll)} (patchů: {report.PatchTargets.Count})");
            foreach (string problem in report.Problems)
                Console.WriteLine($"      {(before == null ? "" : before.Problems.Contains(problem) ? "[starý] " : "[NOVÝ] ")}{problem}");
            foreach (string patch in report.Unverifiable)
                Console.WriteLine($"      nelze ověřit (cíl se určuje za běhu): {patch}");
            if (before != null)
            {
                foreach (string name in Changed(before.PatchTargets, report.PatchTargets))
                    Console.WriteLine($"      změněný kód patchované metody, projít: {name}");
                foreach (string name in Changed(before.Enums, report.Enums))
                    Console.WriteLine($"      změněný enum, mod přebuildovat: {name}");
            }
            return report.Problems.Count;
        }

        /// <summary>Klíče, které jsou v obou verzích, ale s jinou hodnotou.</summary>
        private static IEnumerable<string> Changed(Dictionary<string, string> before, Dictionary<string, string> now) =>
            now.Where(p => before.TryGetValue(p.Key, out string old) && old != p.Value).Select(p => p.Key);

        /// <summary>DLL v kořenech modů (jen ty hra načítá jako mod). Podsložky lib\ a archived_versions ne.</summary>
        private static List<string> ModDlls(string root) =>
            Directory.Exists(root)
                ? Directory.GetDirectories(root).SelectMany(d => Directory.GetFiles(d, "*.dll")).OrderBy(f => f).ToList()
                : new List<string>();

        /// <summary>Nahradí uloženou výchozí verzi kopií DLL nainstalované hry.</summary>
        private static int SaveBaseline(string managed, string baselineDir)
        {
            Directory.CreateDirectory(baselineDir);
            foreach (string old in Directory.GetFiles(baselineDir, "*.dll"))
                File.Delete(old);
            foreach (string dll in Directory.GetFiles(managed, "*.dll"))
                File.Copy(dll, Path.Combine(baselineDir, Path.GetFileName(dll)));
            Console.WriteLine($"Uloženo: build {new GameVersion(baselineDir, new string[0]).Build} → {baselineDir}");
            return 0;
        }
    }
}
