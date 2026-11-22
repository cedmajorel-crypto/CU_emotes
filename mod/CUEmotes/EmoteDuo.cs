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
            public float Sens;                // câlin : côté figé au départ (+1 = la cible est à droite) ; 0 = suivre les têtes
            // 1.2 (tope-là, « accepteurMarche ») : le marcheur (toujours le joueur local, champ « Offreur ») peut être
            // l'ACCEPTEUR qui vient se placer devant l'offreur (champ « Cible ») ; « Accepteur » est alors l'id de l'offreur.
            public bool MarcheurAccepteur;
            public EmoteDefinition DefMarcheur, DefBut;   // geste du marcheur et geste de l'autre (rôle principal / « partenaire »)
        }

        // Geste à deux en cours, tel que cette machine l'affiche.
        private sealed class Paire
        {
            public Body Offreur, Cible;
            public uint IdOffreur, IdCible;
            public EmoteDefinition Def;
            public bool OffreurLocal, CibleLocale;
            public bool ReleveEcrit;
            public float Sens;            // câlin : côté figé au départ (+1 = la cible est à droite de l'offreur) ; 0 = suivre les têtes
            public float AccroupiOffreur, AccroupiCible;   // « egaliserEpaules » : accroupi voulu (0 à 1) de chacun
            public float DernierJournalAccroupi = -10f;
        }

        // Chez celui qui a accepté : l'offreur est en train de venir (entre « offre prise » et le départ du geste).
        private sealed class Attente
        {
            public uint IdOffreur;
            public Body Offreur;
            public float Fin;            // Time.time au-delà duquel on n'attend plus (filet si aucun message n'arrive)
            // 1.2 (tope-là) : c'est l'OFFREUR (nous) qui attend que l'accepteur vienne se placer. « IdOffreur » = notre id,
            // « Offreur » = le personnage de l'accepteur (vers qui se tourner), « IdAutre » = l'id de l'accepteur.
            public bool CoteOffreur;
            public uint IdAutre;
            public EmoteDefinition Def;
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
            float hMax = HauteurMaxDe(def);
            if (dy > hMax) { Plugin.Logger.LogInfo($"Distance: heights too different ({dy:F1} units, maximum {hMax:F1})"); return "move_closer"; }
            return null;
        }

        // ------------------------------------------------------------------
        // 1. Préparation (machine de l'offreur)
        // ------------------------------------------------------------------

        public static void Preparer(Body offreur, Body cible, uint accepteur, EmoteDefinition def, int numero, bool mannequin = false)
        {
            _marche = new Marche { Offreur = offreur, Cible = cible, Accepteur = accepteur, Def = def, Numero = numero, Debut = Time.time, Mannequin = mannequin, DefMarcheur = def, DefBut = def.Partenaire };
            if (mannequin) CouperContact(offreur, cible);
            // Mode mannequin d'une emote où l'accepteur marche (tope-là) : le mannequin ne peut pas marcher, c'est le joueur
            // qui se place, bras levé (pose d'attente), puis le mannequin lève et tape en décalé.
            if (mannequin && def.Attente != null) EmotePlayer.Demarrer(offreur, def.Attente, locale: true, origine: "offer pose (mannequin)");
            if (def.Partenaire != null && offreur != null && cible != null) _marche.Sens = SensEntre(offreur, cible);
            Plugin.Logger.LogInfo($"Two-player emote {def.Id} #{numero}: offerer moving into position towards player {accepteur} (distance {Vector2.Distance(Centre(offreur), Centre(cible)):F1} units)");
        }

        // Chez l'accepteur (« accepteurMarche », tope-là) : c'est nous qui allons nous placer devant l'offreur.
        public static void PreparerVenue(Body moi, Body offreur, uint idOffreur, EmoteDefinition def, int numero)
        {
            _marche = new Marche { Offreur = moi, Cible = offreur, Accepteur = idOffreur, Def = def, Numero = numero, Debut = Time.time, MarcheurAccepteur = true, DefMarcheur = def.Partenaire, DefBut = def };
            if (moi != null && offreur != null) _marche.Sens = SensEntre(moi, offreur);
            Plugin.Logger.LogInfo($"Two-player emote {def.Id} #{numero}: we accepted, moving into position in front of player {idOffreur} (distance {Vector2.Distance(Centre(moi), Centre(offreur)):F1} units)");
        }

        // Chez l'offreur (« accepteurMarche ») : l'accepteur vient se placer ; on l'attend tourné vers lui, bras levé.
        public static void AttendreVenue(Body offreur, Body accepteur, uint idAccepteur, EmoteDefinition def)
        {
            _attente = new Attente { IdOffreur = EmoteNet.IdLocal(), Offreur = accepteur, Fin = Time.time + DureeMarcheMax + 2.5f, CoteOffreur = true, IdAutre = idAccepteur, Def = def };
            Plugin.Logger.LogInfo($"Two-player emote {def.Id}: offer taken by player {idAccepteur}, they are coming into position (moving cancels)");
        }

        // L'offreur (nous) attend-il encore cet accepteur ?
        public static bool AttendVenue(uint idAccepteur) => _attente != null && _attente.CoteOffreur && _attente.IdAutre == idAccepteur;

        // Ce personnage est-il en train d'être placé par le mod ? (sa pose d'attente n'est alors pas interrompue par la marche)
        public static bool EnMarche(Body b) => b != null && _marche != null && _marche.Offreur == b;

        // Fin de l'attente côté offreur sans geste : on baisse le bras (le « stop » habituel prévient les autres).
        private static void FinVenue(Attente a, string raison, bool prevenir)
        {
            Body moi = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            if (moi != null && a.Def != null && a.Def.Attente != null && EmotePlayer.Courante(moi) == a.Def.Attente)
                EmotePlayer.Arreter(moi, "waiting ended (" + raison + ")");
            Plugin.Logger.LogInfo($"Two-player emote {a.Def?.Id}: we stop waiting for player {a.IdAutre} — {raison}");
            if (prevenir) EmoteNet.EnvoyerAuxPairsDuo(CanalRompre, new JObject { ["id"] = EmoteNet.IdLocal(), ["offreur"] = EmoteNet.IdLocal(), ["raison"] = raison });
        }

        // Point visé pendant la marche, vu du marcheur.
        private static Vector3 PointMarche(Marche m)
        {
            return PointPour(m.Offreur, m.Cible, m.DefMarcheur, m.DefBut, PremiereVisee(m.DefMarcheur), m.Sens);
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
            else if (!EmotePlayer.MesurerBras(m.Offreur, m.DefMarcheur, out Vector3 epaule, out float portee)) echec = "gesture no longer possible";
            else
            {
                EmotePlayer.Relever(m.Offreur);
                EmotePlayer.Relever(m.Cible);   // la cible, telle qu'elle est affichée ici, est debout avant qu'on mesure
                Vector3 tete = PointMarche(m);
                float distance = Vector2.Distance(epaule, tete);
                float dx = tete.x - epaule.x;
                float dy = tete.y - epaule.y;
                float versCible = Mathf.Sign(Centre(m.Cible).x - Centre(m.Offreur).x);
                if (versCible == 0f) versCible = m.Offreur.isRight ? 1f : -1f;
                if (m.Sens != 0f) versCible = m.Sens;   // câlin : côté figé au départ (les têtes se croisent en fin d'approche)

                // L'offreur se tourne d'abord vers la cible (même immobile). Tant que ses membres ne sont pas du bon
                // côté (l'épaule du bras qui caresse doit être devant, vers la cible), on ne mesure rien.
                bool deFace = (m.Offreur.isRight ? 1f : -1f) == versCible;   // lu AVANT le demi-tour : ses membres ne suivent qu'à l'image suivante
                // Emote où les deux s'enlacent (1.2) : la cible doit aussi faire face, sinon son demi-tour la décalerait
                // d'environ une unité après la mesure (leçon de la 0.9.4). Le délai de placement (3 s) borne l'attente.
                if (m.Def.Partenaire != null && (m.Cible.isRight ? 1f : -1f) != -versCible) deFace = false;
                Orienter(m.Offreur, m.Cible, m.Sens);
                if (EstHote() || m.Mannequin) Orienter(m.Cible, m.Offreur, -m.Sens);   // voir Tourner : l'hôte retourne aussi le personnage de l'invité ; un mannequin est local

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
                // Câlin (vise « dos ») : l'écart se règle directement de l'épaule au point visé, pas entre les têtes. La
                // tête mesurée d'un mannequin tourné à droite est ~1 unité à côté de son corps (test du 22/11/2026) :
                // l'offreur placé à droite ne trouvait aucune place.
                EmoteDefinition.Chaine visee = PremiereVisee(m.Def);
                if (visee != null && visee.Vise != "tete") decalage = 0f;
                // Puis (22/11/2026) : écart mesuré d'épaule à épaule. Réglé sur le bord du dos, il collait les corps
                // quand la cible est mince (Milky : 0,35 à 0,47 entre les épaules, contre 0,85 entre deux SAW-01).
                // Puis (22/11/2026, 3e test) : écart mesuré entre les PIVOTS des torses. En marchant, le jeu penche torse
                // et bras vers la souris autour de ce pivot (Body.cs l. 3815, ~12° en regardant à droite, ~0 à gauche) :
                // l'épaule mesurée bougeait, et l'offreur finissait ~0,1 plus près en regardant à droite. Le pivot, lui,
                // ne bouge pas. « decalage » = ce qu'il faut ajouter à l'avance (épaule → point visé) pour avoir l'écart
                // entre pivots ; il est mesuré à la même image, donc l'inclinaison s'annule.
                if (visee != null && visee.Vise != "tete" && m.Def.Partenaire != null)   // « dos » (câlin) et « rencontre » (tope-là)
                    decalage = ((PivotTorseX(m.Cible) - tete.x) - (PivotTorseX(m.Offreur) - epaule.x)) * versCible;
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
                        Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: offerer in position after {Time.time - m.Debut:F2} s (target point {distance:F2} units from the shoulder: {avance:F2} ahead [allowed {avanceMin:F2} to {avanceMax:F2}], {dy:F2} in height; arm length {portee:F2}; heads {Mathf.Abs(Centre(m.Cible).x - Centre(m.Offreur).x):F2} units apart for {ecartVoulu:F2} wanted{(brasTropCourt ? " (arm too short for this gap)" : "")}; target head width {LargeurTete(m.Cible):F2}; speed {vitesse:F1}{EcartsCalin(m.Offreur, m.Cible, m.Def)})");
                        if (m.MarcheurAccepteur) EmoteOffre.PartirAccepteur(m.Offreur, m.Cible, m.Accepteur, m.Def, m.Numero);
                        else EmoteOffre.Partir(m.Offreur, m.Cible, m.Accepteur, m.Def, m.Numero);
                    }
                }
            }
            if (echec == null) return;

            _marche = null;
            if (m.Offreur != null) m.Offreur.moveDir = Vector2.zero;
            Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: abandoned while getting into position — {echec}");
            if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
            if (m.Def.Attente != null && m.Offreur != null && EmotePlayer.Courante(m.Offreur) == m.Def.Attente)
                EmotePlayer.Arreter(m.Offreur, "positioning abandoned");   // mannequin : la pose d'attente du joueur
            if (m.MarcheurAccepteur)
                // Nous (l'accepteur) renonçons : l'offreur cesse de nous attendre et baisse le bras.
                EmoteNet.EnvoyerAuxPairsDuo(CanalRompre, new JObject { ["id"] = EmoteNet.IdLocal(), ["offreur"] = m.Accepteur, ["raison"] = echec });
            else if (!m.Mannequin) EmoteNet.EnvoyerAuJoueur(EmoteOffre.CanalRefus, m.Accepteur, new JObject { ["id"] = EmoteNet.IdLocal(), ["n"] = m.Numero, ["raison"] = echec });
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
            // Câlin : côtés figés dès le départ (mesurés sur les torses, voir SensEntre), pour le dos visé et les demi-tours.
            // Pris sur le sens de l'offreur, que la marche a tourné vers la cible : au contact, les torses se chevauchent
            // et SensEntre se trompait (Milky, 3 fois sur 3, test du 22/11/2026).
            float sens = def.Partenaire != null ? (offreur.isRight ? 1f : -1f) : 0f;
            EmotePlayer.Viser(offreur, (EmoteDefinition.Chaine c) => cible != null ? PointPour(offreur, cible, def, def.Partenaire, c, sens) : (Vector3?)null);
            Body local = PlayerCamera.main != null ? PlayerCamera.main.body : null;
            // Emote où la cible a son propre geste (câlin) : il part en même temps, visé sur l'offreur. S'il ne peut pas
            // partir (bras pris, au sol...), le geste de l'offreur s'arrête aussi : la paire est une unité.
            if (def.Partenaire != null)
            {
                bool cibleLocaleIci = !offreurLocal && cible == local;
                if (!EmotePlayer.Demarrer(cible, def.Partenaire, locale: cibleLocaleIci, origine: origine + ", partner role"))
                {
                    Plugin.Logger.LogInfo($"Two-player emote {def.Id}: the partner gesture could not start on '{cible.name}', pair cancelled");
                    EmotePlayer.Arreter(offreur, "partner gesture impossible", notifier: offreurLocal);
                    if (cibleLocaleIci) EmoteNet.EnvoyerAuxPairsDuo(CanalRompre, new JObject { ["id"] = idCible, ["offreur"] = idOffreur, ["raison"] = "unable" });
                    return false;
                }
                EmotePlayer.Viser(cible, (EmoteDefinition.Chaine c) => offreur != null ? PointPour(cible, offreur, def.Partenaire, def, c, -sens) : (Vector3?)null);
            }
            else EmotePlayer.Parler(cible, def.PhrasesCible, def.PhraseDelai, def.Id + " (target)");   // caresse : celui qui la reçoit
            if (_attente != null && _attente.IdOffreur == idOffreur) _attente = null;   // l'offreur est arrivé, le geste commence
            _paires.RemoveAll(p => p.Offreur == offreur || p.Cible == cible);
            _paires.Add(new Paire
            {
                Offreur = offreur, Cible = cible, IdOffreur = idOffreur, IdCible = idCible, Def = def,
                OffreurLocal = offreurLocal, CibleLocale = !offreurLocal && cible == local, Sens = sens,
            });
            Plugin.Logger.LogInfo($"Two-player emote {def.Id}: '{offreur.name}' (player {idOffreur}) pets '{cible.name}' (player {idCible}), at {Vector2.Distance(Centre(offreur), Centre(cible)):F1} units{(sens != 0f ? (sens > 0f ? ", sides fixed: target on the right" : ", sides fixed: target on the left") : "")}{EcartsCalin(offreur, cible, def)}");
            return true;
        }

        // Appelé à chaque image pour CHAQUE personnage affiché, avant que le jeu calcule sa pose.
        // La cible d'un geste en cours : yeux fermés, pas d'assise (relevée si elle était assise).
        public static void SuivreCorps(Body b)
        {
            if (_paires.Count == 0 || b == null) return;
            foreach (Paire p in _paires)
            {
                if (p.Def.EgaliserEpaules && (p.Offreur == b || p.Cible == b)) Accroupir(p, b);
                // Câlin : celui qui propose ferme aussi les yeux (« yeuxFermes »).
                if (p.Offreur == b && p.Def.YeuxFermes) { b.eyeCloseTime = Mathf.Max(b.eyeCloseTime, 0.25f); return; }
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

        // « egaliserEpaules » (câlin, 22/11/2026) : le plus grand s'accroupit jusqu'à avoir les épaules au niveau de l'autre.
        // Appelé AVANT HandleVisuals, qui passe crouchAmount à l'animateur ; HandlePhysics, juste avant, l'a ramené
        // vers 0 ou 1 selon « crouching » : on le remplace à chaque image. Réglage par la mesure (épaules affichées à
        // l'image précédente), donc sans connaître la taille des personnages ni l'effet exact de l'accroupi.
        private static void Accroupir(Paire p, Body b)
        {
            bool estOffreur = p.Offreur == b;
            Body autre = estOffreur ? p.Cible : p.Offreur;
            if (autre == null || !b.standing || !b.grounded) return;
            if (!EmotePlayer.MesurerBras(b, estOffreur ? p.Def : p.Def.Partenaire, out Vector3 moi, out _)) return;
            if (!EmotePlayer.MesurerBras(autre, estOffreur ? p.Def.Partenaire : p.Def, out Vector3 lui, out _)) return;
            float ecart = moi.y - lui.y;                     // > 0 : mes épaules sont plus hautes
            float c = estOffreur ? p.AccroupiOffreur : p.AccroupiCible;
            if (Mathf.Abs(ecart) > 0.04f) c = Mathf.Clamp01(c + Mathf.Clamp(ecart * 3f, -1.5f, 1.5f) * Time.deltaTime);
            if (estOffreur) p.AccroupiOffreur = c; else p.AccroupiCible = c;
            if (c > 0.001f) b.crouchAmount = Mathf.Max(b.crouchAmount, c);
            if (c > 0.001f && Time.time - p.DernierJournalAccroupi > 1f)
            {
                p.DernierJournalAccroupi = Time.time;
                Plugin.Logger.LogInfo($"Two-player emote {p.Def.Id}: '{b.name}' ({(estOffreur ? "offerer" : "target")}) crouches {c:F2} (shoulders {ecart:+0.00;-0.00} units from the partner's)");
            }
        }

        // Appelé à chaque image pour le joueur local.
        public static void Tick(Body local)
        {
            try
            {
                SuivreMarche();
                SuivreAttente();
                RetablirContactSiFini();
                for (int i = _paires.Count - 1; i >= 0; i--)
                {
                    Paire p = _paires[i];
                    // Le geste est fini (fin normale, arrêt reçu, interruption de l'offreur) : la paire n'existe plus.
                    // Câlin : si l'un des deux gestes s'est arrêté (stop reçu, interruption), l'autre s'arrête aussi ici.
                    bool partenaireFini = p.Def.Partenaire != null && p.Cible != null && EmotePlayer.Courante(p.Cible) != p.Def.Partenaire;
                    if (p.Offreur == null || p.Cible == null || EmotePlayer.Courante(p.Offreur) != p.Def || partenaireFini)
                    {
                        ArreterPaire(p, "pair ended");
                        _paires.RemoveAt(i);
                        Plugin.Logger.LogInfo($"Two-player emote {p.Def.Id}: pair ended (player {p.IdOffreur} with player {p.IdCible})");
                        continue;
                    }
                    // Le personnage du joueur local reste tourné vers son partenaire pendant tout le geste.
                    if (p.OffreurLocal) Orienter(p.Offreur, p.Cible, p.Sens);
                    else if (p.CibleLocale) Orienter(p.Cible, p.Offreur, -p.Sens);
                    // Sur la machine de l'hôte, les personnages des invités sont retournés ici aussi (voir Tourner).
                    if (EstHote())
                    {
                        if (!p.OffreurLocal) Orienter(p.Offreur, p.Cible, p.Sens);
                        if (!p.CibleLocale) Orienter(p.Cible, p.Offreur, -p.Sens);
                    }
                    if (p.OffreurLocal)
                    {
                        string fin = null;
                        if (RaisonQuitter() != null) fin = "player " + RaisonQuitter();
                        else if (!p.Cible.conscious) fin = "the target lost consciousness";
                        else if (!p.Cible.standing) fin = "the target fell";
                        else if (EmotePlayer.MesurerBras(p.Offreur, p.Def, out Vector3 epaule, out float portee)
                                 && Vector2.Distance(epaule, PointCaresse(p.Cible, p.Def, p.Offreur, p.Sens)) > portee + 1.5f)
                            fin = $"the target moved away ({Vector2.Distance(epaule, PointCaresse(p.Cible, p.Def, p.Offreur, p.Sens)):F2} units for an arm length of {portee:F2})";
                        if (fin != null)
                        {
                            EmotePlayer.Arreter(p.Offreur, fin);   // envoie le « stop » habituel aux autres
                            ArreterPaire(p, fin);                   // câlin : le geste du partenaire s'arrête aussi ici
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
                            // Câlin : notre propre geste s'arrête sans « stop » en plus (« rompre » suffit aux autres).
                            if (p.Def.Partenaire != null && EmotePlayer.Courante(p.Cible) == p.Def.Partenaire)
                                EmotePlayer.Arreter(p.Cible, "pair interrupted: " + fin, notifier: false);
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
                // Tope-là : nous (l'accepteur) venions nous placer devant cet offreur, qui a renoncé.
                if (_marche != null && _marche.MarcheurAccepteur && _marche.Accepteur == cible)
                {
                    Marche m = _marche;
                    _marche = null;
                    if (m.Offreur != null) m.Offreur.moveDir = Vector2.zero;
                    Plugin.Logger.LogInfo($"Two-player emote {m.Def.Id} #{m.Numero}: positioning stopped, player {cible} no longer waits — {raison}");
                    if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
                    return;
                }
                // Tope-là : nous (l'offreur) attendions cet accepteur, qui a renoncé : on baisse le bras.
                if (_attente != null && _attente.CoteOffreur && _attente.IdAutre == cible && offreur == EmoteNet.IdLocal())
                {
                    Attente a = _attente;
                    _attente = null;
                    FinVenue(a, "player " + cible + " gave up: " + raison, prevenir: false);
                    if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
                    return;
                }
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
                    // (tope-là : l'offreur qui renonce envoie « offreur » = lui-même ; si le geste était déjà parti ici, il s'arrête aussi)
                    if (p.IdOffreur != offreur || (p.IdCible != cible && p.IdOffreur != cible)) continue;
                    // Chez l'offreur lui-même, pas de « stop » supplémentaire : tout le monde a reçu ce message.
                    EmotePlayer.Arreter(p.Offreur, "pair interrupted: " + raison, notifier: false);
                    if (p.Def.Partenaire != null && EmotePlayer.Courante(p.Cible) == p.Def.Partenaire)
                        EmotePlayer.Arreter(p.Cible, "pair interrupted: " + raison, notifier: false);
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
            if (_attente.CoteOffreur)
            {
                Attente a = _attente;
                Body moi = PlayerCamera.main != null ? PlayerCamera.main.body : null;
                string fin = null;
                if (Time.time > a.Fin) fin = "the other player did not arrive";
                else if (RaisonQuitter() != null) fin = "cancelled (" + RaisonQuitter() + ")";
                else if (moi == null || a.Def == null || a.Def.Attente == null || EmotePlayer.Courante(moi) != a.Def.Attente) fin = "offer pose interrupted";
                if (fin == null) { Tourner(moi, a.Offreur); return; }
                _attente = null;
                FinVenue(a, fin, prevenir: true);
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("duo_cancelled"));
                return;
            }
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
        internal static Vector3 PointCaresse(Body cible, EmoteDefinition def, Body offreur = null, float sens = 0f)
        {
            EmoteDefinition.Chaine c = PremiereVisee(def);
            if (c != null && c.Vise == "rencontre" && offreur != null) return PointRencontre(offreur, cible, def, def.Partenaire, c, sens);
            return PointVise(cible, c, offreur, sens);
        }

        // Tope-là (1.2, vise « rencontre ») : point COMMUN aux deux personnages, calculé à chaque image sur chaque machine
        // d'après les personnages affichés ; les deux mains y vont, donc elles se rencontrent quelles que soient les tailles.
        //  - largeur : milieu des deux épaules, moins `sens` × « cote » (demi-écart entre les paumes, en unités) : chaque
        //    main s'arrête de son côté ;
        //  - hauteur : haut de la tête la plus basse + « hauteur » (en unités), plafonné pour CHACUN des deux bras à ce
        //    qu'il atteint à 92 % de sa longueur à cette distance.
        // `moi` = celui qui vise, `sens` = +1 si l'autre est à sa droite. Sans mesure d'épaule : milieu des têtes.
        internal static Vector3 PointRencontre(Body moi, Body autre, EmoteDefinition defMoi, EmoteDefinition defAutre, EmoteDefinition.Chaine chaine, float sens)
        {
            float marge = chaine != null && chaine.Caresse != null ? chaine.Caresse.Hauteur : 0.1f;
            float paume = chaine != null && chaine.Caresse != null ? Mathf.Max(0f, chaine.Caresse.Cote) : 0.12f;
            Vector3 teteMoi = HautDeLaTete(moi), teteAutre = HautDeLaTete(autre);
            float y = Mathf.Min(teteMoi.y, teteAutre.y) + marge;
            bool okMoi = EmotePlayer.MesurerBras(moi, defMoi, out Vector3 eMoi, out float rMoi);
            bool okAutre = EmotePlayer.MesurerBras(autre, defAutre, out Vector3 eAutre, out float rAutre);
            if (!okMoi || !okAutre) return new Vector3((teteMoi.x + teteAutre.x) * 0.5f - sens * paume, y, 0f);
            float x = (eMoi.x + eAutre.x) * 0.5f;
            y = Mathf.Min(y, Plafond(eMoi, rMoi, x), Plafond(eAutre, rAutre, x));
            return new Vector3(x - sens * paume, y, 0f);
        }

        // Hauteur la plus haute qu'un bras (épaule `e`, longueur `r`) atteint à 92 % de sa longueur, à l'abscisse `x`.
        private static float Plafond(Vector3 e, float r, float x)
        {
            float rayon = r * 0.92f, dx = Mathf.Abs(x - e.x);
            return dx < rayon ? e.y + Mathf.Sqrt(rayon * rayon - dx * dx) : e.y;
        }

        // Point visé par la chaîne `c` de celui qui vise (`moi`) : rencontre (tope-là) ou point sur l'autre.
        private static Vector3 PointPour(Body moi, Body autre, EmoteDefinition defMoi, EmoteDefinition defAutre, EmoteDefinition.Chaine c, float sens)
        {
            return c != null && c.Vise == "rencontre" ? PointRencontre(moi, autre, defMoi, defAutre, c, sens) : PointVise(autre, c, moi, sens);
        }

        // Première chaîne visée d'une emote (celle qui sert à mesurer le bras et la distance).
        private static EmoteDefinition.Chaine PremiereVisee(EmoteDefinition def)
        {
            if (def != null && def.Chaines != null)
                foreach (EmoteDefinition.Chaine c in def.Chaines)
                    if (c.Vise != null && c.Caresse != null) return c;
            return null;
        }

        // Point visé par une chaîne sur le partenaire. « tete » : sur l'image de la tête (membre 0), « cote » de 0 à 0,5.
        // « dos » (câlin, 1.2) : sur l'image du haut du torse (membre 1), « cote » de 0 à 1 (1 = bord éloigné = le dos).
        // `sens` (câlin) : côté figé au départ, +1 si celui qui vise est à gauche de la cible ; 0 = déduit des têtes.
        internal static Vector3 PointVise(Body cible, EmoteDefinition.Chaine chaine, Body offreur = null, float sens = 0f)
        {
            float hauteur = 0.65f, cote = 0.25f;
            bool dos = chaine != null && chaine.Vise == "dos";
            if (chaine != null && chaine.Caresse != null) { hauteur = Mathf.Clamp01(chaine.Caresse.Hauteur); cote = Mathf.Clamp(chaine.Caresse.Cote, 0f, dos ? 1f : 0.5f); }
            int indice = dos ? 1 : 0;
            Limb tete = cible.limbs != null && cible.limbs.Length > indice ? cible.limbs[indice] : null;
            SpriteRenderer sr = tete != null ? tete.GetComponent<SpriteRenderer>() : null;
            if (sr == null) return cible.transform.position + Vector3.up * 1.5f;
            float x = sr.bounds.center.x;
            if (offreur != null)
            {
                // De quel côté est celui qui caresse ? (d'après les têtes affichées)
                float vers = sens != 0f ? sens : Mathf.Sign(x - HautDeLaTete(offreur).x);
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
        // Câlin (22/11/2026) : les têtes se rejoignent et, buste penché, se croisent ; Tourner, qui compare les têtes,
        // retournait alors un personnage dos à l'autre. `sens` ≠ 0 : côté figé au départ (+1 = regarder à droite).
        private static void Orienter(Body moi, Body vers, float sens)
        {
            if (sens == 0f) { Tourner(moi, vers); return; }
            if (moi == null || !moi.standing) return;
            if ((sens > 0f) != moi.isRight) moi.SwitchDir();
        }

        // Côté de `vers` vu de `de` (+1 = à droite), pour figer les côtés d'un câlin. Mesuré sur le haut du torse,
        // qui suit le corps (la tête mesurée d'un mannequin peut être à ~1 unité du corps, test du 22/11/2026).
        private static float SensEntre(Body de, Body vers)
        {
            float d = TorseX(vers) - TorseX(de);
            if (Mathf.Abs(d) < 0.3f) d = Centre(vers).x - Centre(de).x;
            if (Mathf.Abs(d) < 0.05f) return de.isRight ? 1f : -1f;
            return Mathf.Sign(d);
        }

        // Journal (câlin) : écarts horizontaux entre les pivots des torses et entre les épaules, pour comparer gauche et droite.
        private static string EcartsCalin(Body offreur, Body cible, EmoteDefinition def)
        {
            if (def.Partenaire == null || offreur == null || cible == null) return "";
            float pivots = Mathf.Abs(PivotTorseX(cible) - PivotTorseX(offreur));
            string epaules = EmotePlayer.MesurerBras(offreur, def, out Vector3 a, out _) && EmotePlayer.MesurerBras(cible, def.Partenaire, out Vector3 b, out _)
                ? Mathf.Abs(b.x - a.x).ToString("F2") : "?";
            return $"; torso pivots {pivots:F2} apart, shoulders {epaules} apart (offerer facing {(offreur.isRight ? "right" : "left")})";
        }

        // Pivot du torse (membre n°1) : le point autour duquel le jeu penche torse et bras vers la souris.
        internal static float PivotTorseX(Body b)
        {
            return b.limbs != null && b.limbs.Length > 1 && b.limbs[1] != null ? b.limbs[1].transform.position.x : b.transform.position.x;
        }

        private static float TorseX(Body b)
        {
            Limb torse = b.limbs != null && b.limbs.Length > 1 ? b.limbs[1] : null;
            SpriteRenderer sr = torse != null ? torse.GetComponent<SpriteRenderer>() : null;
            return sr != null ? sr.bounds.center.x : b.transform.position.x;
        }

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
            EmoteDefinition.Chaine c = PremiereVisee(def);
            return c != null ? Mathf.Clamp(c.Caresse.Ecart, 0.3f, 6f) : 4.5f;
        }

        // Différence de hauteur maximale entre les deux personnages (JSON « caresse.hauteurMax », 2 par défaut).
        private static float HauteurMaxDe(EmoteDefinition def)
        {
            EmoteDefinition.Chaine c = PremiereVisee(def);
            return c != null ? Mathf.Clamp(c.Caresse.HauteurMax, 0.2f, HauteurMax) : HauteurMax;
        }

        // Test mannequin seulement (22/11/2026) : Casualties Together supprime les collisions entre joueurs, pas avec un
        // personnage non-joueur. Le mannequin bloquait donc l'offreur à ~1,5 unité et se faisait pousser (câlin, écart 1).
        // On coupe le contact entre les deux personnages de la marche à la fin du geste, comme en coop, puis on le rend.
        private static readonly List<KeyValuePair<Collider2D, Collider2D>> _contactsCoupes = new List<KeyValuePair<Collider2D, Collider2D>>();
        private static Body _contactA, _contactB;

        private static void CouperContact(Body a, Body b)
        {
            RetablirContact();
            if (a == null || b == null) return;
            foreach (Collider2D ca in a.GetComponentsInChildren<Collider2D>(true))
                foreach (Collider2D cb in b.GetComponentsInChildren<Collider2D>(true))
                {
                    if (ca == null || cb == null || Physics2D.GetIgnoreCollision(ca, cb)) continue;   // déjà ignoré : on n'y touchera pas au retour
                    Physics2D.IgnoreCollision(ca, cb, true);
                    _contactsCoupes.Add(new KeyValuePair<Collider2D, Collider2D>(ca, cb));
                }
            _contactA = a; _contactB = b;
            Plugin.Logger.LogInfo($"Mannequin: contact between the two characters disabled ({_contactsCoupes.Count} collider pair(s))");
        }

        private static void RetablirContact()
        {
            if (_contactsCoupes.Count == 0) return;
            int n = 0;
            foreach (var kv in _contactsCoupes)
                if (kv.Key != null && kv.Value != null) { Physics2D.IgnoreCollision(kv.Key, kv.Value, false); n++; }
            _contactsCoupes.Clear();
            _contactA = _contactB = null;
            Plugin.Logger.LogInfo($"Mannequin: contact between the two characters restored ({n} collider pair(s))");
        }

        // Rétablit le contact quand plus rien n'engage les deux personnages (marche abandonnée ou geste fini).
        private static void RetablirContactSiFini()
        {
            if (_contactsCoupes.Count == 0) return;
            if (_contactA != null && _contactB != null && (EnPaire(_contactA) || EnPaire(_contactB))) return;
            RetablirContact();
        }

        // Ce personnage est-il déjà engagé dans une emote à deux (placement, attente ou geste) ?
        public static bool EnPaire(Body b)
        {
            if (b == null) return false;
            if (_marche != null && (_marche.Offreur == b || _marche.Cible == b)) return true;
            if (_attente != null && PlayerCamera.main != null && PlayerCamera.main.body == b) return true;
            foreach (Paire p in _paires) if (p.Offreur == b || p.Cible == b) return true;
            return false;
        }

        // Arrête les deux gestes d'une paire sur cette machine. Si l'un des deux est le joueur local, son « stop »
        // habituel part aux autres (EmotePlayer ne prévient le réseau que pour le joueur local) : ainsi un arrêt
        // décidé ici (ex. le partenaire distant semble avoir bougé) n'est jamais vu d'un seul côté.
        private static void ArreterPaire(Paire p, string raison)
        {
            if (EmotePlayer.Courante(p.Offreur) == p.Def) EmotePlayer.Arreter(p.Offreur, raison);
            if (p.Def.Partenaire != null && EmotePlayer.Courante(p.Cible) == p.Def.Partenaire) EmotePlayer.Arreter(p.Cible, raison);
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
