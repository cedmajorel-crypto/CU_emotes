using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CUEmotes
{
    // Emote à deux, après l'acceptation (étapes 4 et 5 de l'étude ETUDE_DUO_2026-11-13.md).
    //
    // Rôles : l'OFFREUR (celui qui a proposé) fait le geste ; la CIBLE (celui qui a accepté) le reçoit.
    // Chaque machine n'agit que sur le personnage de son joueur — c'est le mod coop qui recopie ensuite sa
    // position, son sens et son regard chez les autres. Rien n'est jamais téléporté.
    //
    //  1. Préparation, sur la machine de l'offreur : son personnage se tourne vers la cible et fait quelques pas
    //     (marche normale du jeu) jusqu'à avoir la tête de la cible à portée de bras. Une touche de déplacement
    //     du joueur annule tout. Quand il est placé, il annonce le « départ » à tout le monde.
    //  2. Geste, sur toutes les machines : le bras de l'offreur vise le haut de la tête de la cible (calcul refait
    //     à chaque image) et la caresse ; la cible se lève si elle était assise, se tourne vers l'offreur, ferme les
    //     yeux. La paire est une unité : si l'un des deux bouge, saute ou tombe, le geste s'arrête pour les deux.
    //
    // Message ajouté : rompre { id, offreur, raison } — la cible prévient qu'elle a repris la main (pendant le
    // placement de l'offreur comme pendant le geste).
    //
    // Quitter à tout moment : chez les deux joueurs, une touche de déplacement ou de saut, le clic d'attaque, le
    // lancer ou l'ouverture de l'inventaire arrêtent l'emote, et la touche passe normalement au jeu.
    // Mode de test seul ([Debug] TestPatAtCursor) : hors session, l'emote se joue tout de suite et la main vise le curseur.
    internal static class EmoteDuo
    {
        public const float MarcheMax = 5f;          // unités du jeu : distance que l'offreur peut parcourir seul pour se placer
        public const float HauteurMax = 2f;         // unités : différence de hauteur au-delà de laquelle on ne tente rien
        private const float DureeMarcheMax = 3f;    // s : au-delà, le placement est abandonné
        private const float ContactLoin = 0.99f;    // la main peut aller jusqu'à 99 % de la longueur du bras
        private const float ContactPres = 0.40f;    // ...et à plus de 40 % (sinon l'offreur recule d'un pas)
        internal const string CanalRompre = Plugin.CanalPrefixe + "rompre";

        // Préparation en cours sur cette machine (l'offreur est le joueur local).
        private sealed class Marche
        {
            public Body Offreur, Cible;
            public uint Accepteur;
            public EmoteDefinition Def;
            public int Numero;
            public float Debut;
            public float Direction;      // -1, 0, +1 : sens de marche demandé au jeu
            public bool Mannequin;       // test seul : la cible est un personnage non-joueur, rien n'est envoyé
            public float PlaceDepuis = -1f;
        }

        // Geste à deux en cours, tel que cette machine l'affiche.
        private sealed class Paire
        {
            public Body Offreur, Cible;
            public uint IdOffreur, IdCible;
            public EmoteDefinition Def;
            public bool OffreurLocal, CibleLocale;
            public bool ReleveEcrit;
        }

        // Chez celui qui a accepté : l'offreur est en train de venir (entre « offre prise » et le départ du geste).
        private sealed class Attente
        {
            public uint IdOffreur;
            public Body Offreur;
            public float Fin;            // Time.time au-delà duquel on n'attend plus (filet si aucun message n'arrive)
        }

        private static Attente _attente;
        private static Marche _marche;
        private static readonly List<Paire> _paires = new List<Paire>();

        // ------------------------------------------------------------------
        // Distances
        // ------------------------------------------------------------------

        // Renvoie null si l'offreur peut rejoindre la cible par une courte marche, sinon le texte à afficher.
        public static string TropLoin(Body offreur, Body cible, EmoteDefinition def)
        {
            if (offreur == null || cible == null) return "no_character";
            float portee = EmotePlayer.MesurerBras(offreur, def, out _, out float p) ? p : 1.5f;
            float dx = Mathf.Abs(Centre(cible).x - Centre(offreur).x);
            float dy = Mathf.Abs(Centre(cible).y - Centre(offreur).y);
            if (dx > portee + MarcheMax) { Plugin.Logger.LogInfo($"Distance: {dx:F1} units, maximum {portee + MarcheMax:F1}"); return "move_closer"; }
            if (dy > HauteurMax) { Plugin.Logger.LogInfo($"Distance: heights too different ({dy:F1} units, maximum {HauteurMax:F1})"); return "move_closer"; }
            return null;
        }

        // ------------------------------------------------------------------
        // 1. Préparation (machine de l'offreur)
        // ------------------------------------------------------------------

        public static void Preparer(Body offreur, Body cible, uint accepteur, EmoteDefinition def, int numero, bool mannequin = false)
        {
            _marche = new Marche { Offreur = offreur, Cible = cible, Accepteur = accepteur, Def = def, Numero = numero, Debut = Time.time, Mannequin = mannequin };
            Plugin.Logger.LogInfo($"Two-player emote {def.Id} #{numero}: offerer moving into position towards player {accepteur} (distance {Vector2.Distance(Centre(offreur), Centre(cible)):F1} units)");
        }

        private static void SuivreMarche()
        {
            Marche m = _marche;
            if (m == null) return;
            string echec = null;
            if (m.Offreur == null || m.Cible == null) echec = "character gone";
            else if (RaisonQuitter() != null) echec = "cancelled (" + RaisonQuitter() + ")";
            else if (!m.Offreur.conscious || !m.Offreur.standing) echec = "the offerer fell";
            else if (!m.Cible.conscious) echec = "the target lost consciousness";
            else if (Time.time - m.Debut > DureeMarcheMax) echec = "could not get into position";
            else if (!EmotePlayer.MesurerBras(m.Offreur, m.Def, out Vector3 epaule, out float portee)) echec = "gesture no longer possible";
            else
            {
                EmotePlayer.Relever(m.Offreur);
                EmotePlayer.Relever(m.Cible);   // la cible, telle qu'elle est affichée ici, est debout avant qu'on mesure
                Vector3 tete = PointCaresse(m.Cible, m.Def, m.Offreur);
                float distance = Vector2.Distance(epaule, tete);
                float dx = tete.x - epaule.x;
                float dy = tete.y - epaule.y;
                float versCible = Mathf.Sign(Centre(m.Cible).x - Centre(m.Offreur).x);
                if (versCible == 0f) versCible = m.Offreur.isRight ? 1f : -1f;

                // L'offreur se tourne d'abord vers la cible (même immobile). Tant que ses membres ne sont pas du bon
                // côté (l'épaule du bras qui caresse doit être devant, vers la cible), on ne mesure rien.
                bool deFace = (m.Offreur.isRight ? 1f : -1f) == versCible;   // lu AVANT le demi-tour : ses membres ne suivent qu'à l'image suivante
                Tourner(m.Offreur, m.Cible);
                if (EstHote()) Tourner(m.Cible, m.Offreur);   // voir Tourner : l'hôte retourne aussi le personnage de l'invité

                // « avance » = distance horizontale de l'épaule au point visé, comptée VERS la cible : négative si la
                // cible est passée derrière l'offreur. Elle doit tomber entre un minimum (les deux personnages ne se
                // chevauchent pas) et un maximum (la main y arrive avec le bras à 90 % de sa longueur, vu la hauteur).
                float avance = dx * versCible;
                float rayon = portee * ContactLoin;
                float carre = rayon * rayon - dy * dy;
                float avanceMax = carre > 0f ? Mathf.Sqrt(carre) : 0f;
                // Écart voulu entre les deux têtes (JSON « caresse.ecart », 2,5 par défaut). L'épaule n'est pas à l'aplomb
                // de la tête : « decalage » = de combien elle est en avant (+) ou en arrière (−). L'avance visée est donc
                // l'écart voulu moins ce décalage, sans dépasser ce que le bras atteint.
                float decalage = (Centre(m.Cible).x - Centre(m.Offreur).x) * versCible - avance;
                float ecartVoulu = EcartVoulu(m.Def);
                float but = Mathf.Min(avanceMax - 0.03f, ecartVoulu - decalage);
                bool brasTropCourt = ecartVoulu - decalage > avanceMax - 0.03f;
                float avanceMin = Mathf.Max(but - 0.20f, 0.6f);
                float avanceHaut = Mathf.Min(avanceMax, but + 0.05f);   // au-delà, encore un petit pas en avant
                float vitesse = Mathf.Abs(m.Offreur.rb.velocity.x);
                bool immobile = m.Offreur.grounded && vitesse < 0.3f;
                // Freinage : le personnage court et glisse un peu après l'ordre d'arrêt. On cesse donc d'avancer d'autant
                // plus tôt qu'il va vite (0,2 s de course), en visant l'intérieur de l'intervalle admis ; sinon il
                // traversait la cible sur son élan et devait faire demi-tour derrière elle.
                float frein = Mathf.Clamp(vitesse * 0.2f, 0.25f, 2f);

                if (!deFace)
                {
                    m.Direction = 0f;                   // demi-tour en cours : on attend l'image suivante
                    m.PlaceDepuis = -1f;
                }
                else if (avanceMax < 0.3f)
                {
                    // Trop haut ou trop bas pour ce bras. On laisse d'abord 0,5 s : la cible finit peut-être de se relever.
                    m.Direction = 0f;
                    m.PlaceDepuis = -1f;
                    if (Time.time - m.Debut > 0.5f) echec = $"head out of reach ({Mathf.Abs(dy):F2} units {(dy > 0f ? "above" : "below")} the shoulder, arm length {portee:F2})";
                }
                else if (avance > but + frein)
                {
                    m.Direction = versCible;            // trop loin : avancer
                    m.PlaceDepuis = -1f;
                }
                else if (avance > avanceHaut)
                {
                    // Presque arrivé : on laisse le personnage finir sur son élan ; s'il s'arrête trop court, un petit pas de plus.
                    m.Direction = immobile ? versCible : 0f;
                    m.PlaceDepuis = -1f;
                }
                else if (avance < avanceMin)
                {
                    m.Direction = -versCible;           // trop près, ou cible passée derrière : s'écarter
                    m.PlaceDepuis = -1f;
                }
                else
                {
                    // Bien placé, face à la cible : on s'arrête, on attend d'être posé et immobile, puis le geste part.
                    m.Direction = 0f;
                    if (m.PlaceDepuis < 0f) m.PlaceDepuis = Time.time;
                    if (immobile || Time.time - m.PlaceDepuis > 0.6f)
                    {
                        _marche = null;
                        Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: offerer in position after {Time.time - m.Debut:F2} s (target point {distance:F2} units from the shoulder: {avance:F2} ahead [allowed {avanceMin:F2} to {avanceMax:F2}], {dy:F2} in height; arm length {portee:F2}; heads {Mathf.Abs(Centre(m.Cible).x - Centre(m.Offreur).x):F2} units apart for {ecartVoulu:F2} wanted{(brasTropCourt ? " (arm too short for this gap)" : "")}; target head width {LargeurTete(m.Cible):F2}; speed {vitesse:F1})");
                        EmoteOffre.Partir(m.Offreur, m.Cible, m.Accepteur, m.Def, m.Numero);
                    }
                }
            }
            if (echec == null) return;

            _marche = null;
            if (m.Offreur != null) m.Offreur.moveDir = Vector2.zero;
            Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: abandoned while getting into position — {echec}");
            if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
            if (!m.Mannequin) EmoteNet.EnvoyerAuJoueur(EmoteOffre.CanalRefus, m.Accepteur, new JObject { ["id"] = EmoteNet.IdLocal(), ["n"] = m.Numero, ["raison"] = echec });
        }

        // ------------------------------------------------------------------
        // 2. Geste (toutes les machines)
        // ------------------------------------------------------------------

        // Lance le geste de l'offreur, visé sur la tête de la cible, et inscrit la paire.
        public static bool Demarrer(Body offreur, Body cible, uint idOffreur, uint idCible, EmoteDefinition def, bool offreurLocal, string origine)
        {
            if (!EmotePlayer.Demarrer(offreur, def, locale: offreurLocal, origine: origine))
            {
                Plugin.Logger.LogInfo($"Two-player emote {def.Id}: the gesture could not start on '{(offreur != null ? offreur.name : "?")}'");
                return false;
            }
            if (cible == null)
            {
                Plugin.Logger.LogInfo($"Two-player emote {def.Id}: no displayed character for the target (player {idCible}), gesture played without aiming");
                return true;
            }
            EmotePlayer.Viser(offreur, () => cible != null ? PointCaresse(cible, def, offreur) : (Vector3?)null);
            Body local = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (_attente != null && _attente.IdOffreur == idOffreur) _attente = null;   // l'offreur est arrivé, le geste commence
            _paires.RemoveAll(p => p.Offreur == offreur || p.Cible == cible);
            _paires.Add(new Paire
            {
                Offreur = offreur, Cible = cible, IdOffreur = idOffreur, IdCible = idCible, Def = def,
                OffreurLocal = offreurLocal, CibleLocale = !offreurLocal && cible == local,
            });
            Plugin.Logger.LogInfo($"Two-player emote {def.Id}: '{offreur.name}' (player {idOffreur}) pets '{cible.name}' (player {idCible}), at {Vector2.Distance(Centre(offreur), Centre(cible)):F1} units");
            return true;
        }

        // Appelé à chaque image pour CHAQUE personnage affiché, avant que le jeu calcule sa pose.
        // La cible d'un geste en cours : yeux fermés, pas d'assise (relevée si elle était assise).
        public static void SuivreCorps(Body b)
        {
            if (_paires.Count == 0 || b == null) return;
            foreach (Paire p in _paires)
            {
                if (p.Cible != b) continue;
                b.eyeCloseTime = Mathf.Max(b.eyeCloseTime, 0.25f);   // réglage du jeu : yeux fermés tant qu'il est positif
                if (EmotePlayer.Relever(b) && !p.ReleveEcrit)
                {
                    p.ReleveEcrit = true;
                    Plugin.Logger.LogInfo($"Two-player emote {p.Def.Id}: target '{b.name}' was sitting, stood up");
                }
                return;
            }
        }

        // Appelé à chaque image pour le joueur local.
        public static void Tick(Body local)
        {
            try
            {
                SuivreMarche();
                SuivreAttente();
                for (int i = _paires.Count - 1; i >= 0; i--)
                {
                    Paire p = _paires[i];
                    // Le geste est fini (fin normale, arrêt reçu, interruption de l'offreur) : la paire n'existe plus.
                    if (p.Offreur == null || p.Cible == null || EmotePlayer.Courante(p.Offreur) != p.Def)
                    {
                        _paires.RemoveAt(i);
                        Plugin.Logger.LogInfo($"Two-player emote {p.Def.Id}: pair ended (player {p.IdOffreur} with player {p.IdCible})");
                        continue;
                    }
                    // Le personnage du joueur local reste tourné vers son partenaire pendant tout le geste.
                    if (p.OffreurLocal) Tourner(p.Offreur, p.Cible);
                    else if (p.CibleLocale) Tourner(p.Cible, p.Offreur);
                    // Sur la machine de l'hôte, les personnages des invités sont retournés ici aussi (voir Tourner).
                    if (EstHote())
                    {
                        if (!p.OffreurLocal) Tourner(p.Offreur, p.Cible);
                        if (!p.CibleLocale) Tourner(p.Cible, p.Offreur);
                    }
                    if (p.OffreurLocal)
                    {
                        string fin = null;
                        if (RaisonQuitter() != null) fin = "player " + RaisonQuitter();
                        else if (!p.Cible.conscious) fin = "the target lost consciousness";
                        else if (!p.Cible.standing) fin = "the target fell";
                        else if (EmotePlayer.MesurerBras(p.Offreur, p.Def, out Vector3 epaule, out float portee)
                                 && Vector2.Distance(epaule, PointCaresse(p.Cible, p.Def, p.Offreur)) > portee + 1.5f)
                            fin = $"the target moved away ({Vector2.Distance(epaule, PointCaresse(p.Cible, p.Def, p.Offreur)):F2} units for an arm length of {portee:F2})";
                        if (fin != null)
                        {
                            EmotePlayer.Arreter(p.Offreur, fin);   // envoie le « stop » habituel aux autres
                            _paires.RemoveAt(i);                    // les commandes sont rendues au joueur tout de suite
                        }
                    }
                    else if (p.CibleLocale)
                    {
                        string fin = null;
                        // Codes envoyés à l'autre joueur, qui les traduit dans sa langue (Textes.Autre).
                        if (RaisonQuitter() != null) fin = RaisonQuitter();
                        else if (!local.grounded) fin = "jumped";
                        else if (!local.standing) fin = "fell";
                        else if (!local.conscious) fin = "unconscious";
                        if (fin != null)
                        {
                            Plugin.Logger.LogInfo($"Two-player emote {p.Def.Id}: interrupted by the target (local player) — {fin}");
                            EmoteNet.EnvoyerAuxPairsDuo(CanalRompre, new JObject { ["id"] = p.IdCible, ["offreur"] = p.IdOffreur, ["raison"] = fin });
                            EmotePlayer.Arreter(p.Offreur, "pair interrupted: " + fin, notifier: false);
                            _paires.RemoveAt(i);                    // les commandes sont rendues au joueur tout de suite
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Two-player emote: error, pairs dropped ({ex.GetType().Name}: {ex.Message})");
                Reinitialiser();
            }
        }

        // La cible a bougé : chez tout le monde, le geste de l'offreur s'arrête.
        public static void RecevoirRompre(JToken payload)
        {
            try
            {
                uint cible = payload.Value<uint?>("id") ?? 0u;
                uint offreur = payload.Value<uint?>("offreur") ?? 0u;
                string raison = payload.Value<string>("raison") ?? "?";
                Plugin.Logger.LogInfo($"Network: received {CanalRompre} from player {cible}, gesture of player {offreur} ({raison}), {EmoteNet.Ecoule(payload)}");
                if (EmoteNet.SessionActive && cible == EmoteNet.IdLocal()) return;   // notre propre message
                // L'offreur (nous) était en train de se placer : il s'arrête aussitôt.
                if (_marche != null && _marche.Accepteur == cible && offreur == EmoteNet.IdLocal())
                {
                    Marche m = _marche;
                    _marche = null;
                    if (m.Offreur != null) m.Offreur.moveDir = Vector2.zero;
                    Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: positioning stopped, player {cible} took back control — {raison}");
                    if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
                    return;
                }
                foreach (Paire p in _paires)
                {
                    if (p.IdOffreur != offreur || p.IdCible != cible) continue;
                    // Chez l'offreur lui-même, pas de « stop » supplémentaire : tout le monde a reçu ce message.
                    EmotePlayer.Arreter(p.Offreur, "pair interrupted: " + raison, notifier: false);
                    if (p.OffreurLocal && PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_interrupted", Textes.Autre(raison)));
                    return;
                }
                Plugin.Logger.LogInfo($"Network: no gesture of player {offreur} with player {cible} to stop here");
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Network: unreadable break message ({ex.Message})"); }
        }

        // ------------------------------------------------------------------
        // Commandes du joueur local pendant la préparation et le geste
        // ------------------------------------------------------------------

        // Appelé à la place de PlayerCamera.HandleInput (voir EmoteWheel.AvantHandleInput). Renvoie true si le mod
        // tient les commandes pour cette image : marche automatique, ou immobilité, et regard tourné vers le partenaire
        // (le jeu oriente le personnage du côté où il regarde). La touche « pause » rend toujours la main au jeu.
        public static bool ControlerEntrees(PlayerCamera cam)
        {
            if (cam == null || cam.body == null) return false;
            if (Input.GetKeyDown(KeyBinds.GetBind("pause"))) return false;
            // Le joueur reprend la main (déplacement, saut, attaque, lancer, inventaire) : la touche va au jeu dès cette
            // image, et Tick arrête l'emote dans la même image.
            if (RaisonQuitter() != null) return false;
            Body b = cam.body;
            if (_marche != null && _marche.Offreur == b && _marche.Cible != null)
            {
                b.moveDir = new Vector2(_marche.Direction, 0f);
                b.targetLookPos = HautDeLaTete(_marche.Cible);
                return true;
            }
            foreach (Paire p in _paires)
            {
                Body partenaire = p.OffreurLocal && p.Offreur == b ? p.Cible : (p.CibleLocale && p.Cible == b ? p.Offreur : null);
                if (partenaire == null) continue;
                b.moveDir = Vector2.zero;
                b.targetLookPos = HautDeLaTete(partenaire);
                return true;
            }
            return false;
        }

        // Le joueur reprend-il la main ? Renvoie ce qu'il fait (pour le journal), ou null.
        // Touches du jeu (celles réglées dans ses options) : gauche, droite, haut, bas, saut, attaque, lancer, inventaire.
        private static string RaisonQuitter()
        {
            if (Input.GetKey(KeyBinds.GetBind("left")) || Input.GetKey(KeyBinds.GetBind("right"))
                || Input.GetKey(KeyBinds.GetBind("up")) || Input.GetKey(KeyBinds.GetBind("down"))) return "moved";
            if (Input.GetKey(KeyBinds.GetBind("jump"))) return "jumped";
            if (Input.GetKey(KeyBinds.GetBind("attack"))) return "attacked";
            if (Input.GetKey(KeyBinds.GetBind("throw"))) return "threw";
            if (Input.GetKeyDown(KeyBinds.GetBind("toggleinventory"))) return "inventory";
            return null;
        }

        // ------------------------------------------------------------------
        // Chez celui qui a accepté, pendant que l'offreur vient vers lui
        // ------------------------------------------------------------------

        // Appelé quand l'offreur confirme que notre acceptation est prise (retrait de l'offre « prise par » nous).
        public static void AttendreArrivee(uint idOffreur, Body corpsOffreur)
        {
            _attente = new Attente { IdOffreur = idOffreur, Offreur = corpsOffreur, Fin = Time.time + DureeMarcheMax + 1.5f };
            string nom = corpsOffreur != null ? corpsOffreur.name : "";
            if (nom.StartsWith("Body_")) nom = nom.Substring(5);
            if (nom == "") nom = Textes.T("player_n", idOffreur);
            Plugin.Logger.LogInfo($"Two-player emote: acceptance taken by player {idOffreur}, they are coming into position (moving cancels)");
            if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("accepted_coming", nom));
        }

        // L'offreur a renoncé (refus reçu) : plus rien à attendre.
        // Renvoie true si on attendait bien cet offreur.
        public static bool FinAttente(uint idOffreur)
        {
            if (_attente == null || _attente.IdOffreur != idOffreur) return false;
            _attente = null;
            return true;
        }

        private static void SuivreAttente()
        {
            if (_attente == null) return;
            if (Time.time > _attente.Fin) { _attente = null; return; }
            string raison = RaisonQuitter();
            if (raison == null)
            {
                // En attendant l'offreur : notre personnage se lève s'il était assis et se tourne vers lui.
                Body moi = PlayerCamera.main != null ? PlayerCamera.main.body : null;
                EmotePlayer.Relever(moi);
                Tourner(moi, _attente.Offreur);
                return;
            }
            uint offreur = _attente.IdOffreur;
            _attente = null;
            Plugin.Logger.LogInfo($"Two-player emote: cancelled before the gesture by the local player ({raison}), player {offreur} notified");
            EmoteNet.EnvoyerAuxPairsDuo(CanalRompre, new JObject { ["id"] = EmoteNet.IdLocal(), ["offreur"] = offreur, ["raison"] = raison });
            if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
        }

        // ------------------------------------------------------------------
        // Mode de test seul : la main vise le curseur
        // ------------------------------------------------------------------

        // Renvoie true si la demande a été traitée ici (réglage actif et pas de session coop).
        public static bool TestSolo(Body joueur, EmoteDefinition def)
        {
            if (Plugin.TestCaresse == null || !Plugin.TestCaresse.Value || EmoteNet.SessionActive) return false;
            if (EmotePlayer.Courante(joueur) == def) { EmotePlayer.Arreter(joueur, "re-selected (solo test)"); return true; }
            string refus = EmotePlayer.RaisonRefus(joueur, def, out string detail);
            if (refus != null)
            {
                Plugin.Logger.LogInfo($"Solo test {def.Id}: refused — {refus} | {detail}");
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("cant_emote", Textes.Raison(refus)));
                return true;
            }
            if (!EmotePlayer.Demarrer(joueur, def, locale: true, origine: "solo test, hand aims at the cursor")) return true;
            EmotePlayer.Viser(joueur, () =>
            {
                Camera vue = Camera.main;
                if (vue == null) return null;
                Vector3 p = vue.ScreenToWorldPoint(Input.mousePosition);
                p.z = 0f;
                return p;
            });
            return true;
        }

        // ------------------------------------------------------------------

        public static void Reinitialiser()
        {
            _marche = null;
            _attente = null;
            _paires.Clear();
        }

        // Point de la tête où la main doit se poser : au milieu en largeur, et à la hauteur réglée dans le JSON
        // (« caresse.hauteur » : 0 = bas de l'image de la tête, 1 = tout en haut ; 0,7 par défaut, sous les oreilles).
        // `offreur` (facultatif) : celui qui caresse ; la main se pose alors sur le côté de la tête tourné vers lui
        // (« caresse.cote » : 0 = bord de la tête de son côté, 0,5 = milieu ; 0,25 par défaut).
        internal static Vector3 PointCaresse(Body cible, EmoteDefinition def, Body offreur = null)
        {
            float hauteur = 0.65f, cote = 0.25f;
            if (def != null && def.Chaines != null)
                foreach (EmoteDefinition.Chaine c in def.Chaines)
                    if (c.Vise != null && c.Caresse != null) { hauteur = Mathf.Clamp01(c.Caresse.Hauteur); cote = Mathf.Clamp(c.Caresse.Cote, 0f, 0.5f); break; }
            Limb tete = cible.limbs != null && cible.limbs.Length > 0 ? cible.limbs[0] : null;
            SpriteRenderer sr = tete != null ? tete.GetComponent<SpriteRenderer>() : null;
            if (sr == null) return cible.transform.position + Vector3.up * 1.5f;
            float x = sr.bounds.center.x;
            if (offreur != null)
            {
                // De quel côté est celui qui caresse ? (d'après les têtes affichées)
                float vers = Mathf.Sign(x - HautDeLaTete(offreur).x);
                if (vers != 0f) x -= vers * sr.bounds.extents.x * (1f - 2f * cote);
            }
            return new Vector3(x, Mathf.Lerp(sr.bounds.min.y, sr.bounds.max.y, hauteur), 0f);
        }

        // Tourne un personnage vers un autre. Le jeu ne retourne un personnage que lorsqu'il marche ou attaque :
        // immobile, il faut le lui demander.
        // Qui a le droit de le faire ? Dans Casualties Together, l'hôte diffuse le sens de tous les personnages, mais
        // un invité n'envoie PAS le sien à l'hôte : l'hôte le déduit du regard et de la marche. Un invité qui se
        // retourne sur place n'était donc pas vu retourné chez l'hôte (constaté le 14/11/2026). Règle :
        //  - chaque machine retourne le personnage de son propre joueur ;
        //  - l'hôte retourne en plus, chez lui, les personnages des invités engagés dans une emote à deux — et comme
        //    c'est lui qui diffuse le sens, les autres invités le voient aussi ;
        //  - un invité ne retourne jamais le personnage d'un autre : l'hôte le remettrait dans l'autre sens aussitôt.
        private static void Tourner(Body moi, Body vers)
        {
            if (moi == null || vers == null || !moi.standing) return;
            float ecart = Centre(vers).x - Centre(moi).x;
            if (Mathf.Abs(ecart) < 0.05f) return;
            if ((ecart > 0f) != moi.isRight) moi.SwitchDir();
        }

        // Position d'un personnage à l'écran : son torse (membre n°1, celui que le jeu prend comme pivot des bras).
        // L'objet « Body » lui-même ne suit pas exactement le personnage affiché : le 14/11/2026 il donnait deux
        // personnages à 0,4 unité l'un de l'autre alors que l'épaule de l'un était à 1,5 unité de la tête de l'autre.
        // (0.9.7) En largeur : le milieu de la tête affichée. En hauteur : l'objet « Body », qui suit le sol. Le torse,
        // essayé en 0.9.6, donnait 2 unités d'écart de hauteur entre deux personnages au même niveau (l'un assis ?)
        // et faisait refuser toutes les acceptations.
        internal static Vector3 Centre(Body b)
        {
            return new Vector3(HautDeLaTete(b).x, b.transform.position.y, 0f);
        }

        // Largeur de l'image de la tête d'un personnage (pour le journal).
        private static float LargeurTete(Body b)
        {
            Limb tete = b.limbs != null && b.limbs.Length > 0 ? b.limbs[0] : null;
            SpriteRenderer sr = tete != null ? tete.GetComponent<SpriteRenderer>() : null;
            return sr != null ? sr.bounds.size.x : 0f;
        }

        // Écart voulu entre les têtes au début du geste (JSON « caresse.ecart »).
        private static float EcartVoulu(EmoteDefinition def)
        {
            if (def != null && def.Chaines != null)
                foreach (EmoteDefinition.Chaine c in def.Chaines)
                    if (c.Vise != null && c.Caresse != null) return Mathf.Clamp(c.Caresse.Ecart, 1f, 6f);
            return 4.5f;
        }

        // Cette machine est-elle l'hôte de la session coop ? (false hors session ou en cas de doute)
        private static bool EstHote()
        {
            try { return EmoteNet.SessionActive && CUCoreLib.Networking.MultiplayerApi.IsHost; }
            catch { return false; }
        }

        internal static Vector3 HautDeLaTete(Body b)
        {
            Limb tete = b.limbs != null && b.limbs.Length > 0 ? b.limbs[0] : null;
            SpriteRenderer sr = tete != null ? tete.GetComponent<SpriteRenderer>() : null;
            if (sr != null) return new Vector3(sr.bounds.center.x, sr.bounds.max.y, 0f);
            return b.transform.position + Vector3.up * 2f;
        }
    }
}
