// Interface languages: strings, saved choice (%APPDATA%\LogiLight\ui.ini) and vector flags.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LogiLight
{
    static partial class L
    {
        public static readonly string[] Codes = { "fr", "en", "es", "de", "it", "pt" };
        public static readonly string[] Names = { "Français", "English", "Español", "Deutsch", "Italiano", "Português" };
        public static int Lang = 1;
        static readonly string File_ = Path.Combine(Settings.Dir, "ui.ini");

        public static string Code { get { return Codes[Lang]; } }

        static readonly Dictionary<string, string> prefs = new Dictionary<string, string>();

        /// <summary>Reads ui.ini (language and small UI flags); the language falls back to Windows' display language.</summary>
        public static void Load()
        {
            try
            {
                if (File.Exists(File_))
                    foreach (var line in File.ReadAllLines(File_))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0) prefs[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
            }
            catch (Exception) { }
            string code = Pref("lang") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            int i = Array.IndexOf(Codes, code);
            Lang = i >= 0 ? i : 1;
        }

        public static void Set(int index) { Lang = index; SetPref("lang", Codes[index]); }

        public static string Pref(string key) { string v; return prefs.TryGetValue(key, out v) ? v : null; }

        public static void SetPref(string key, string value)
        {
            prefs[key] = value;
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                var sb = new System.Text.StringBuilder();
                foreach (var kv in prefs) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                File.WriteAllText(File_, sb.ToString());
            }
            catch (Exception) { }
        }

        public static string T(string key)
        {
            string[] v;
            return S_.TryGetValue(key, out v) ? v[Lang] : key;
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }
        public static bool Has(string key) { return S_.ContainsKey(key); }

        //                                         Français                 English                  Español                  Deutsch                  Italiano                 Português
        static readonly Dictionary<string, string[]> S_ = new Dictionary<string, string[]>
        {
            { "tagline",        new[] { "Éclairage Logitech G, sans G HUB", "Logitech G lighting, without G HUB", "Iluminación Logitech G, sin G HUB", "Logitech-G-Beleuchtung, ohne G HUB", "Illuminazione Logitech G, senza G HUB", "Iluminação Logitech G, sem G HUB" } },
            { "refresh",        new[] { "Actualiser", "Refresh", "Actualizar", "Aktualisieren", "Aggiorna", "Atualizar" } },
            { "single",         new[] { "Couleur unique", "One colour", "Color único", "Einheitsfarbe", "Colore unico", "Cor única" } },
            { "language",       new[] { "Langue", "Language", "Idioma", "Sprache", "Lingua", "Idioma" } },
            { "ghub.warn",      new[] { "G HUB est lancé : il peut réécrire l'éclairage par-dessus LogiLight.", "G HUB is running: it may overwrite the lighting set by LogiLight.", "G HUB está abierto: puede sobrescribir la iluminación de LogiLight.", "G HUB läuft: Es kann die Beleuchtung von LogiLight überschreiben.", "G HUB è in esecuzione: può sovrascrivere l'illuminazione di LogiLight.", "O G HUB está aberto: pode substituir a iluminação do LogiLight." } },
            { "ghub.quit",      new[] { "Quitter G HUB", "Quit G HUB", "Cerrar G HUB", "G HUB beenden", "Chiudi G HUB", "Fechar G HUB" } },
            { "ghub.killed",    new[] { "G HUB fermé ({0} processus{1}). Désactive son lancement automatique pour t'en passer.", "G HUB closed ({0} processes{1}). Disable its autostart to do without it.", "G HUB cerrado ({0} procesos{1}). Desactiva su inicio automático para prescindir de él.", "G HUB beendet ({0} Prozesse{1}). Deaktiviere den Autostart, um darauf zu verzichten.", "G HUB chiuso ({0} processi{1}). Disattiva l'avvio automatico per farne a meno.", "G HUB fechado ({0} processos{1}). Desative o arranque automático para dispensá-lo." } },
            { "ghub.protected", new[] { ", {0} protégés", ", {0} protected", ", {0} protegidos", ", {0} geschützt", ", {0} protetti", ", {0} protegidos" } },
            { "sec.presets",    new[] { "PRÉRÉGLAGES", "PRESETS", "PREAJUSTES", "VOREINSTELLUNGEN", "PRESET", "PREDEFINIÇÕES" } },
            { "sec.devices",    new[] { "APPAREILS", "DEVICES", "DISPOSITIVOS", "GERÄTE", "DISPOSITIVI", "DISPOSITIVOS" } },
            { "startup",        new[] { "Lancer avec Windows", "Start with Windows", "Iniciar con Windows", "Mit Windows starten", "Avvia con Windows", "Iniciar com o Windows" } },
            { "startup.on",     new[] { "LogiLight démarrera dans la zone de notification et appliquera ton éclairage à chaque ouverture de session.", "LogiLight will start in the notification area and apply your lighting every time you sign in.", "LogiLight se iniciará en el área de notificación y aplicará tu iluminación cada vez que inicies sesión.", "LogiLight startet im Infobereich und wendet deine Beleuchtung bei jeder Anmeldung an.", "LogiLight si avvierà nell'area di notifica e applicherà la tua illuminazione a ogni accesso.", "O LogiLight vai iniciar na área de notificação e aplicar a tua iluminação sempre que iniciares sessão." } },
            { "startup.off",    new[] { "Démarrage automatique désactivé.", "Autostart disabled.", "Inicio automático desactivado.", "Autostart deaktiviert.", "Avvio automatico disattivato.", "Arranque automático desativado." } },
            { "startup.err",    new[] { "Impossible de modifier le démarrage : {0}", "Could not change startup: {0}", "No se pudo cambiar el inicio: {0}", "Autostart konnte nicht geändert werden: {0}", "Impossibile modificare l'avvio: {0}", "Não foi possível alterar o arranque: {0}" } },

            { "p.saveFirst",    new[] { "Enregistrer mes lumières", "Save my lighting", "Guardar mi iluminación", "Beleuchtung speichern", "Salva la mia illuminazione", "Guardar a minha iluminação" } },
            { "p.save",         new[] { "Enregistrer", "Save", "Guardar", "Speichern", "Salva", "Guardar" } },
            { "p.ideas",        new[] { "Inspiration", "Inspiration", "Inspiración", "Inspiration", "Ispirazione", "Inspiração" } },
            { "p.hint",         new[] { "Règle tes lumières, puis enregistre-les sous le nom de ton choix.", "Set up your lights, then save them under any name you like.", "Ajusta tus luces y guárdalas con el nombre que quieras.", "Stelle deine Beleuchtung ein und speichere sie unter einem Namen deiner Wahl.", "Regola le luci, poi salvale con il nome che preferisci.", "Ajusta as luzes e guarda-as com o nome que quiseres." } },
            { "p.apply",        new[] { "Appliquer", "Apply", "Aplicar", "Anwenden", "Applica", "Aplicar" } },
            { "p.replace",      new[] { "Remplacer par la config actuelle", "Replace with current setup", "Sustituir por la configuración actual", "Durch aktuelle Einstellung ersetzen", "Sostituisci con la configurazione attuale", "Substituir pela configuração atual" } },
            { "p.rename",       new[] { "Renommer…", "Rename…", "Renombrar…", "Umbenennen…", "Rinomina…", "Mudar o nome…" } },
            { "p.delete",       new[] { "Supprimer", "Delete", "Eliminar", "Löschen", "Elimina", "Eliminar" } },
            { "p.deleted",      new[] { "Préréglage « {0} » supprimé.", "Preset “{0}” deleted.", "Preajuste «{0}» eliminado.", "Voreinstellung „{0}“ gelöscht.", "Preset «{0}» eliminato.", "Predefinição «{0}» eliminada." } },
            { "p.new",          new[] { "Nouveau préréglage", "New preset", "Nuevo preajuste", "Neue Voreinstellung", "Nuovo preset", "Nova predefinição" } },
            { "p.default",      new[] { "Ma config {0}", "My setup {0}", "Mi configuración {0}", "Meine Einstellung {0}", "La mia configurazione {0}", "A minha configuração {0}" } },
            { "p.updated",      new[] { "Préréglage « {0} » mis à jour.", "Preset “{0}” updated.", "Preajuste «{0}» actualizado.", "Voreinstellung „{0}“ aktualisiert.", "Preset «{0}» aggiornato.", "Predefinição «{0}» atualizada." } },
            { "p.saved",        new[] { "Préréglage « {0} » enregistré.", "Preset “{0}” saved.", "Preajuste «{0}» guardado.", "Voreinstellung „{0}“ gespeichert.", "Preset «{0}» salvato.", "Predefinição «{0}» guardada." } },
            { "p.renameTitle",  new[] { "Renommer le préréglage", "Rename preset", "Renombrar preajuste", "Voreinstellung umbenennen", "Rinomina preset", "Mudar o nome da predefinição" } },
            { "p.exists",       new[] { "Un préréglage porte déjà ce nom.", "A preset with that name already exists.", "Ya existe un preajuste con ese nombre.", "Eine Voreinstellung mit diesem Namen existiert bereits.", "Esiste già un preset con questo nome.", "Já existe uma predefinição com esse nome." } },
            { "p.saveErr",      new[] { "Impossible d'enregistrer les préréglages : {0}", "Could not save presets: {0}", "No se pudieron guardar los preajustes: {0}", "Voreinstellungen konnten nicht gespeichert werden: {0}", "Impossibile salvare i preset: {0}", "Não foi possível guardar as predefinições: {0}" } },
            { "p.none",         new[] { "« {0} » ne contient aucun des appareils branchés.", "“{0}” has none of the connected devices.", "«{0}» no incluye ninguno de los dispositivos conectados.", "„{0}“ enthält keines der angeschlossenen Geräte.", "«{0}» non contiene nessuno dei dispositivi collegati.", "«{0}» não inclui nenhum dos dispositivos ligados." } },
            { "p.applied",      new[] { "« {0} » appliqué.", "“{0}” applied.", "«{0}» aplicado.", "„{0}“ angewendet.", "«{0}» applicato.", "«{0}» aplicado." } },
            { "p.name",         new[] { "Nom du préréglage", "Preset name", "Nombre del preajuste", "Name der Voreinstellung", "Nome del preset", "Nome da predefinição" } },
            { "cancel",         new[] { "Annuler", "Cancel", "Cancelar", "Abbrechen", "Annulla", "Cancelar" } },
            { "customColor",    new[] { "Couleur personnalisée…", "Custom colour…", "Color personalizado…", "Eigene Farbe…", "Colore personalizzato…", "Cor personalizada…" } },

            { "pr.rainbow",     new[] { "Arc-en-ciel", "Rainbow", "Arcoíris", "Regenbogen", "Arcobaleno", "Arco-íris" } },
            { "pr.breathe",     new[] { "Respiration", "Breathing", "Respiración", "Atmen", "Respiro", "Respiração" } },
            { "pr.sunset",      new[] { "Coucher de soleil", "Sunset", "Atardecer", "Sonnenuntergang", "Tramonto", "Pôr do sol" } },
            { "pr.aurora",      new[] { "Aurore", "Aurora", "Aurora", "Polarlicht", "Aurora", "Aurora" } },
            { "pr.neon",        new[] { "Néon", "Neon", "Neón", "Neon", "Neon", "Néon" } },
            { "pr.white",       new[] { "Blanc", "White", "Blanco", "Weiß", "Bianco", "Branco" } },
            { "pr.off",         new[] { "Éteint", "Off", "Apagado", "Aus", "Spento", "Desligado" } },

            { "scan",           new[] { "Recherche des appareils Logitech…", "Looking for Logitech devices…", "Buscando dispositivos Logitech…", "Suche nach Logitech-Geräten…", "Ricerca dei dispositivi Logitech…", "A procurar dispositivos Logitech…" } },
            { "scan.short",     new[] { "Recherche…", "Searching…", "Buscando…", "Suche…", "Ricerca…", "A procurar…" } },
            { "scan.err",       new[] { "Erreur de détection : {0}", "Detection error: {0}", "Error de detección: {0}", "Erkennungsfehler: {0}", "Errore di rilevamento: {0}", "Erro de deteção: {0}" } },
            { "also",           new[] { "Aussi détecté, sans éclairage réglable :", "Also found, no adjustable lighting:", "También detectado, sin iluminación ajustable:", "Ebenfalls erkannt, ohne einstellbare Beleuchtung:", "Rilevato anche, senza illuminazione regolabile:", "Também detetado, sem iluminação ajustável:" } },
            { "empty.title",    new[] { "Aucun appareil à éclairage réglable", "No device with adjustable lighting", "Ningún dispositivo con iluminación ajustable", "Kein Gerät mit einstellbarer Beleuchtung", "Nessun dispositivo con illuminazione regolabile", "Nenhum dispositivo com iluminação ajustável" } },
            { "empty.text",     new[] { "Branche une souris ou un clavier Logitech G, puis clique sur Actualiser.", "Plug in a Logitech G mouse or keyboard, then click Refresh.", "Conecta un ratón o teclado Logitech G y pulsa Actualizar.", "Schließe eine Logitech-G-Maus oder -Tastatur an und klicke auf Aktualisieren.", "Collega un mouse o una tastiera Logitech G, poi fai clic su Aggiorna.", "Liga um rato ou teclado Logitech G e clica em Atualizar." } },
            { "zones",          new[] { "{0} zones", "{0} zones", "{0} zonas", "{0} Zonen", "{0} zone", "{0} zonas" } },
            { "zone1",          new[] { "1 zone", "1 zone", "1 zona", "1 Zone", "1 zona", "1 zona" } },
            { "perZone",        new[] { "Couleur par zone", "Colour per zone", "Color por zona", "Farbe pro Zone", "Colore per zona", "Cor por zona" } },
            { "speed",          new[] { "Vitesse", "Speed", "Velocidad", "Tempo", "Velocità", "Velocidade" } },
            { "brightness",     new[] { "Luminosité", "Brightness", "Brillo", "Helligkeit", "Luminosità", "Brilho" } },
            { "zones15",        new[] { "Zones 1 → 5", "Zones 1 → 5", "Zonas 1 → 5", "Zonen 1 → 5", "Zone 1 → 5", "Zonas 1 → 5" } },
            { "gradient",       new[] { "Dégradé 1 → 5", "Gradient 1 → 5", "Degradado 1 → 5", "Verlauf 1 → 5", "Sfumatura 1 → 5", "Gradiente 1 → 5" } },
            { "copyZone1",      new[] { "Copier la zone 1 partout", "Copy zone 1 everywhere", "Copiar la zona 1 a todas", "Zone 1 überall übernehmen", "Copia la zona 1 ovunque", "Copiar a zona 1 para todas" } },
            { "applyFail",      new[] { "Échec sur {0}. Clique sur Actualiser.", "Failed on {0}. Click Refresh.", "Error en {0}. Pulsa Actualizar.", "Fehler bei {0}. Klicke auf Aktualisieren.", "Errore su {0}. Fai clic su Aggiorna.", "Falha em {0}. Clica em Atualizar." } },
            { "saveErr",        new[] { "Sauvegarde impossible : {0}", "Could not save: {0}", "No se pudo guardar: {0}", "Speichern fehlgeschlagen: {0}", "Impossibile salvare: {0}", "Não foi possível guardar: {0}" } },
            { "status.devices", new[] { "{0} appareil(s) à éclairage réglable", "{0} device(s) with adjustable lighting", "{0} dispositivo(s) con iluminación ajustable", "{0} Gerät(e) mit einstellbarer Beleuchtung", "{0} dispositivo/i con illuminazione regolabile", "{0} dispositivo(s) com iluminação ajustável" } },
            { "cat.installed",  new[] { "catalogue G HUB installé ({0} identifiants)", "installed G HUB catalogue ({0} ids)", "catálogo de G HUB instalado ({0} ids)", "installierter G-HUB-Katalog ({0} IDs)", "catalogo G HUB installato ({0} id)", "catálogo do G HUB instalado ({0} ids)" } },
            { "cat.embedded",   new[] { "catalogue G HUB intégré ({0} identifiants)", "built-in G HUB catalogue ({0} ids)", "catálogo de G HUB integrado ({0} ids)", "integrierter G-HUB-Katalog ({0} IDs)", "catalogo G HUB integrato ({0} id)", "catálogo do G HUB integrado ({0} ids)" } },

            { "fx.off",         new[] { "Éteint", "Off", "Apagado", "Aus", "Spento", "Desligado" } },
            { "fx.static",      new[] { "Couleur fixe", "Static colour", "Color fijo", "Statische Farbe", "Colore fisso", "Cor fixa" } },
            { "fx.breathe",     new[] { "Respiration", "Breathing", "Respiración", "Atmen", "Respiro", "Respiração" } },
            { "fx.cycle",       new[] { "Cycle de couleurs", "Colour cycle", "Ciclo de colores", "Farbwechsel", "Ciclo di colori", "Ciclo de cores" } },
            { "fx.wave",        new[] { "Vague", "Wave", "Onda", "Welle", "Onda", "Onda" } },
            { "fx.pulse",       new[] { "Pulsation", "Pulse", "Pulso", "Puls", "Pulsazione", "Pulsação" } },
            { "fx.other",       new[] { "Effet 0x{0}", "Effect 0x{0}", "Efecto 0x{0}", "Effekt 0x{0}", "Effetto 0x{0}", "Efeito 0x{0}" } },
            { "dir.lr",         new[] { "Gauche → droite", "Left → right", "Izquierda → derecha", "Links → rechts", "Sinistra → destra", "Esquerda → direita" } },
            { "dir.rl",         new[] { "Droite → gauche", "Right → left", "Derecha → izquierda", "Rechts → links", "Destra → sinistra", "Direita → esquerda" } },
            { "dir.out",        new[] { "Centre → bords", "Centre → edges", "Centro → bordes", "Mitte → Ränder", "Centro → bordi", "Centro → bordas" } },
            { "dir.in",         new[] { "Bords → centre", "Edges → centre", "Bordes → centro", "Ränder → Mitte", "Bordi → centro", "Bordas → centro" } },

            { "z.keyboard",     new[] { "Clavier entier", "Whole keyboard", "Teclado entero", "Ganze Tastatur", "Tastiera intera", "Teclado inteiro" } },
            { "z.n",            new[] { "Zone {0}", "Zone {0}", "Zona {0}", "Zone {0}", "Zona {0}", "Zona {0}" } },
            { "z.dpi",          new[] { "Bande DPI", "DPI strip", "Franja DPI", "DPI-Leiste", "Striscia DPI", "Faixa DPI" } },
            { "z.primary",      new[] { "Principale", "Primary", "Principal", "Haupt", "Principale", "Principal" } },
            { "z.logo",         new[] { "Logo", "Logo", "Logo", "Logo", "Logo", "Logótipo" } },
            { "z.left",         new[] { "Côté gauche", "Left side", "Lado izquierdo", "Linke Seite", "Lato sinistro", "Lado esquerdo" } },
            { "z.right",        new[] { "Côté droit", "Right side", "Lado derecho", "Rechte Seite", "Lato destro", "Lado direito" } },

            { "conn.usb",       new[] { "USB", "USB", "USB", "USB", "USB", "USB" } },
            { "conn.wireless",  new[] { "Sans fil (récepteur {0}, appareil {1})", "Wireless (receiver {0}, device {1})", "Inalámbrico (receptor {0}, dispositivo {1})", "Kabellos (Empfänger {0}, Gerät {1})", "Wireless (ricevitore {0}, dispositivo {1})", "Sem fios (recetor {0}, dispositivo {1})" } },
            { "note.none",      new[] { "pas d'éclairage", "no lighting", "sin iluminación", "keine Beleuchtung", "nessuna illuminazione", "sem iluminação" } },
            { "note.protocol",  new[] { "éclairage non pris en charge", "lighting not supported", "iluminación no compatible", "Beleuchtung nicht unterstützt", "illuminazione non supportata", "iluminação não suportada" } },

            { "t.MOUSE",        new[] { "Souris", "Mouse", "Ratón", "Maus", "Mouse", "Rato" } },
            { "t.KEYBOARD",     new[] { "Clavier", "Keyboard", "Teclado", "Tastatur", "Tastiera", "Teclado" } },
            { "t.HEADSET",      new[] { "Casque", "Headset", "Auriculares", "Headset", "Cuffie", "Auscultadores" } },
            { "t.STEERING_WHEEL", new[] { "Volant", "Wheel", "Volante", "Lenkrad", "Volante", "Volante" } },
            { "t.PEDALS",       new[] { "Pédalier", "Pedals", "Pedales", "Pedale", "Pedaliera", "Pedais" } },
            { "t.CAMERA",       new[] { "Webcam", "Webcam", "Cámara web", "Webcam", "Webcam", "Webcam" } },
            { "t.MICROPHONE",   new[] { "Micro", "Microphone", "Micrófono", "Mikrofon", "Microfono", "Microfone" } },
            { "t.SPEAKER",      new[] { "Enceinte", "Speaker", "Altavoz", "Lautsprecher", "Altoparlante", "Coluna" } },
            { "t.CHARGE_PAD",   new[] { "Tapis de charge", "Charging pad", "Base de carga", "Ladepad", "Tappetino di ricarica", "Base de carregamento" } },
            { "tray.open",      new[] { "Ouvrir LogiLight", "Open LogiLight", "Abrir LogiLight", "LogiLight öffnen", "Apri LogiLight", "Abrir o LogiLight" } },
            { "tray.quit",      new[] { "Quitter", "Quit", "Salir", "Beenden", "Esci", "Sair" } },
            { "tray.lights",    new[] { "Éclairage", "Lighting", "Iluminación", "Beleuchtung", "Illuminazione", "Iluminação" } },
            { "tray.on",        new[] { "Allumé", "On", "Encendido", "An", "Acceso", "Ligado" } },
            { "tray.off",       new[] { "Éteint", "Off", "Apagado", "Aus", "Spento", "Desligado" } },
            { "tray.mine",      new[] { "MES PRÉRÉGLAGES", "MY PRESETS", "MIS PREAJUSTES", "MEINE VOREINSTELLUNGEN", "I MIEI PRESET", "AS MINHAS PREDEFINIÇÕES" } },
            { "tray.looks",     new[] { "AMBIANCES", "LOOKS", "AMBIENTES", "STIMMUNGEN", "ATMOSFERE", "AMBIENTES" } },
            { "menu.mine",      new[] { "Mes préréglages", "My presets", "Mis preajustes", "Meine Voreinstellungen", "I miei preset", "As minhas predefinições" } },
            { "menu.looks",     new[] { "Ambiances", "Looks", "Ambientes", "Stimmungen", "Atmosfere", "Ambientes" } },
            { "tray.noPresets", new[] { "Aucun préréglage enregistré pour l'instant.", "No saved presets yet.", "Aún no hay preajustes guardados.", "Noch keine gespeicherten Voreinstellungen.", "Nessun preset salvato per ora.", "Ainda não há predefinições guardadas." } },
            { "tray.noDevices", new[] { "Aucun appareil détecté", "No device found", "Ningún dispositivo detectado", "Kein Gerät gefunden", "Nessun dispositivo rilevato", "Nenhum dispositivo detetado" } },
            { "tray.still",     new[] { "LogiLight reste dans la zone de notification. Clic droit sur l'icône pour quitter.", "LogiLight keeps running in the notification area. Right-click the icon to quit.", "LogiLight sigue en el área de notificación. Clic derecho en el icono para salir.", "LogiLight läuft im Infobereich weiter. Rechtsklick auf das Symbol zum Beenden.", "LogiLight resta nell'area di notifica. Clic destro sull'icona per uscire.", "O LogiLight continua na área de notificação. Clique direito no ícone para sair." } },
            { "tray.current",   new[] { "Réglage actuel", "Current setup", "Configuración actual", "Aktuelle Einstellung", "Configurazione attuale", "Configuração atual" } },
            { "login",           new[] { "Lancer à l'ouverture de session", "Start at login", "Iniciar al abrir sesión", "Beim Anmelden starten", "Avvia all'accesso", "Iniciar ao entrar na sessão" } },
            { "login.on",        new[] { "LogiLight démarrera à l'ouverture de session et appliquera ton éclairage.", "LogiLight will start at login and apply your lighting.", "LogiLight se iniciará al abrir sesión y aplicará tu iluminación.", "LogiLight startet bei der Anmeldung und wendet deine Beleuchtung an.", "LogiLight si avvierà all'accesso e applicherà la tua illuminazione.", "O LogiLight vai iniciar ao entrar na sessão e aplicar a tua iluminação." } },
            { "login.move",      new[] { "Déplace d'abord LogiLight dans le dossier Applications.", "Move LogiLight to the Applications folder first.", "Mueve primero LogiLight a la carpeta Aplicaciones.", "Verschiebe LogiLight zuerst in den Ordner Programme.", "Sposta prima LogiLight nella cartella Applicazioni.", "Move primeiro o LogiLight para a pasta Aplicações." } },
            { "perm.title",      new[] { "Accès aux appareils refusé", "Device access denied", "Acceso a los dispositivos denegado", "Gerätezugriff verweigert", "Accesso ai dispositivi negato", "Acesso aos dispositivos negado" } },
            { "perm.linux",      new[] { "Linux réserve les périphériques HID à root. Installe une règle udev une fois (commande copiée ci-dessous), puis débranche et rebranche tes appareils.", "Linux restricts HID devices to root. Install a udev rule once (command below), then unplug and replug your devices.", "Linux reserva los dispositivos HID a root. Instala una regla udev una vez (comando abajo) y vuelve a conectar tus dispositivos.", "Linux erlaubt HID-Geräte nur für root. Installiere einmalig eine udev-Regel (Befehl unten) und stecke deine Geräte neu ein.", "Linux riserva i dispositivi HID a root. Installa una regola udev una volta (comando qui sotto), poi ricollega i dispositivi.", "O Linux reserva os dispositivos HID ao root. Instala uma regra udev uma vez (comando abaixo) e volta a ligar os dispositivos." } },
            { "perm.mac",        new[] { "Autorise LogiLight dans Réglages Système › Confidentialité et sécurité › Surveillance de l'entrée, puis relance-le.", "Allow LogiLight in System Settings › Privacy & Security › Input Monitoring, then restart it.", "Permite LogiLight en Ajustes del Sistema › Privacidad y seguridad › Monitorización de entrada y reinícialo.", "Erlaube LogiLight unter Systemeinstellungen › Datenschutz & Sicherheit › Eingabeüberwachung und starte es neu.", "Consenti LogiLight in Impostazioni di Sistema › Privacy e sicurezza › Monitoraggio input, poi riavvialo.", "Permite o LogiLight em Definições do Sistema › Privacidade e segurança › Monitorização de entrada e reinicia-o." } },
            { "perm.copy",       new[] { "Copier la commande", "Copy command", "Copiar comando", "Befehl kopieren", "Copia comando", "Copiar comando" } },
            { "perm.copied",     new[] { "Commande copiée. Colle-la dans un terminal.", "Command copied. Paste it into a terminal.", "Comando copiado. Pégalo en una terminal.", "Befehl kopiert. Füge ihn in ein Terminal ein.", "Comando copiato. Incollalo in un terminale.", "Comando copiado. Cola-o num terminal." } },
            { "hex",             new[] { "Hex", "Hex", "Hex", "Hex", "Hex", "Hex" } },
            { "t.",             new[] { "Périphérique", "Device", "Dispositivo", "Gerät", "Dispositivo", "Dispositivo" } },
        };
    }
}
