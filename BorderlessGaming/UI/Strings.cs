using System;
using System.Collections.Generic;
using System.Windows.Markup;
using BorderlessGaming.Logic.Models;

namespace BorderlessGaming.UI
{
    /// <summary>
    ///     Texts of the interface in English and German. Other languages see English for now.
    /// </summary>
    public static class Strings
    {
        private static readonly Dictionary<string, (string En, string De)> Texts = new()
        {
            ["running"] = ("Running now", "Läuft gerade"),
            ["notRunning"] = ("Saved, not running", "Gespeichert, läuft nicht"),
            ["settings"] = ("Settings", "Einstellungen"),
            ["hint"] = ("Pick a preset, set your own size or drag the window into place.", "Wähle eine Vorlage, gib eine eigene Größe ein oder zieh das Fenster an seinen Platz."),
            ["monitor"] = ("Monitor", "Monitor"),
            ["monitorItem"] = ("{0}: {1} × {2}", "{0}: {1} × {2}"),
            ["presets"] = ("Presets", "Vorlagen"),
            ["full"] = ("Whole monitor", "Ganzer Monitor"),
            ["21:9 center"] = ("21:9 centered", "21:9 mittig"),
            ["16:9 center"] = ("16:9 centered", "16:9 mittig"),
            ["16:9 left"] = ("16:9 left", "16:9 links"),
            ["16:9 right"] = ("16:9 right", "16:9 rechts"),
            ["16:9 small"] = ("16:9 smaller", "16:9 kleiner"),
            ["4:3 center"] = ("4:3 centered", "4:3 mittig"),
            ["ownSize"] = ("Custom size", "Eigene Größe"),
            ["width"] = ("Width", "Breite"),
            ["height"] = ("Height", "Höhe"),
            ["horizontal"] = ("Horizontal", "Waagerecht"),
            ["vertical"] = ("Vertical", "Senkrecht"),
            ["left"] = ("Left", "Links"),
            ["center"] = ("Center", "Mittig"),
            ["right"] = ("Right", "Rechts"),
            ["top"] = ("Top", "Oben"),
            ["bottom"] = ("Bottom", "Unten"),
            ["fromLeft"] = ("From left", "Abstand links"),
            ["fromTop"] = ("From top", "Abstand oben"),
            ["auto"] = ("Apply automatically at next start", "Beim nächsten Start automatisch anwenden"),
            ["hideTaskbar"] = ("Hide the taskbar while the game runs", "Taskleiste ausblenden, solange das Spiel läuft"),
            ["more"] = ("More options", "Weitere Optionen"),
            ["topMost"] = ("Always on top", "Immer im Vordergrund"),
            ["hideCursor"] = ("Hide the mouse cursor", "Mauszeiger ausblenden"),
            ["removeMenus"] = ("Remove the menu bar", "Menüleiste entfernen"),
            ["mute"] = ("Mute in the background", "Im Hintergrund stummschalten"),
            ["delay"] = ("Wait 10 seconds after the game starts", "Nach dem Spielstart 10 Sekunden warten"),
            ["apply"] = ("Apply", "Anwenden"),
            ["save"] = ("Save", "Speichern"),
            ["restore"] = ("Restore border", "Rahmen wiederherstellen"),
            ["remove"] = ("Remove", "Entfernen"),
            ["hide"] = ("Hide from this list", "In dieser Liste ausblenden"),
            ["infoBordered"] = ("Still has its border", "Noch mit Rahmen"),
            ["infoBorderless"] = ("Borderless, {0} × {1}", "Randlos, {0} × {1}"),
            ["infoSaved"] = ("Saved, {0} × {1}", "Gespeichert, {0} × {1}"),
            ["infoKeepSize"] = ("Saved, keeps its size", "Gespeichert, Größe bleibt"),
            ["statusDirty"] = ("Changes are not applied yet.", "Änderungen noch nicht übernommen."),
            ["statusActive"] = ("Runs borderless.", "Läuft randlos."),
            ["statusActiveAuto"] = ("Runs borderless and will do so at the next start.", "Läuft randlos, beim nächsten Start passiert das automatisch."),
            ["statusWaiting"] = ("Will be applied as soon as the game starts.", "Wird angewendet, sobald das Spiel startet."),
            ["statusRestored"] = ("The border is back until the next start.", "Der Rahmen ist bis zum nächsten Start zurück."),
            ["emptyTitle"] = ("Start a game", "Starte ein Spiel"),
            ["emptyText"] = ("Set it to windowed mode. It then shows up on the left.", "Stell es auf Fenstermodus. Es erscheint dann links in der Liste."),
            ["previewHelp"] = ("Window position. Drag it or use the arrow keys.", "Fensterposition. Ziehen oder mit den Pfeiltasten verschieben."),
            ["done"] = ("Done", "Fertig"),
            ["appearance"] = ("Appearance", "Darstellung"),
            ["theme"] = ("Theme", "Design"),
            ["themeSystem"] = ("Same as Windows", "Wie Windows"),
            ["themeLight"] = ("Light", "Hell"),
            ["themeDark"] = ("Dark", "Dunkel"),
            ["language"] = ("Language", "Sprache"),
            ["startup"] = ("Start and close", "Starten und Schließen"),
            ["runOnStartup"] = ("Start with Windows", "Mit Windows starten"),
            ["startupFailed"] = ("Windows did not accept this change.", "Windows hat diese Änderung nicht angenommen."),
            ["startMinimized"] = ("Start in the notification area", "Im Infobereich starten"),
            ["closeToTray"] = ("Keep running in the notification area when closed", "Beim Schließen im Infobereich weiterlaufen"),
            ["hideTips"] = ("Do not show notifications", "Keine Benachrichtigungen anzeigen"),
            ["hotkeys"] = ("Keyboard shortcuts", "Tastenkürzel"),
            ["hotkeyBorderless"] = ("Win + F6 removes or restores the border of the active window", "Win + F6 entfernt den Rahmen des aktiven Fensters oder stellt ihn wieder her"),
            ["hotkeyMouseLock"] = ("Scroll Lock keeps the mouse inside the active window", "Rollen hält die Maus im aktiven Fenster"),
            ["hotkeyMouseHide"] = ("Win + Scroll Lock hides the mouse cursor", "Win + Rollen blendet den Mauszeiger aus"),
            ["advanced"] = ("Advanced", "Erweitert"),
            ["slowDetection"] = ("Look for new windows less often", "Seltener nach neuen Fenstern suchen"),
            ["resetHidden"] = ("Show hidden windows again", "Ausgeblendete Fenster wieder anzeigen"),
            ["openData"] = ("Open settings folder", "Einstellungsordner öffnen"),
            ["classic"] = ("Open the old interface", "Alte Oberfläche öffnen"),
            ["classicHint"] = ("For rules by window title and other special cases.", "Für Regeln nach Fenstertitel und andere Sonderfälle."),
            ["about"] = ("Version {0}. Based on Borderless Gaming by Andrew Sampson, GPL 2.0.", "Version {0}. Basiert auf Borderless Gaming von Andrew Sampson, GPL 2.0."),
            ["trayOpen"] = ("Open", "Öffnen"),
            ["trayExit"] = ("Exit", "Beenden"),
            ["trayRunning"] = ("Borderless Gaming keeps running here.", "Borderless Gaming läuft hier weiter.")
        };

        public static bool German => (Config.Instance?.AppSettings.DefaultCulture ?? "").StartsWith("de");

        public static string Get(string key)
        {
            return German ? Texts[key].De : Texts[key].En;
        }

        public static string Get(string key, params object[] values)
        {
            return string.Format(Get(key), values);
        }
    }

    /// <summary>
    ///     {ui:Text key} in XAML
    /// </summary>
    public class TextExtension : MarkupExtension
    {
        public TextExtension(string key)
        {
            Key = key;
        }

        [ConstructorArgument("key")]
        public string Key { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return Strings.Get(Key);
        }
    }
}
