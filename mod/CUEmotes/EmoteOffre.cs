using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

namespace CUEmotes
{
    // Offres d'emote à deux (étude ETUDE_DUO_2026-11-13.md, étapes 2 et 3 : l'offre, son icône, et l'acceptation).
    //
    // Choisir une emote de type « a_deux » ne joue rien : le joueur fait une offre, visible par les joueurs proches
    // sous la forme d'une icône au-dessus de sa tête. L'offre dure 8 s ; re-choisir l'emote l'annule ; il faut
    // attendre 5 s entre deux offres (règle vérifiée aussi par ceux qui reçoivent).
    //
    // Messages (envoyés seulement aux joueurs qui ont annoncé « duo » dans leur hello) :
    //  - offre   : { id, emote, n, duree }   id = offreur, n = numéro de l'offre chez lui
    //  - retrait : { id, n, raison }
    //  - accepte : { id, offreur, n }        id = accepteur ; envoyé au seul offreur (s'il a annoncé le niveau 2)
    //  - depart  : { id, avec, emote, n, depart }   id = offreur, avec = accepteur ; envoyé par l'offreur à tous
    //  - refus   : { id, n, raison }           id = offreur ; envoyé au joueur dont l'acceptation arrive trop tard
    // Hors session, l'offre existe quand même sur cette machine : l'icône s'affiche au-dessus de soi.
    //
    // Acceptation (étape 3) : clic droit sur l'icône d'un autre joueur, ou touche de secours (U par défaut).
    // C'est la machine de l'offreur qui tranche : la première acceptation reçue gagne. Elle retire l'offre chez
    // tout le monde, annonce le « départ », et l'offreur joue seul le geste provisoire de l'emote (pas de visée,
    // pas de placement : étapes suivantes). Le tick de départ est transmis mais pas encore utilisé.
    internal static class EmoteOffre
    {
        public const float Duree = 8f;            // s : validité d'une offre
        public const float Delai = 5f;            // s : attente entre deux offres du même joueur
        public const float RayonAffichage = 25f;  // unités du jeu : au-delà, l'icône d'un autre joueur est masquée
        private const float HauteurIcone = 0.9f;  // unités du jeu au-dessus du haut de la tête
        public const float RayonAcceptation = 9f; // unités du jeu : distance maximale pour accepter (celle du menu de Together)
        private const float AttenteReponse = 2f;  // s : sans réponse de l'offreur après ce délai, l'acceptation est abandonnée
        private const int MargeDepart = 15;       // ticks (0,5 s à 30 ticks/s) : avance du tick de départ transmis (pas encore utilisé)

        internal const string CanalOffre = Plugin.CanalPrefixe + "offre";
        internal const string CanalRetrait = Plugin.CanalPrefixe + "retrait";
        internal const string CanalAccepte = Plugin.CanalPrefixe + "accepte";
        internal const string CanalDepart = Plugin.CanalPrefixe + "depart";
        internal const string CanalRefus = Plugin.CanalPrefixe + "refus";

        private sealed class Offre
        {
            public float DernierMessage = -100f;   // offre locale : dernier affichage du message d'attente (aide)
            public uint Joueur;
            public bool Locale;
            public Body Corps;
            public EmoteDefinition Def;
            public int Numero;
            public float Fin;              // Time.time de l'expiration
            public RectTransform Icone;
            public TextMeshProUGUI Texte;
            public bool Visible;
            public bool Survolee;          // le curseur est sur l'icône (offre d'un autre joueur)
            public float Acceptee = -1f;   // Time.time de l'envoi de notre acceptation ; -1 = pas envoyée
        }

        private static readonly Dictionary<uint, Offre> _offres = new Dictionary<uint, Offre>();          // une offre au plus par joueur
        private static readonly Dictionary<uint, float> _finPrecedente = new Dictionary<uint, float>();   // Time.time de la fin de la dernière offre de chaque joueur
        private static int _numero;
        private static bool _iconeDecrite;
        private static int _frameSurvol = -10;     // dernière image où le curseur était sur l'icône d'un autre joueur
        private static bool _clicEnCours;          // le clic droit d'acceptation n'est pas encore relâché

        // Vrai tant que le clic droit doit être retiré au jeu : curseur sur l'icône d'une offre, ou clic d'acceptation
        // pas encore relâché. EmoteWheel saute alors PlayerCamera.HandleDragging (prise d'objet, menu de Together).
        public static bool AvaleClicDroit => (_clicEnCours && Input.GetKey(KeyBinds.GetBind("iteminteract"))) || Time.frameCount <= _frameSurvol + 1;

        // Emote actuellement offerte par le joueur de cette machine (pour marquer sa part dans la roue).
        public static EmoteDefinition OffreLocale
        {
            get { Offre o = Locale(); return o != null ? o.Def : null; }
        }

        private static Offre Locale()
        {
            foreach (Offre o in _offres.Values) if (o.Locale) return o;
            return null;
        }

        // ------------------------------------------------------------------
        // Demande du joueur local (roue, ou touche directe s'il en a configuré une)
        // ------------------------------------------------------------------

        public static void Demander(Body joueur, EmoteDefinition def)
        {
            if (joueur == null || def == null) return;
            // Mode de test seul ([Debug] TestPatAtCursor, hors session) : le geste se joue tout de suite, la main vise le curseur.
            if (EmoteDuo.TestSolo(joueur, def)) return;
            // Aide (1.2) : sans aucun autre joueur ayant le mod, une offre ne servirait à rien. (Le mode mannequin, lui,
            // est pris avant, dans Commande.)
            if (EmoteNet.NombrePairs == 0 && !EmoteNet.ModeBoucle)
            {
                Plugin.Logger.LogInfo($"Offer {def.Id}: not made — no other player with CU Emotes here (help message shown)");
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("need_player"));
                return;
            }
            uint moi = EmoteNet.IdLocal();

            Offre enCours = Locale();
            if (enCours != null)
            {
                bool meme = enCours.Def == def;
                Retirer(enCours, meme ? "cancelled (re-selected)" : "cancelled (another offer requested)", envoyer: true);
                if (meme) return;
            }

            string refus = null;
            if (!joueur.conscious) refus = "unconscious";
            else if (!joueur.standing) refus = "on_ground";
            else if (EmoteDuo.EnPaire(joueur)) refus = "busy";
            else if (_finPrecedente.TryGetValue(moi, out float fin) && Time.time - fin < Delai)
                refus = $"wait:{Mathf.CeilToInt(Delai - (Time.time - fin))}";
            string detail = "";
            // Inutile de proposer un geste qu'on ne pourra pas faire : il faut une main présente et libre
            // (le bras avant de préférence, sinon le bras arrière : voir « repli » dans le JSON).
            if (refus == null) refus = EmotePlayer.RaisonIndisponible(joueur, def, out detail);
            string membres = refus == null ? detail : "";
            if (refus != null)
            {
                Plugin.Logger.LogInfo($"Offer {def.Id}: refused — {refus}{(detail != "" ? " | " + detail : "")}");
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("cant_offer", Textes.Raison(refus)));
                return;
            }

            // Une offre remplace l'emote solo en cours (et une emote solo lancée ensuite retire l'offre, voir Tick).
            if (EmotePlayer.EstActive(joueur)) EmotePlayer.Arreter(joueur, "replaced by the offer " + def.Id);

            var o = new Offre { Joueur = moi, Locale = true, Corps = joueur, Def = def, Numero = ++_numero, Fin = Time.time + Duree };
            _offres[moi] = o;
            Plugin.Logger.LogInfo($"Offer {def.Id} #{o.Numero}: made by the local player (player {moi}), valid for {Duree:F0} s, gesture planned with: {membres} — {EmoteNet.Instant()}");
            EmoteNet.EnvoyerAuxPairsDuo(CanalOffre, new JObject { ["id"] = moi, ["emote"] = def.Id, ["n"] = o.Numero, ["duree"] = Duree });
            // Pose d'attente (tope-là : bras levé), jouée ici ; les autres machines la jouent à la réception de l'offre.
            // Locale : si elle s'arrête ici (mouvement…), le « stop » habituel l'arrête aussi chez les autres.
            if (def.Attente != null) EmotePlayer.Demarrer(joueur, def.Attente, locale: true, origine: "offer pose");
            AfficherAttente(o);
        }

        // Aide (1.2) : tant que notre offre est ouverte, « en attente qu'un joueur accepte (clic droit ou <AcceptKey>)… ».
        // Une alerte du jeu dure 6 s : on la renouvelle toutes les 5 s, et on l'efface quand l'offre se termine.
        private static string TexteAttente()
        {
            KeyCode touche = Plugin.ToucheAccepter != null ? Plugin.ToucheAccepter.Value : KeyCode.None;
            return touche == KeyCode.None ? Textes.T("offer_waiting_nokey") : Textes.T("offer_waiting", touche.ToString());
        }

        private static void AfficherAttente(Offre o)
        {
            if (PlayerCamera.main == null) return;
            o.DernierMessage = Time.time;
            PlayerCamera.main.DoAlert(TexteAttente());
        }

        private static void EffacerAttente()
        {
            PlayerCamera cam = PlayerCamera.main;
            if (cam != null && cam.alertText != null && cam.alertText.text == TexteAttente()) cam.alertTime = 0f;
        }

        private static void Retirer(Offre o, string raison, bool envoyer, bool garderPose = false)
        {
            _offres.Remove(o.Joueur);
            if (o.Locale) EffacerAttente();
            // La pose d'attente finit avec l'offre, sauf si l'offre est prise d'une emote où l'accepteur vient se placer :
            // l'offreur garde alors le bras levé jusqu'au départ du geste (qui la remplace) ou jusqu'à l'abandon.
            if (o.Def.Attente != null && o.Corps != null && EmotePlayer.Courante(o.Corps) == o.Def.Attente)
            {
                if (garderPose) { if (!o.Locale) GarderPose(o.Corps, o.Def); }
                else EmotePlayer.Arreter(o.Corps, "offer ended (" + raison + ")", notifier: o.Locale);
            }
            _finPrecedente[o.Joueur] = Time.time;
            if (o.Icone != null) UnityEngine.Object.Destroy(o.Icone.gameObject);
            Plugin.Logger.LogInfo($"Offer {o.Def.Id} #{o.Numero} from player {o.Joueur} ({(o.Locale ? "local" : "remote")}): withdrawn — {raison}");
            if (o.Locale && envoyer)
                EmoteNet.EnvoyerAuxPairsDuo(CanalRetrait, new JObject { ["id"] = o.Joueur, ["n"] = o.Numero, ["raison"] = raison });
        }

        // Fin de partie : les icônes ont été détruites avec la scène.
        public static void Reinitialiser()
        {
            if (_offres.Count > 0) Plugin.Logger.LogInfo($"Offers: {_offres.Count} offer(s) forgotten (end of game)");
            foreach (Offre o in _offres.Values)
                if (o.Icone != null) UnityEngine.Object.Destroy(o.Icone.gameObject);
            _offres.Clear();
            _finPrecedente.Clear();
            _iconeDecrite = false;
            _clicEnCours = false;
            _frameSurvol = -10;
        }

        // ------------------------------------------------------------------
        // Réception
        // ------------------------------------------------------------------

        public static void RecevoirOffre(JToken payload)
        {
            try
            {
                uint id = payload.Value<uint?>("id") ?? 0u;
                string emote = payload.Value<string>("emote");
                int n = payload.Value<int?>("n") ?? 0;
                float duree = Mathf.Clamp(payload.Value<float?>("duree") ?? Duree, 1f, Duree);
                Plugin.Logger.LogInfo($"Network: received {CanalOffre} from player {id}, emote {emote}, #{n}, {EmoteNet.Ecoule(payload)}");
                if (EmoteNet.SessionActive && id == EmoteNet.IdLocal()) return;   // c'est notre propre offre

                // Anti-spam côté receveur : 5 s entre deux offres du même joueur (0,5 s de tolérance pour le trajet).
                if (_finPrecedente.TryGetValue(id, out float fin) && Time.time - fin < Delai - 0.5f)
                {
                    Plugin.Logger.LogInfo($"Offer from player {id} ignored: too soon ({Time.time - fin:F1} s after the previous one, minimum {Delai:F0} s)");
                    return;
                }
                EmoteDefinition def = EmoteLibrary.Trouver(emote);
                if (def == null || !def.ADeux) { Plugin.Logger.LogInfo($"Offer from player {id} ignored: two-player emote '{emote}' unknown here"); return; }
                Body corps = EmoteNet.CorpsDe(id);
                if (corps == null) { Plugin.Logger.LogInfo($"Offer from player {id} ignored: no displayed character for them"); return; }

                if (_offres.TryGetValue(id, out Offre ancienne)) Retirer(ancienne, "replaced by a new offer", envoyer: false);
                _offres[id] = new Offre { Joueur = id, Locale = false, Corps = corps, Def = def, Numero = n, Fin = Time.time + duree };
                if (def.Attente != null) EmotePlayer.Demarrer(corps, def.Attente, locale: false, origine: "offer pose, player " + id);
                Plugin.Logger.LogInfo($"Offer {def.Id} #{n} from player {id}: visible here for {duree:F0} s");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable offer ({ex.Message})"); }
        }

        public static void RecevoirRetrait(JToken payload)
        {
            try
            {
                uint id = payload.Value<uint?>("id") ?? 0u;
                int n = payload.Value<int?>("n") ?? 0;
                string raison = payload.Value<string>("raison") ?? "?";
                Plugin.Logger.LogInfo($"Network: received {CanalRetrait} from player {id}, #{n} ({raison}), {EmoteNet.Ecoule(payload)}");
                if (EmoteNet.SessionActive && id == EmoteNet.IdLocal()) return;
                if (!_offres.TryGetValue(id, out Offre o) || o.Locale || (n != 0 && o.Numero != n))
                {
                    Plugin.Logger.LogInfo($"Network: no offer #{n} from player {id} to withdraw here");
                    return;
                }
                Body offreur = o.Corps;
                EmoteDefinition def = o.Def;
                bool prise = raison.StartsWith("taken by player ");
                Retirer(o, "withdrawal received: " + raison, envoyer: false, garderPose: prise && def.AccepteurMarche);
                if (raison == "taken by player " + EmoteNet.IdLocal())
                {
                    // Tope-là : c'est nous (l'accepteur) qui allons nous placer devant l'offreur, qui nous attend bras levé.
                    if (def.AccepteurMarche && PlayerCamera.main != null && PlayerCamera.main.body != null)
                        EmoteDuo.PreparerVenue(PlayerCamera.main.body, offreur, id, def, o.Numero);
                    else EmoteDuo.AttendreArrivee(id, offreur);
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable withdrawal ({ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // À chaque image (appelé pour le joueur local) : expiration, fins anticipées, icônes
        // ------------------------------------------------------------------

        public static void Tick(Body joueurLocal)
        {
            // Le clic d'acceptation reste retiré au jeu jusqu'à ce que le bouton soit relâché.
            if (_clicEnCours && !Input.GetKey(KeyBinds.GetBind("iteminteract"))) _clicEnCours = false;
            if (_posesGardees.Count > 0) SuivrePosesGardees();
            if (_offres.Count == 0) return;
            var liste = new List<Offre>(_offres.Values);
            foreach (Offre o in liste)
            {
                try
                {
                    if (o.Corps == null) { Retirer(o, "character gone", envoyer: o.Locale); continue; }
                    if (o.Locale)
                    {
                        string fin = null;
                        if (Time.time >= o.Fin) fin = "expired";
                        else if (!o.Corps.conscious) fin = "lost consciousness";
                        else if (!o.Corps.standing) fin = "fell to the ground";
                        else if (o.Def.Attente != null && EmotePlayer.Courante(o.Corps) != o.Def.Attente)
                            fin = EmotePlayer.EstActive(o.Corps) ? "emote started" : "offer pose interrupted";
                        else if (o.Def.Attente == null && EmotePlayer.EstActive(o.Corps)) fin = "emote started";
                        else
                        {
                            string perdu = EmotePlayer.RaisonIndisponible(o.Corps, o.Def, out _);
                            if (perdu != null) fin = "gesture no longer possible (" + perdu + ")";
                        }
                        if (fin != null) { Retirer(o, fin, envoyer: true); continue; }
                        if (Time.time - o.DernierMessage > 5f) AfficherAttente(o);
                    }
                    else if (o.Acceptee >= 0f && Time.time - o.Acceptee > AttenteReponse)
                    {
                        // Notre acceptation est partie mais l'offreur n'a rien répondu (ni départ, ni refus).
                        o.Acceptee = -1f;
                        Plugin.Logger.LogInfo($"Offer {o.Def.Id} #{o.Numero} from player {o.Joueur}: no reply to our acceptance after {AttenteReponse:F0} s");
                    }
                    else if (Time.time >= o.Fin + 1f)
                    {
                        // L'offreur envoie normalement un retrait à l'expiration ; ceci est le filet s'il se perd.
                        Retirer(o, "expired here (no withdrawal received)", envoyer: false);
                        continue;
                    }
                    PlacerIcone(o, joueurLocal);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"Offer {o.Def.Id} from player {o.Joueur}: error, offer withdrawn ({ex.GetType().Name}: {ex.Message})");
                    Retirer(o, "internal error", envoyer: o.Locale);
                }
            }
            try { GererAcceptation(joueurLocal); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Offer: error during acceptance ({ex.GetType().Name}: {ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // Acceptation : survol de l'icône, clic droit ou touche de secours (joueur local)
        // ------------------------------------------------------------------

        private static void GererAcceptation(Body joueurLocal)
        {
            PlayerCamera cam = PlayerCamera.main;
            bool entreesLibres = joueurLocal != null && cam != null && !EmoteWheel.Ouverte && !PauseHandler.paused
                                 && !(ConsoleScript.instance != null && ConsoleScript.instance.active)
                                 && cam.dragItem == null;   // pas pendant qu'on déplace un objet à la souris

            // Offre survolée : la plus proche du curseur parmi celles des autres joueurs dont la zone contient le curseur.
            Offre survol = null;
            float meilleure = float.MaxValue;
            Vector2 souris = Input.mousePosition;
            foreach (Offre o in _offres.Values)
            {
                bool dessus = false;
                if (entreesLibres && !o.Locale && o.Visible && o.Icone != null)
                {
                    float e = Mathf.Max(0.01f, o.Icone.lossyScale.x);
                    Vector2 d = souris - (Vector2)o.Icone.position;   // l'icône est posée par son bas, au milieu
                    dessus = Mathf.Abs(d.x) <= 85f * e && d.y >= -6f * e && d.y <= 70f * e;
                    if (dessus && d.sqrMagnitude < meilleure) { meilleure = d.sqrMagnitude; survol = o; }
                }
                if (!dessus && o.Survolee) Survoler(o, false);
            }
            foreach (Offre o in _offres.Values)
                if (o.Survolee != (o == survol)) Survoler(o, o == survol);
            if (survol != null) _frameSurvol = Time.frameCount;
            if (!entreesLibres) return;

            // Clic droit (la touche « interagir avec un objet » du jeu) sur l'icône, ou touche de secours.
            if (survol != null && Input.GetKeyDown(KeyBinds.GetBind("iteminteract")))
            {
                _clicEnCours = true;
                Accepter(joueurLocal, survol, "right-click on the icon");
                return;
            }
            KeyCode secours = Plugin.ToucheAccepter.Value;
            if (secours == KeyCode.None || !Input.GetKeyDown(secours)) return;
            Offre cible = survol;
            if (cible == null)
            {
                // Sans survol : l'offre du joueur le plus proche du personnage local.
                float pres = float.MaxValue;
                foreach (Offre o in _offres.Values)
                {
                    if (o.Locale || o.Corps == null) continue;
                    float dist = Vector2.Distance(joueurLocal.transform.position, o.Corps.transform.position);
                    if (dist < pres) { pres = dist; cible = o; }
                }
            }
            if (cible == null) { Plugin.Logger.LogInfo($"Offer: key {secours} pressed, no offer from another player to accept"); return; }
            Accepter(joueurLocal, cible, "key " + secours);
        }

        private static void Survoler(Offre o, bool dessus)
        {
            o.Survolee = dessus;
            if (o.Texte == null) return;
            o.Texte.text = TexteIcone(o, dessus);
            o.Texte.color = dessus ? new Color(1f, 0.95f, 0.55f, 1f) : Color.white;
        }

        // Contenu de l'icône : pictogramme d'interaction du jeu, nom de l'emote, et au survol la façon d'accepter.
        private static string TexteIcone(Offre o, bool survol)
        {
            bool pictogramme = o.Texte != null && (o.Texte.spriteAsset != null || TMP_Settings.defaultSpriteAsset != null);
            string texte = pictogramme ? $"<size=200%><sprite index=20></size>\n{o.Def.Nom}" : o.Def.Nom;
            if (survol)
            {
                KeyCode secours = Plugin.ToucheAccepter.Value;
                texte += "\n<size=75%>" + (secours != KeyCode.None ? Textes.T("offer_accept_key", secours) : Textes.T("offer_accept")) + "</size>";
            }
            return texte;
        }

        private static void Accepter(Body joueurLocal, Offre o, string moyen)
        {
            string refus = null, loin;
            float distance = o.Corps != null ? Vector2.Distance(joueurLocal.transform.position, o.Corps.transform.position) : float.MaxValue;
            if (o.Acceptee >= 0f) refus = "already_accepted";
            else if (!joueurLocal.conscious) refus = "unconscious";
            else if (EmoteDuo.EnPaire(joueurLocal)) refus = "busy";
            else if ((loin = EmoteDuo.TropLoin(o.Corps, joueurLocal, o.Def)) != null) refus = loin;   // l'offre reste valable : on peut se rapprocher
            else if (EmoteNet.NiveauDuoDe(o.Joueur) < 2) refus = "old_version";
            // Câlin (1.2) : celui qui accepte fait aussi un geste ; on vérifie qu'il le peut AVANT que l'offreur marche.
            string detail = "";
            if (refus == null && o.Def.Partenaire != null)
            {
                if (!joueurLocal.standing) refus = "on_ground";
                else if (joueurLocal.inWater) refus = "in_water";
                else if (joueurLocal.currentClimbable != null) refus = "climbing";
                else if (!joueurLocal.grounded) refus = "in_air";
                else refus = EmotePlayer.RaisonIndisponible(joueurLocal, o.Def.Partenaire, out detail);   // bras, mains libres
            }
            if (refus != null)
            {
                Plugin.Logger.LogInfo($"Offer {o.Def.Id} #{o.Numero} from player {o.Joueur}: acceptance ({moyen}) refused here — {refus}{(detail != "" ? " | " + detail : "")}");
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("cant_accept", Textes.Raison(refus)));
                return;
            }
            Plugin.Logger.LogInfo($"Offer {o.Def.Id} #{o.Numero} from player {o.Joueur}: accepted by the local player ({moyen}, at {distance:F1} units) — {EmoteNet.Instant()}");
            o.Acceptee = Time.time;
            if (!EmoteNet.EnvoyerAuJoueur(CanalAccepte, o.Joueur, new JObject { ["id"] = EmoteNet.IdLocal(), ["offreur"] = o.Joueur, ["n"] = o.Numero }))
                o.Acceptee = -1f;
        }

        // Chez l'offreur : la première acceptation reçue gagne.
        public static void RecevoirAcceptation(JToken payload)
        {
            try
            {
                uint accepteur = payload.Value<uint?>("id") ?? 0u;
                uint offreur = payload.Value<uint?>("offreur") ?? 0u;
                int n = payload.Value<int?>("n") ?? 0;
                Plugin.Logger.LogInfo($"Network: received {CanalAccepte} from player {accepteur}, for offer #{n} from player {offreur}, {EmoteNet.Ecoule(payload)}");
                uint moi = EmoteNet.IdLocal();
                if (offreur != moi || accepteur == moi) return;   // ne nous concerne pas

                Offre o = Locale();
                string refus = null;
                if (o == null || o.Numero != n) refus = "too_late";
                else if (o.Corps == null || !o.Corps.conscious || !o.Corps.standing) refus = "offerer_unable";
                if (refus != null)
                {
                    Plugin.Logger.LogInfo($"Offer #{n}: acceptance from player {accepteur} refused — {refus}");
                    EmoteNet.EnvoyerAuJoueur(CanalRefus, accepteur, new JObject { ["id"] = moi, ["n"] = n, ["raison"] = refus });
                    return;
                }

                // Trop loin pour une courte marche : refus « rapproche-toi », l'offre reste valable jusqu'à son terme.
                Body cible = EmoteNet.CorpsDe(accepteur);
                string loin = EmoteDuo.TropLoin(o.Corps, cible, o.Def);
                if (loin != null)
                {
                    Plugin.Logger.LogInfo($"Offer #{n}: acceptance from player {accepteur} refused — {loin} (the offer stays valid)");
                    EmoteNet.EnvoyerAuJoueur(CanalRefus, accepteur, new JObject { ["id"] = moi, ["n"] = n, ["raison"] = loin });
                    return;
                }

                // Gagné : l'offre est retirée chez tout le monde, puis l'offreur se place (EmoteDuo) avant d'annoncer le départ.
                EmoteDefinition def = o.Def;
                Body corps = o.Corps;
                if (def.AccepteurMarche)
                {
                    // Tope-là : l'accepteur vient se placer (sur sa machine) ; on l'attend, bras levé.
                    Retirer(o, "taken by player " + accepteur, envoyer: true, garderPose: true);
                    EmoteDuo.AttendreVenue(corps, cible, accepteur, def);
                    return;
                }
                Retirer(o, "taken by player " + accepteur, envoyer: true);
                EmoteDuo.Preparer(corps, cible, accepteur, def, n);
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable acceptance ({ex.Message})"); }
        }

        // Chez l'offreur, une fois placé (voir EmoteDuo) : le départ est annoncé à tous et le geste commence ici.
        internal static void Partir(Body corps, Body cible, uint accepteur, EmoteDefinition def, int n)
        {
            uint moi = EmoteNet.IdLocal();
            int tick = EmoteNet.TickLocal();
            int depart = tick < 0 ? -1 : (tick + MargeDepart) % 65536;
            Plugin.Logger.LogInfo($"Two-player emote {def.Id} #{n}: start, player {moi} (offerer) with player {accepteur}; start tick sent {depart} (not used yet)");
            EmoteNet.EnvoyerAuxPairsDuo(CanalDepart, new JObject { ["id"] = moi, ["avec"] = accepteur, ["emote"] = def.Id, ["n"] = n, ["depart"] = depart, ["par"] = moi });
            EmoteDuo.Demarrer(corps, cible, moi, accepteur, def, offreurLocal: true, origine: "two-player with player " + accepteur);
        }

        // Chez l'accepteur, une fois placé devant l'offreur (« accepteurMarche », tope-là) : c'est lui qui annonce le départ.
        // Le message garde la forme habituelle (« id » = l'offreur, « avec » = l'accepteur) ; « par » dit qui l'envoie.
        internal static void PartirAccepteur(Body moi, Body offreur, uint idOffreur, EmoteDefinition def, int n)
        {
            uint id = EmoteNet.IdLocal();
            int tick = EmoteNet.TickLocal();
            int depart = tick < 0 ? -1 : (tick + MargeDepart) % 65536;
            Plugin.Logger.LogInfo($"Two-player emote {def.Id} #{n}: start, player {idOffreur} (offerer) with player {id} (us, in position); start tick sent {depart} (not used yet)");
            EmoteNet.EnvoyerAuxPairsDuo(CanalDepart, new JObject { ["id"] = idOffreur, ["avec"] = id, ["emote"] = def.Id, ["n"] = n, ["depart"] = depart, ["par"] = id });
            EmoteDuo.Demarrer(offreur, moi, idOffreur, id, def, offreurLocal: false, origine: "two-player, player " + idOffreur + " with us");
        }

        // Pose d'attente gardée après la prise de l'offre (machines autres que l'offreur) : filet si ni le départ ni le
        // « stop » de l'offreur n'arrivent, elle s'arrête d'elle-même après ce délai.
        private static readonly List<KeyValuePair<Body, float>> _posesGardees = new List<KeyValuePair<Body, float>>();
        private static readonly Dictionary<Body, EmoteDefinition> _defPosesGardees = new Dictionary<Body, EmoteDefinition>();

        private static void GarderPose(Body corps, EmoteDefinition def)
        {
            _posesGardees.RemoveAll(kv => kv.Key == corps);
            _posesGardees.Add(new KeyValuePair<Body, float>(corps, Time.time + 8f));
            _defPosesGardees[corps] = def.Attente;
        }

        private static void SuivrePosesGardees()
        {
            for (int i = _posesGardees.Count - 1; i >= 0; i--)
            {
                Body corps = _posesGardees[i].Key;
                bool finie = corps == null || !_defPosesGardees.TryGetValue(corps, out EmoteDefinition pose) || EmotePlayer.Courante(corps) != pose;
                if (!finie && Time.time < _posesGardees[i].Value) continue;
                if (!finie) EmotePlayer.Arreter(corps, "offer pose: nothing received, stopped after 8 s", notifier: false);
                if (corps != null) _defPosesGardees.Remove(corps);
                _posesGardees.RemoveAt(i);
            }
        }

        // Chez les autres joueurs (dont l'accepteur) : l'offreur annonce le départ, son geste est joué sur son personnage.
        public static void RecevoirDepart(JToken payload)
        {
            try
            {
                uint offreur = payload.Value<uint?>("id") ?? 0u;
                uint accepteur = payload.Value<uint?>("avec") ?? 0u;
                string emote = payload.Value<string>("emote");
                int n = payload.Value<int?>("n") ?? 0;
                int depart = payload.Value<int?>("depart") ?? -1;
                Plugin.Logger.LogInfo($"Network: received {CanalDepart} from player {offreur} with player {accepteur}, emote {emote}, #{n}, start tick {depart} (not used yet), {EmoteNet.Ecoule(payload)}");
                uint par = payload.Value<uint?>("par") ?? offreur;   // 1.2 : l'accepteur peut annoncer le départ (tope-là)
                uint moi = EmoteNet.IdLocal();
                if (EmoteNet.SessionActive && par == moi) return;   // notre propre annonce
                bool offreurLocal = offreur == moi;
                if (offreurLocal && !EmoteDuo.AttendVenue(accepteur))
                {
                    // Nous (l'offreur) avons déjà renoncé : l'accepteur s'arrête, rien ne part.
                    Plugin.Logger.LogInfo($"Two-player emote {emote} #{n}: start from player {accepteur} ignored, we are no longer waiting for them");
                    EmoteNet.EnvoyerAuxPairsDuo(EmoteDuo.CanalRompre, new JObject { ["id"] = moi, ["offreur"] = moi, ["raison"] = "no longer waiting" });
                    return;
                }
                if (accepteur == moi) Plugin.Logger.LogInfo($"Two-player emote {emote} #{n}: our acceptance is confirmed by player {offreur}");

                EmoteDefinition def = EmoteLibrary.Trouver(emote);
                if (def == null || !def.ADeux) { Plugin.Logger.LogInfo($"Start from player {offreur} ignored: two-player emote '{emote}' unknown here"); return; }
                Body corps = offreurLocal && PlayerCamera.main != null ? PlayerCamera.main.body : EmoteNet.CorpsDe(offreur);
                if (corps == null) { Plugin.Logger.LogInfo($"Start from player {offreur} ignored: no displayed character for them"); return; }
                // Filet : si le retrait n'est pas encore arrivé, l'offre est retirée ici.
                if (_offres.TryGetValue(offreur, out Offre o) && !o.Locale) Retirer(o, "start received", envoyer: false);
                // La cible : notre personnage si c'est nous qui avons accepté, sinon celui affiché ici pour l'accepteur.
                Body cible = accepteur == moi && PlayerCamera.main != null ? PlayerCamera.main.body : EmoteNet.CorpsDe(accepteur);
                EmoteDuo.Demarrer(corps, cible, offreur, accepteur, def, offreurLocal: offreurLocal, origine: $"two-player, player {offreur} with player {accepteur}");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable start message ({ex.Message})"); }
        }

        // Chez l'accepteur arrivé trop tard.
        public static void RecevoirRefus(JToken payload)
        {
            try
            {
                uint offreur = payload.Value<uint?>("id") ?? 0u;
                int n = payload.Value<int?>("n") ?? 0;
                string raison = payload.Value<string>("raison") ?? "?";
                Plugin.Logger.LogInfo($"Network: received {CanalRefus} from player {offreur}, offer #{n} ({raison}), {EmoteNet.Ecoule(payload)}");
                if (_offres.TryGetValue(offreur, out Offre o) && !o.Locale) o.Acceptee = -1f;
                // L'offreur a renoncé pendant son placement (offre déjà retirée ici) : message commun aux deux joueurs.
                bool pendantPlacement = EmoteDuo.FinAttente(offreur);
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(pendantPlacement ? Textes.T("duo_cancelled") : Textes.T("accept_failed", Textes.Raison(raison)));
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable refusal ({ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // Icône au-dessus de l'offreur
        // ------------------------------------------------------------------

        // L'icône est un texte d'interface, cloné d'un texte du jeu pour garder sa police, posé à l'écran au-dessus
        // de la tête du personnage. Elle montre le pictogramme d'interaction du jeu (celui de l'infobulle des objets
        // utilisables, « sprite index=20 » de sa police) et, dessous, le nom de l'emote. Rien du jeu n'est copié
        // dans les fichiers du mod.
        private static void PlacerIcone(Offre o, Body joueurLocal)
        {
            PlayerCamera cam = PlayerCamera.main;
            Camera vue = Camera.main;
            if (cam == null || vue == null || cam.radialMenu == null) return;

            bool proche = o.Locale || joueurLocal == null
                          || Vector2.Distance(joueurLocal.transform.position, o.Corps.transform.position) <= RayonAffichage;
            if (o.Icone == null)
            {
                if (!proche) return;
                Creer(o, cam);
                if (o.Icone == null) return;
            }
            if (proche != o.Visible)
            {
                o.Visible = proche;
                o.Icone.gameObject.SetActive(proche);
                Plugin.Logger.LogInfo($"Offer {o.Def.Id} #{o.Numero} from player {o.Joueur}: icon {(proche ? "shown" : $"hidden (more than {RayonAffichage:F0} units away)")}");
            }
            if (!proche) return;
            // Roue ouverte : l'icône de MA propre offre est masquée (elle chevauche le nom au centre ; le contour vert suffit).
            bool cacher = o.Locale && EmoteWheel.Ouverte;
            if (o.Icone.gameObject.activeSelf == cacher) o.Icone.gameObject.SetActive(!cacher);

            Vector3 ecran = vue.WorldToScreenPoint(HautDeLaTete(o.Corps) + Vector3.up * HauteurIcone);
            o.Icone.position = new Vector3(ecran.x, ecran.y, 0f);
        }

        private static void Creer(Offre o, PlayerCamera cam)
        {
            GameObject modele = cam.radialText != null ? cam.radialText.gameObject : null;
            TextMeshProUGUI texte = EmoteWheel.ClonerTexte(modele, cam.radialMenu.parent, "CUEmotes_Offre_" + o.Joueur);
            if (texte == null)
            {
                if (!_iconeDecrite) { _iconeDecrite = true; Plugin.Logger.LogWarning("Offer: no game text to clone, the icon cannot be shown"); }
                return;
            }
            bool pictogramme = texte.spriteAsset != null || TMP_Settings.defaultSpriteAsset != null;
            texte.richText = true;
            texte.enableWordWrapping = false;
            texte.overflowMode = TextOverflowModes.Overflow;
            texte.alignment = TextAlignmentOptions.Bottom;
            o.Texte = texte;
            texte.text = TexteIcone(o, false);
            RectTransform rt = texte.rectTransform;
            rt.pivot = new Vector2(0.5f, 0f);          // le bas du texte est posé au-dessus de la tête
            rt.sizeDelta = new Vector2(300f, 90f);
            rt.SetAsFirstSibling();                    // derrière le reste de l'interface du jeu
            rt.gameObject.SetActive(false);
            o.Icone = rt;
            o.Visible = false;
            if (!_iconeDecrite)
            {
                _iconeDecrite = true;
                Plugin.Logger.LogInfo($"Offer: icon built from a game text (font '{(texte.font != null ? texte.font.name : "?")}', size {texte.fontSize:F0}, interaction pictogram {(pictogramme ? "available" : "unavailable: only the name is shown")})");
            }
        }

        private static Vector3 HautDeLaTete(Body b)
        {
            Limb tete = b.limbs != null && b.limbs.Length > 0 ? b.limbs[0] : null;
            SpriteRenderer sr = tete != null ? tete.GetComponent<SpriteRenderer>() : null;
            if (sr != null) return new Vector3(sr.bounds.center.x, sr.bounds.max.y, 0f);
            return b.transform.position + Vector3.up * 2f;
        }
    }
}
