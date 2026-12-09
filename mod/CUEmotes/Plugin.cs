using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CUEmotes
{
    // Point d'entrée du mod. BepInEx crée cet objet au démarrage du jeu (avant le menu)
    // et appelle Awake() une fois.
    [BepInPlugin(ModGUID, ModName, ModVersion)]
    [BepInDependency("net.cucorelib", BepInDependency.DependencyFlags.HardDependency)] // CUCoreLib doit être chargé avant nous
    public class Plugin : BaseUnityPlugin
    {
        public const string ModGUID = "heuryus.cuemotes";      // identifiant unique du mod (sert aussi de nom au fichier de config)
        public const string ModName = "CU Emotes";
        public const string ModVersion = "1.3.0";
        public const string CanalPrefixe = "cuemotes.";   // préfixe de tous nos futurs canaux réseau (CUCoreLib MultiplayerApi), pour ne jamais entrer en collision avec un autre mod

        // Journal du mod : chaque ligne apparaît dans BepInEx\LogOutput.log, préfixée par [Info   :CU Emotes]
        internal static new ManualLogSource Logger;
        public static Plugin Instance { get; private set; }

        // Réglages lus depuis BepInEx\config\heuryus.cuemotes.cfg (créé au premier lancement, modifiable au bloc-notes).
        // Les touches de chaque emote sont dans la section [Keys], créée par EmoteLibrary à partir des fichiers JSON.
        // Les angles, durées, décalages et images sont dans les fichiers plugins\CUEmotes\emotes\*.json.
        public static ConfigEntry<KeyCode> ToucheRoue;     // touche à maintenir pour ouvrir la roue d'emotes
        public static ConfigEntry<int> RoueParPage;        // nombre maximum de parts par page de la roue
        public static ConfigEntry<bool> TestMannequin;     // true = seul : les emotes se jouent sur le personnage non-joueur le plus proche
        public static ConfigEntry<bool> TestCaresse;       // true = test seul du geste à deux : la main vise le curseur
        public static ConfigEntry<KeyCode> ToucheAccepter; // touche de secours pour accepter une offre d'emote à deux
        public static ConfigEntry<bool> TouchesDirectes;   // false = les touches directes (J, K, L...) sont ignorées, seule la roue joue les emotes
        public static ConfigEntry<bool> JournalRoue;       // true = relevé unique de la roue d'inventaire du jeu (préparation de la roue d'emotes)
        public static ConfigEntry<bool> JournalMembres;   // true = réécrit le tableau des membres (debug de l'étape 2)
        public static ConfigEntry<bool> JournalAngles;    // true = écrit les angles des bras à chaque image pendant la première demi-seconde d'une emote
        public static ConfigEntry<bool> ModeBoucle;        // true = en solo, les emotes passent par les messages réseau (test sans second joueur)
        public static ConfigEntry<bool> TestAuto;          // true = joue toutes les emotes à la suite 5 s après l'apparition du joueur (vérification par le journal)
        public static ConfigEntry<string> DossierExportMains; // dossier où écrire les images de comparaison des sprites retouchés (vide = désactivé)
        public static ConfigEntry<bool> RechargementAChaud;    // true = la touche ReloadKey relit les JSON des emotes sans relancer le jeu
        public static ConfigEntry<KeyCode> ToucheRechargement; // touche du rechargement à chaud (F5 par défaut)
        public static ConfigEntry<bool> SansAssiseAuto;        // true = le personnage ne s'assoit plus tout seul après 12 s d'immobilité
        public static ConfigEntry<bool> ReposAssis;            // true = une fois assis, la récupération d'endurance est doublée (hôte en coop)

        private readonly Harmony _harmony = new Harmony(ModGUID);

        private void Awake()
        {
            Logger = base.Logger;
            Instance = this;

            JournalMembres = Config.Bind("Debug", "LogLimbs", false,
                "true = writes the limb table of each character to the log (useful for development).");

            JournalAngles = Config.Bind("Debug", "LogAngles", false,
                "true = during the first half-second of each emote, writes the angles of the six arm segments every frame (set by the game → displayed); also, while the local player stands without an emote, writes the leg pose (angles, joints, lowest point) every 0.5 s. Verbose: turn off after testing.");

            JournalRoue = Config.Bind("Debug", "LogInventoryWheel", false,
                "true = the first time the game's inventory wheel opens, writes the list of its elements to the log (useful for development).");

            DossierExportMains = Config.Bind("Debug", "HandExportFolder", "",
                "Folder where an enlarged image (original | copy) of each sprite modified by an emote is written. Empty = disabled.");

            TestMannequin = Config.Bind("Debug", "TestDummy", false,
                "true = when no other player has the mod, the selected emote plays on the nearest non-player character (for example one placed with the game console command \"spawncharacter 1 cursor\") instead of the player; a two-player emote is done BY the player ON that character. Used to test the other characters without playing them.");
            TestCaresse = Config.Bind("Debug", "TestPatAtCursor", false,
                "true = outside a coop session, selecting a two-player emote plays it immediately on your own character with the hand aiming at the cursor (to tune the gesture without a second player).");
            TestAuto = Config.Bind("Debug", "AutoTest", false,
                "true = 5 s after the character spawns, plays every emote in a row without any key press (to check an installation by reading the log).");
            RechargementAChaud = Config.Bind("Debug", "HotReload", false,
                "true = the ReloadKey reloads every emote JSON file without restarting the game (to tune emotes). Only on your PC: the other players keep their own files.");
            ToucheRechargement = Config.Bind("Debug", "ReloadKey", KeyCode.F5,
                "Key that reloads the emote JSON files when HotReload = true. None = disabled.");
            ToucheRoue = Config.Bind("Wheel", "Key", KeyCode.Y,
                "Key to hold to open the emote wheel; point at a slice with the mouse and release to play. Esc or release in the center = cancel. None = wheel disabled.");
            RoueParPage = Config.Bind("Wheel", "SlicesPerPage", 12,
                new ConfigDescription("Maximum number of emotes per wheel page (beyond that: pages, switched with the mouse wheel).", new AcceptableValueRange<int>(4, 12)));
            ToucheAccepter = Config.Bind("Duo", "AcceptKey", KeyCode.U,
                "Fallback key to accept another player's two-player emote offer (the one under the cursor, otherwise the nearest player's). Right-clicking the icon does the same. None = disabled.");
            TouchesDirectes = Config.Bind("Keys", "DirectKeys", true,
                "true = the direct emote keys (section [Keys]) work. false = only the wheel plays emotes.");
            SansAssiseAuto = Config.Bind("Gameplay", "NoAutoSit", false,
                "true = your character no longer sits down by itself after 12 s without moving (the \"Sit down\" emote still works). Purely visual. In co-op, players who have CU Emotes 1.1.0 or later also see you stay standing. Read at game start.");
            ReposAssis = Config.Bind("Gameplay", "SitRest", true,
                "true (default) = once your character is sitting, stamina recovers twice as fast; false = turned off. Nothing else changes (no energy, no mood). In co-op, only the host's setting counts and the host applies it to every player. Read at game start.");
            ModeBoucle = Config.Bind("Network", "LoopbackMode", false,
                "true = in solo, a key sends the network message and the emote is only played when it is received (network test without a second player). No effect in a coop session.");

            // Fin de partie (scène déchargée) : on arrête tout, on libère les sprites retouchés et on oublie les joueurs connus.
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += scene =>
            {
                EmotePlayer.ToutArreter("end of game");
                SpriteModifier.Vider();
                EmoteNet.Reinitialiser();
                EmoteOffre.Reinitialiser();
                EmoteDuo.Reinitialiser();
                Commande.Oublier();
                EmoteActions.Oublier();
                EmoteWheel.Oublier();
            };

            // Charge les emotes depuis le dossier emotes\ à côté du DLL, et crée une touche de config par emote.
            // Touches par défaut (JSON) : J saluer, K pouce, L haussement. G est prise par le jeu, H par le mod CatPatch.
            // Textes du mod dans la langue du jeu (fichiers Locales\, fusionnés dans le jeu par CUCoreLib).
            Textes.Charger(Path.GetDirectoryName(Info.Location));
            EmoteLibrary.Charger(Path.GetDirectoryName(Info.Location), Config);

            // Applique toutes les classes marquées [HarmonyPatch] de ce DLL (voir Patches.cs).
            _harmony.PatchAll();

            // Roue d'emotes : pendant qu'elle est ouverte, les entrées du jeu (visée, marche, attaque, clic droit) sont suspendues.
            EmoteWheel.Installer(_harmony);

            // Réseau coop (CUCoreLib MultiplayerApi) : handlers hello/start/stop. Sans mod coop ni mode boucle, rien ne change.
            EmoteNet.Initialiser();

            // Diagnostic : squelette des trois personnages jouables, lu dans leurs préfabs (sans rien instancier).
            if (JournalMembres.Value) DiagnosticPersonnages();   // diagnostic seulement (la démo n'a pas les préfabs : avertissements inutiles)

            Logger.LogInfo($"Compatibility: {Compat.Decrire()}");
            Logger.LogInfo($"Plugin {ModName} v{ModVersion} loaded — {EmoteLibrary.Emotes.Count} emote(s)");
        }

        // ------------------------------------------------------------------
        // Nouvelle version (1.3) : vérification en ligne fournie par CUCoreLib (CUCoreUtils.CheckModVersion, liste
        // publique des versions Nexus). Lancée une fois, à la première image. Hors ligne ou en cas d'erreur : rien,
        // sans message. Si une version plus récente existe : un petit texte au MENU seulement (jamais en partie),
        // une seule fois par session, pendant DureeAvisVersion secondes.
        // ------------------------------------------------------------------
        private const float DureeAvisVersion = 15f;
        private bool _versionDemandee;
        private string _versionActuelle, _versionPublique;   // posées par le rappel de CUCoreLib (version plus récente seulement)
        private float _avisDebut = -1f;
        private bool _avisFini;
        private GUIStyle _styleAvis;

        private void Update()
        {
            if (_versionDemandee) return;
            _versionDemandee = true;
            try { DemanderVersion(); }
            catch (System.Exception ex) { Logger.LogInfo($"Update check unavailable ({ex.GetType().Name}): skipped"); }   // CUCoreLib trop ancien
        }

        // À part (NoInlining) : si CUCoreLib n'a pas CheckModVersion, l'erreur arrive à l'appel de cette méthode et Update la rattrape.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void DemanderVersion()
        {
            CUCoreLib.Helpers.CUCoreUtils.CheckModVersion(ModGUID, (actuelle, derniere) =>
            {
                _versionActuelle = actuelle;
                _versionPublique = derniere;
                Logger.LogInfo($"Update check: CU Emotes {derniere} is available (this is {actuelle})");
            });
        }

        private void OnGUI()
        {
            if (_versionPublique == null || _avisFini) return;
            if (PlayerCamera.main != null) { if (_avisDebut >= 0f) _avisFini = true; return; }   // en partie : jamais ; déjà vu au menu : fini
            if (_avisDebut < 0f) _avisDebut = Time.unscaledTime;
            if (Time.unscaledTime - _avisDebut > DureeAvisVersion) { _avisFini = true; return; }
            if (_styleAvis == null)
                _styleAvis = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 60), alignment = TextAnchor.LowerLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.8f) } };
            GUI.Label(new Rect(10f, 0f, Screen.width - 20f, Screen.height - 10f), Textes.T("update_available", _versionActuelle, _versionPublique), _styleAvis);
        }

        // Lit les préfabs des personnages (ceux que PlayerCamera.SpawnCharacter charge) et écrit, pour chacun,
        // le nombre et les noms des membres, plus la taille en pixels du sprite de la main avant (pour dessiner les PNG).
        private static void DiagnosticPersonnages()
        {
            string[][] personnages =
            {
                new[] { "0", "SAW-01", "Special/Characters/Experiment" },
                new[] { "1", "SAW-03", "Special/Characters/Milky" },
                new[] { "2", "SAW-12", "Special/Characters/Dune" },
            };
            foreach (string[] p in personnages)
            {
                try
                {
                    var prefab = Resources.Load<GameObject>(p[2]);
                    if (prefab == null) { Logger.LogWarning($"Character {p[0]} ({p[1]}): prefab '{p[2]}' not found"); continue; }
                    Body body = prefab.GetComponentInChildren<Body>(true);
                    if (body == null || body.limbs == null) { Logger.LogWarning($"Character {p[0]} ({p[1]}): no Body/limbs in the prefab"); continue; }

                    var noms = new System.Text.StringBuilder();
                    string infoMain = "front hand: unknown sprite", infoMainB = "back hand: unknown sprite";
                    for (int i = 0; i < body.limbs.Length; i++)
                    {
                        Limb l = body.limbs[i];
                        noms.Append(i > 0 ? "," : "").Append(l ? l.name : "null");
                        if (l != null && (l.name == "HandF" || i == 5)) infoMain = DecrireMain("front", l);
                        if (l != null && (l.name == "HandB" || i == 8)) infoMainB = DecrireMain("back", l);   // tailles acceptées par SpriteModifier.TaillesMain
                    }
                    Logger.LogInfo($"Character {p[0]} ({p[1]}, prefab {p[2]}): {body.limbs.Length} limbs [{noms}] ; {infoMain} ; {infoMainB}");
                }
                catch (System.Exception ex)
                {
                    Logger.LogWarning($"Character {p[0]} ({p[1]}): diagnostic failed ({ex.Message})");
                }
            }
        }

        private static string DecrireMain(string cote, Limb l)
        {
            var sr = l.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return $"{cote} hand '{l.name}': no sprite";
            Sprite s = sr.sprite;
            return $"{cote} hand '{l.name}': sprite '{s.name}' {s.rect.width}×{s.rect.height} px, {s.pixelsPerUnit} px/unit, pivot ({s.pivot.x};{s.pivot.y}) px, order {sr.sortingOrder}";
        }
    }
}
