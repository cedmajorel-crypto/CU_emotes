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
    public partial class Plugin : BaseUnityPlugin
    {
        public const string ModGUID = "heuryus.cuemotes";      // identifiant unique du mod (sert aussi de nom au fichier de config)
        public const string ModName = "CU Emotes";
        public const string ModVersion = "1.4.0";
        public const string CanalPrefixe = "cuemotes.";   // préfixe de tous nos futurs canaux réseau (CUCoreLib MultiplayerApi), pour ne jamais entrer en collision avec un autre mod

        // Journal du mod : chaque ligne apparaît dans BepInEx\LogOutput.log, préfixée par [Info   :CU Emotes]
        internal static new ManualLogSource Logger;
        public static Plugin Instance { get; private set; }

        // Réglages lus depuis BepInEx\config\heuryus.cuemotes.cfg (créé au premier lancement, modifiable au bloc-notes).
        // Les touches de chaque emote sont dans la section [Keys], créée par EmoteLibrary à partir des fichiers JSON.
        // Les angles, durées, décalages et images sont dans les fichiers plugins\CUEmotes\emotes\*.json.
        // Les réglages (ConfigEntry) sont tous déclarés dans Plugin.Reglages.cs.

        // Valeurs de [Wheel] HideCoopEmotes (noms anglais : ils apparaissent tels quels dans le .cfg et ConfigurationManager).
        public enum CacherCoop { Never, WithoutTogether, WhenNoPartner }

        // Messages écrits à chaque action (roue ouverte/fermée, emote lancée/finie, réseau...) : écrits en Info seulement si
        // [Debug] VerboseLog = true, sinon pas écrits du tout (choix de Ced, 19/12/2026 : en Debug, ils restaient dans le
        // journal Unity Player.log). Pour diagnostiquer le bug d'un joueur, lui demander d'activer VerboseLog.
        internal static void Detail(string message)
        {
            if (JournalDetaille != null && JournalDetaille.Value) Logger.LogInfo(message);
        }

        // Casualties Together (GUID « CasualtiesMP ») chargé par BepInEx ? Sans dépendance : lu dans la liste du Chainloader,
        // à la première demande (en partie, tous les plugins sont chargés, quel que soit l'ordre de chargement).
        public const string GuidTogether = "CasualtiesMP";
        private static bool? _togetherPresent;
        public static bool TogetherPresent
        {
            get
            {
                if (_togetherPresent == null)
                {
                    try { _togetherPresent = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(GuidTogether); }
                    catch { _togetherPresent = true; }   // en cas de doute, on ne cache rien
                }
                return _togetherPresent.Value;
            }
        }

        private readonly Harmony _harmony = new Harmony(ModGUID);

        private void Awake()
        {
            Logger = base.Logger;
            Instance = this;

            DeclarerReglages();   // tous les réglages : Plugin.Reglages.cs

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
            MenuReglages.Installer(Config);   // onglet « CU Emotes » du menu Options (CUCoreLib), après les touches des emotes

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
            RelireFichierSiModifie();   // .cfg enregistré au bloc-notes pendant la partie : relu (Plugin.Reglages.cs)
            MenuReglages.Synchroniser();   // première recopie .cfg → menu du jeu, dès que ses réglages sont chargés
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
