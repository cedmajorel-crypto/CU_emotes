using System.Collections.Generic;
using UnityEngine;

namespace CUEmotes
{
    // Emotes qui déclenchent une routine du JEU au lieu d'une pose (champ « action » du JSON) : « ebrouer », « asseoir ».
    //
    // « ebrouer » : lance Body.WaterShake, l'ébrouement que le jeu fait déjà tout seul (Body.HandleDogWaterShaking) :
    // son « dogshake », tremblement des membres pendant 1 s, humidité −25 au total. Le jeu le refait toutes les 12 s tant
    // que le personnage est mouillé à plus de 30, a froid (< 36,6 °C) et n'est pas dans l'eau.
    // Règles de l'emote :
    //  - pas de délai : séchage proportionnel, 35 % de l'humidité au-dessus de 30 (100 → 75,5 → 59,6 → 49,2 → 42,5…,
    //    toujours moins que le chiffon qui divise par deux) et 5 points d'endurance du jeu par ébrouement ; après le nôtre, le compteur du jeu repart
    //    de zéro, il ne s'ébroue donc pas une seconde fois juste derrière ; l'ébrouement automatique reste inchangé ;
    //  - refus si un ébrouement (du jeu ou de nous, noté par un patch) est déjà en cours ou si le personnage est dans l'eau ;
    //  - séchage seulement au-dessus de 30 d'humidité, comme le jeu ; à 30 ou moins : animation seule, sans séchage (humidité
    //    de départ maintenue pendant l'ébrouement) ni coût d'endurance, et message pour le joueur local : « déjà sec » à 5
    //    ou moins (plus d'icône « mouillé » dans le jeu), « presque sec » au-dessus ;
    //    même chose au-dessus de 30 si la secousse retirerait moins de 0,5 (humidité sous ~31,4) ;
    //  - jeu complet : seulement pour les personnages à fourrure (Body.hasFur, absent de la démo : voir Compat).
    // En coop, chaque machine qui reçoit « cuemotes.start » lance l'ébrouement sur le corps qu'elle affiche. Together
    // recopie l'humidité de l'hôte sur tous les PC : seul le séchage fait chez l'hôte compte.
    internal static class EmoteActions
    {
        public const string Ebrouer = "ebrouer";
        public const float DureeEbrouement = 1f;    // Body.WaterShake : boucle de 1 s
        public const float SeuilSechage = 30f;      // Body.HandleDogWaterShaking : wetness > 30
        private const float SeuilIcone = 5f;        // MoodleManager : icône « mouillé » seulement au-dessus de 5 → « déjà sec »

        // Dernier ébrouement (du jeu ou de nous) par personnage : Time.time au départ. Clé = id d'instance du Body.
        private static readonly Dictionary<int, float> _dernier = new Dictionary<int, float>();

        // Ébrouements sans séchage en cours : humidité à ne pas laisser descendre, jusqu'à l'instant « Fin ».
        private struct Plancher { public float Valeur; public float Fin; }
        private static readonly Dictionary<int, Plancher> _planchers = new Dictionary<int, Plancher>();

        // « asseoir » : le jeu assoit tout seul un personnage resté immobile plus de 12 s (Body.idleTime > 12 dans
        // Body.HandleVisuals : animations « ExperimentSit » et « ArmsSit »). L'emote tient ce compteur au-dessus de 12 :
        // c'est le jeu qui fait asseoir. Elle tourne en boucle jusqu'à un mouvement, un arrêt demandé ou une relance ;
        // à l'arrêt le personnage est relevé comme quand on se remet à marcher. Purement visuel, comme dans le jeu.
        public const string Asseoir = "asseoir";
        public const float SeuilAssise = 12f;          // Body.HandleVisuals : idleTime > 12
        private const float InactiviteAssise = 12.5f;  // valeur tenue pendant l'emote
        private const float InactiviteMasquee = 11.9f; // valeur vue par le jeu quand l'assise automatique est coupée

        public static bool Connue(string action) => action == Ebrouer || action == Asseoir;
        public static bool EstAssise(EmoteDefinition def) => def != null && def.Action == Asseoir;

        // Raison de refus propre à l'action (null = rien à redire). Appelé par EmotePlayer.RaisonRefus.
        public static string RaisonRefus(Body b, EmoteDefinition def, out string detail)
        {
            detail = "";
            if (b == null || def == null) return null;
            if (def.Action == Asseoir)
            {
                // Le jeu n'assoit pas un personnage désespéré (Body.HandleVisuals : totalHappiness > -90 exigé).
                if (b.totalHappiness <= -90f) { detail = $"totalHappiness={b.totalHappiness:F0} (the game needs > -90 to sit)"; return "too_upset"; }
                return null;
            }
            if (def.Action != Ebrouer) return null;
            if (Compat.SansFourrure(b)) { detail = "hasFur=false"; return "no_fur"; }
            if (b.inWater || (b.bodyAffect != null && b.bodyAffect.wasWater))
            {
                detail = $"inWater={b.inWater} bodyAffect.wasWater={b.bodyAffect != null && b.bodyAffect.wasWater}";
                return "in_water";
            }
            // Plus de délai (1.1.0, après test) : seul un ébrouement déjà en cours (du jeu ou de nous) est refusé.
            if (_dernier.TryGetValue(b.GetInstanceID(), out float depart))
            {
                float ecoule = Time.time - depart;
                if (ecoule < DureeEbrouement) { detail = $"last shake {ecoule:F2} s ago (lasts {DureeEbrouement:F0} s)"; return "already_shaking"; }
            }
            return null;
        }

        // Lance l'action au démarrage de l'emote (joueur local, joueur distant ou réception réseau).
        public static void Lancer(Body b, EmoteDefinition def, bool locale)
        {
            if (b == null || def == null || def.Action != Ebrouer) return;
            int id = b.GetInstanceID();
            if (_dernier.TryGetValue(id, out float depart) && Time.time - depart < DureeEbrouement)
            {
                // Corps distant déjà en train de s'ébrouer sur cette machine : pas de second ébrouement par-dessus.
                Plugin.Detail($"Shake off on '{b.name}': already shaking on this machine ({Time.time - depart:F2} s), not started again");
                return;
            }
            float avant = b.wetness;
            // Séchage proportionnel : 35 % de l'excès au-dessus de 30 (au plus 24,5 à 100, donc toujours sous les 25 du jeu).
            // Moins de 0,5 à retirer (humidité sous ~31,4) : comme sous 30 (animation, ni séchage ni coût, « presque sec »).
            float montant = avant > SeuilSechage ? (avant - SeuilSechage) * PartSechee : 0f;
            bool seche = montant >= SechageMin;
            if (!seche) montant = 0f;
            // Le jeu retire 25 en 1 s (Body.WaterShake) : un plancher arrête le séchage au montant voulu (ou à 0 sous le seuil).
            float plancher = seche ? avant - montant : avant;
            if (plancher > 0f && (!seche || montant < SechageJeu)) _planchers[id] = new Plancher { Valeur = plancher, Fin = Time.time + DureeEbrouement + 0.1f };

            // Coût d'endurance seulement quand la secousse sèche ; message pour le joueur local (« plus sec » ou « presque sec »).
            float endurance = b.stamina;
            if (seche) b.stamina = Mathf.Max(0f, b.stamina - CoutEndurance);
            if (locale && Plugin.MessagesEffets.Value && PlayerCamera.main != null && PlayerCamera.main.body == b)
                PlayerCamera.main.DoAlert(Textes.T(seche ? "drier" : avant <= SeuilIcone ? "already_dry" : "almost_dry"));

            b.StartCoroutine("WaterShake");   // routine du jeu ; notée par le patch (Noter)
            b.wetShakeTime = 0f;              // l'ébrouement automatique ne repart pas juste derrière le nôtre
            Plugin.Detail($"Shake off on '{b.name}' ({(locale ? "local" : "remote")}): wetness {avant:F1}, stamina {endurance:F1} → {b.stamina:F1} — " +
                (seche ? $"above {SeuilSechage:F0}: dries by {montant:F1} (35 % above {SeuilSechage:F0}){(Network() ? " (only the host's values count in co-op)" : "")}"
                       : $"would dry less than {SechageMin:F1}: animation only, wetness and stamina kept, '{(avant <= SeuilIcone ? "already dry" : "almost dry")}' message"));
        }

        // Séchage par ébrouement demandé : part de l'humidité au-dessus de 30.
        private const float PartSechee = 0.35f;
        private const float SechageMin = 0.5f;      // en dessous, la secousse ne sèche pas et ne coûte rien
        private const float SechageJeu = 25f;       // Body.WaterShake : 25 par seconde pendant 1 s
        public const float CoutEndurance = 5f;      // endurance du jeu (0 à 100) prise à chaque ébrouement demandé

        private static bool Network() => EmoteNet.NombrePairs > 0;

        // Patch de Body.WaterShake : tout ébrouement, automatique ou non, ouvre le délai.
        public static void Noter(Body b)
        {
            if (b != null) _dernier[b.GetInstanceID()] = Time.time;
        }

        // À chaque image, pour chaque personnage (Prefix de HandleVisuals) : maintien de l'humidité d'un ébrouement sans séchage.
        public static void Tick(Body b)
        {
            if (_planchers.Count == 0 || b == null) return;
            int id = b.GetInstanceID();
            if (!_planchers.TryGetValue(id, out Plancher p)) return;
            if (Time.time > p.Fin) { _planchers.Remove(id); return; }
            if (b.wetness < p.Valeur) b.wetness = p.Valeur;
        }

        // ------------------------------------------------------------------
        // S'asseoir
        // ------------------------------------------------------------------

        // Chaque image pendant l'emote « s'asseoir » (à la place du maintien debout des autres emotes).
        public static void MaintenirAssis(Body b)
        {
            if (b != null && b.idleTime < InactiviteAssise) b.idleTime = InactiviteAssise;
        }

        // Option « pas d'assise automatique » ([Gameplay] NoAutoSit). Le vrai compteur est gardé : pendant le seul calcul
        // de Body.HandleVisuals, le jeu voit 11,9 s (pas d'assise), puis la vraie valeur est rendue (Postfix), augmentée du
        // temps écoulé. Les yeux qui se ferment après 160 s (FacialExpression, lu hors de HandleVisuals) restent intacts.
        // Effet de bord : pendant ce calcul, le jeu croit le personnage inactif depuis moins de 160 s, donc la tête
        // continue de suivre le curseur.
        private static readonly Dictionary<int, float> _masques = new Dictionary<int, float>();
        private static readonly HashSet<int> _relevesEcrits = new HashSet<int>();

        public static void MasquerAssise(Body b)
        {
            if (b == null || b.idleTime <= InactiviteMasquee) return;
            if (EstAssise(EmotePlayer.Courante(b)) || !EmoteNet.SansAssiseAuto(b)) return;
            _masques[b.GetInstanceID()] = b.idleTime;
            b.idleTime = InactiviteMasquee;
            // Déjà assis quand l'option s'applique (ex. annonce d'un joueur reçue après coup) : on le relève.
            if (EmotePlayer.Relever(b) && _relevesEcrits.Add(b.GetInstanceID()))
                Plugin.Detail($"No auto-sit: character '{b.name}' was sitting, stood up");
        }

        public static void RendreAssise(Body b)
        {
            if (_masques.Count == 0 || b == null) return;
            int id = b.GetInstanceID();
            if (!_masques.TryGetValue(id, out float vrai)) return;
            _masques.Remove(id);
            // Le jeu a remis le compteur à 0 (le personnage a bougé) : on garde 0 ; sinon vraie valeur + temps écoulé.
            if (b.idleTime > 0f) b.idleTime = vrai + Mathf.Max(0f, b.idleTime - InactiviteMasquee);
        }

        // Option « repos assis » ([Gameplay] SitRest) : une fois assis, la récupération d'endurance du jeu compte double.
        // Le jeu ne fait remonter l'endurance qu'à un seul endroit de Body.HandleBody (immobile ou pas debout, plafond
        // max(70, bloodOxygen)). Prefix : endurance notée ; Postfix : si elle a monté et que le corps est assis (clip
        // « ExperimentSit »), le même gain est ajouté une seconde fois, sans dépasser le plafond du jeu. Rien d'autre
        // (ni énergie, ni moral). Coop : l'hôte calcule l'endurance de tous et l'envoie (Together) ; seul l'hôte applique
        // l'option, la sienne vaut pour tout le monde. Un client n'applique rien (sa valeur serait écrasée).
        public static bool ReposApplique => Plugin.ReposAssis != null && Plugin.ReposAssis.Value && EmoteNet.Autorite;

        public static void DoublerEndurance(Body b, float avant)
        {
            if (b == null || !ReposApplique) return;
            float gain = b.stamina - avant;
            if (gain <= 0f || !EmotePlayer.EstAssis(b)) return;
            float plafond = Mathf.Max(70f, b.bloodOxygen);
            if (b.stamina >= plafond) return;
            float apres = Mathf.Min(b.stamina + gain, plafond);
            if (PlayerCamera.main != null && PlayerCamera.main.body == b) { _bonusLocal += apres - b.stamina; _gainJeuLocal += gain; }
            b.stamina = apres;
        }

        // Message en bas de l'écran quand le joueur local s'assoit, si le repos assis s'applique à lui :
        // solo ou hôte avec l'option, client dont l'hôte a annoncé l'option dans « hello ».
        private static bool _assisLocal;
        private static float _bonusLocal, _gainJeuLocal;   // endurance gagnée pendant la séance assise : ajout du mod / gain du jeu

        public static void SuivreReposLocal(Body b)
        {
            bool assis = EmotePlayer.EstAssis(b);
            if (assis == _assisLocal) return;
            _assisLocal = assis;
            if (!assis)
            {
                if (_gainJeuLocal > 0f)
                    Plugin.Detail($"Sit rest: '{b.name}' stood up, stamina while seated: game +{_gainJeuLocal:F1}, sit rest +{_bonusLocal:F1} (now {b.stamina:F1})");
                _bonusLocal = _gainJeuLocal = 0f;
                return;
            }
            _bonusLocal = _gainJeuLocal = 0f;
            bool actif = EmoteNet.Autorite ? ReposApplique : EmoteNet.HoteRepos;
            if (!actif) return;
            Plugin.Detail($"Sit rest: '{b.name}' sat down, stamina recovery doubled while seated (stamina {b.stamina:F1})");
            if (Plugin.MessagesEffets.Value && PlayerCamera.main != null) PlayerCamera.main.DoAlert(Textes.T("sit_rest"));
        }

        // Fin de partie : plus rien à suivre.
        public static void Oublier()
        {
            _dernier.Clear();
            _planchers.Clear();
            _assisLocal = false;
            _masques.Clear();
            _relevesEcrits.Clear();
        }
    }
}
