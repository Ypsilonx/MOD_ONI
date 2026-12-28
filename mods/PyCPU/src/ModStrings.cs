namespace PyCPU
{
    /// <summary>Texty budovy PyCPU zobrazované ve hře.</summary>
    public static class ModStrings
    {
        /// <summary>Kořen klíčů pro budovu v tabulce STRINGS hry.</summary>
        private const string Root = "STRINGS.BUILDINGS.PREFABS.PYCPU.";

        /// <summary>Název budovy; zároveň výchozí název z UserNameable, který PyCpu nahradí za cpu_&lt;id&gt;.</summary>
        public const string Name = "PyCPU";

        /// <summary>Popis vstupního portu (kolečko v overlay automatizace).</summary>
        public const string InputPort = "Vstup IN{0}";
        /// <summary>Popis výstupního portu.</summary>
        public const string OutputPort = "Výstup OUT{0}";
        /// <summary>Popis kontrolního portu RUN.</summary>
        public const string RunPort = "RUN";

        /// <summary>Řádek stavu v detailu budovy: {0} název skriptu, {1} stav.</summary>
        public const string StateLine = "Skript {0}: {1}";
        /// <summary>Stav: běží.</summary>
        public const string StateRunning = "běží";
        /// <summary>Stav: spí po io.sleep, {0} zbývající ticky.</summary>
        public const string StateSleeping = "čeká (io.sleep, ještě {0} ticků)";
        /// <summary>Stav: RUN je červený.</summary>
        public const string StateStopped = "zastaven (RUN červený)";
        /// <summary>Stav: pauza z editoru.</summary>
        public const string StatePaused = "pozastaven v editoru, výstupy drží";
        /// <summary>Stav: Stop z editoru.</summary>
        public const string StateHalted = "zastaven v editoru (Stop)";
        /// <summary>Stav: chyba skriptu.</summary>
        public const string StateError = "CHYBA";
        /// <summary>Nadpis logu v tooltipu.</summary>
        public const string LogHeader = "Log (io.log, print):";
        /// <summary>Prázdný log.</summary>
        public const string LogEmpty = "(prázdný)";

        /// <summary>Plovoucí text po úspěšném načtení skriptu.</summary>
        public const string PopLoaded = "Skript načten";
        /// <summary>Plovoucí text při chybě skriptu.</summary>
        public const string PopError = "Chyba skriptu";

        /// <summary>Plovoucí text po uložení do knihovny.</summary>
        public const string PopSavedToLibrary = "Uloženo do knihovny";
        /// <summary>Plovoucí text, když uložení do knihovny selže (detail v Player.log).</summary>
        public const string PopLibraryFailed = "Knihovna: chyba zápisu";

        /// <summary>Plovoucí text, když nahrání z knihovny selže (detail v Player.log).</summary>
        public const string PopLibraryLoadFailed = "Knihovna: chyba čtení";

        /// <summary>Tlačítko uložení do knihovny.</summary>
        public const string ButtonLibrary = "Do knihovny";
        /// <summary>Tooltip tlačítka knihovny.</summary>
        public const string ButtonLibraryTooltip =
            "Zkopíruje skript do knihovny Klei\\OxygenNotIncluded\\pycpu_library pod názvem CPU " +
            "(stejnojmenný přepíše). Z knihovny ho pak nahraješ do CPU v jakékoli kolonii.";

        /// <summary>Plovoucí text po přejmenování skriptu spolu s CPU.</summary>
        public const string PopRenamed = "Skript přejmenován";
        /// <summary>Plovoucí text po připojení ke sdílenému skriptu, {0} počet CPU.</summary>
        public const string PopShared = "Sdílený skript (běží na {0} CPU)";
        /// <summary>Plovoucí text po nahrání skriptu z knihovny, {0} název.</summary>
        public const string PopFromLibrary = "Nahráno z knihovny: {0}";
        /// <summary>Řádek tooltipu stavu u sdíleného skriptu, {0} počet CPU.</summary>
        public const string SharedInfo = "Sdílený skript: stejný soubor používá {0} CPU (každé má vlastní běh a storage).";

        /// <summary>Klíč nadpisu panelu s knihovnou (panel čte nadpis z tabulky STRINGS).</summary>
        public const string LibraryTitleKey = "STRINGS.UI.UISIDESCREENS.PYCPU_LIBRARY.TITLE";
        /// <summary>Popis panelu knihovny.</summary>
        public const string LibraryDescription =
            "Kliknutím nahraješ skript z knihovny do tohoto CPU a CPU se podle něj přejmenuje. " +
            "Původní verze skriptu jde do pycpu\\_smazane.";
        /// <summary>Popis prázdné knihovny.</summary>
        public const string LibraryEmpty = "Knihovna je prázdná. Skript do ní uložíš tlačítkem „Do knihovny“.";
        /// <summary>Tooltip volby v knihovně, {0} název skriptu.</summary>
        public const string LibraryOptionTooltip = "Nahrát do tohoto CPU skript {0}.py z knihovny a přejmenovat CPU podle něj";

        /// <summary>Tlačítko editoru ve hře.</summary>
        public const string ButtonEditor = "Editor";
        /// <summary>Tooltip tlačítka editoru ve hře.</summary>
        public const string ButtonEditorTooltip = "Otevře skript v okně přímo ve hře.";
        /// <summary>Titulek okna editoru, {0} název skriptu, {1} <see cref="EditorUnsaved"/> nebo nic.</summary>
        public const string EditorTitle = "PyCPU – {0}.py{1}";
        /// <summary>Doplněk titulku u rozepsaného textu.</summary>
        public const string EditorUnsaved = " (neuloženo)";
        /// <summary>Spodní řádek editoru při psaní.</summary>
        public const string EditorTyping = "Píšeš do editoru, klávesy nejdou do hry. Ctrl+S = uložit, klik mimo okno = zpět do hry, Esc = zavřít.";
        /// <summary>Spodní řádek editoru, když kurzor není v kódu.</summary>
        public const string EditorIdle = "Klávesy ovládají hru. Kliknutím do kódu začneš psát, Esc = zavřít.";
        /// <summary>Tlačítko zavření editoru.</summary>
        public const string EditorClose = "Zavřít";
        /// <summary>Tlačítko uložení.</summary>
        public const string EditorSave = "Uložit (Ctrl+S)";
        /// <summary>Tlačítko zahození neuložených změn.</summary>
        public const string EditorRevert = "Vrátit změny";
        /// <summary>Tlačítko restartu v editoru.</summary>
        public const string EditorRestart = "Restart (smaže storage)";
        /// <summary>Zpráva po uložení.</summary>
        public const string EditorSaved = "Uloženo a načteno. Rozběhne ho Spustit.";
        /// <summary>Záložky pravého sloupce editoru.</summary>
        public static readonly string[] EditorTabs = { "Stav", "Knihovna", "Nápověda" };
        /// <summary>Tlačítko kroku zpět.</summary>
        public const string EditorUndo = "Zpět (Ctrl+Z)";
        /// <summary>Zpráva po obnovení textu z minula.</summary>
        public const string EditorRestored = "Obnoven rozepsaný text z minula, zatím neuložený. Vrátit změny ho zahodí.";
        /// <summary>Zpráva po vložení z knihovny, {0} název.</summary>
        public const string EditorInserted = "Vloženo z knihovny: {0}. Uložením se CPU podle něj přejmenuje, Ctrl+Z vrátí předchozí kód.";
        /// <summary>Doplněk stavu, když je kód jen ke čtení.</summary>
        public const string EditorLocked = " – kód je zamčený, pro úpravy dej Stop";
        /// <summary>Totéž, když se text v okně liší od běžícího kódu.</summary>
        public const string EditorLockedUnsaved = " – POZOR, běží uložený kód, ne text v okně. Pro úpravy dej Stop";
        /// <summary>Tlačítko vložení u zamčeného kódu.</summary>
        public const string LibraryInsertLocked = "Pro vložení dej nejdřív Stop";
        /// <summary>Nadpis uložení do knihovny.</summary>
        public const string LibrarySaveHeader = "Uložit kód z editoru pod názvem";
        /// <summary>Tlačítko uložení, když název v knihovně už je.</summary>
        public const string LibraryOverwrite = "Přepsat v knihovně";
        /// <summary>Nadpis seznamu.</summary>
        public const string LibraryListHeader = "Skripty v knihovně (kliknutím náhled)";
        /// <summary>Tlačítko vložení do editoru.</summary>
        public const string LibraryInsert = "Vložit do editoru (nahradí kód)";
        /// <summary>Zpráva po uložení, {0} název.</summary>
        public const string LibrarySaved = "Uloženo do knihovny: {0}";
        /// <summary>Zpráva při chybě, {0} důvod.</summary>
        public const string LibraryFailed = "Knihovna: {0}";
        /// <summary>Tlačítko spuštění.</summary>
        public const string EditorRun = "▶ Spustit";
        /// <summary>Tlačítko pauzy.</summary>
        public const string EditorPause = "Pauza";
        /// <summary>Tlačítko jednoho ticku.</summary>
        public const string EditorStep = "Krok";
        /// <summary>Tlačítko zastavení.</summary>
        public const string EditorStop = "■ Stop";
        /// <summary>Zpráva, když se má něco spustit při pauze hry.</summary>
        public const string EditorGamePaused = "Hra je pozastavená, provede se po jejím spuštění.";
        /// <summary>Číslo posledního ticku, {0} hodnota.</summary>
        public const string EditorTick = "io.tick = {0}";
        /// <summary>Zpráva při chybě zápisu, {0} důvod.</summary>
        public const string EditorSaveFailed = "Nejde uložit: {0}";
        /// <summary>Důvod, proč nejde uložit: CPU nemá připojený soubor.</summary>
        public const string NoFile = "soubor skriptu není dostupný";
        /// <summary>Otázka při konfliktu se souborem.</summary>
        public const string EditorConflict = "Soubor se mezitím změnil jinde (třeba ve VS Code). Kterou verzi nechat?";
        /// <summary>Konflikt: nechat text z editoru.</summary>
        public const string EditorKeepMine = "Můj text";
        /// <summary>Konflikt: převzít soubor.</summary>
        public const string EditorTakeExternal = "Verzi ze souboru";
        /// <summary>Zpráva po volbě vlastního textu.</summary>
        public const string EditorKeptMine = "Nechávám tvůj text, ulož ho přes Ctrl+S. Verze ze souboru je v pycpu\\_smazane.";
        /// <summary>Nadpisy pravého sloupce editoru.</summary>
        public const string EditorState = "Stav";
        /// <summary>Nadpis vstupů.</summary>
        public const string EditorInputs = "Vstupy (do políčka ruční hodnota, prázdné = ze hry)";
        /// <summary>Nadpis výstupů.</summary>
        public const string EditorOutputs = "Výstupy";
        /// <summary>Nadpis storage.</summary>
        public const string EditorStorage = "storage";

        /// <summary>Tlačítko otevření skriptu v editoru.</summary>
        public const string ButtonEdit = "Upravit ve VS Code";
        /// <summary>Tooltip tlačítka editoru.</summary>
        public const string ButtonEditTooltip =
            "Otevře soubor skriptu ve VS Code (bez VS Code v Poznámkovém bloku). Po uložení se skript do 1 s načte.";
        /// <summary>Tlačítko restartu.</summary>
        public const string ButtonRestart = "Restart";
        /// <summary>Tooltip tlačítka restartu.</summary>
        public const string ButtonRestartTooltip =
            "Načte skript znovu, VYMAŽE storage a zavolá start(). Obnoví i CPU zastavené chybou.";

        /// <summary>Zapíše texty do tabulky STRINGS. Musí proběhnout před registrací budovy.</summary>
        public static void Register()
        {
            Strings.Add(Root + "NAME", Name);
            Strings.Add(LibraryTitleKey, "Knihovna skriptů");
            Strings.Add(Root + "DESC", "Programovatelná jednotka řízená skriptem v Pythonu.");
            Strings.Add(Root + "EFFECT",
                "Čte 4 vstupy a nastavuje 4 výstupy (32bitová čísla na ribbon kabelech) podle Python skriptu. " +
                "Běží, dokud je RUN zelený nebo nezapojený.");
        }
    }
}
