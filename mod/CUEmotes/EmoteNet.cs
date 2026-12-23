using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CUCoreLib.Networking;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CUEmotes
{
    // Synchronisation des emotes en coop (Casualties Together), via l'API publique de CUCoreLib (MultiplayerApi).
    //
    // Protocole (version 1), canaux préfixés « cuemotes. », charges utiles JSON :
    //  - hello : { id, version, proto, reponse }  à l'arrivée dans une partie ; chaque joueur qui a le mod répond (reponse=true).
    //            On n'envoie « start »/« stop » qu'aux joueurs qui ont répondu avec le même numéro de protocole.
    //  - start : { id, emote, t }  id = joueur qui lance, emote = identifiant JSON, t = horodatage UTC (ms) de l'envoi.
    //  - stop  : { id, t }
    // Les handlers de CUCoreLib ne reçoivent que la charge utile (pas l'expéditeur) : l'identifiant du joueur voyage dedans.
    //
    // Mode boucle (config [Network] LoopbackMode, désactivé par défaut) : en solo, une touche n'exécute plus l'emote
    // directement, elle envoie « start » avec BroadcastEverywhere ; sans session, CUCoreLib exécute le handler local
    // (c'est son comportement documenté), et c'est la réception qui joue l'emote. Tout le trajet est ainsi testable seul.
    //
    // Sans le mod coop, ou en solo sans mode boucle : aucun message, l'emote est jouée directement comme avant.
    internal static class EmoteNet
    {
        public const int Protocole = 1;
        public const int NiveauDuoLocal = 2;   // capacité « emotes à deux » annoncée par cette version (2 = sait accepter une offre)
        private const string CanalHello = Plugin.CanalPrefixe + "hello";
        private const string CanalStart = Plugin.CanalPrefixe + "start";
        private const string CanalStop = Plugin.CanalPrefixe + "stop";

        private sealed class Pair
        {
            public uint Id;
            public string Version;
            public int Proto;
            public int NiveauDuo;            // champ « duo » de son hello : 0 = rien, 1 = offres (0.7.4 à 0.7.11), 2 = offres + acceptation (0.8.0)
            public bool SansAssise;          // champ « sansAssise » (1.1.0) : ce joueur a coupé l'assise automatique
            public bool ReposHote;           // champ « reposHote » (1.1.0) : ce joueur est l'hôte et applique le repos assis
            public bool Duo => NiveauDuo > 0;
            public bool Compatible => Proto == Protocole;
        }

        private static readonly Dictionary<uint, Pair> _pairs = new Dictionary<uint, Pair>();
        private static bool _initialise;
        private static int _helloEnvoyeDans = -1;   // id d'instance du Body du joueur pour lequel « hello » a été envoyé

        public static bool ModeBoucle => Plugin.ModeBoucle != null && Plugin.ModeBoucle.Value;
        // Nombre d'autres joueurs ayant le mod, vus dans cette partie (0 quand on joue seul, même en hébergeant).
        public static int NombrePairs => _pairs.Count;
        // Parmi eux, ceux qui peuvent faire une emote à deux avec nous (même protocole et capacité « duo » annoncée).
        // Un joueur parti en cours de partie reste compté jusqu'au retour au menu (Reinitialiser).
        public static int NombrePartenairesDuo
        {
            get { int n = 0; foreach (Pair p in _pairs.Values) if (p.Compatible && p.Duo) n++; return n; }
        }
        public static bool SessionActive
        {
            get { try { return MultiplayerApi.IsAvailable && MultiplayerApi.IsRunning; } catch { return false; } }
        }
        // Les messages servent-ils ? (session coop en cours, ou mode boucle)
        public static bool Reseau => SessionActive || ModeBoucle;
        // Cette machine fait-elle foi pour les valeurs du corps (endurance…) ? Solo, ou hôte d'une session coop.
        public static bool Autorite
        {
            get { try { return !SessionActive || MultiplayerApi.IsServer; } catch { return true; } }
        }
        // Client : l'hôte a-t-il annoncé le repos assis ([Gameplay] SitRest) dans son « hello » ?
        public static bool HoteRepos
        {
            get { foreach (Pair p in _pairs.Values) if (p.ReposHote) return true; return false; }
        }

        // ------------------------------------------------------------------
        // Initialisation
        // ------------------------------------------------------------------

        public static void Initialiser()
        {
            if (_initialise) return;
            _initialise = true;
            try
            {
                MultiplayerApi.RegisterHandler(CanalHello, RecevoirHello);
                MultiplayerApi.RegisterHandler(CanalStart, RecevoirStart);
                MultiplayerApi.RegisterHandler(CanalStop, RecevoirStop);
                MultiplayerApi.RegisterHandler(EmoteOffre.CanalOffre, EmoteOffre.RecevoirOffre);
                MultiplayerApi.RegisterHandler(EmoteOffre.CanalRetrait, EmoteOffre.RecevoirRetrait);
                MultiplayerApi.RegisterHandler(EmoteOffre.CanalAccepte, EmoteOffre.RecevoirAcceptation);
                MultiplayerApi.RegisterHandler(EmoteOffre.CanalDepart, EmoteOffre.RecevoirDepart);
                MultiplayerApi.RegisterHandler(EmoteOffre.CanalRefus, EmoteOffre.RecevoirRefus);
                MultiplayerApi.RegisterHandler(EmoteDuo.CanalRompre, EmoteDuo.RecevoirRompre);
                Plugin.Logger.LogInfo($"Network: two-player emote handlers registered ({EmoteOffre.CanalOffre}, {EmoteOffre.CanalRetrait})");
                Plugin.Logger.LogInfo($"Network: handlers registered ({CanalHello}, {CanalStart}, {CanalStop}), protocol {Protocole}, coop mod {(MultiplayerApi.IsAvailable ? "present" : "absent")}, loopback mode {(ModeBoucle ? "enabled" : "disabled")}");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Network: registration failed ({ex.Message}); emotes will stay local");
            }
            EmotePlayer.OnArretLocal = (body, raison) => EnvoyerStop(raison);
        }

        // Fin de partie : on oublie les joueurs connus.
        public static void Reinitialiser()
        {
            if (_pairs.Count > 0) Plugin.Detail($"Network: {_pairs.Count} player(s) forgotten (end of game)");
            _pairs.Clear();
            _corpsSansAssise.Clear();
            _helloEnvoyeDans = -1;
        }

        // ------------------------------------------------------------------
        // Hello
        // ------------------------------------------------------------------

        // Appelé au premier affichage du joueur local dans une partie.
        public static void AnnoncerArrivee(Body joueur)
        {
            if (joueur == null || _helloEnvoyeDans == joueur.GetInstanceID() || !Reseau) return;
            _helloEnvoyeDans = joueur.GetInstanceID();
            Envoyer(CanalHello, Hello(reponse: false), "everyone");
        }

        // Un réglage annoncé dans « hello » (NoAutoSit, SitRest) a changé en cours de partie (1.4) : on le renvoie aussitôt,
        // sous forme de réponse (les autres mettent à jour ce qu'ils savent de ce joueur, sans répondre à leur tour).
        // Les versions 1.1 à 1.3 lisent déjà ces champs à chaque « hello » reçu.
        public static void AnnoncerReglages(string reglage)
        {
            if (!Reseau || _helloEnvoyeDans < 0) return;
            Plugin.Detail($"Network: setting {reglage} changed, sent again to the other players");
            Envoyer(CanalHello, Hello(reponse: true), "everyone");
        }

        private static JObject Hello(bool reponse) => new JObject
        {
            ["id"] = IdLocal(),
            ["version"] = Plugin.ModVersion,
            ["proto"] = Protocole,
            ["reponse"] = reponse,
            ["t"] = Maintenant(),
            ["tick"] = TickLocal(),
            ["duo"] = NiveauDuoLocal,   // capacité « emotes à deux » ; le numéro de protocole reste 1 pour continuer d'échanger avec les 0.5 à 0.7
            ["sansAssise"] = Plugin.SansAssiseAuto != null && Plugin.SansAssiseAuto.Value,   // option « pas d'assise automatique » (ignorée par les versions antérieures)
            ["reposHote"] = EmoteActions.ReposApplique && SessionActive,   // hôte qui applique le repos assis (sert au message des clients)
        };

        // ------------------------------------------------------------------
        // Option « pas d'assise automatique »
        // ------------------------------------------------------------------

        // L'assise n'est pas synchronisée par Together : chaque machine décide pour chaque corps qu'elle affiche.
        // L'option s'applique donc au joueur local s'il l'a activée, et aux joueurs distants qui l'ont annoncée dans « hello ».
        private static readonly HashSet<int> _corpsSansAssise = new HashSet<int>();
        private static float _corpsSansAssiseLu = -10f;

        public static bool SansAssiseAuto(Body b)
        {
            if (b == null) return false;
            if (PlayerCamera.main != null && PlayerCamera.main.body == b) return Plugin.SansAssiseAuto != null && Plugin.SansAssiseAuto.Value;
            bool aucun = true;
            foreach (Pair p in _pairs.Values) if (p.SansAssise) { aucun = false; break; }
            if (aucun) return false;
            // Corps des joueurs concernés relus au plus une fois par seconde (lecture par réflexion).
            if (Time.time - _corpsSansAssiseLu > 1f)
            {
                _corpsSansAssiseLu = Time.time;
                _corpsSansAssise.Clear();
                foreach (Pair p in _pairs.Values)
                {
                    if (!p.SansAssise) continue;
                    Body c = CorpsDe(p.Id);
                    if (c != null) _corpsSansAssise.Add(c.GetInstanceID());
                }
            }
            return _corpsSansAssise.Contains(b.GetInstanceID());
        }

        private static void RecevoirHello(JToken payload)
        {
            try
            {
                uint id = payload.Value<uint?>("id") ?? 0u;
                string version = payload.Value<string>("version") ?? "?";
                int proto = payload.Value<int?>("proto") ?? 0;
                bool reponse = payload.Value<bool?>("reponse") ?? false;
                bool moi = id == IdLocal() && !ModeBoucle;
                Plugin.Logger.LogInfo($"Network: received {CanalHello} from player {id} (version {version}, protocol {proto}, {(reponse ? "reply" : "announce")}, {Ecoule(payload)}){(moi ? " — that's me, ignored" : "")}");
                if (moi) return;
                bool dejaConnu = _pairs.TryGetValue(id, out Pair ancien) && ancien.Version == version;   // réglage renvoyé : pas de 2e avertissement
                var pair = new Pair { Id = id, Version = version, Proto = proto, NiveauDuo = payload.Value<int?>("duo") ?? 0, SansAssise = payload.Value<bool?>("sansAssise") ?? false, ReposHote = payload.Value<bool?>("reposHote") ?? false };
                _pairs[id] = pair;
                _corpsSansAssiseLu = -10f;
                if (pair.SansAssise) Plugin.Logger.LogInfo($"Network: player {id} turned off auto-sit, their character stays standing on this machine");
                if (pair.ReposHote) Plugin.Logger.LogInfo($"Network: host {id} applies sit rest (stamina recovery doubled while seated)");
                Plugin.Logger.LogInfo($"Network: player {id} {(pair.Duo ? "supports" : "does not support")} two-player emotes{(pair.Duo ? $" (level {pair.NiveauDuo}{(pair.NiveauDuo >= 2 ? ", including acceptance" : ", without acceptance")})" : "")}");
                if (version != Plugin.ModVersion)
                {
                    Plugin.Logger.LogWarning($"Network: player {id} has CU Emotes {version}, this machine has {Plugin.ModVersion}: behavior may differ, use the same version on both sides");
                    if (!dejaConnu && PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("versions", Plugin.ModVersion, id, version));
                }
                if (!pair.Compatible) Plugin.Logger.LogWarning($"Network: player {id} uses protocol {proto}, ours is {Protocole}: no emotes exchanged with them");
                if (!reponse) Envoyer(CanalHello, Hello(reponse: true), "everyone");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable hello ({ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // Start / stop
        // ------------------------------------------------------------------

        // Le joueur local a appuyé sur la touche d'une emote (les refus ont déjà été vérifiés par l'appelant).
        public static void Declencher(Body joueur, EmoteDefinition def)
        {
            if (ModeBoucle && !SessionActive)
            {
                // Boucle : on n'exécute rien ici, c'est la réception du message qui jouera l'emote.
                Envoyer(CanalStart, new JObject { ["id"] = IdLocal(), ["emote"] = def.Id, ["t"] = Maintenant(), ["tick"] = TickLocal() }, "loopback");
                return;
            }
            EmotePlayer.Demarrer(joueur, def, locale: true, origine: "key");
            if (SessionActive)
                EnvoyerAuxPairs(CanalStart, new JObject { ["id"] = IdLocal(), ["emote"] = def.Id, ["t"] = Maintenant(), ["tick"] = TickLocal() });
        }

        private static void EnvoyerStop(string raison)
        {
            if (!Reseau) return;
            var payload = new JObject { ["id"] = IdLocal(), ["t"] = Maintenant(), ["tick"] = TickLocal(), ["raison"] = raison };
            if (ModeBoucle && !SessionActive) Envoyer(CanalStop, payload, "loopback");
            else EnvoyerAuxPairs(CanalStop, payload);
        }

        private static void RecevoirStart(JToken payload)
        {
            try
            {
                uint id = payload.Value<uint?>("id") ?? 0u;
                string emote = payload.Value<string>("emote");
                Plugin.Detail($"Network: received {CanalStart} from player {id}, emote {emote}, {Ecoule(payload)}");
                bool moi = id == IdLocal();
                if (moi && !ModeBoucle) return; // en session, on a déjà joué notre propre emote
                EmoteDefinition def = EmoteLibrary.Trouver(emote);
                if (def == null) { Plugin.Detail($"Network: emote '{emote}' unknown here, ignored"); return; }
                if (def.ADeux) { Plugin.Detail($"Network: '{emote}' is a two-player emote, it is not played by a plain start: ignored"); return; }
                Body body = moi ? CorpsLocal() : CorpsDe(id);
                if (body == null) { Plugin.Detail($"Network: no displayed character for player {id}, emote ignored"); return; }
                EmotePlayer.Demarrer(body, def, locale: moi, origine: moi ? "loopback" : "network, player " + id);
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable start ({ex.Message})"); }
        }

        private static void RecevoirStop(JToken payload)
        {
            try
            {
                uint id = payload.Value<uint?>("id") ?? 0u;
                Plugin.Detail($"Network: received {CanalStop} from player {id} ({payload.Value<string>("raison") ?? "?"}), {Ecoule(payload)}");
                bool moi = id == IdLocal();
                if (moi && !ModeBoucle) return;
                Body body = moi ? CorpsLocal() : CorpsDe(id);
                if (body == null || !EmotePlayer.EstActive(body)) { Plugin.Detail($"Network: nothing to stop for player {id}"); return; }
                EmotePlayer.Arreter(body, "stop received from player " + id, notifier: false);
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable stop ({ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // Envoi
        // ------------------------------------------------------------------

        private static void Envoyer(string canal, JObject payload, string cible)
        {
            // Ligne écrite avant l'envoi : CUCoreLib peut exécuter le handler local pendant l'appel (journal dans l'ordre).
            Plugin.Detail($"Network: sending {canal} → {cible} {Resume(payload)} — {Instant()}");
            try { if (!MultiplayerApi.BroadcastEverywhere(canal, payload)) Plugin.Logger.LogWarning($"Network: sending {canal} refused by CUCoreLib"); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: sending {canal} failed ({ex.Message})"); }
        }

        // Session : seulement aux joueurs qui ont répondu « hello » avec notre protocole.
        private static void EnvoyerAuxPairs(string canal, JObject payload)
        {
            int n = 0;
            foreach (Pair p in _pairs.Values)
            {
                if (!p.Compatible) continue;
                Plugin.Detail($"Network: sending {canal} → player {p.Id} {Resume(payload)} — {Instant()}");
                try { if (!MultiplayerApi.BroadcastToPeer(canal, p.Id, payload)) Plugin.Logger.LogWarning($"Network: sending {canal} to player {p.Id} refused by CUCoreLib"); }
                catch (Exception ex) { Plugin.Logger.LogWarning($"Network: sending {canal} to player {p.Id} failed ({ex.Message})"); }
                n++;
            }
            if (n == 0) Plugin.Detail($"Network: {canal} not sent, no known compatible player ({_pairs.Count} player(s) seen)");
        }

        // Niveau « duo » annoncé par un joueur (0 s'il est inconnu ou incompatible).
        internal static int NiveauDuoDe(uint id)
        {
            return _pairs.TryGetValue(id, out Pair p) && p.Compatible ? p.NiveauDuo : 0;
        }

        // Message destiné à un seul joueur (acceptation d'une offre, refus). Renvoie false s'il n'est pas parti.
        internal static bool EnvoyerAuJoueur(string canal, uint id, JObject payload)
        {
            payload["t"] = Maintenant();
            payload["tick"] = TickLocal();
            Plugin.Detail($"Network: sending {canal} → player {id} {Resume(payload)} — {Instant()}");
            try
            {
                if (MultiplayerApi.BroadcastToPeer(canal, id, payload)) return true;
                Plugin.Logger.LogWarning($"Network: sending {canal} to player {id} refused by CUCoreLib");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: sending {canal} to player {id} failed ({ex.Message})"); }
            return false;
        }

        // Emotes à deux : seulement aux joueurs compatibles qui ont annoncé « duo ». Les anciennes versions ne reçoivent rien.
        internal static void EnvoyerAuxPairsDuo(string canal, JObject payload)
        {
            payload["t"] = Maintenant();
            payload["tick"] = TickLocal();
            int n = 0;
            foreach (Pair p in _pairs.Values)
            {
                if (!p.Compatible || !p.Duo) continue;
                Plugin.Detail($"Network: sending {canal} → player {p.Id} {Resume(payload)} — {Instant()}");
                try { if (!MultiplayerApi.BroadcastToPeer(canal, p.Id, payload)) Plugin.Logger.LogWarning($"Network: sending {canal} to player {p.Id} refused by CUCoreLib"); }
                catch (Exception ex) { Plugin.Logger.LogWarning($"Network: sending {canal} to player {p.Id} failed ({ex.Message})"); }
                n++;
            }
            if (n == 0) Plugin.Detail($"Network: {canal} not sent, no player supporting two-player emotes ({_pairs.Count} player(s) seen)");
        }

        private static string Resume(JObject p) => p.ContainsKey("emote") ? $"[emote {p["emote"]}]" : "";

        // ------------------------------------------------------------------
        // Horodatage
        // ------------------------------------------------------------------

        private static double Maintenant() => (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        // Texte de journal à la réception : délai d'horloge (les horloges des PC ne sont pas synchronisées, la valeur
        // inclut leur écart), puis tick de Together lu ici, tick lu par l'expéditeur à l'envoi, écart, et instant local.
        internal static string Ecoule(JToken payload)
        {
            double? t = payload.Value<double?>("t");
            string horloge = t.HasValue ? $"{Maintenant() - t.Value:F0} ms after sending" : "no timestamp";
            int local = TickLocal();
            int? envoi = payload.Value<int?>("tick");
            string tick;
            if (local < 0) tick = "local tick unreadable";
            else if (!envoi.HasValue || envoi.Value < 0) tick = $"local tick {local}, sender without tick";
            else tick = $"local tick {local}, sender {envoi.Value}, gap {EcartTick(envoi.Value, local):+0;-0;0}";
            return $"{horloge}, {tick}, at {Time.realtimeSinceStartup:F2} s";
        }

        // Texte de journal à l'envoi : tick lu ici et instant local (secondes depuis le lancement du jeu).
        internal static string Instant()
        {
            int local = TickLocal();
            return $"{(local < 0 ? "local tick unreadable" : "local tick " + local)}, at {Time.realtimeSinceStartup:F2} s";
        }

        // ------------------------------------------------------------------
        // Tick du mod coop (Together.Net.ServerTick) : compteur commun à tous les joueurs d'une session.
        // L'hôte y recopie le compteur de son gestionnaire d'entités, les clients leur estimation de celui de l'hôte.
        // Entier de 16 bits : il reboucle à 65 536. Lu par réflexion ; -1 hors session ou s'il est introuvable.
        // ------------------------------------------------------------------

        private static FieldInfo _champTick;
        private static bool _tickCherche;

        public static int TickLocal()
        {
            if (!SessionActive) return -1;
            try
            {
                if (!_tickCherche)
                {
                    _tickCherche = true;
                    Type net = null;
                    try { net = MultiplayerApi.ResolveKrokMpType("Net"); } catch { }
                    if (net == null || net.GetField("ServerTick", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) == null)
                    {
                        Assembly a = MultiplayerApi.KrokMpAssembly;
                        net = a != null ? a.GetType("Together.Net") : null;
                    }
                    _champTick = net != null ? net.GetField("ServerTick", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
                    if (_champTick != null) Plugin.Logger.LogInfo($"Tick: {net.FullName}.ServerTick readable (type {_champTick.FieldType.Name})");
                    else Plugin.Logger.LogWarning("Tick: Net.ServerTick not found in the coop mod, ticks will not be recorded");
                }
                return _champTick != null ? Convert.ToInt32(_champTick.GetValue(null)) : -1;
            }
            catch (Exception ex)
            {
                if (_champTick != null) Plugin.Logger.LogWarning($"Tick: read failed ({ex.Message}), ticks will no longer be recorded");
                _champTick = null;
                return -1;
            }
        }

        // Écart « local − expéditeur » en tenant compte du rebouclage à 65 536 (résultat entre −32 768 et +32 767).
        internal static int EcartTick(int expediteur, int local)
        {
            return (((local - expediteur + 32768) % 65536) + 65536) % 65536 - 32768;
        }

        // ------------------------------------------------------------------
        // Identité des joueurs (via les helpers de réflexion publics de CUCoreLib, résistants aux renommages de Together)
        // ------------------------------------------------------------------

        private static Type _typeJoueur;
        private static MemberInfo _membreJoueurLocal, _membreId, _membreDict, _membreCorps;

        // Identifiant du joueur local dans la session ; 0 hors session (mode boucle).
        public static uint IdLocal()
        {
            if (!SessionActive) return 0u;
            try
            {
                object joueur = Lire(MembreJoueurLocal(), null);
                if (joueur == null) return 0u;
                if (_membreId == null) _membreId = MultiplayerApi.FindKrokMpMember(joueur.GetType(), "clientId");
                return ConvertirId(Lire(_membreId, joueur));
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable local id ({ex.Message})"); return 0u; }
        }

        private static Body CorpsLocal()
        {
            return MultiplayerApi.TryGetLocalBody(out Body b) ? b : (PlayerCamera.main != null ? PlayerCamera.main.body : null);
        }

        // Corps affiché sur cette machine pour un joueur de la session.
        internal static Body CorpsDe(uint id)
        {
            try
            {
                if (_membreDict == null) _membreDict = MultiplayerApi.FindKrokMpMember(TypeJoueur(), "ClientIdToPlayerDict");
                if (!(Lire(_membreDict, null) is IDictionary dict)) return null;
                foreach (DictionaryEntry e in dict)
                {
                    if (ConvertirId(e.Key) != id || e.Value == null) continue;
                    if (_membreCorps == null) _membreCorps = MultiplayerApi.FindKrokMpMember(e.Value.GetType(), "body");
                    return Lire(_membreCorps, e.Value) as Body;
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable body of player {id} ({ex.Message})"); }
            return null;
        }

        private static Type TypeJoueur() => _typeJoueur ?? (_typeJoueur = MultiplayerApi.ResolveKrokMpType("NetPlayer"));
        private static MemberInfo MembreJoueurLocal() => _membreJoueurLocal ?? (_membreJoueurLocal = MultiplayerApi.FindKrokMpMember(TypeJoueur(), "LOCAL_PLAYER"));

        private static object Lire(MemberInfo m, object instance)
        {
            if (m is FieldInfo f) return f.GetValue(instance);
            if (m is PropertyInfo p && p.CanRead) return p.GetValue(instance, null);
            return null;
        }

        // Les identifiants de Together peuvent être un entier non signé ou une petite structure avec un champ « id ».
        private static uint ConvertirId(object v)
        {
            if (v == null) return 0u;
            Type t = v.GetType();
            if (t == typeof(byte) || t == typeof(ushort) || t == typeof(uint) || t == typeof(ulong)) return Convert.ToUInt32(v);
            FieldInfo f = t.GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f != null ? ConvertirId(f.GetValue(v)) : 0u;
        }
    }
}
