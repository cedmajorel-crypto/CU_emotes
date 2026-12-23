using System;
using System.Collections.Generic;
using UnityEngine;

namespace CUEmotes
{
    // Joue les emotes (définies par les données, voir EmoteDefinition) sur les personnages.
    // Une emote en cours par personnage : le joueur local, et en coop les joueurs distants (leur corps est un vrai
    // Body affiché par cette machine, le lecteur est le même).
    //
    // Principe (voie B, animation par code) : le jeu recalcule à chaque image la pose des membres visibles
    // à partir de son squelette animé (Body.HandleVisuals). Juste après, notre Postfix déplace et fait tourner
    // chaque chaîne de segments autour de ses articulations. Comme le jeu réécrit tout à l'image suivante,
    // il suffit d'arrêter d'appliquer la pose pour que les membres reviennent à leur place : rien à remettre à zéro.
    internal static class EmotePlayer
    {
        // État d'une emote en cours sur un personnage.
        private sealed class Instance
        {
            public Body Body;
            public string Phrase;     // phrase tirée, dite à PhraseA (« phraseDelai ») ; perdue si l'emote finit avant
            public float PhraseA;
            public EmoteDefinition Def;
            public bool Locale;            // true = joueur de cette machine (ses interruptions sont annoncées au réseau)
            public float Debut;            // Time.time au démarrage (Time.time s'arrête quand le jeu est en pause)
            public Limb[][] Chaines;       // membres résolus, une liste par chaîne
            public float[][] Ppu;          // pixels par unité de chaque segment (pour convertir les décalages en pixels)
            public Vector3[][] Attache;    // tampon : articulation du segment suivant, dans le repère du segment courant
            public List<GameObject> Images;
            public List<SpriteModifier.Etat> Sprites;
            public List<OrdreModifie> Ordres;   // membres dont l'ordre d'affichage est changé pendant l'emote
            public bool ReleveEcrit;            // la ligne « personnage relevé » a déjà été écrite pour cette emote
            public bool[] MainLibre;            // par chaîne : elle exige une main libre (un objet pris en cours arrête l'emote)
            public Vector3[][] PoseJeuPosition; // pose posée par le jeu à la dernière image, avant notre geste (par chaîne, par segment)
            public Quaternion[][] PoseJeuRotation;
            public bool PoseJeuValide;          // vrai entre notre Postfix et le Prefix de l'image suivante
            public Limb[] Bras;                 // diagnostic JournalAngles : les six segments de bras (null = pas encore cherchés)
            public Func<EmoteDefinition.Chaine, Vector3?> Cible;   // geste visé : point du monde que la main de cette chaîne doit atteindre (null = pas de cible)
            public bool ViseeEcrite;            // la ligne « geste visé » a déjà été écrite pour cette emote
            // Geste visé : dernières rotations appliquées (bras, avant-bras) et sens du personnage, par chaîne, pour garder
            // le même sens de rotation d'une image à l'autre (voir Continu).
            public readonly Dictionary<EmoteDefinition.Chaine, float[]> DernieresVisees = new Dictionary<EmoteDefinition.Chaine, float[]>();
            // Queue (1.4) : objet tourné par TailScript, chaîne « Tail » qui l'anime, et angle que le jeu lui a donné à sa
            // dernière image (avant le nôtre ; NaN = pas encore vu).
            public Transform Queue;
            public EmoteDefinition.Chaine QueueDef;
            public float QueueNaturel = float.NaN;
            public bool BrasAnimes;             // une chaîne jouée anime un bras ou une main (voir SansPoseArme)
            public int SonSuivant;              // « sons » (1.4) : indice du prochain son à jouer (premier passage seulement)
        }

        // Queues animées : identifiant de l'objet queue → emote en cours (lu à chaque image par le patch de TailScript.Update).
        private static readonly Dictionary<int, Instance> _parQueue = new Dictionary<int, Instance>();

        // Inactivité : le jeu compte dans Body.idleTime le temps passé sans bouger et, au-delà de 12 s, rejoue à chaque
        // image les animations assises (Body.HandleVisuals). Une emote compte comme une activité : tant qu'elle joue,
        // le compteur est plafonné sous ce seuil. Il n'est pas remis à zéro : en dessous de 5 s le jeu donne de
        // l'expérience à qui porte une charge lourde, et une emote en boucle en donnerait sans fin.
        private const float PlafondInactivite = 11f;
        private const float InactiviteApresEmote = 5f;   // valeur rendue à la fin : 7 s avant de s'asseoir, pas d'expérience

        // Ordre d'affichage changé sur un membre : le décalage appliqué et les éléments qui l'ont reçu.
        private sealed class OrdreModifie
        {
            public Limb Membre;
            public string Nom;
            public int Delta;
            public List<Renderer> Touches = new List<Renderer>();
        }

        private static readonly Dictionary<int, Instance> _parBody = new Dictionary<int, Instance>(); // clé = id d'instance du Body

        // Appelé quand une emote du joueur LOCAL s'arrête (toute cause sauf un « stop » reçu du réseau) : EmoteNet envoie « stop ».
        public static Action<Body, string> OnArretLocal;

        // Indices standard des membres (Body.LimbNum + tableau de l'étape 2), utilisés si un nom n'est pas trouvé.
        private static readonly Dictionary<string, int> IndicesStandard = new Dictionary<string, int>
        {
            { "Head", 0 }, { "UpTorso", 1 }, { "DownTorso", 2 },
            { "UpArmF", 3 }, { "DownArmF", 4 }, { "HandF", 5 },
            { "UpArmB", 6 }, { "DownArmB", 7 }, { "HandB", 8 },
            { "ThighF", 9 }, { "CrusF", 10 }, { "FootF", 11 },
            { "ThighB", 12 }, { "CrusB", 13 }, { "FootB", 14 },
        };

        public static bool EstActive(Body b) => b != null && _parBody.ContainsKey(b.GetInstanceID());
        public static EmoteDefinition Courante(Body b) => (b != null && _parBody.TryGetValue(b.GetInstanceID(), out Instance i)) ? i.Def : null;
        public static int NombreActives => _parBody.Count;

        // ------------------------------------------------------------------
        // Conditions
        // ------------------------------------------------------------------

        // Renvoie null si l'emote peut démarrer, sinon la raison courte (affichée à l'écran).
        // `detail` reçoit la valeur exacte qui a déclenché le refus (pour le journal).
        public static string RaisonRefus(Body b, EmoteDefinition def, out string detail)
        {
            detail = "";
            if (b == null) return "no_character";
            if (!b.standing) { detail = "standing=false"; return "on_ground"; }
            if (!b.conscious) { detail = $"alive={b.alive} consciousness={b.consciousness:F1} (threshold 30)"; return "unconscious"; }
            if (b.shock >= 10f) { detail = $"shock={b.shock:F1} (threshold 10)"; return "in_shock"; }
            if (b.sleeping) { detail = "sleeping=true"; return "asleep"; }
            if (b.exercising) { detail = "exercising=true"; return "exercising"; }
            if (Compat.MouvementForceBloque(b) || !b.movingAllowed) { detail = $"forceNoMovement={Compat.MouvementForceBloque(b)} movingAllowed={b.movingAllowed}"; return "movement_blocked"; }
            if (b.currentClimbable != null) { detail = $"currentClimbable={b.currentClimbable.name}"; return "climbing"; }
            if (b.inWater) { detail = "inWater=true"; return "in_water"; }
            if (!b.grounded) { detail = "grounded=false"; return "in_air"; }
            if (b.moveDir.x != 0f || Mathf.Abs(b.rb.velocity.x) > 0.5f) { detail = $"moveDir.x={b.moveDir.x:F2} velocity.x={b.rb.velocity.x:F2} (threshold 0.5)"; return "moving"; }
            if (b.attackCooldown > 0f) { detail = $"attackCooldown={b.attackCooldown:F2}"; return "attacking"; }
            // Règles propres à une routine du jeu (ébrouement : fourrure, eau, délai partagé).
            string refusAction = EmoteActions.RaisonRefus(b, def, out string detailAction);
            if (refusAction != null) { detail = detailAction; return refusAction; }
            // Membres et mains : on ne refuse que si une chaîne indispensable ne peut pas se jouer (voir Resoudre).
            Resolution r = Resoudre(b, def);
            if (r.Refus != null) { detail = r.Detail; return r.Refus; }   // ex. « bras avant manquant », « main avant occupée »
            return null;
        }

        public const string RefusEnLAir = "in_air";
        public const string RefusEnMouvement = "moving";
        public const string RaisonExercice = "started exercising";

        // Renvoie null si l'emote peut continuer, sinon la raison de l'interruption (pour le journal).
        // Chaque machine applique ces règles au corps qu'elle affiche, local ou distant.
        private static string RaisonInterruption(Instance inst)
        {
            Body b = inst.Body;
            if (b == null) return "character gone";
            if (!b.standing) return "fell to the ground (ragdoll)";
            if (!b.conscious) return "lost consciousness";
            if (b.shock >= 10f) return "in shock";
            // États du joueur vérifiés au lancement (RaisonRefus) et, depuis la 0.7.6, à chaque image : s'endormir ou
            // commencer un exercice pendant une emote l'arrête. Seulement pour le joueur de cette machine : c'est lui
            // qui connaît son état, et son arrêt est envoyé aux autres par le « stop » habituel.
            if (inst.Locale)
            {
                if (b.sleeping) return "fell asleep";
                if (b.exercising) return RaisonExercice;
                if (Compat.MouvementForceBloque(b) || !b.movingAllowed) return "movement blocked";
            }
            if (b.currentClimbable != null) return "started climbing";
            if (b.inWater) return "entered water";
            if (!b.grounded) return "jump or fall";
            // Pour le personnage d'un AUTRE joueur, sa commande de marche arrive avec un peu de retard (il peut sembler
            // marcher encore à l'instant où son geste commence) : on laisse 0,75 s ; c'est sa machine qui décide et envoie « stop ».
            // Exception : la pose d'attente d'une offre (« attente », tope-là) tient pendant que le mod fait marcher ce
            // personnage pour le placer (mode mannequin : l'offreur marche bras levé).
            if (b.moveDir.x != 0f && (inst.Locale || Time.time - inst.Debut > 0.75f) && !(inst.Def.EstAttente && EmoteDuo.EnMarche(b))) return "movement";
            if (b.attackCooldown > 0f) return "attack";
            // Membre animé perdu en cours d'emote (amputation, arrachement) : le jeu désactive son objet et le marque.
            foreach (Limb[] chaine in inst.Chaines)
                foreach (Limb l in chaine)
                    if (l == null || l.dismembered) return "limb lost (" + (l != null ? NomPartie(l.name) : "?") + ")";
            // Un objet pris en main n'arrête l'emote que si la chaîne jouée exige une main libre.
            if (inst.MainLibre != null)
                for (int c = 0; c < inst.Chaines.Length; c++)
                    if (inst.MainLibre[c] && MainOccupee(b, inst.Chaines[c], out _, out string d)) return "item picked up (" + d + ")";
            // Une emote en boucle n'a pas de fin : elle tourne jusqu'à une interruption ci-dessus ou un arrêt demandé.
            if (!inst.Def.Boucle && Time.time - inst.Debut >= inst.Def.Duree) return "normal end";
            return null;
        }

        // ------------------------------------------------------------------
        // Quels membres animer ? (membres manquants, mains occupées, repli sur l'autre bras)
        // ------------------------------------------------------------------

        // Résultat pour une emote sur un personnage : les membres réellement animés, chaîne par chaîne.
        private sealed class Resolution
        {
            public Limb[][] Chaines;     // tableau vide = chaîne sautée ; plus court que la définition = chaîne raccourcie
            public int?[][] Ordres;      // ordres d'affichage à appliquer (ceux de la chaîne, ou de son repli)
            public bool[] MainLibre;     // la chaîne jouée exige une main libre (un objet pris en cours l'arrête)
            public bool[] Repli;         // la chaîne est jouée par ses membres de rechange
            public string Refus;         // null si l'emote peut se jouer, sinon le texte court pour le joueur
            public string Detail = "";   // précision pour le journal
            public string Resume = "";   // ce qui sera joué, pour le journal
            public Transform Queue;      // queue animée par la chaîne QueueChaine (null = aucune)
            public int QueueChaine = -1;
        }

        // Principe : on ne refuse que si l'emote aurait l'air cassée.
        //  - une chaîne se joue jusqu'au dernier segment présent (bras sans main), sauf si elle est marquée « complet » ;
        //  - une chaîne qui ne peut pas se jouer essaie son « repli » (l'autre bras) ;
        //  - sinon elle est sautée, à moins d'être « indispensable » : alors l'emote est refusée, avec la raison précise.
        // Les membres sont retrouvés par leur nom (UpArmF, HandB, Head...) ; si un personnage les nomme autrement,
        // on retombe sur l'indice standard du jeu.
        private static Resolution Resoudre(Body b, EmoteDefinition def)
        {
            int n = def.Chaines.Count;
            var r = new Resolution { Chaines = new Limb[n][], Ordres = new int?[n][], MainLibre = new bool[n], Repli = new bool[n] };
            var resume = new System.Text.StringBuilder();
            bool quelqueChose = false;
            for (int c = 0; c < n; c++)
            {
                EmoteDefinition.Chaine ch = def.Chaines[c];
                if (c > 0) resume.Append(" ; ");
                if (ch.EstQueue)
                {
                    // Chaîne de la queue : pas de membre du jeu (tableau vide), la queue est gardée à part.
                    r.Chaines[c] = new Limb[0];
                    Transform q = TrouverQueue(b);
                    if (q != null && r.Queue == null)
                    {
                        r.Queue = q;
                        r.QueueChaine = c;
                        quelqueChose = true;
                        resume.Append("Tail (").Append(q.name).Append(')');
                        continue;
                    }
                    string echecQueue = q == null ? Manquant(EmoteDefinition.NomQueue) : null;
                    if (echecQueue != null && ch.Indispensable)
                    {
                        r.Refus = echecQueue;
                        r.Detail = $"no tail on this character (charType={b.charType})";
                        return r;
                    }
                    resume.Append("Tail skipped (").Append(echecQueue ?? "already used by another chain").Append(')');
                    continue;
                }
                Limb[] membres = Essayer(b, ch.Segments, ch.Complet, ch.MainLibre, out string echec, out string detail);
                bool repli = false;
                string echecRepli = null;
                if (membres == null && ch.Repli != null && ch.Repli.Segments != null)
                {
                    membres = Essayer(b, ch.Repli.Segments, ch.Complet, ch.MainLibre || ch.Repli.MainLibre, out echecRepli, out string detailRepli);
                    repli = membres != null;
                    if (!repli) detail += " ; fallback: " + detailRepli;
                }
                else if (membres != null && membres.Length < ch.SegmentsMin && ch.Repli != null && ch.Repli.Segments != null)
                {
                    // Chaîne trop raccourcie (ex. moignon seul) : le repli la remplace s'il a plus de segments.
                    Limb[] autres = Essayer(b, ch.Repli.Segments, ch.Complet, ch.MainLibre || ch.Repli.MainLibre, out _, out _);
                    if (autres != null && autres.Length > membres.Length)
                    {
                        echec = Manquant(ch.Segments[membres.Length]);
                        membres = autres;
                        repli = true;
                    }
                }
                // Membres déjà animés par une chaîne précédente (son repli a pris ce bras) : chaîne sautée.
                if (membres != null && DejaPris(r.Chaines, c, membres))
                {
                    r.Chaines[c] = new Limb[0];
                    resume.Append(string.Join(">", ch.Segments)).Append(" skipped (limbs already used by another chain)");
                    continue;
                }
                if (membres == null)
                {
                    if (ch.Indispensable)
                    {
                        r.Refus = Fusionner(echec, echecRepli);
                        r.Detail = detail;
                        return r;
                    }
                    r.Chaines[c] = new Limb[0];
                    resume.Append(string.Join(">", ch.Segments)).Append(" skipped (").Append(echec).Append(')');
                    continue;
                }
                quelqueChose = true;
                r.Chaines[c] = membres;
                r.Ordres[c] = repli ? ch.Repli.Ordres : ch.Ordres;
                r.MainLibre[c] = ch.MainLibre || (repli && ch.Repli.MainLibre);
                r.Repli[c] = repli;
                for (int i = 0; i < membres.Length; i++) resume.Append(i > 0 ? ">" : "").Append(membres[i].name);
                if (repli) resume.Append(" (fallback: ").Append(echec).Append(')');
                else if (membres.Length < ch.Segments.Length) resume.Append(" (shortened: ").Append(Manquant(ch.Segments[membres.Length])).Append(')');
            }
            if (n == 0)
            {
                // Emote sans chaîne (routine du jeu, ex. ébrouement) : aucun membre animé par le mod.
                r.Resume = "none (game routine: " + def.Action + ")";
                return r;
            }
            if (!quelqueChose)
            {
                r.Refus = "no_limb";
                r.Detail = resume.ToString();
                return r;
            }
            // Une chaîne a été sautée : celles qui restent et ont un « ordresSiSeul » passent devant (bras arrière resté seul).
            bool uneSautee = false;
            for (int c = 0; c < n; c++) if (r.Chaines[c].Length == 0 && c != r.QueueChaine) uneSautee = true;
            if (uneSautee)
                for (int c = 0; c < n; c++)
                    if (r.Chaines[c].Length > 0 && !r.Repli[c] && def.Chaines[c].OrdresSiSeul != null)
                    {
                        r.Ordres[c] = def.Chaines[c].OrdresSiSeul;
                        resume.Append(" ; ").Append(r.Chaines[c][0].name).Append("… moved to front (alone)");
                    }
            r.Resume = resume.ToString();
            return r;
        }

        private static bool DejaPris(Limb[][] chaines, int jusquA, Limb[] membres)
        {
            for (int c = 0; c < jusquA; c++)
                if (chaines[c] != null)
                    foreach (Limb l in chaines[c])
                        if (Array.IndexOf(membres, l) >= 0) return true;
            return false;
        }

        // Message quand ni la chaîne ni son repli ne peuvent se jouer : « mains occupées », « mains manquantes »,
        // ou les deux raisons à la suite (« main avant manquante, main arrière occupée »).
        private static string Fusionner(string echec, string echecRepli)
        {
            if (echecRepli == null) return echec;
            if (echec.EndsWith("_hand") && echecRepli.EndsWith("_hand"))
            {
                if (echec.StartsWith("holding:") && echecRepli.StartsWith("holding:")) return "hands_full";
                if (echec.StartsWith("missing:") && echecRepli.StartsWith("missing:")) return "hands_missing";
            }
            return echec + ", " + echecRepli;
        }

        // Membres d'une chaîne (ou d'un repli). Null si elle ne peut pas se jouer ; `echec` dit pourquoi.
        private static Limb[] Essayer(Body b, string[] noms, bool complet, bool mainLibre, out string echec, out string detail)
        {
            echec = null;
            detail = "";
            var liste = new List<Limb>();
            for (int i = 0; i < noms.Length; i++)
            {
                Limb l = TrouverMembre(b, noms[i]);
                if (l == null || l.dismembered)
                {
                    detail = l == null ? $"limb '{noms[i]}' not found on this character (charType={b.charType})" : $"limb '{noms[i]}' torn off";
                    if (complet || i == 0) { echec = Manquant(noms[i]); return null; }
                    break;   // chaîne raccourcie : on joue ce qui précède
                }
                liste.Add(l);
            }
            Limb[] membres = liste.ToArray();
            if (mainLibre && MainOccupee(b, membres, out string main, out string objet))
            {
                echec = "holding:" + main;
                detail = objet;
                return null;
            }
            return membres;
        }

        // Null si l'emote peut se jouer sur ce personnage (alors `detail` dit avec quels membres), sinon le texte
        // court du refus (« bras avant manquant », « main avant occupée »). Sert aux offres d'emote à deux.
        public static string RaisonIndisponible(Body b, EmoteDefinition def, out string detail)
        {
            detail = "";
            if (b == null || def == null) return null;
            Resolution r = Resoudre(b, def);
            detail = r.Refus != null ? r.Detail : r.Resume;
            return r.Refus;
        }

        // Nom courant de la partie du corps à laquelle appartient un segment (pour les messages).
        private static string NomPartie(string segment)
        {
            switch (segment)
            {
                case "HandF": return "front_hand";
                case "HandB": return "back_hand";
                case "UpArmF": case "DownArmF": return "front_arm";
                case "UpArmB": case "DownArmB": return "back_arm";
                case "Head": return "head";
                case "UpTorso": case "DownTorso": return "torso";
                case "ThighF": case "CrusF": case "FootF": return "front_leg";
                case "ThighB": case "CrusB": case "FootB": return "back_leg";
                case EmoteDefinition.NomQueue: return "tail";
                default: return segment;
            }
        }

        // « bras avant manquant », « main arrière manquante »...
        private static string Manquant(string segment)
        {
            return "missing:" + NomPartie(segment);   // code traduit à l'affichage (Textes.Raison)
        }

        private static Limb TrouverMembre(Body b, string nom)
        {
            if (b.limbs == null) return null;
            foreach (Limb l in b.limbs)
                if (l != null && l.name == nom) return l;
            if (IndicesStandard.TryGetValue(nom, out int idx) && idx < b.limbs.Length && b.limbs[idx] != null)
            {
                Plugin.Detail($"Limb '{nom}' not found by name on this character (charType={b.charType}): standard index {idx} ('{b.limbs[idx].name}') used");
                return b.limbs[idx];
            }
            return null;
        }

        // Queue d'un personnage : l'objet qui porte TailScript (enfant du bas du torse chez les 3 personnages, 20/12/2026).
        // Body.tail n'est pas rempli par le jeu (1.1.0) : on ne s'y fie qu'en premier essai. Objet désactivé = pas de queue.
        private static Transform TrouverQueue(Body b)
        {
            if (b.tail != null && b.tail.gameObject.activeInHierarchy) return b.tail;
            TailScript ts = b.GetComponentInChildren<TailScript>(false);
            return ts != null ? ts.transform : null;
        }

        // Une main de cette chaîne tient-elle réellement un objet ?
        // Dans le jeu, chaque InventorySlot a un drapeau `isHand` (vraie main, par opposition au sac, aux poches, à la tête)
        // et le membre `limb` qui le porte ; un objet y est « tenu » quand il est enfant de l'emplacement (HoldingItem(slot)).
        // Les emplacements d'inventaire ne comptent pas. L'objet tenu est rattaché à la main : il la suit quand on la bouge,
        // c'est pourquoi la plupart des emotes se jouent maintenant avec un objet en main.
        private static bool MainOccupee(Body b, Limb[] chaine, out string main, out string detail)
        {
            main = "";
            detail = "";
            if (b.slots == null || chaine == null) return false;
            for (int i = 0; i < b.slots.Length; i++)
            {
                InventorySlot s = b.slots[i];
                if (s == null || !s.isHand || s.limb == null || !b.HoldingItem(i)) continue;
                foreach (Limb l in chaine)
                    if (l == s.limb)
                    {
                        Item item = b.GetItem(i);
                        main = NomPartie(s.limb.name);
                        detail = $"slot {i} (isHand=true, limb={s.limb.name}, handSlot={b.handSlot}) holds '{(item != null ? item.name : "?")}'";
                        return true;
                    }
            }
            return false;
        }

        // Cette main tient-elle un objet ? (pour ne pas retoucher son sprite : le pouce se fait alors sans pouce dessiné)
        public static bool MainTientObjet(Limb main)
        {
            Body b = main != null ? main.body : null;
            if (b == null || b.slots == null) return false;
            for (int i = 0; i < b.slots.Length; i++)
            {
                InventorySlot s = b.slots[i];
                if (s != null && s.isHand && s.limb == main && b.HoldingItem(i)) return true;
            }
            return false;
        }

        // Pour le journal : contenu de tous les emplacements (à rapporter en cas de doute).
        public static string DecrireEmplacements(Body b)
        {
            if (b.slots == null) return "slots=null";
            var sb = new System.Text.StringBuilder($"handSlot={b.handSlot} ; ");
            for (int i = 0; i < b.slots.Length; i++)
            {
                InventorySlot s = b.slots[i];
                if (s == null) { sb.Append($"[{i}:null] "); continue; }
                Item item = b.HoldingItem(i) ? b.GetItem(i) : null;
                sb.Append($"[{i} {s.name} isHand={s.isHand} limb={(s.limb ? s.limb.name : "-")} item={(item ? item.name : "empty")}] ");
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Démarrage / arrêt / suivi
        // ------------------------------------------------------------------

        // Phrase au hasard dans la bulle du jeu (Talker), pour tout personnage qui joue l'emote sur cette machine : chaque
        // PC tire la sienne, rien n'est envoyé (voir DireJeu).
        public static void Parler(Body b, Newtonsoft.Json.Linq.JToken phrases, float delai, string id)
        {
            if (b == null || phrases == null) return;
            List<string> liste = EmoteDefinition.PhrasesPour(phrases, Textes.Langue);
            if (liste == null || liste.Count == 0) return;
            string phrase = liste[UnityEngine.Random.Range(0, liste.Count)];
            if (string.IsNullOrEmpty(phrase)) { Plugin.Detail($"Emote {id}: '{b.name}' stays silent (drawn)"); return; }
            // Délai : tenu par le mod (Suivre), pas par Talker.TalkDelayed, dont la signature diffère entre la démo et le jeu
            // complet (MissingMethodException en démo, test coop du 22/11/2026).
            if (delai > 0f && _parBody.TryGetValue(b.GetInstanceID(), out Instance inst))
            {
                inst.Phrase = phrase;
                inst.PhraseA = Time.time + delai;
                return;
            }
            Dire(b, phrase, id);
        }

        private static void Dire(Body b, string phrase, string id)
        {
            if (b == null || b.talker == null) { Plugin.Detail($"Emote {id}: no speech bubble, phrase skipped"); return; }
            // L'appel au jeu est dans sa propre méthode : si sa signature change un jour, l'erreur (levée à la compilation
            // de cette méthode) est attrapée ici et ne casse jamais l'emote.
            try { DireJeu(b, phrase); Plugin.Detail($"Emote {id}: '{b.name}' says \"{phrase}\""); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Emote {id}: phrase skipped ({ex.GetType().Name}: {ex.Message})"); }
        }

        // Écrit directement dans la bulle (texte, puis Talker.Update l'affiche lettre par lettre avec le son de voix et
        // l'efface). PAS Talker.Talk : Together l'intercepte (5.4.1 : un invité ne peut faire parler aucun personnage,
        // diagnostic du 22/11/2026) et le relaie aux autres. Ainsi chaque PC tire et montre sa phrase, sans doublon.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void DireJeu(Body b, string phrase)
        {
            if (!b.conscious) throw new InvalidOperationException("character unconscious");
            Talker t = b.talker;
            t.currentString = phrase;
            t.text.text = "";
            t.timeSinceTalked = 0f;
        }

        // Démarre l'emote sur un personnage. `locale` = joueur de cette machine. Renvoie false (avec la raison dans le
        // journal) si le personnage n'est pas debout ou si un membre manque : jamais d'exception.
        public static bool Demarrer(Body b, EmoteDefinition def, bool locale, string origine)
        {
            if (b == null || def == null) return false;
            if (EstActive(b)) Arreter(b, "replaced by " + def.Id, notifier: false);
            if (!b.standing)
            {
                Plugin.Detail($"Emote {def.Id} ({origine}) skipped: character '{b.name}' on the ground");
                return false;
            }
            Resolution resolution = Resoudre(b, def);
            if (resolution.Refus != null)
            {
                Plugin.Detail($"Emote {def.Id} ({origine}) skipped: {resolution.Refus} | {resolution.Detail}");
                return false;
            }
            Limb[][] chaines = resolution.Chaines;

            var inst = new Instance { Body = b, Def = def, Locale = locale, Chaines = chaines, Debut = Time.time, MainLibre = resolution.MainLibre };
            inst.Attache = new Vector3[chaines.Length][];
            inst.Ppu = new float[chaines.Length][];
            var membres = new Dictionary<string, Limb>();
            for (int c = 0; c < chaines.Length; c++)
            {
                inst.Attache[c] = new Vector3[chaines[c].Length];
                inst.Ppu[c] = new float[chaines[c].Length];
                for (int i = 0; i < chaines[c].Length; i++)
                {
                    inst.Ppu[c][i] = EmoteOverlay.PixelsParUnite(chaines[c][i].GetComponent<SpriteRenderer>());
                    membres[def.Chaines[c].Segments[i]] = chaines[c][i];
                }
            }
            // Les images et sprites retouchés peuvent viser un membre hors des chaînes.
            if (def.Images != null)
                foreach (EmoteDefinition.Image im in def.Images)
                    if (!membres.ContainsKey(im.Segment)) { Limb l = TrouverMembre(b, im.Segment); if (l != null) membres[im.Segment] = l; }
            if (def.Sprites != null)
                foreach (EmoteDefinition.ModifSprite ms in def.Sprites)
                    if (!membres.ContainsKey(ms.Segment)) { Limb l = TrouverMembre(b, ms.Segment); if (l != null) membres[ms.Segment] = l; }

            _parBody[b.GetInstanceID()] = inst;
            foreach (Limb[] ch in chaines)
                foreach (Limb l in ch)
                    if (l != null && (l.name.Contains("Arm") || l.name.Contains("Hand"))) inst.BrasAnimes = true;
            if (resolution.Queue != null)
            {
                inst.Queue = resolution.Queue;
                inst.QueueDef = def.Chaines[resolution.QueueChaine];
                _parQueue[inst.Queue.GetInstanceID()] = inst;
            }
            string duree = def.Boucle ? $"looping, {def.Duree - def.DebutBoucle:F2} s per cycle after a {def.DebutBoucle:F2} s intro" : $"duration {def.Duree:F1} s";
            Plugin.Detail($"Emote {def.Id}: start on '{b.name}' ({origine}, {(locale ? "local" : "remote")}, {duree}, facing {(b.isRight ? "right" : "left")}, charType={b.charType}) — limbs: {resolution.Resume}");
            try { Parler(b, def.Phrases, def.PhraseDelai, def.Id); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Emote {def.Id}: phrase skipped ({ex.Message})"); }
            if (def.Action != null)
            {
                try { EmoteActions.Lancer(b, def, locale); }
                catch (Exception ex) { Plugin.Logger.LogError($"Emote {def.Id}: could not start the game routine '{def.Action}' ({ex.Message})"); }
            }
            // Avant les images : elles prennent l'ordre d'affichage de leur membre au moment où elles sont créées.
            try
            {
                inst.Ordres = AppliquerOrdres(resolution.Ordres, chaines);
                // Tout le personnage passe devant (ou derrière) d'un cran : les décalages s'additionnent à ceux des chaînes
                // et sont retirés un par un à l'arrêt (RestaurerOrdres).
                if (def.OrdreCorps != 0) inst.Ordres = DecalerCorps(b, def.OrdreCorps, inst.Ordres);
            }
            catch (Exception ex) { Plugin.Logger.LogError($"Emote {def.Id}: could not change the sorting order ({ex.Message})"); }
            // Tout de suite, sans attendre l'image suivante : un personnage assis est relevé avant que le jeu pose les membres.
            GarderActif(inst);
            try { inst.Images = EmoteOverlay.Creer(def, membres); }
            catch (Exception ex) { Plugin.Logger.LogError($"Emote {def.Id}: could not create the images ({ex.Message})"); }
            // Retouches posées sur des membres de rechange : décalage propre au repli (les deux mains n'ont pas le même dessin).
            Dictionary<string, float[]> decalagesSprites = null;
            for (int c = 0; c < chaines.Length; c++)
            {
                if (!resolution.Repli[c] || def.Chaines[c].Repli == null || def.Chaines[c].Repli.DecalageSprites == null) continue;
                decalagesSprites ??= new Dictionary<string, float[]>();
                foreach (string segment in def.Chaines[c].Segments) decalagesSprites[segment] = def.Chaines[c].Repli.DecalageSprites;
            }
            try { inst.Sprites = SpriteModifier.Appliquer(def, membres, decalagesSprites); }
            catch (Exception ex) { Plugin.Logger.LogError($"Emote {def.Id}: could not replace the sprites ({ex.Message})"); }
            return true;
        }

        // Arrête l'emote d'un personnage. `notifier` = prévenir le réseau si c'est le joueur local (false pour un stop reçu).
        public static void Arreter(Body b, string raison, bool notifier = true)
        {
            if (b == null || !_parBody.TryGetValue(b.GetInstanceID(), out Instance inst)) return;
            Terminer(inst, raison, notifier);
        }

        private static void Terminer(Instance inst, string raison, bool notifier)
        {
            _parBody.Remove(inst.Body != null ? inst.Body.GetInstanceID() : 0);
            // Queue : on arrête seulement de l'imposer. TailScript repart de notre dernier angle et revient seul à sa position
            // (repos ≈ 24°, en 1 à 3 s), ce qui fait la sortie en douceur.
            if (inst.Queue != null) _parQueue.Remove(inst.Queue.GetInstanceID());
            RemettrePoseJeu(inst);   // le jeu repart de sa propre pose, pas de la dernière image de l'emote
            float duree = Time.time - inst.Debut;
            Plugin.Detail($"Emote {inst.Def.Id}: end on '{(inst.Body ? inst.Body.name : "?")}' ({(inst.Locale ? "local" : "remote")}) — {raison} (after {duree:F2} s)");
            EmoteOverlay.Detruire(inst.Images);
            SpriteModifier.Restaurer(inst.Sprites, raison);   // quelle que soit la cause de l'arrêt, le sprite d'origine revient ici
            RestaurerOrdres(inst, raison);                     // idem pour l'ordre d'affichage des membres
            // Fin de « s'asseoir » sans mouvement (arrêt demandé, relance) : le jeu ne relève que sur un mouvement, on le fait ici.
            // Sauf si l'arrêt vient d'un exercice (1.4, bug signalé par vorpalvoid) : Body.DoWorkout vient de lancer son animation
            // par Animator.Play, mais l'animateur montre encore « ExperimentSit » jusqu'à l'image suivante ; relever ici jouerait
            // « Grounded » par-dessus, et le jeu ne relance pas l'animation de l'exercice. Sans le mod, l'exercice part de l'assise.
            bool exercice = raison == RaisonExercice || (inst.Body != null && inst.Body.exercising);
            if (EmoteActions.EstAssise(inst.Def) && inst.Body != null && inst.Body.standing && !exercice && Relever(inst.Body))
                Plugin.Detail($"Emote {inst.Def.Id}: character '{inst.Body.name}' stood up");
            // Le compteur d'inactivité repart de 5 s : le personnage ne s'assoit pas dans la seconde qui suit une longue emote.
            if (inst.Body != null && inst.Body.idleTime > InactiviteApresEmote) inst.Body.idleTime = InactiviteApresEmote;
            if (inst.Locale && notifier) OnArretLocal?.Invoke(inst.Body, raison);
        }

        public static void ToutArreter(string raison)
        {
            var liste = new List<Instance>(_parBody.Values);
            foreach (Instance inst in liste) Terminer(inst, raison, notifier: false);
        }

        // Appelé chaque image (Prefix de HandleVisuals de chaque Body), avant que le jeu recalcule la pose.
        public static void Suivre(Body b)
        {
            if (b == null || !_parBody.TryGetValue(b.GetInstanceID(), out Instance inst)) return;
            RemettrePoseJeu(inst);
            GarderActif(inst);
            if (inst.Phrase != null && Time.time >= inst.PhraseA) { string p = inst.Phrase; inst.Phrase = null; Dire(b, p, inst.Def.Id); }
            if (inst.Def.YeuxFermes) b.eyeCloseTime = Mathf.Max(b.eyeCloseTime, 0.25f);   // réglage du jeu : yeux fermés tant qu'il est positif
            JouerSons(inst);
            string raison = RaisonInterruption(inst);
            if (raison != null) Terminer(inst, raison, notifier: true);
        }

        // « sons » (1.4) : chaque son est joué une fois, quand son instant est passé (premier passage d'une boucle).
        // Sur chaque machine qui affiche l'emote (comme la queue et les yeux) : Together ne transmet l'aboiement que sur
        // appui de la touche « bark », pas un Bark() appelé par le mod (test coop du 21/12/2026), donc pas de doublon.
        private static void JouerSons(Instance inst)
        {
            List<EmoteDefinition.Son> sons = inst.Def.Sons;
            if (sons == null) return;
            float ecoule = Time.time - inst.Debut;
            while (inst.SonSuivant < sons.Count && sons[inst.SonSuivant].T <= ecoule)
            {
                EmoteDefinition.Son s = sons[inst.SonSuivant++];
                if (!s.Connu) continue;
                try
                {
                    if (s.Nom == "bark")
                    {
                        PantSound ps = inst.Body.GetComponent<PantSound>();
                        if (ps == null) continue;
                        ps.Bark();   // le jeu refuse s'il a aboyé (ou mangé) il y a moins de 0,5 s, ou si l'endurance est basse
                        Plugin.Detail($"Emote {inst.Def.Id}: sound \"bark\" at {ecoule:0.00} s");
                    }
                }
                catch (Exception ex) { Plugin.Logger.LogWarning($"Emote {inst.Def.Id}: sound \"{s.Nom}\" not played ({ex.Message})"); }
            }
        }

        // Empêche le passage automatique en position assise pendant une emote, pour tout personnage affiché par cette
        // machine (en coop l'assise n'est pas synchronisée : chaque machine tient son propre compteur pour chaque corps).
        // Si le personnage est déjà assis, il est relevé comme le fait le jeu quand on se remet à bouger :
        // animation « Grounded » sur le corps et sur les bras, transition de redressement relancée.
        private static void GarderActif(Instance inst)
        {
            Body b = inst.Body;
            if (b == null) return;
            // Emote « s'asseoir » : l'inverse, le compteur est tenu au-dessus de 12 s et le jeu fait asseoir le personnage.
            if (EmoteActions.EstAssise(inst.Def)) { EmoteActions.MaintenirAssis(b); return; }
            if (b.idleTime > PlafondInactivite) b.idleTime = PlafondInactivite;

            bool releve = false;
            if (ClipCourant(b.bodyAnimator) == "ExperimentSit")
            {
                b.bodyAnimator.Play("Grounded");
                b.standLerpTime = 0f;
                releve = true;
            }
            if (ClipCourant(b.armsAnimator) == "ArmsSit")
            {
                b.armsAnimator.Play("Grounded");
                releve = true;
            }
            if (releve && !inst.ReleveEcrit)
            {
                inst.ReleveEcrit = true;
                Plugin.Detail($"Emote {inst.Def.Id}: character '{b.name}' was sitting, stood up ({(inst.Locale ? "local" : "remote")})");
            }
        }

        // Le corps est-il assis par le jeu (animation « ExperimentSit », assise automatique ou emote « s'asseoir ») ?
        public static bool EstAssis(Body b) => b != null && ClipCourant(b.bodyAnimator) == "ExperimentSit";

        // Nom de l'animation en cours sur un animateur du jeu (null s'il n'y en a pas).
        private static string ClipCourant(Animator a)
        {
            if (a == null) return null;
            AnimatorClipInfo[] infos = a.GetCurrentAnimatorClipInfo(0);
            return infos.Length > 0 && infos[0].clip != null ? infos[0].clip.name : null;
        }

        // ------------------------------------------------------------------
        // Ordre d'affichage temporaire (champ « ordres » d'une chaîne)
        // ------------------------------------------------------------------

        // Dans le jeu, l'ordre d'affichage d'un membre est fixé une fois pour toutes (Limb.Awake) ; ce qui est collé
        // dessus (vêtement, sprite temporaire, particules de sang) reçoit à sa création « ordre du membre + un écart ».
        // On décale donc le membre ET tout ce qu'il porte de la même valeur, et on retire cette valeur à la fin.
        private static List<OrdreModifie> AppliquerOrdres(int?[][] ordresParChaine, Limb[][] chaines)
        {
            List<OrdreModifie> liste = null;
            for (int c = 0; c < chaines.Length; c++)
            {
                int?[] ordres = ordresParChaine != null ? ordresParChaine[c] : null;   // ceux de la chaîne, ou de son repli
                if (ordres == null) continue;
                for (int i = 0; i < chaines[c].Length && i < ordres.Length; i++)
                {
                    if (!ordres[i].HasValue) continue;
                    Limb membre = chaines[c][i];
                    var sr = membre.GetComponent<SpriteRenderer>();
                    if (sr == null) continue;
                    int avant = sr.sortingOrder;
                    int delta = ordres[i].Value - avant;
                    if (delta == 0) continue;
                    var m = new OrdreModifie { Membre = membre, Nom = membre.name, Delta = delta };
                    foreach (Renderer r in membre.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sortingOrder += delta;
                        m.Touches.Add(r);
                    }
                    if (liste == null) liste = new List<OrdreModifie>();
                    liste.Add(m);
                    Plugin.Detail($"Sorting order of {m.Nom}: {avant} → {ordres[i].Value} ({m.Touches.Count} element(s) shifted by {delta:+0;-0})");
                }
            }
            return liste;
        }

        // Champ « ordreCorps » : chaque membre du personnage (et ce qu'il porte) reçoit le même décalage. L'ordre des
        // membres entre eux ne change pas ; seul le personnage entier passe devant un autre qui le chevauche.
        private static List<OrdreModifie> DecalerCorps(Body b, int delta, List<OrdreModifie> liste)
        {
            if (b.limbs == null) return liste;
            int n = 0;
            foreach (Limb membre in b.limbs)
            {
                if (membre == null) continue;
                var m = new OrdreModifie { Membre = membre, Nom = membre.name, Delta = delta };
                foreach (Renderer r in membre.GetComponentsInChildren<Renderer>(true))
                {
                    r.sortingOrder += delta;
                    m.Touches.Add(r);
                }
                if (liste == null) liste = new List<OrdreModifie>();
                liste.Add(m);
                n++;
            }
            Plugin.Detail($"Sorting order of the whole character '{b.name}': {n} limb(s) shifted by {delta:+0;-0}");
            return liste;
        }

        private static void RestaurerOrdres(Instance inst, string raison)
        {
            if (inst.Ordres == null) return;
            foreach (OrdreModifie m in inst.Ordres)
            {
                if (m.Membre == null) continue;   // personnage détruit (fin de partie) : rien à remettre
                int remis = 0;
                foreach (Renderer r in m.Membre.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // Décalé par nous au départ, ou créé pendant l'emote à partir de l'ordre décalé du membre
                    // (vêtement enfilé, sprite temporaire du jeu). Un objet pris en main entre-temps n'est pas touché.
                    bool decale = m.Touches.Contains(r) || r.name == "TempSprite" || r.GetComponent("WearableExtension") != null;
                    if (!decale) continue;
                    r.sortingOrder -= m.Delta;
                    remis++;
                }
                var sr = m.Membre.GetComponent<SpriteRenderer>();
                Plugin.Detail($"Sorting order of {m.Nom} restored ({(sr != null ? sr.sortingOrder.ToString() : "?")}, {remis} element(s)) — {raison}");
            }
            inst.Ordres = null;
        }

        // ------------------------------------------------------------------
        // Pose
        // ------------------------------------------------------------------

        // Appelé chaque image (Postfix de HandleVisuals), après que le jeu a posé les membres.
        public static void AppliquerPose(Body b)
        {
            if (b == null || !_parBody.TryGetValue(b.GetInstanceID(), out Instance inst) || !b.standing) return;
            try
            {
                SansPoseArme(inst);
                MemoriserPoseJeu(inst);
                float[] anglesJeu = AnglesBras(inst);     // diagnostic : null s'il est coupé ou si l'emote a plus de 0,5 s
                AppliquerPoseInterne(inst);
                if (anglesJeu != null) EcrireAngles(inst, anglesJeu);
                SpriteModifier.Maintenir(inst.Sprites);   // si le jeu a remis le sprite d'origine pendant l'image, on réapplique la copie
            }
            catch (Exception ex)
            {
                // Une erreur ici tournerait à chaque image : on arrête l'emote et on écrit la cause dans le journal.
                Plugin.Logger.LogError($"Emote {inst.Def.Id}: error while posing, emote stopped: {ex}");
                Terminer(inst, "internal error (see log)", notifier: true);
            }
        }

        // Arme en main (1.4, défaut vu dans une vidéo de joueur, cause mesurée le 20/12/2026) : avec un objet « gun » dans
        // la main, le jeu met l'animateur des bras en pose de visée (bras levé, avant-bras plié, orienté vers la souris à
        // chaque image). Les angles relatifs des emotes s'ajoutaient à cette pose : bras replié par-dessus la tête, et
        // geste qui suit la souris. Pendant une emote qui anime un bras, après le calcul du jeu (Postfix de HandleVisuals) :
        //  - « gun » = false : l'animateur, évalué après les Update, revient à la pose mains vides ;
        //  - l'arme est remise dans sa position portée (celle que le jeu lui donne quand le mouvement est bloqué) au lieu
        //    d'être pointée vers la souris.
        // À la fin de l'emote, on n'y touche plus : le jeu remet « gun » à vrai à l'image suivante et le bras repart en visée.
        private static void SansPoseArme(Instance inst)
        {
            Body b = inst.Body;
            if (!inst.BrasAnimes || b.armsAnimator == null || !b.HoldingItem(b.handSlot)) return;
            Item item = b.GetItem(b.handSlot);
            if (item == null || item.Stats == null || !item.Stats.HasTag("gun")) return;
            b.armsAnimator.SetBool("gun", false);
            item.transform.localEulerAngles = new Vector3(0f, 0f, item.Stats.slotRotation);
        }

        // Pose du jeu mise de côté, puis remise avant son prochain calcul.
        //
        // En temps normal le jeu réécrit chaque membre à chaque image. Mais pendant un redressement (standLerpTime < 1 :
        // 0,4 s après la position assise ou une chute, quelques images après un saut ou un choc), Body.HandleVisuals
        // mélange la pose de l'image PRÉCÉDENTE avec la nouvelle (Vector2.Lerp, Mathf.LerpAngle). Si l'image précédente
        // contient notre geste, il est gardé puis rajouté par-dessus : les angles s'empilent et les bras tournent sur
        // eux-mêmes. On rend donc au jeu sa propre pose juste avant qu'il calcule, et le geste n'est ajouté qu'une fois.
        private static void MemoriserPoseJeu(Instance inst)
        {
            if (inst.PoseJeuPosition == null)
            {
                inst.PoseJeuPosition = new Vector3[inst.Chaines.Length][];
                inst.PoseJeuRotation = new Quaternion[inst.Chaines.Length][];
                for (int c = 0; c < inst.Chaines.Length; c++)
                {
                    inst.PoseJeuPosition[c] = new Vector3[inst.Chaines[c].Length];
                    inst.PoseJeuRotation[c] = new Quaternion[inst.Chaines[c].Length];
                }
            }
            for (int c = 0; c < inst.Chaines.Length; c++)
                for (int i = 0; i < inst.Chaines[c].Length; i++)
                {
                    Transform tr = inst.Chaines[c][i].transform;
                    inst.PoseJeuPosition[c][i] = tr.localPosition;
                    inst.PoseJeuRotation[c][i] = tr.rotation;
                }
            inst.PoseJeuValide = true;
        }

        // Appelé avant le calcul du jeu (Prefix) et à l'arrêt de l'emote. Sans effet si rien n'a été mémorisé depuis,
        // ou si le personnage n'est plus debout (au sol, ses membres sont pilotés par la physique).
        private static void RemettrePoseJeu(Instance inst)
        {
            if (!inst.PoseJeuValide) return;
            inst.PoseJeuValide = false;
            if (inst.Body == null || !inst.Body.standing) return;
            for (int c = 0; c < inst.Chaines.Length; c++)
                for (int i = 0; i < inst.Chaines[c].Length; i++)
                {
                    Limb l = inst.Chaines[c][i];
                    if (l == null) continue;
                    l.transform.localPosition = inst.PoseJeuPosition[c][i];
                    l.transform.rotation = inst.PoseJeuRotation[c][i];
                }
        }

        // ------------------------------------------------------------------
        // Diagnostic (config [Debug] LogAngles, désactivé par défaut)
        // ------------------------------------------------------------------

        private static readonly string[] NomsBras = { "UpArmF", "DownArmF", "HandF", "UpArmB", "DownArmB", "HandB" };
        private const float DureeJournalAngles = 0.5f;

        // Angles (degrés, 0 à 360) des six segments de bras tels que le jeu vient de les poser, avant notre geste.
        private static float[] AnglesBras(Instance inst)
        {
            if (Plugin.JournalAngles == null || !Plugin.JournalAngles.Value) return null;
            if (Time.time - inst.Debut > DureeJournalAngles) return null;
            if (inst.Bras == null)
            {
                inst.Bras = new Limb[NomsBras.Length];
                if (inst.Body.limbs != null)
                    for (int n = 0; n < NomsBras.Length; n++)
                        foreach (Limb l in inst.Body.limbs)
                            if (l != null && l.name == NomsBras[n]) { inst.Bras[n] = l; break; }
            }
            var angles = new float[NomsBras.Length];
            for (int n = 0; n < NomsBras.Length; n++)
                angles[n] = inst.Bras[n] != null ? inst.Bras[n].transform.eulerAngles.z : float.NaN;
            return angles;
        }

        // Diagnostic jambes (même réglage LogAngles, 09/12/2026) : pose debout du jeu, joueur local, SANS emote en cours.
        // Une ligne toutes les 0,5 s. Repère du corps (unités, x vers l'avant si isRight) : pour chaque segment,
        // angle par rapport au corps, position du pivot du sprite, position de l'articulation (hanche / genou / cheville),
        // bas du sprite (boîte englobante, transparence comprise) et nom du sprite. Ne change rien au jeu.
        private static readonly string[] NomsJambes = { "ThighF", "CrusF", "FootF", "ThighB", "CrusB", "FootB" };
        private static float _prochainJournalJambes;

        public static void JournalJambes(Body b)
        {
            if (Plugin.JournalAngles == null || !Plugin.JournalAngles.Value) return;
            if (b == null || !b.standing || b.limbs == null || PlayerCamera.main == null || PlayerCamera.main.body != b) return;
            if (_parBody.ContainsKey(b.GetInstanceID()) || Time.time < _prochainJournalJambes) return;
            _prochainJournalJambes = Time.time + 0.5f;
            Transform c = b.transform;
            var sb = new System.Text.StringBuilder();
            sb.Append($"Legs (standing, no emote) isRight={b.isRight} scale=({c.lossyScale.x:F3};{c.lossyScale.y:F3}) bodyZ={c.eulerAngles.z:F2} idle={b.idleTime:F1} s vel={b.rb.velocity.magnitude:F2}");
            foreach (string nom in NomsJambes)
            {
                Limb l = null;
                foreach (Limb x in b.limbs) if (x != null && x.name == nom) { l = x; break; }
                if (l == null) { sb.Append($" | {nom} missing"); continue; }
                Vector3 pivot = c.InverseTransformPoint(l.transform.position);
                Vector3 art = c.InverseTransformPoint(Articulation(l));
                var sr = l.GetComponent<SpriteRenderer>();
                string bas = sr != null ? c.InverseTransformPoint(sr.bounds.min).y.ToString("F4") : "-";
                string sprite = sr != null && sr.sprite != null ? $"{sr.sprite.name} flipX={sr.flipX}" : "-";
                sb.Append($" | {nom} z={Mathf.DeltaAngle(c.eulerAngles.z, l.transform.eulerAngles.z):F2} pivot=({pivot.x:F4};{pivot.y:F4}) joint=({art.x:F4};{art.y:F4}) minY={bas} {sprite}");
            }
            Plugin.Logger.LogInfo(sb.ToString());
        }

        // Une ligne par image : pour chaque segment, l'angle posé par le jeu puis l'angle affiché (jeu + geste).
        // Si la correction tient, l'angle du jeu évolue doucement d'une image à l'autre pendant un redressement.
        private static void EcrireAngles(Instance inst, float[] anglesJeu)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"Angles {inst.Def.Id} t={Time.time - inst.Debut:F3} s, standLerp={inst.Body.standLerpTime:F2}, idle={inst.Body.idleTime:F1} s");
            for (int n = 0; n < NomsBras.Length; n++)
            {
                if (inst.Bras[n] == null) continue;
                sb.Append($" | {NomsBras[n]} {anglesJeu[n]:F0}→{inst.Bras[n].transform.eulerAngles.z:F0}");
            }
            Plugin.Logger.LogInfo(sb.ToString());
        }

        private static void AppliquerPoseInterne(Instance inst)
        {
            Body b = inst.Body;
            float t = inst.Def.Temps(Time.time - inst.Debut);   // en boucle : le temps revient au début de la partie répétée
            // Sens : le jeu retourne le personnage avec localScale.x = -1 quand il regarde à gauche et multiplie
            // ses propres angles par num = isRight ? 1 : -1 ; on fait pareil pour que les gestes partent vers l'avant des deux côtés.
            float sens = b.isRight ? 1f : -1f;

            for (int c = 0; c < inst.Chaines.Length; c++)
            {
                Limb[] chaine = inst.Chaines[c];
                Vector3[] attache = inst.Attache[c];
                EmoteDefinition.Chaine def = inst.Def.Chaines[c];

                // 1) Avant de bouger quoi que ce soit : où est l'articulation du segment suivant, dans le repère du segment courant ?
                //    (position posée par l'animation du jeu : le coude est sur le bras, le poignet sur l'avant-bras)
                for (int i = 1; i < chaine.Length; i++)
                    attache[i] = chaine[i - 1].transform.InverseTransformPoint(Articulation(chaine[i]));

                // 2) Puis on traite la chaîne dans l'ordre : chaque segment est recollé sur l'articulation (déjà déplacée)
                //    du précédent, décalé de son propre décalage, puis tourné de la rotation cumulée (parents + la sienne).
                // Geste visé (emote à deux) : les rotations du bras et de l'avant-bras sont calculées pour atteindre la cible.
                float[] vise = (def.Vise != null && inst.Cible != null && chaine.Length >= 2) ? AnglesVises(inst, chaine, def, t) : null;
                float cumul = 0f;
                for (int i = 0; i < chaine.Length; i++)
                {
                    Transform tr = chaine[i].transform;
                    Vector3 pivot;
                    if (i == 0)
                    {
                        pivot = Articulation(chaine[0]); // articulation de base (épaule, cou...)
                    }
                    else
                    {
                        pivot = chaine[i - 1].transform.TransformPoint(attache[i]); // coude / poignet, après déplacement du parent
                        tr.position += pivot - Articulation(chaine[i]);            // recoller
                    }

                    // Décalage en pixels du jeu (x vers l'avant, y vers le haut) → unités du monde.
                    inst.Def.Deplacement(def, i, t, out float dx, out float dy);
                    if (dx != 0f || dy != 0f)
                    {
                        var d = new Vector3(dx * sens / inst.Ppu[c][i], dy / inst.Ppu[c][i], 0f);
                        tr.position += d;
                        pivot += d;
                    }

                    if (vise != null) cumul = vise[Mathf.Min(i, 1)];   // la main suit l'avant-bras
                    else cumul += inst.Def.Angle(def, i, t) * sens;
                    if (vise == null && def.Absolu)
                    {
                        // Angle voulu par rapport au corps, quelle que soit la pose du jeu (regard vers la souris).
                        float actuel = Mathf.DeltaAngle(b.transform.eulerAngles.z, tr.eulerAngles.z);
                        float ecart = Mathf.DeltaAngle(actuel, cumul);
                        if (ecart != 0f) tr.RotateAround(pivot, Vector3.forward, ecart);
                    }
                    else if (cumul != 0f) tr.RotateAround(pivot, Vector3.forward, cumul);
                }
            }
        }

        // ------------------------------------------------------------------
        // Queue (1.4) : TailScript.Update calcule chaque image le nouvel angle À PARTIR de l'angle actuel de la queue.
        // Avant son calcul, on lui rend son propre angle de l'image précédente (il ne part pas du nôtre) ; après, on note
        // ce nouvel angle « naturel » puis on impose celui de l'emote.
        // ------------------------------------------------------------------

        public static void QueueAvant(Transform q)
        {
            if (_parQueue.Count == 0 || q == null || !_parQueue.TryGetValue(q.GetInstanceID(), out Instance inst)) return;
            if (!float.IsNaN(inst.QueueNaturel)) AngleLocal(q, inst.QueueNaturel);
        }

        public static void QueueApres(Transform q)
        {
            if (_parQueue.Count == 0 || q == null || !_parQueue.TryGetValue(q.GetInstanceID(), out Instance inst)) return;
            Body b = inst.Body;
            if (b == null || !b.standing) return;
            try
            {
                float naturel = q.localEulerAngles.z;
                if (naturel > 180f) naturel -= 360f;
                inst.QueueNaturel = naturel;
                float angle = inst.Def.Angle(inst.QueueDef, 0, inst.Def.Temps(Time.time - inst.Debut));
                if (inst.QueueDef.Absolu)
                {
                    // Angle par rapport au corps, dans le sens du regard (même convention que les membres) : mesuré le
                    // 20/12/2026, il augmente de 1° quand l'angle local de la queue augmente de 1°, des deux côtés.
                    float actuel = Mathf.DeltaAngle(b.transform.eulerAngles.z, q.eulerAngles.z) * (b.isRight ? 1f : -1f);
                    AngleLocal(q, naturel + Mathf.DeltaAngle(actuel, angle));
                }
                else AngleLocal(q, naturel + angle);
            }
            catch (Exception ex)
            {
                _parQueue.Remove(q.GetInstanceID());
                Plugin.Logger.LogError($"Emote {inst.Def.Id}: tail animation stopped ({ex.GetType().Name}: {ex.Message})");
            }
        }

        private static void AngleLocal(Transform q, float z)
        {
            Vector3 e = q.localEulerAngles;
            e.z = z;
            q.localEulerAngles = e;
        }

        // ------------------------------------------------------------------
        // Geste visé : la main va chercher un point (le haut de la tête du partenaire)
        // ------------------------------------------------------------------

        // Donne (ou retire, avec null) une cible au geste en cours d'un personnage.
        public static void Viser(Body b, Func<Vector3?> cible)
        {
            Viser(b, cible != null ? (Func<EmoteDefinition.Chaine, Vector3?>)(_ => cible()) : null);
        }

        // Variante : un point par chaîne (câlin : chaque bras vise son endroit du dos).
        public static void Viser(Body b, Func<EmoteDefinition.Chaine, Vector3?> cible)
        {
            if (b != null && _parBody.TryGetValue(b.GetInstanceID(), out Instance inst)) inst.Cible = cible;
        }

        // Empêche l'assise et relève un personnage assis, comme pendant une emote (voir GarderActif).
        // Sert à la cible d'une emote à deux, qui n'a pas d'emote à elle. Renvoie true s'il a fallu le relever.
        public static bool Relever(Body b)
        {
            if (b == null) return false;
            if (b.idleTime > PlafondInactivite) b.idleTime = PlafondInactivite;
            bool releve = false;
            if (ClipCourant(b.bodyAnimator) == "ExperimentSit")
            {
                b.bodyAnimator.Play("Grounded");
                b.standLerpTime = 0f;
                releve = true;
            }
            if (ClipCourant(b.armsAnimator) == "ArmsSit")
            {
                b.armsAnimator.Play("Grounded");
                releve = true;
            }
            return releve;
        }

        // Épaule et longueur utile du bras qui ferait le geste visé de cette emote (bras + avant-bras + demi-main).
        public static bool MesurerBras(Body b, EmoteDefinition def, out Vector3 epaule, out float portee)
        {
            epaule = Vector3.zero;
            portee = 0f;
            if (b == null || def == null || !b.standing) return false;
            Limb[][] chaines;
            if (_parBody.TryGetValue(b.GetInstanceID(), out Instance inst) && inst.Def == def) chaines = inst.Chaines;
            else
            {
                Resolution r = Resoudre(b, def);
                if (r.Refus != null) return false;
                chaines = r.Chaines;
            }
            for (int c = 0; c < chaines.Length && c < def.Chaines.Count; c++)
            {
                if (def.Chaines[c].Vise == null || chaines[c] == null || chaines[c].Length < 2) continue;
                MesurerChaine(chaines[c], out epaule, out _, out _, out float l1, out float l2);
                portee = l1 + l2;
                return portee > 0.05f;
            }
            return false;
        }

        // Épaule, coude et point de la main (dans la pose du moment), et longueurs des deux tronçons : épaule→coude,
        // coude→main. Le point de la main est le CENTRE de son image tel que le jeu l'affiche (depuis la 0.9.2) : on ne
        // suppose plus rien sur l'endroit où la main est attachée à l'avant-bras. `poignet` reçoit ce point.
        private static void MesurerChaine(Limb[] chaine, out Vector3 epaule, out Vector3 coude, out Vector3 poignet, out float l1, out float l2)
        {
            epaule = Articulation(chaine[0]);
            coude = Articulation(chaine[1]);
            l1 = Vector2.Distance(epaule, coude);
            if (chaine.Length >= 3)
            {
                SpriteRenderer sr = chaine[2].GetComponent<SpriteRenderer>();
                poignet = sr != null && sr.sprite != null ? sr.bounds.center : Articulation(chaine[2]);
                poignet.z = coude.z;
                l2 = Vector2.Distance(coude, poignet);
            }
            else
            {
                // Bras sans main : on suppose un avant-bras de la longueur du bras, dans son prolongement.
                poignet = coude + (coude - epaule);
                l2 = l1;
            }
        }

        // Rotations à donner au bras [0] et à l'avant-bras [1] (degrés, dans le monde, par rapport à la pose du jeu)
        // pour que la main arrive sur la cible : triangle épaule – coude – main, coude vers le bas. Le geste monte
        // pendant l'entrée, tient, puis redescend ; pendant la tenue, l'avant-bras fait un léger va-et-vient.
        private static float[] AnglesVises(Instance inst, Limb[] chaine, EmoteDefinition.Chaine def, float t)
        {
            Vector3? cible = inst.Cible(def);
            if (!cible.HasValue) return null;
            MesurerChaine(chaine, out Vector3 epaule, out Vector3 coude, out Vector3 poignet, out float l1, out float l2);
            if (l1 < 0.02f || l2 < 0.02f) return null;

            // Geste en étapes (« trajet », tope-là) : la main vise d'abord un point levé de son côté (« preparation »),
            // puis glisse vers le point visé (« avance »), recule un peu après le choc (« recul »).
            Vector3 point = cible.Value;
            float poidsTrajet = -1f;
            if (def.Trajet != null)
            {
                EmoteDefinition.Trajet(def, t, out poidsTrajet, out float avance, out float recul);
                float avant = inst.Body.isRight ? 1f : -1f, longueur = l1 + l2;
                float px = def.Preparation != null ? def.Preparation[0] : 0.25f, py = def.Preparation != null ? def.Preparation[1] : 0.85f;
                Vector3 levee = epaule + new Vector3(avant * px * longueur, py * longueur, 0f);
                point = Vector3.Lerp(levee, cible.Value, avance) - new Vector3(avant * recul, 0f, 0f);
            }
            Vector2 v = (Vector2)(point - epaule);
            float distance = v.magnitude;
            if (distance < 0.01f) return null;
            float d = Mathf.Clamp(distance, Mathf.Abs(l1 - l2) + 0.02f, l1 + l2 - 0.02f);   // hors de portée : bras tendu vers la cible
            float versCible = Mathf.Atan2(v.y, v.x);
            float ouverture = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            float brasA = versCible + ouverture, brasB = versCible - ouverture;
            float angleBras = Mathf.Sin(brasA) < Mathf.Sin(brasB) ? brasA : brasB;          // des deux solutions, celle au coude le plus bas
            Vector2 nouveauCoude = (Vector2)epaule + l1 * new Vector2(Mathf.Cos(angleBras), Mathf.Sin(angleBras));
            Vector2 but = (Vector2)epaule + v / distance * d;
            float angleAvantBras = Mathf.Atan2(but.y - nouveauCoude.y, but.x - nouveauCoude.x);

            float actuelBras = Mathf.Atan2(coude.y - epaule.y, coude.x - epaule.x) * Mathf.Rad2Deg;
            float actuelAvantBras = Mathf.Atan2(poignet.y - coude.y, poignet.x - coude.x) * Mathf.Rad2Deg;

            // Poids du geste : 0 → 1 pendant l'entrée, 1 pendant la tenue, 1 → 0 pendant la sortie.
            // En boucle (câlin) : l'entrée dure « debutBoucle », puis le geste tient sans sortie ; la caresse (tapotements)
            // se répète à chaque tour de la partie [debutBoucle, duree] et vaut 0 aux deux bouts (la boucle se referme).
            float duree = inst.Def.Duree;
            bool boucle = inst.Def.Boucle && inst.Def.DebutBoucle > 0.05f;
            float entree = boucle ? inst.Def.DebutBoucle : Mathf.Min(0.4f, duree / 3f);
            float sortie = boucle ? duree + 1f : duree - entree;   // en boucle : jamais atteinte
            float x = t < entree ? t / entree : (t > sortie ? (duree - t) / entree : 1f);
            x = Mathf.Clamp01(x);
            float poids = x * x * (3f - 2f * x);
            if (poidsTrajet >= 0f) poids = poidsTrajet;

            // Caresse : pendant la tenue, la main se soulève puis revient, « passages » fois.
            float caresse = 0f;
            float tenue = boucle ? duree - entree : duree - 2f * entree;
            if (def.Trajet == null && def.Caresse != null && tenue > 0.05f && t >= entree && t <= entree + tenue)
            {
                float phase = (t - entree) / tenue * Mathf.Max(1, def.Caresse.Passages);
                float leve = 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * phase));                // 0 → 1 → 0 à chaque passage
                caresse = def.Caresse.Amplitude * leve * (Mathf.Cos(angleAvantBras) >= 0f ? 1f : -1f);   // vers le haut des deux côtés
            }

            if (!inst.ViseeEcrite)
            {
                inst.ViseeEcrite = true;
                Plugin.Detail($"Emote {inst.Def.Id}: aimed gesture on '{inst.Body.name}' — arm {l1:F2} + {l2:F2} = {l1 + l2:F2} units, target {distance:F2} units from the shoulder{(distance > l1 + l2 ? " (out of reach: arm extended)" : "")}");
                // Points mesurés (monde), pour vérifier la géométrie : épaule, coude, centre de l'image de la main, attache de la main.
                Vector3 attacheMain = chaine.Length >= 3 ? Articulation(chaine[2]) : poignet;
                Plugin.Detail($"Emote {inst.Def.Id}: measured points — shoulder ({epaule.x:F2};{epaule.y:F2}), elbow ({coude.x:F2};{coude.y:F2}), hand center ({poignet.x:F2};{poignet.y:F2}), hand attachment ({attacheMain.x:F2};{attacheMain.y:F2}), target ({cible.Value.x:F2};{cible.Value.y:F2})");
            }
            // Rotation à appliquer depuis la pose du jeu. DeltaAngle prend le plus court chemin : près de 180° (main levée
            // au-dessus de la tête, tope-là), un rien le faisait basculer de l'autre côté et l'avant-bras se pliait à
            // l'envers pendant la montée ou la descente (Dune, 22/11/2026). On garde donc la rotation la plus proche de
            // celle de l'image précédente ; à la première image, une grande rotation part vers l'avant.
            float sensCorps = inst.Body.isRight ? 1f : -1f;
            float dBras = Mathf.DeltaAngle(actuelBras, angleBras * Mathf.Rad2Deg);
            float dAvantBras = Mathf.DeltaAngle(actuelAvantBras, angleAvantBras * Mathf.Rad2Deg);
            if (inst.DernieresVisees.TryGetValue(def, out float[] precedentes) && precedentes[2] == sensCorps)
            {
                dBras = Continu(dBras, precedentes[0]);
                dAvantBras = Continu(dAvantBras, precedentes[1]);
            }
            else
            {
                dBras = VersLAvant(dBras, sensCorps);
                dAvantBras = VersLAvant(dAvantBras, sensCorps);
            }
            inst.DernieresVisees[def] = new[] { dBras, dAvantBras, sensCorps };
            return new[]
            {
                poids * dBras,
                poids * dAvantBras + caresse,
            };
        }

        // Même angle à 360° près, le plus proche de `precedent`.
        private static float Continu(float d, float precedent)
        {
            while (d - precedent > 180f) d -= 360f;
            while (d - precedent < -180f) d += 360f;
            return d;
        }

        // Grande rotation (plus de 90°) vers l'arrière : on prend plutôt le tour équivalent vers l'avant (sens du corps).
        private static float VersLAvant(float d, float sens)
        {
            return d * sens < -90f ? d + 360f * sens : d;
        }

        // Point d'articulation d'un segment, en coordonnées monde (même convention que le jeu pour bonusRot).
        private static Vector3 Articulation(Limb l)
        {
            return l.joint != null ? l.transform.TransformPoint(l.joint.anchor) : l.transform.position;
        }
    }
}
