using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using KSerialization;
using UnityEngine;

namespace PyCPU
{
    /// <summary>Stav CPU zobrazovaný ve hře.</summary>
    public enum PyCpuState
    {
        /// <summary>Skript běží (tick každých 200 ms).</summary>
        Running,
        /// <summary>Skript běží, ale přeskakuje ticky po <c>io.sleep(n)</c>.</summary>
        Sleeping,
        /// <summary>RUN je červený.</summary>
        Stopped,
        /// <summary>Pozastaveno v editoru: tick se nevolá, výstupy drží poslední hodnotu.</summary>
        Paused,
        /// <summary>Zastaveno tlačítkem Stop v editoru; výstupy jsou 0.</summary>
        Halted,
        /// <summary>Chyba skriptu nebo jeho načtení; výstupy jsou 0.</summary>
        Error,
    }

    /// <summary>
    /// Logika budovy PyCPU: 5× za sekundu předá vstupy Python skriptu a jeho výstupy pošle do sítě.
    /// Skript je soubor podle názvu budovy (<see cref="ScriptFiles"/>), kopie zdrojáku a storage jsou v savu.
    /// Typ se ukládá do savu pod jménem PyCPU.PyCpu – nepřejmenovávat.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public class PyCpu : KMonoBehaviour, ISim200ms
    {
        /// <summary>Jak často (s) kontrolovat změnu souboru skriptu.</summary>
        private const float FileCheckInterval = 1f;

        /// <summary>Událost, kterou vyvolá UserNameable.SetName (parametr: nový název).</summary>
        private const int NameChangedEvent = 1102426921;

        /// <summary>Událost dokončené dekonstrukce (Deconstructable.OnCompleteWork); při ukončení hry nepřijde.</summary>
        private const int DeconstructedEvent = -702296337;

        /// <summary>Všechna CPU ve hře (kvůli hlídání, že má každé vlastní skript).</summary>
        private static readonly HashSet<PyCpu> All = new HashSet<PyCpu>();

        /// <summary>Symboly teček PROGRAM a ERROR v animaci (převzaté z ONICPU).</summary>
        private static readonly KAnimHashedString ProgramDot = "dot_prog";
        private static readonly KAnimHashedString ErrorDot = "dot_err";

        /// <summary>Barvy teček: rozsvícená zelená, rozsvícená červená, zhasnutá (barvy jako v ONICPU).</summary>
        private static readonly Color DotGreen = new Color(0.4f, 1f, 0.4f);
        private static readonly Color DotRed = new Color(1f, 0.4f, 0.4f);
        private static readonly Color DotOff = new Color(40 / 255f, 58 / 255f, 46 / 255f);

#pragma warning disable CS0649 // Pole plní hra přes [MyCmpGet] za běhu.
        [MyCmpGet]
        private LogicPorts ports;

        [MyCmpGet]
        private KBatchedAnimController animController;

        [MyCmpGet]
        private UserNameable nameable;

        [MyCmpGet]
        private KPrefabID prefabId;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        /// <summary>Kopie zdrojáku: save funguje i bez souboru a smazaný soubor se z ní obnoví.</summary>
        [Serialize]
        private string source;

        /// <summary>Obsah <c>storage</c> skriptu jako JSON.</summary>
        [Serialize]
        private string storageJson;

        /// <summary>Už proběhl <c>start()</c>; po načtení savu se proto nevolá znovu.</summary>
        [Serialize]
        private bool started;

        /// <summary>Kolik ticků ještě přeskočit po <c>io.sleep(n)</c>.</summary>
        [Serialize]
        private int sleepLeft;

        /// <summary>Počet ticků od start() včetně přeskočených (<c>io.tick</c>).</summary>
        [Serialize]
        private int tickCount;

        /// <summary>Pauza z editoru (v savu, aby se CPU po načtení samo nerozběhlo).</summary>
        [Serialize]
        private bool paused;

        /// <summary>Stop z editoru.</summary>
        [Serialize]
        private bool halted;

        /// <summary>Při pauze provést jeden tick.</summary>
        private bool stepRequested;

        /// <summary>Ruční hodnoty vstupů z editoru; null = skutečný signál. Do savu nejdou.</summary>
        private readonly int?[] manualInputs = new int?[PyCpuConfig.PinCount];

        private readonly int[] inputs = new int[PyCpuConfig.PinCount];
        private readonly int[] outputs = new int[PyCpuConfig.PinCount];
        private IScriptInstance script;
        private ScriptFile file;
        private string hostError;
        private string reportedError;
        private float fileCheckTimer;

        /// <summary>Soubor skriptu nešel otevřít nebo přečíst; CheckFile to zkouší znovu.</summary>
        private bool retryOpen;

        /// <summary>Soubor nešel přejmenovat; CPU běží dál se starým souborem a CheckFile to zkouší znovu.</summary>
        private bool retryRename;

        private bool? wasActive;
        private bool? wasError;

        /// <summary>Běží, když je RUN zelený, nebo když není zapojený.</summary>
        public bool IsRunning =>
            !ports.IsPortConnected(PyCpuConfig.RunPortId) || ports.GetInputValue(PyCpuConfig.RunPortId) != 0;

        /// <summary>Název budovy, a tím i skriptu.</summary>
        public string ScriptName => nameable.savedName;

        /// <summary>Plná cesta k souboru skriptu, null než se soubor poprvé připojí.</summary>
        public string ScriptPath => file?.Path;

        /// <summary>Zdrojový kód, který je právě načtený (pro editor ve hře).</summary>
        public string Source => source;

        /// <summary>Chyba skriptu nebo jeho načtení, null když je vše v pořádku.</summary>
        public string Error => hostError ?? script?.Error;

        /// <summary>Posledních několik řádků z <c>io.log</c> a <c>print</c>.</summary>
        public string[] Logs => script?.Logs ?? new string[0];

        /// <summary>Hodnoty vstupů z posledního ticku (jen ke čtení).</summary>
        public int[] Inputs => inputs;

        /// <summary>Hodnota, kterou výstup právě posílá do sítě (u zastaveného nebo chybného CPU 0).</summary>
        public int GetOutput(int index) => ports.GetOutputValue(PyCpuConfig.OutputPortIds[index]);

        /// <summary>Kolik ticků ještě skript spí po <c>io.sleep(n)</c>.</summary>
        public int SleepLeft => sleepLeft;

        /// <summary>Hodnota <c>io.tick</c> posledního ticku.</summary>
        public int TickCount => tickCount;

        /// <summary>Aktuální stav pro zobrazení ve hře.</summary>
        public PyCpuState State =>
            Error != null ? PyCpuState.Error
            : !IsRunning ? PyCpuState.Stopped
            : halted ? PyCpuState.Halted
            : paused ? PyCpuState.Paused
            : sleepLeft > 0 ? PyCpuState.Sleeping
            : PyCpuState.Running;

        /// <summary>Výchozí název, připojení souboru skriptu, hlídání přejmenování a status itemy.</summary>
        protected override void OnSpawn()
        {
            base.OnSpawn();
            // Animace (převzatá z ONICPU) má dva štítky jazyka přes sebe; oba jsou „Python“, druhý stačí skrýt.
            animController.SetSymbolVisiblity("lang_1", false);
            if (string.IsNullOrEmpty(nameable.savedName) || nameable.savedName == ModStrings.Name)
                nameable.SetName("cpu_" + prefabId.InstanceID);
            // Hodnoty výstupů ukládá LogicPorts sám; skript na ně po načtení navazuje.
            for (int i = 0; i < PyCpuConfig.PinCount; i++)
                outputs[i] = ports.GetOutputValue(PyCpuConfig.OutputPortIds[i]);
            PyCpuStatusItems.Add(selectable, this);
            All.Add(this);
            CopySharedSource();
            Subscribe(DeconstructedEvent, _ => RetireFile());
            Subscribe(NameChangedEvent, _ => OnRenamed());
            OpenFile(announce: false);
        }

        /// <summary>Vyřadí CPU z evidence (rozebrání i ukončení hry).</summary>
        protected override void OnCleanUp()
        {
            All.Remove(this);
            base.OnCleanUp();
        }

        /// <summary>
        /// Přejmenování CPU přejmenuje i soubor, obsah zůstane. Název, který už má jiné CPU, dostane číslo, protože každé
        /// CPU má vlastní skript. Osiřelý soubor nového názvu (bez CPU) jde do koše.
        /// </summary>
        private void OnRenamed()
        {
            bool isRetry = retryRename;
            retryRename = false;
            string newPath = ScriptFiles.PathFor(ScriptName);
            if (file == null || string.Equals(file.Path, newPath, StringComparison.OrdinalIgnoreCase))
                return;
            if (IsUsedByOther(ScriptName))
            {
                RenameTo(ScriptName); // SetName zavolá OnRenamed znovu, už s volným názvem
                PopText(PopFXManager.Instance.sprite_Plus, string.Format(ModStrings.PopNameTaken, ScriptName));
                return;
            }
            ScriptFile oldFile = file;
            string oldPath = file.Path;
            try
            {
                if (File.Exists(newPath))
                    Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: osiřelý soubor stejného názvu {ScriptFiles.Retire(newPath)}");
                // Odpojit dřív, než se soubor přesune, jinak by ho CheckFile obnovil.
                file = null;
                if (File.Exists(oldPath))
                    File.Move(oldPath, newPath);
                else
                    new ScriptFile(newPath).Write(source ?? ScriptFiles.Template);
                Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: skript přejmenován ({oldPath} -> {newPath})");
                OpenFile(announce: false);
                PopText(PopFXManager.Instance.sprite_Plus, ModStrings.PopRenamed);
            }
            catch (Exception e)
            {
                // Nejspíš přechodný zámek (OneDrive, editor): skript v paměti běží dál.
                if (file == null)
                    file = oldFile;
                retryRename = true;
                if (!isRetry)
                    Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: skript nejde přejmenovat, zkusím to znovu: {e.Message}");
            }
        }

        /// <summary>
        /// Save z verze, kde víc CPU sdílelo jeden skript: vezme si kopii kódu ze společného souboru. Nový název
        /// a vlastní soubor pak přidělí <see cref="OpenFile"/>.
        /// </summary>
        private void CopySharedSource()
        {
            try
            {
                if (IsUsedByOther(ScriptName))
                    source = File.ReadAllText(ScriptFiles.PathFor(ScriptName));
            }
            catch (Exception e)
            {
                // Zůstane kopie kódu ze savu.
                Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: společný skript nejde přečíst: {e.Message}");
            }
        }

        /// <summary>
        /// Po rozebrání uklidí soubor skriptu (<see cref="ScriptFiles.Retire"/>).
        /// </summary>
        private void RetireFile()
        {
            retryOpen = false;
            retryRename = false;
            if (file == null)
                return;
            string path = file.Path;
            // Odpojit hned, jinak by CheckFile v dalším ticku smazaný soubor obnovil.
            file = null;
            try
            {
                Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: starý skript {ScriptFiles.Retire(path)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: starý skript nejde uklidit: {e.Message}");
            }
        }

        /// <summary>Před uložením savu převezme aktuální storage ze skriptu.</summary>
        [OnSerializing]
        private void OnSerializing()
        {
            if (script != null)
                storageJson = script.StorageJson;
        }

        /// <summary>5× za sekundu: kontrola souboru, volání skriptu a odeslání výstupů.</summary>
        /// <param name="dt">Uplynulý čas v sekundách.</param>
        public void Sim200ms(float dt)
        {
            fileCheckTimer += dt;
            if (fileCheckTimer >= FileCheckInterval)
            {
                fileCheckTimer = 0;
                CheckFile();
            }

            for (int i = 0; i < PyCpuConfig.PinCount; i++)
                inputs[i] = manualInputs[i] ?? ports.GetInputValue(PyCpuConfig.InputPortIds[i]);

            bool running = IsRunning && !halted;
            if (Error == null)
            {
                if (!running)
                    StopScript();
                else if (!paused || stepRequested)
                    RunTick();
                ReportError();
            }
            stepRequested = false;

            // Zastavené nebo chybné CPU drží výstupy na 0 (bezpečný stav).
            bool active = running && Error == null;
            for (int i = 0; i < PyCpuConfig.PinCount; i++)
                SetOutput(i, active ? outputs[i] : 0);
            UpdateVisuals(active && !paused);
        }

        /// <summary>Zavolá stop(), pokud skript běžel; další spuštění začne od start().</summary>
        private void StopScript()
        {
            if (!started || Error != null)
                return;
            started = false;
            sleepLeft = 0;
            script.Stop(inputs, outputs);
            ClearOutputs();
        }

        /// <summary>Editor: spustí CPU, po pauze naváže, po Stop začne od start().</summary>
        public void Run() => paused = halted = false;

        /// <summary>Editor: přestane volat tick(), výstupy drží.</summary>
        public void Pause() => paused = true;

        /// <summary>Editor: provede jeden tick (hned, jak hra běží) a zůstane pozastavené.</summary>
        public void Step()
        {
            halted = false;
            paused = true;
            stepRequested = true;
        }

        /// <summary>Editor: zavolá stop() a výstupy dá na 0; storage zůstane.</summary>
        public void Halt()
        {
            // Hned, ne až v dalším ticku: Spustit hned po Stop by jinak stop() i start() přeskočilo.
            StopScript();
            ReportError();
            halted = true;
            paused = false;
        }

        /// <summary>Editor: nahradí vstup ruční hodnotou.</summary>
        /// <param name="index">Číslo vstupu.</param>
        /// <param name="value">Hodnota, null = zase skutečný signál.</param>
        public void SetManualInput(int index, int? value) => manualInputs[index] = value;

        /// <summary>
        /// Jeden tick běžícího CPU: případně start(), pak tick(), pokud skript zrovna nespí.
        /// První tick po start() má io.tick = 0.
        /// </summary>
        private void RunTick()
        {
            if (!started)
            {
                started = true;
                tickCount = 0;
                script.TickCount = 0;
                script.Start(inputs, outputs);
                sleepLeft = script.SleepTicks;
            }
            else
            {
                tickCount++;
            }
            if (sleepLeft > 0)
            {
                sleepLeft--;
                return;
            }
            script.TickCount = tickCount;
            script.Tick(inputs, outputs);
            sleepLeft = script.SleepTicks;
        }

        /// <summary>
        /// Načte soubor znovu, vymaže storage a při dalším ticku zavolá start(). Slouží i k obnovení po chybě.
        /// </summary>
        public void Restart()
        {
            script = null;
            storageJson = null;
            started = false;
            sleepLeft = 0;
            ClearOutputs();
            OpenFile(announce: true);
        }

        /// <summary>
        /// Smí se kód v editoru měnit? Jen když CPU stojí (Stop nebo chyba), aby hráč neupravoval něco jiného, než co běží.
        /// </summary>
        public bool IsEditable => halted || Error != null;

        /// <summary>
        /// Přejmenuje CPU, a tím i soubor skriptu. Když název používá jiné CPU, přidá číslo, aby mělo každé vlastní skript.
        /// </summary>
        /// <param name="name">Požadovaný název.</param>
        private void RenameTo(string name)
        {
            string unique = name;
            if (IsUsedByOther(name))
                for (int n = 2; !IsFree(unique = $"{name}_{n}"); n++) { }
            if (unique == ScriptName)
                return;
            nameable.SetName(unique);
            if (DetailsScreen.Instance != null && DetailsScreen.Instance.target == gameObject)
                StartCoroutine(RefreshTitle());
        }

        /// <summary>
        /// Obnoví titulek otevřeného panelu budovy, hra to po SetName sama neudělá. Až v dalším snímku: po ručním
        /// přejmenování do něj hra ještě zapíše text, který hráč napsal.
        /// </summary>
        private System.Collections.IEnumerator RefreshTitle()
        {
            yield return null;
            if (DetailsScreen.Instance != null && DetailsScreen.Instance.target == gameObject)
                DetailsScreen.Instance.OnRefreshData(null);
        }

        /// <summary>Používá skript s tímto názvem jiné CPU?</summary>
        private bool IsUsedByOther(string name)
        {
            string path = ScriptFiles.PathFor(name);
            foreach (PyCpu cpu in All)
                if (cpu != this && string.Equals(cpu.ScriptPath, path, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>
        /// Smí se název s číslem přidělit tomuto CPU? Cizí soubor nestačí nemít v evidenci: při načítání savu může
        /// patřit CPU, které hra ještě nepřipravila.
        /// </summary>
        private bool IsFree(string name)
        {
            string path = ScriptFiles.PathFor(name);
            return string.Equals(ScriptPath, path, StringComparison.OrdinalIgnoreCase)
                || (!File.Exists(path) && !IsUsedByOther(name));
        }

        /// <summary>
        /// Uloží text z editoru ve hře do souboru a hned ho načte; funguje i při pauze hry. CPU stojící na chybě
        /// zůstane zastavené, rozběhne ho až Spustit.
        /// </summary>
        /// <param name="text">Nový zdrojový kód.</param>
        /// <param name="newName">Kód je z knihovny: přejmenovat CPU na tento název a původní skript dát do koše. Jinak null.</param>
        /// <returns>Chyba zápisu, nebo null. Chyby skriptu jsou v <see cref="Error"/>.</returns>
        public string SaveSource(string text, string newName)
        {
            if (file == null)
                return ModStrings.NoFile;
            if (Error != null)
            {
                halted = true;
                paused = false;
            }
            try
            {
                if (newName != null)
                {
                    ScriptFiles.Backup(file.Path);
                    RenameTo(newName);
                }
                file.Write(text);
            }
            catch (Exception e)
            {
                return e.Message;
            }
            LoadScript(text, announce: true);
            return null;
        }

        /// <summary>Aktuální obsah souboru skriptu, null když nejde přečíst.</summary>
        public string ReadFile()
        {
            try
            {
                return file != null && file.Exists ? File.ReadAllText(file.Path) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: soubor nejde přečíst: {e.Message}");
                return null;
            }
        }

        /// <summary>Zkopíruje soubor skriptu do koše, než ho editor přepíše.</summary>
        /// <returns>Chyba, nebo null.</returns>
        public string BackupFile()
        {
            if (file == null)
                return ModStrings.NoFile;
            try
            {
                ScriptFiles.Backup(file.Path);
                return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        /// <summary>Čitelný výpis storage pro editor.</summary>
        public string DescribeStorage() => script?.DescribeStorage() ?? "{}";

        /// <summary>Otevře soubor skriptu v editoru (VS Code se složkou skriptů kolonie).</summary>
        public void OpenInEditor()
        {
            if (file == null)
                return;
            if (!file.Exists)
                CheckFile();
            try
            {
                ScriptFiles.InstallHelp(ScriptFiles.Folder());
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} Nápovědu nejde zkopírovat: {e.Message}");
            }
            EditorLauncher.Open(file.Path, ScriptFiles.Folder());
        }

        /// <summary>Zkopíruje aktuální skript do knihovny (stejnojmenný soubor přepíše, původní jde do jejího koše).</summary>
        public void SaveToLibrary()
        {
            try
            {
                if (file != null && !file.Exists)
                    CheckFile();
                string name = ScriptFiles.SaveToLibrary(ScriptName, File.ReadAllText(file.Path));
                Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: uloženo do knihovny ({name}.py)");
                PopText(PopFXManager.Instance.sprite_Plus, ModStrings.PopSavedToLibrary);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: do knihovny nejde uložit: {e.Message}");
                PopText(PopFXManager.Instance.sprite_Negative, ModStrings.PopLibraryFailed);
            }
        }

        /// <summary>
        /// Nahraje do CPU skript z knihovny a přejmenuje CPU podle něj. Původní upravenou verzi zazálohuje do koše.
        /// </summary>
        /// <param name="name">Název skriptu v knihovně (bez .py).</param>
        public void LoadFromLibrary(string name)
        {
            if (file == null)
                return;
            try
            {
                string text = File.ReadAllText(ScriptFiles.LibraryPathFor(name));
                ScriptFiles.Backup(file.Path);
                RenameTo(name);
                file.Write(text);
                Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: načteno z knihovny ({name}.py)");
                LoadScript(text, announce: false);
                if (Error == null)
                    PopText(PopFXManager.Instance.sprite_Plus, string.Format(ModStrings.PopFromLibrary, name));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: z knihovny nejde načíst {name}.py: {e.Message}");
                PopText(PopFXManager.Instance.sprite_Negative, ModStrings.PopLibraryLoadFailed);
            }
        }

        /// <summary>
        /// Připojí soubor podle aktuálního názvu budovy: existující soubor načte, chybějící vytvoří
        /// z kopie v savu, u nové budovy ze šablony. Název obsazený jiným CPU (starší save) nejdřív očísluje.
        /// </summary>
        /// <param name="announce">Ukázat nad budovou potvrzení „skript načten“ (ne při načítání savu).</param>
        private void OpenFile(bool announce)
        {
            retryOpen = false;
            try
            {
                if (IsUsedByOther(ScriptName))
                {
                    string taken = ScriptName;
                    RenameTo(taken);
                    Debug.Log($"{PyCpuMod.LogPrefix} {taken}: název už má jiné CPU, toto dostalo vlastní skript {ScriptName}");
                }
                file = new ScriptFile(ScriptFiles.PathFor(ScriptName));
                if (file.Exists)
                {
                    LoadScript(file.Read(), announce);
                    return;
                }
                string text = string.IsNullOrEmpty(source) ? ScriptFiles.Template : source;
                file.Write(text);
                LoadScript(text, announce);
            }
            catch (Exception e)
            {
                retryOpen = true;
                FailHost($"Soubor skriptu nejde otevřít: {e.Message}");
            }
        }

        /// <summary>Jednou za sekundu: změněný soubor načte znovu, smazaný obnoví z kopie, neúspěch zkusí znovu.</summary>
        private void CheckFile()
        {
            if (retryOpen)
            {
                OpenFile(announce: false);
                return;
            }
            if (retryRename)
                OnRenamed();
            if (file == null)
                return;
            try
            {
                if (!file.Exists)
                    file.Write(source ?? ScriptFiles.Template);
                else if (file.ChangedOnDisk)
                    LoadScript(file.Read(), announce: true);
            }
            catch (IOException)
            {
                // Editor soubor právě zapisuje; zkusí se to znovu za sekundu.
            }
            catch (Exception e)
            {
                retryOpen = true;
                FailHost($"Soubor skriptu nejde přečíst: {e.Message}");
            }
        }

        /// <summary>
        /// Načte skript. Stejný zdroják už běžícího skriptu nenačítá znovu. Při změně zdrojáku nebo po chybě
        /// převezme storage a zavolá znovu start().
        /// </summary>
        /// <param name="text">Zdrojový kód.</param>
        /// <param name="announce">Ukázat nad budovou potvrzení „skript načten“, když se načte bez chyby.</param>
        private void LoadScript(string text, bool announce)
        {
            if (script != null)
            {
                // Skript zastavený chybou se uložením beze změny zkusí spustit znovu.
                if (text == source && script.Error == null)
                {
                    // Skript v paměti je v pořádku, selhal jen přístup k souboru: pokračovat bez restartu.
                    hostError = null;
                    return;
                }
                storageJson = script.StorageJson;
                started = false;
                sleepLeft = 0;
                ClearOutputs();
            }
            source = text;
            hostError = null;
            try
            {
                script = ScriptBackendLoader.Get().Load(ScriptName, text, storageJson);
                Debug.Log($"{PyCpuMod.LogPrefix} {ScriptName}: skript načten ({file?.Path})");
            }
            catch (Exception e)
            {
                script = null;
                FailHost($"Python se nepodařilo načíst: {e}");
            }
            if (announce && Error == null)
                PopText(PopFXManager.Instance.sprite_Plus, ModStrings.PopLoaded);
            ReportError();
        }

        /// <summary>Zastaví CPU s chybou hostitele (soubor, načtení Pythonu).</summary>
        private void FailHost(string message)
        {
            hostError = message;
            ReportError();
        }

        /// <summary>Novou chybu ukáže nad budovou a zapíše jednou do Player.log.</summary>
        private void ReportError()
        {
            string error = Error;
            if (error == reportedError)
                return;
            reportedError = error;
            if (error == null)
                return;
            Debug.LogWarning($"{PyCpuMod.LogPrefix} {ScriptName}: {error}");
            PopText(PopFXManager.Instance.sprite_Negative, ModStrings.PopError);
        }

        /// <summary>Krátce zobrazí plovoucí text nad budovou.</summary>
        private void PopText(Sprite icon, string text)
        {
            // Při načítání savu PopFXManager ještě nemusí existovat.
            if (PopFXManager.Instance != null)
                PopFXManager.Instance.SpawnFX(icon, text, transform);
        }

        /// <summary>Animace on/off a tečky PROGRAM (skript v pořádku) a ERROR (chyba) podle stavu.</summary>
        private void UpdateVisuals(bool active)
        {
            if (active != wasActive)
            {
                wasActive = active;
                animController.Play(active ? "on" : "off", active ? KAnim.PlayMode.Loop : KAnim.PlayMode.Once);
            }
            bool error = Error != null;
            if (error != wasError)
            {
                wasError = error;
                animController.SetSymbolTint(ProgramDot, error ? DotOff : DotGreen);
                animController.SetSymbolTint(ErrorDot, error ? DotRed : DotOff);
            }
        }

        /// <summary>Zapomene hodnoty výstupů, aby je nový běh skriptu nezdědil po předchozím.</summary>
        private void ClearOutputs() => Array.Clear(outputs, 0, outputs.Length);

        /// <summary>Nastaví výstup; signál do sítě posílá jen při změně hodnoty.</summary>
        private void SetOutput(int index, int value)
        {
            HashedString port = PyCpuConfig.OutputPortIds[index];
            if (ports.GetOutputValue(port) != value)
                ports.SendSignal(port, value);
        }
    }
}
