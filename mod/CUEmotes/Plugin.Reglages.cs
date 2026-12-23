using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace CUEmotes
{
    // Tous les réglages du mod, au même endroit (1.4) : section, nom, valeur par défaut, limites, description anglaise,
    // ordre d'affichage. Prépare un futur menu en jeu (et sert déjà à ConfigurationManager, s'il est installé).
    //
    // Fichier : BepInEx\config\heuryus.cuemotes.cfg. Les noms de section et de réglage ne changent JAMAIS (sinon les
    // joueurs perdent leurs valeurs). Les touches de chaque emote ([Keys] <id>) sont déclarées par EmoteLibrary, une par
    // fichier JSON, avec le même ordre que la roue.
    //
    // En direct : chaque réglage est relu au moment où il sert (pas de copie au démarrage). Quand il change depuis un menu
    // (ConfigurationManager, futur menu du mod), il s'applique tout de suite ou à la prochaine occasion indiquée dans sa
    // description. Les réglages envoyés aux autres joueurs (NoAutoSit, SitRest) sont renvoyés aussitôt (EmoteNet.AnnoncerReglages).
    public partial class Plugin
    {
        public static ConfigEntry<KeyCode> ToucheRoue;     // touche à maintenir pour ouvrir la roue d'emotes
        public static ConfigEntry<bool> RejouerDerniere;   // appui court sur la touche de la roue = dernière emote (1.4, demande de vorpalvoid)
        public static ConfigEntry<float> DelaiAppui;       // s : durée d'appui avant l'ouverture de la roue quand RejouerDerniere est actif
        public static ConfigEntry<int> RoueParPage;        // nombre maximum de parts par page de la roue
        public static ConfigEntry<CacherCoop> CacherEmotesCoop; // quand les emotes à deux sont retirées de la roue (1.4, voir EmoteWheel.PreparerListe)
        public static ConfigEntry<bool> TouchesDirectes;   // false = les touches directes (J, K, L...) sont ignorées, seule la roue joue les emotes
        public static ConfigEntry<KeyCode> ToucheAccepter; // touche de secours pour accepter une offre d'emote à deux
        public static ConfigEntry<bool> ReposAssis;        // true = une fois assis, la récupération d'endurance est doublée (hôte en coop)
        public static ConfigEntry<bool> SansAssiseAuto;    // true = le personnage ne s'assoit plus tout seul après 12 s d'immobilité
        public static ConfigEntry<bool> MessagesEffets;    // false = pas de message à l'écran pour l'effet d'une emote (séchage, repos assis) (1.4, demande de vorpalvoid)
        public static ConfigEntry<bool> ModeBoucle;        // true = en solo, les emotes passent par les messages réseau (test sans second joueur)
        public static ConfigEntry<bool> JournalDetaille;   // true = les messages de chaque action (roue, emotes, réseau...) vont au journal en Info (1.4)
        public static ConfigEntry<bool> JournalMembres;    // true = réécrit le tableau des membres (debug de l'étape 2)
        public static ConfigEntry<bool> JournalAngles;     // true = écrit les angles des bras à chaque image pendant la première demi-seconde d'une emote
        public static ConfigEntry<bool> JournalRoue;       // true = relevé unique de la roue d'inventaire du jeu (préparation de la roue d'emotes)
        public static ConfigEntry<string> DossierExportMains; // dossier où écrire les images de comparaison des sprites retouchés (vide = désactivé)
        public static ConfigEntry<bool> TestMannequin;     // true = seul : les emotes se jouent sur le personnage non-joueur le plus proche
        public static ConfigEntry<bool> TestCaresse;       // true = test seul du geste à deux : la main vise le curseur
        public static ConfigEntry<bool> TestAuto;          // true = joue toutes les emotes à la suite 5 s après l'apparition du joueur (vérification par le journal)
        public static ConfigEntry<bool> RechargementAChaud;    // true = la touche ReloadKey relit les JSON des emotes sans relancer le jeu
        public static ConfigEntry<KeyCode> ToucheRechargement; // touche du rechargement à chaud (F5 par défaut)

        // Ordre d'affichage : dans une section, le plus grand en premier. « avance » = réglage de développement (caché par
        // défaut dans ConfigurationManager, sous « Advanced settings »).
        internal static ConfigDescription Desc(string texte, int ordre, AcceptableValueBase limites = null, bool avance = false)
        {
            if (avance) texte = "(Developer) " + texte;   // réglage de développement : dit dans sa description
            return new ConfigDescription(texte, limites, new ConfigurationManagerAttributes { Order = ordre, IsAdvanced = avance ? true : (bool?)null });
        }

        private void DeclarerReglages()
        {
            // ---- [Wheel] ----
            ToucheRoue = Config.Bind("Wheel", "Key", KeyCode.Y, Desc(
                "Key to hold to open the emote wheel; point at a slice with the mouse and release to play. Esc or release in the center = cancel. None = wheel disabled. With QuickReplay, a short press replays your last emote instead.", 100));
            RejouerDerniere = Config.Bind("Wheel", "QuickReplay", false, Desc(
                "true = a short press of the wheel key replays your last emote (pressing again while it plays stops it); hold the key to open the wheel. false (default) = the wheel opens as soon as the key is pressed. Before any emote has been played, the wheel always opens at once.", 90));
            DelaiAppui = Config.Bind("Wheel", "HoldTime", 0.5f, Desc(
                "With QuickReplay: how long, in seconds, to hold the wheel key before the wheel opens. A shorter press replays the last emote.", 80,
                new AcceptableValueRange<float>(0.15f, 1.5f)));
            RoueParPage = Config.Bind("Wheel", "SlicesPerPage", 12, Desc(
                "Maximum number of emotes per wheel page (beyond that: pages, switched with the mouse wheel). Applies the next time the wheel opens.", 70,
                new AcceptableValueRange<int>(4, 12)));
            CacherEmotesCoop = Config.Bind("Wheel", "HideCoopEmotes", CacherCoop.WhenNoPartner, Desc(
                "When to hide the two-player emotes (Hug, Head pat, High five...) from the wheel. Never = always shown. WithoutTogether = hidden only when the co-op mod Casualties: Together is not installed. WhenNoPartner (default) = hidden unless another player with CU Emotes is in your game; they appear a few seconds after a friend joins. Applies the next time the wheel opens.", 60));

            // ---- [Keys] (les touches de chaque emote suivent, déclarées par EmoteLibrary) ----
            TouchesDirectes = Config.Bind("Keys", "DirectKeys", true, Desc(
                "true = the direct emote keys (below) work. false = only the wheel plays emotes.", 10000));

            // ---- [Duo] ----
            ToucheAccepter = Config.Bind("Duo", "AcceptKey", KeyCode.U, Desc(
                "Fallback key to accept another player's two-player emote offer (the one under the cursor, otherwise the nearest player's). Right-clicking the icon does the same. None = disabled.", 100));

            // ---- [Gameplay] ----
            ReposAssis = Config.Bind("Gameplay", "SitRest", true, Desc(
                "true (default) = once your character is sitting, stamina recovers twice as fast; false = turned off. Nothing else changes (no energy, no mood). In co-op, only the host's setting counts and the host applies it to every player. Applies the next time a character sits down.", 100));
            SansAssiseAuto = Config.Bind("Gameplay", "NoAutoSit", false, Desc(
                "true = your character no longer sits down by itself after 12 s without moving (the \"Sit down\" emote still works). Purely visual. In co-op, players who have CU Emotes 1.1.0 or later also see you stay standing.", 90));
            MessagesEffets = Config.Bind("Gameplay", "EffectMessages", true, Desc(
                "true (default) = shows a short message at the bottom of the screen when an emote has a game effect (Shake off: 'You feel drier'..., Sit: 'At rest: stamina recovers faster'). false = these messages are hidden; the effects still apply. Messages that explain why an emote was refused, and two-player messages, are always shown.", 80));

            // ---- [Network] ----
            ModeBoucle = Config.Bind("Network", "LoopbackMode", false, Desc(
                "true = in solo, a key sends the network message and the emote is only played when it is received (network test without a second player). No effect in a coop session.", 100, avance: true));

            // ---- [Debug] ----
            JournalDetaille = Config.Bind("Debug", "VerboseLog", false, Desc(
                "true = writes a log line for every action (wheel opened or closed, emote started or ended, sit rest, shake off, offers, network messages...). Useful to report a bug. false (default) = these lines are hidden; loading messages, warnings and errors are always written.", 100));
            JournalAngles = Config.Bind("Debug", "LogAngles", false, Desc(
                "true = during the first half-second of each emote, writes the angles of the six arm segments every frame (set by the game → displayed); also, while the local player stands without an emote, writes the leg pose (angles, joints, lowest point) every 0.5 s. Verbose: turn off after testing.", 90, avance: true));
            JournalMembres = Config.Bind("Debug", "LogLimbs", false, Desc(
                "true = writes the limb table of each character to the log (useful for development). Applies to the characters that appear afterwards.", 80, avance: true));
            JournalRoue = Config.Bind("Debug", "LogInventoryWheel", false, Desc(
                "true = the first time the game's inventory wheel opens, writes the list of its elements to the log (useful for development).", 70, avance: true));
            DossierExportMains = Config.Bind("Debug", "HandExportFolder", "", Desc(
                "Folder where an enlarged image (original | copy) of each sprite modified by an emote is written. Empty = disabled.", 60, avance: true));
            TestMannequin = Config.Bind("Debug", "TestDummy", false, Desc(
                "true = when no other player has the mod, the selected emote plays on the nearest non-player character (for example one placed with the game console command \"spawncharacter 1 cursor\") instead of the player; a two-player emote is done BY the player ON that character. Used to test the other characters without playing them.", 50, avance: true));
            TestCaresse = Config.Bind("Debug", "TestPatAtCursor", false, Desc(
                "true = outside a coop session, selecting a two-player emote plays it immediately on your own character with the hand aiming at the cursor (to tune the gesture without a second player).", 40, avance: true));
            TestAuto = Config.Bind("Debug", "AutoTest", false, Desc(
                "true = 5 s after the character spawns, plays every emote in a row without any key press (to check an installation by reading the log). Applies the next time the character spawns.", 30, avance: true));
            RechargementAChaud = Config.Bind("Debug", "HotReload", false, Desc(
                "true = the ReloadKey reloads every emote JSON file without restarting the game (to tune emotes). Only on your PC: the other players keep their own files.", 20, avance: true));
            ToucheRechargement = Config.Bind("Debug", "ReloadKey", KeyCode.F5, Desc(
                "Key that reloads the emote JSON files when HotReload = true. None = disabled.", 10, avance: true));

            // Réglages annoncés aux autres joueurs dans « hello » : renvoyés dès qu'ils changent.
            SansAssiseAuto.SettingChanged += (_, __) => EmoteNet.AnnoncerReglages("NoAutoSit");
            ReposAssis.SettingChanged += (_, __) => EmoteNet.AnnoncerReglages("SitRest");
        }

        // Sans menu, on change un réglage en éditant le .cfg. BepInEx ne le lit qu'au lancement : on surveille donc le
        // fichier et on le relit dès qu'il est enregistré (0,5 s après la dernière écriture, sur le fil principal du jeu).
        // Relire ne réécrit pas le fichier : pas de boucle. Une valeur invalide garde la valeur par défaut (règle de BepInEx).
        private FileSystemWatcher _surveillance;
        private static volatile bool _fichierModifie;
        private float _relireA = -1f;
        private bool _surveillanceEssayee;

        private void SurveillerFichier()
        {
            try
            {
                string chemin = Config.ConfigFilePath;
                _surveillance = new FileSystemWatcher(Path.GetDirectoryName(chemin), Path.GetFileName(chemin))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                };
                FileSystemEventHandler signal = (_, __) => _fichierModifie = true;
                _surveillance.Changed += signal;
                _surveillance.Created += signal;
                _surveillance.Renamed += (_, __) => _fichierModifie = true;
                _surveillance.EnableRaisingEvents = true;
            }
            catch (Exception ex) { Logger.LogWarning($"Settings: the config file is not watched, changes made in it apply at the next start ({ex.Message})"); }
        }

        // Le mod lui-même vient de changer une valeur (menu du jeu) : BepInEx réécrit le .cfg, inutile de le relire.
        private static float _ignorerJusqua = -1f;
        internal static void IgnorerRelecture() { _ignorerJusqua = Time.unscaledTime + 1f; }

        private void RelireFichierSiModifie()
        {
            // Surveillance lancée à la première image, après le chargement (les déclarations de Awake écrivent le fichier).
            if (_surveillance == null && !_surveillanceEssayee) { _surveillanceEssayee = true; SurveillerFichier(); }
            if (_fichierModifie)
            {
                _fichierModifie = false;
                _relireA = Time.unscaledTime + 0.5f;   // l'éditeur peut écrire en plusieurs fois
            }
            if (_relireA < 0f || Time.unscaledTime < _relireA) return;
            _relireA = -1f;
            if (Time.unscaledTime < _ignorerJusqua + 0.5f) return;   // écriture faite par le mod (menu), pas par le joueur
            try
            {
                Config.Reload();   // chaque valeur changée déclenche SettingChanged
                Logger.LogInfo("Settings: config file saved during the game, settings reloaded");
            }
            catch (Exception ex) { Logger.LogWarning($"Settings: could not reload the config file ({ex.Message})"); }
        }

        private void OnDestroy()
        {
            if (_surveillance != null) { _surveillance.EnableRaisingEvents = false; _surveillance.Dispose(); }
        }
    }

    // Lu par ConfigurationManager (BepInEx) par son nom et ses champs, sans dépendance : ordre d'affichage et réglages
    // « avancés ». Les champs non remplis (null) gardent le comportement par défaut.
#pragma warning disable 0649
    internal sealed class ConfigurationManagerAttributes
    {
        public int? Order;
        public bool? IsAdvanced;
    }
#pragma warning restore 0649
}
