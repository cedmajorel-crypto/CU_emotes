using UnityEngine;

namespace CUEmotes
{
    // Point d'entrée unique pour « le joueur demande une emote », utilisé par les touches directes et par la roue.
    // Le réseau ne voit aucune différence entre les deux.
    internal static class Commande
    {
        // Emote demandée en l'air : au lieu de la refuser, on la garde un instant et on la lance à l'atterrissage.
        public const float AttenteMax = 1f;            // s : au-delà, la demande est abandonnée avec le message habituel
        private static EmoteDefinition _attente;
        private static int _attenteCorps;
        private static float _attenteFin;

        // raisonArret : texte écrit dans le journal quand on redemande l'emote déjà en cours (ce qui l'arrête).
        public static void Demander(Body joueur, EmoteDefinition def, string raisonArret)
        {
            if (joueur == null || def == null) return;
            _attente = null;   // une nouvelle demande remplace celle qui attendait
            EmoteWheel.DerniereEmote = def.Id;   // appui court sur la touche de la roue ([Wheel] QuickReplay)

            // Mode de test « mannequin » ([Debug] TestDummy, seulement quand aucun autre joueur n'a le mod).
            if (Plugin.TestMannequin != null && Plugin.TestMannequin.Value && EmoteNet.NombrePairs == 0)
            {
                Mannequin(joueur, def);
                return;
            }

            // Emote à deux : on ne joue rien, on fait (ou on annule) une offre aux joueurs proches.
            if (def.ADeux) { EmoteOffre.Demander(joueur, def); return; }

            if (EmotePlayer.EstActive(joueur))
            {
                // Même emote : on arrête. Autre emote : on arrête l'ancienne et la nouvelle démarre directement.
                if (EmotePlayer.Courante(joueur) == def)
                {
                    EmotePlayer.Arreter(joueur, raisonArret);
                    return;
                }
                EmotePlayer.Arreter(joueur, "replaced by " + def.Id);
            }

            string refus = EmotePlayer.RaisonRefus(joueur, def, out string detail);
            if (refus == null)
            {
                // Joue l'emote (et l'annonce aux autres joueurs en coop ; en mode boucle, l'envoi précède le jeu).
                EmoteNet.Declencher(joueur, def);
            }
            else if (refus == EmotePlayer.RefusEnLAir)
            {
                _attente = def;
                _attenteCorps = joueur.GetInstanceID();
                _attenteFin = Time.time + AttenteMax;
                Plugin.Detail($"Emote {def.Id}: requested in the air, waiting for landing ({AttenteMax:F0} s max)");
            }
            else
            {
                Refuser(joueur, def, refus, detail);
            }
        }

        // À chaque image, pour le joueur local : la demande en attente part dès que le personnage est posé et immobile.
        public static void Tick(Body joueur)
        {
            if (_attente == null) return;
            if (joueur == null || joueur.GetInstanceID() != _attenteCorps) { _attente = null; return; }

            EmoteDefinition def = _attente;
            string refus = EmotePlayer.RaisonRefus(joueur, def, out string detail);
            // Encore en l'air, ou en train de glisser juste après l'atterrissage : on attend, jusqu'à la limite.
            bool patienter = refus == EmotePlayer.RefusEnLAir || refus == EmotePlayer.RefusEnMouvement;
            if (patienter && Time.time < _attenteFin) return;

            _attente = null;
            if (refus == null)
            {
                Plugin.Detail($"Emote {def.Id}: landed, starting the pending emote");
                EmoteNet.Declencher(joueur, def);
            }
            else
            {
                Refuser(joueur, def, refus, patienter ? $"{detail} (still after waiting {AttenteMax:F0} s)" : detail);
            }
        }

        // ------------------------------------------------------------------
        // Mode de test « mannequin »
        // ------------------------------------------------------------------

        private const float RayonMannequin = 30f;   // unités du jeu : au-delà, aucun personnage n'est retenu

        // Joue l'emote sur le personnage non-joueur le plus proche (jamais sur un autre joueur : ce mode n'existe que
        // quand on est seul à avoir le mod). Une emote à deux est faite par le joueur sur ce personnage, avec le
        // placement et le geste habituels ; rien n'est envoyé sur le réseau.
        private static void Mannequin(Body joueur, EmoteDefinition def)
        {
            Body mannequin = null;
            float proche = RayonMannequin;
            foreach (Body b in UnityEngine.Object.FindObjectsOfType<Body>())
            {
                if (b == null || b == joueur) continue;
                float d = Vector2.Distance(EmoteDuo.HautDeLaTete(b), EmoteDuo.HautDeLaTete(joueur));
                if (d < proche) { proche = d; mannequin = b; }
            }
            if (mannequin == null)
            {
                Plugin.Detail($"Mannequin: no non-player character within {RayonMannequin:F0} units");
                if (PlayerCamera.main != null) PlayerCamera.main.DoAlert("Mannequin: no character nearby (console: spawncharacter 1 cursor)");
                return;
            }

            if (def.ADeux)
            {
                if (EmotePlayer.EstActive(joueur)) { EmotePlayer.Arreter(joueur, "re-selected (mannequin)"); return; }
                string loin = EmoteDuo.TropLoin(joueur, mannequin, def);
                if (loin != null)
                {
                    Plugin.Detail($"Mannequin: {def.Id} on '{mannequin.name}' refused — {loin}");
                    if (PlayerCamera.main != null) PlayerCamera.main.DoAlert("Mannequin: " + Textes.Raison(loin));
                    return;
                }
                Plugin.Detail($"Mannequin: {def.Id} by the player on '{mannequin.name}' (charType={mannequin.charType}, standing={mannequin.standing}, at {proche:F1} units)");
                EmoteDuo.Preparer(joueur, mannequin, 0u, def, 0, mannequin: true);
                return;
            }

            if (EmotePlayer.Courante(mannequin) == def) { EmotePlayer.Arreter(mannequin, "re-selected (mannequin)", notifier: false); return; }
            Plugin.Detail($"Mannequin: {def.Id} on '{mannequin.name}' (charType={mannequin.charType}, standing={mannequin.standing}, conscious={mannequin.conscious}, at {proche:F1} units)");
            if (!EmotePlayer.Demarrer(mannequin, def, locale: false, origine: "mannequin test") && PlayerCamera.main != null)
                PlayerCamera.main.DoAlert("Mannequin: the emote could not start (see the log)");
        }

        // Fin de partie : plus rien n'attend.
        public static void Oublier() { _attente = null; }

        private static void Refuser(Body joueur, EmoteDefinition def, string refus, string detail)
        {
            // Journal : raison + valeur exacte qui l'a déclenchée + contenu des emplacements (à rapporter en cas de doute).
            Plugin.Detail($"Emote {def.Id}: refused — {refus} | {detail} | {EmotePlayer.DecrireEmplacements(joueur)}");
            if (PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("cant_emote", Textes.Raison(refus))); // message du jeu en bas de l'écran (≈ 6 s)
        }
    }
}
