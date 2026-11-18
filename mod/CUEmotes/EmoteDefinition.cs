using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CUEmotes
{
    // Description d'une emote, lue depuis un fichier JSON du dossier plugins\CUEmotes\emotes\.
    // Ajouter une emote = ajouter un fichier, sans toucher au code.
    //
    // Ce fichier ne dépend pas d'Unity : il est aussi compilé dans l'outil CUEmotes.Validate,
    // qui vérifie les JSON à chaque compilation du mod (voir CUEmotes.csproj).
    //
    // Vocabulaire :
    //  - une "chaîne" = une suite de segments attachés (ex. bras, avant-bras, main) ;
    //  - pour chaque segment, des "clés" (temps, angle) : l'angle est interpolé en douceur entre deux clés ;
    //  - une "oscillation" facultative ajoutée par-dessus : amplitude × sin(2π·fréquence·temps), avec un début,
    //    une amorce (montée progressive) et un retard ;
    //  - l'"enveloppe" de la chaîne (clés 0..1) module l'amplitude des oscillations (0 = pas d'oscillation) ;
    //  - des "décalages" facultatifs par segment : clés (temps, x, y) en pixels du jeu, x = vers l'avant du
    //    personnage, y = vers le haut ; les segments rattachés suivent ;
    //  - des "images" facultatives : PNG du dossier emotes\ collé sur un segment pendant l'emote ;
    //  - "boucle" : l'emote se répète jusqu'à ce qu'on l'arrête. Le temps va de 0 à "duree" une première fois,
    //    puis rejoue sans fin la partie ["debutBoucle", "duree"] ; tout ce qui précède "debutBoucle" est l'entrée
    //    (ex. lever les bras), jouée une seule fois. La pose à "debutBoucle" et la pose à "duree" doivent être
    //    identiques, sinon le fichier est rejeté (le geste sauterait à chaque tour) ;
    //  - des "ordres" facultatifs par segment : ordre d'affichage imposé au membre pendant l'emote (plus grand =
    //    plus devant). Sert à faire passer un membre de l'arrière devant le torse. Repères du jeu : bras arrière
    //    -50/-60/-40, jambe arrière -10 à -30, torse 10/20, tête 50, jambe avant 100 à 80, bras avant 150/160/170.
    public class EmoteDefinition
    {
        [JsonProperty("id")] public string Id;            // identifiant (clé de config, nom dans le journal)
        // Nom affiché, facultatif : un texte, ou un nom par langue du jeu { "EN": "Wave", "fr-FR": "Saluer", "zh-CN": "挥手" }.
        // Sans nom pour la langue active : l'anglais, puis le premier nom donné, puis le nom du fichier.
        [JsonProperty("nom")] public JToken NomBrut;
        [JsonIgnore] public string NomParDefaut;                 // nom du fichier, posé au chargement
        [JsonIgnore] public static Func<string> Langue;          // langue active du jeu (posée par le mod ; null dans l'outil de validation)
        [JsonIgnore] public string Nom => NomPour(Langue != null ? Langue() : "EN");

        public string NomPour(string langue)
        {
            if (NomBrut is JValue v && v.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)v)) return (string)v;
            if (NomBrut is JObject o)
            {
                foreach (string cle in new[] { langue, "EN" })
                    if (cle != null && o[cle] is JValue t && t.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)t)) return (string)t;
                foreach (JProperty p in o.Properties())
                    if (p.Value is JValue t && t.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)t)) return (string)t;
            }
            return !string.IsNullOrWhiteSpace(NomParDefaut) ? NomParDefaut : Id;
        }
        [JsonProperty("icone")] public string Icone;      // facultatif : PNG du dossier emotes\ affiché dans la roue (24×24 px conseillé)
        [JsonProperty("ordre")] public int Ordre = 1000;  // facultatif : place dans la roue (petit = en premier) ; à égalité, ordre des fichiers
        [JsonProperty("type")] public string Type = "solo";   // "solo", ou "a_deux" : la choisir fait une offre aux joueurs proches (le geste à deux n'est pas encore joué)
        [JsonIgnore] public bool ADeux => Type == "a_deux";
        [JsonProperty("boucle")] public bool Boucle;      // true = l'emote se répète jusqu'à ce qu'on l'arrête
        [JsonProperty("debutBoucle")] public float DebutBoucle; // s : début de la partie répétée (0 = toute l'emote) ; seulement avec "boucle"
        [JsonProperty("touche")] public string Touche;    // touche par défaut (nom Unity KeyCode : J, K, F5...)
        [JsonProperty("duree")] public float Duree;       // durée totale en secondes
        // Facultatif : routine du jeu lancée au démarrage (« ebrouer » = Body.WaterShake, « asseoir » = assise du jeu,
        // à utiliser avec "boucle": true). Une emote avec action peut
        // n'avoir aucune chaîne : le jeu anime alors le personnage lui-même.
        [JsonProperty("action")] public string Action;
        [JsonProperty("chaines")] public List<Chaine> Chaines = new List<Chaine>();
        [JsonProperty("images")] public List<Image> Images = new List<Image>();
        [JsonProperty("sprites")] public List<ModifSprite> Sprites = new List<ModifSprite>();

        // Sprite d'un membre remplacé pendant l'emote par une copie retouchée (ex. une main avec le pouce levé).
        // Coordonnées en pixels du sprite d'origine : origine en bas à gauche, y vers le haut (convention Unity) ;
        // une position hors du sprite agrandit la copie, le pivot reste au même endroit à l'écran.
        public class ModifSprite
        {
            [JsonProperty("segment")] public string Segment;      // membre dont le sprite est remplacé (ex. HandF)
            [JsonProperty("fichier")] public string Fichier;      // PNG facultatif du dossier emotes\ collé sur la copie (s'il existe)
            [JsonProperty("position")] public float[] Position;   // (x, y) où coller le PNG
            [JsonProperty("auto")] public PouceAuto Auto;         // dessin automatique si le PNG est absent
        }

        public class PouceAuto
        {
            [JsonProperty("position")] public float[] Position;   // (x, y) du coin bas-gauche du bloc
            [JsonProperty("taille")] public float[] Taille;       // (largeur, hauteur) en pixels
        }

        // Va-et-vient de l'avant-bras pendant un geste visé (la main se soulève puis revient sur la tête).
        public class Caresse
        {
            [JsonProperty("amplitude")] public float Amplitude = 8f;          // degrés
            [JsonProperty("passages")] public int Passages = 3;               // nombre d'allers-retours pendant la tenue
            // Où poser la main sur la tête du partenaire : 0 = bas de l'image de la tête, 1 = tout en haut (pointe des oreilles).
            [JsonProperty("hauteur")] public float Hauteur = 0.65f;
            // Écart voulu entre les deux têtes (unités du jeu, mesuré à l'horizontale) quand le geste commence. Si le bras
            // est trop court pour cet écart, les personnages se tiennent au plus loin que le bras permet.
            [JsonProperty("ecart")] public float Ecart = 4.5f;
            // Où poser la main en LARGEUR sur la tête du partenaire : 0 = bord de la tête du côté de celui qui caresse,
            // 0,5 = milieu. Viser le côté proche laisse les deux personnages plus écartés (le bras est court).
            [JsonProperty("cote")] public float Cote = 0.25f;
        }

        public class Chaine
        {
            [JsonProperty("segments")] public string[] Segments;              // noms des membres, du parent vers l'enfant
            // Emote à deux : "tete" = le bras (2 premiers segments) est orienté par le calcul pour que la main arrive sur le
            // haut de la tête du partenaire ; les « angles » ne servent alors que s'il n'y a pas de cible.
            [JsonProperty("vise")] public string Vise;
            [JsonProperty("caresse")] public Caresse Caresse;                 // facultatif : va-et-vient de l'avant-bras une fois la main posée
            [JsonProperty("enveloppe")] public float[][] Enveloppe;           // clés (temps, 0..1) ; absent = 1 partout
            [JsonProperty("angles")] public List<AnimationSegment> Angles;    // un par segment
            [JsonProperty("decalages")] public List<Decalage> Decalages;      // facultatif ; un par segment (null = aucun)
            [JsonProperty("ordres")] public int?[] Ordres;                    // facultatif ; un par segment (null = ordre d'affichage du jeu)

            // Que faire si un membre manque ou si la main est occupée ? Par défaut une chaîne est FACULTATIVE et se
            // joue jusqu'au dernier segment présent (un bras sans main bouge quand même) ; si son premier segment
            // manque, elle est simplement sautée. L'emote n'est refusée que si une chaîne indispensable ne peut pas
            // se jouer, ou s'il ne reste aucune chaîne.
            [JsonProperty("indispensable")] public bool Indispensable;        // sans cette chaîne (ou son repli), l'emote est refusée
            [JsonProperty("complet")] public bool Complet;                    // tous les segments sont exigés (ex. la main pour le pouce)
            [JsonProperty("mainLibre")] public bool MainLibre;                // la main de la chaîne ne doit pas tenir d'objet
            [JsonProperty("repli")] public Repli Repli;                       // facultatif : autres membres à utiliser si la chaîne ne peut pas se jouer
            // Facultatif : nombre de segments en dessous duquel la chaîne raccourcie cède la place à son repli, si le
            // repli en a davantage (saluer : un bras avant réduit à son moignon laisse le geste au bras arrière).
            [JsonProperty("segmentsMin")] public int SegmentsMin;
            // Facultatif : ordres d'affichage utilisés à la place de « ordres » quand une AUTRE chaîne de l'emote est
            // sautée (membre manquant). Sert au bras arrière, caché derrière le torse : s'il reste le seul bras, on le
            // fait passer devant pour que le geste se voie.
            [JsonProperty("ordresSiSeul")] public int?[] OrdresSiSeul;
        }

        // Membres de rechange d'une chaîne (ex. le bras arrière quand la main avant manque). Mêmes angles et décalages.
        public class Repli
        {
            [JsonProperty("segments")] public string[] Segments;              // autant que dans la chaîne, dans le même ordre
            [JsonProperty("ordres")] public int?[] Ordres;                    // facultatif : ordre d'affichage pendant l'emote (bras arrière passé devant)
            [JsonProperty("mainLibre")] public bool MainLibre;                // la main de rechange doit être libre
            // Facultatif : (x, y) en pixels du sprite, ajouté à la position des retouches (« sprites ») de ces membres.
            // Les mains n'ont pas le même dessin : celle de l'arrière fait 5×4 px, celle de l'avant 6×4.
            [JsonProperty("decalageSprites")] public float[] DecalageSprites;
        }

        public class AnimationSegment
        {
            [JsonProperty("cles")] public float[][] Cles;                     // clés (temps, degrés)
            [JsonProperty("oscillation")] public Oscillation Oscillation;     // facultatif
        }

        public class Oscillation
        {
            [JsonProperty("amplitude")] public float Amplitude;   // degrés
            [JsonProperty("frequence")] public float Frequence;   // allers-retours par seconde
            [JsonProperty("debut")] public float Debut;           // s : l'oscillation ne commence qu'à partir de là
            [JsonProperty("amorce")] public float Amorce;         // s : montée progressive de l'amplitude (évite l'à-coup)
            [JsonProperty("retard")] public float Retard;         // s : décalage (ex. la main suit l'avant-bras)
        }

        public class Decalage
        {
            [JsonProperty("cles")] public float[][] Cles;                     // clés (temps, x px, y px)
        }

        public class Image
        {
            [JsonProperty("fichier")] public string Fichier;      // nom du PNG dans le dossier emotes\ (1 px du PNG = 1 px du jeu)
            [JsonProperty("segment")] public string Segment;      // membre porteur (ex. HandF)
            [JsonProperty("decalage")] public float[] Decalage;   // (x, y) en pixels depuis le pivot du membre, dans son repère
            [JsonProperty("rotation")] public float Rotation;     // degrés, dans le repère du membre
            [JsonProperty("teinte")] public string Teinte = "segment"; // "segment" = couleur relevée sur le membre ; "aucune" = couleurs du PNG
            [JsonProperty("devant")] public int Devant = 2;       // ordre de tri ajouté à celui du membre (2 = devant, comme les sprites temporaires du jeu)
        }

        // Avertissement (pas une erreur) : « duree » nettement plus longue que la dernière clé. Le corps suit les clés,
        // pas « duree » : allonger seulement « duree » ajoute une fin où rien ne bouge. null = rien à signaler
        // (aussi pour les emotes sans clé, animées par une routine du jeu : asseoir, ebrouer).
        public string AvertissementDuree()
        {
            float derniere = 0f;
            foreach (Chaine c in Chaines)
            {
                if (c == null) continue;
                if (c.Enveloppe != null) foreach (float[] k in c.Enveloppe) if (k != null && k.Length > 0) derniere = Math.Max(derniere, k[0]);
                if (c.Angles != null) foreach (AnimationSegment a in c.Angles) if (a?.Cles != null) foreach (float[] k in a.Cles) if (k != null && k.Length > 0) derniere = Math.Max(derniere, k[0]);
                if (c.Decalages != null) foreach (Decalage d in c.Decalages) if (d?.Cles != null) foreach (float[] k in d.Cles) if (k != null && k.Length > 0) derniere = Math.Max(derniere, k[0]);
            }
            if (derniere <= 0f || Duree <= derniere + 0.5f) return null;
            return $"'duree' is {Duree:0.##} s but the last key is at {derniere:0.##} s: nothing moves for the last {Duree - derniere:0.##} s. To make the emote longer, also shift the key times ('cles', 'enveloppe').";
        }

        // Vérifie la cohérence du fichier ; renvoie null si tout va bien, sinon le message d'erreur.
        public string Valider()
        {
            if (string.IsNullOrWhiteSpace(Id)) return "missing 'id' field";
            if (NomBrut != null && NomBrut.Type != JTokenType.Null && NomBrut.Type != JTokenType.String)
            {
                if (!(NomBrut is JObject noms)) return "'nom' must be a string or an object { \"EN\": ..., \"fr-FR\": ... }";
                foreach (JProperty p in noms.Properties())
                    if (p.Value.Type != JTokenType.String) return $"'nom': the value for language '{p.Name}' must be a string";
            }
            if (Duree <= 0f) return "'duree' must be > 0";
            if (Type != "solo" && Type != "a_deux") return "'type' must be \"solo\" or \"a_deux\"";
            if (Action != null && Action != "ebrouer" && Action != "asseoir") return "'action' must be \"ebrouer\" or \"asseoir\" (or absent)";
            if (Action == "asseoir" && !Boucle) return "'action' \"asseoir\" needs \"boucle\": true (the character stays seated until stopped)";
            if (Chaines == null) Chaines = new List<Chaine>();
            if (Chaines.Count == 0 && Action == null) return "no chain";
            if (!Boucle && DebutBoucle != 0f) return "'debutBoucle' is only used with \"boucle\": true";
            if (Boucle && (DebutBoucle < 0f || Duree - DebutBoucle < 0.1f))
                return "'debutBoucle' must be ≥ 0 and leave at least 0.1 s before 'duree'";
            foreach (Chaine c in Chaines)
            {
                if (c.Segments == null || c.Segments.Length == 0) return "chain without 'segments'";
                if (c.Vise != null && c.Vise != "tete") return "'vise' must be \"tete\" (or absent)";
                if (c.Vise != null && c.Segments.Length < 2) return "a chain with 'vise' must have at least 2 segments";
                string nomChaine = string.Join(">", c.Segments);
                if (c.Angles == null || c.Angles.Count != c.Segments.Length)
                    return $"chain {nomChaine}: 'angles' must have as many entries as there are segments";
                foreach (AnimationSegment a in c.Angles)
                {
                    if (a == null || a.Cles == null || a.Cles.Length == 0) return $"chain {nomChaine}: segment without 'cles'";
                    string e = ValiderCles(a.Cles, 2, nomChaine + " angles");
                    if (e != null) return e;
                }
                if (c.Enveloppe != null)
                {
                    string e = ValiderCles(c.Enveloppe, 2, nomChaine + " enveloppe");
                    if (e != null) return e;
                }
                if (c.Decalages != null)
                {
                    if (c.Decalages.Count != c.Segments.Length)
                        return $"chain {nomChaine}: 'decalages' must have as many entries as there are segments (null allowed)";
                    foreach (Decalage d in c.Decalages)
                    {
                        if (d == null) continue;
                        if (d.Cles == null || d.Cles.Length == 0) return $"chain {nomChaine}: offset without 'cles'";
                        string e = ValiderCles(d.Cles, 3, nomChaine + " decalages");
                        if (e != null) return e;
                    }
                }
                if (c.Ordres != null && c.Ordres.Length != c.Segments.Length)
                    return $"chain {nomChaine}: 'ordres' must have as many entries as there are segments (null allowed)";
                if (c.OrdresSiSeul != null && c.OrdresSiSeul.Length != c.Segments.Length)
                    return $"chain {nomChaine}: 'ordresSiSeul' must have as many entries as there are segments (null allowed)";
                if (c.Repli != null)
                {
                    if (c.Repli.Segments == null || c.Repli.Segments.Length != c.Segments.Length)
                        return $"chain {nomChaine}: 'repli.segments' must have as many entries as 'segments'";
                    if (c.Repli.Ordres != null && c.Repli.Ordres.Length != c.Segments.Length)
                        return $"chain {nomChaine}: 'repli.ordres' must have as many entries as there are segments (null allowed)";
                    if (c.Repli.DecalageSprites != null && c.Repli.DecalageSprites.Length != 2)
                        return $"chain {nomChaine}: 'repli.decalageSprites' must be [x, y]";
                }
                if (Boucle)
                {
                    // Une boucle doit se refermer : même pose au début et à la fin de la partie répétée.
                    for (int i = 0; i < c.Segments.Length; i++)
                    {
                        float a0 = Angle(c, i, DebutBoucle), a1 = Angle(c, i, Duree);
                        if (Math.Abs(a0 - a1) > 0.5f)
                            return $"chain {nomChaine}, segment {c.Segments[i]}: the loop does not close (angle {a0:F1}° at {DebutBoucle:F2} s, {a1:F1}° at {Duree:F2} s)";
                        Deplacement(c, i, DebutBoucle, out float x0, out float y0);
                        Deplacement(c, i, Duree, out float x1, out float y1);
                        if (Math.Abs(x0 - x1) > 0.05f || Math.Abs(y0 - y1) > 0.05f)
                            return $"chain {nomChaine}, segment {c.Segments[i]}: the loop does not close (offset ({x0:F1};{y0:F1}) at {DebutBoucle:F2} s, ({x1:F1};{y1:F1}) at {Duree:F2} s)";
                    }
                }
            }
            if (Images != null)
            {
                foreach (Image im in Images)
                {
                    if (im == null) return "empty 'images' entry";
                    if (string.IsNullOrWhiteSpace(im.Fichier)) return "image without 'fichier'";
                    if (string.IsNullOrWhiteSpace(im.Segment)) return $"image {im.Fichier} without 'segment'";
                    if (im.Decalage != null && im.Decalage.Length != 2) return $"image {im.Fichier}: 'decalage' must be [x, y]";
                }
            }
            if (Sprites != null)
            {
                foreach (ModifSprite ms in Sprites)
                {
                    if (ms == null) return "empty 'sprites' entry";
                    if (string.IsNullOrWhiteSpace(ms.Segment)) return "sprite without 'segment'";
                    if (ms.Fichier == null && ms.Auto == null) return $"sprite {ms.Segment}: 'fichier' or 'auto' is required";
                    if (ms.Fichier != null && (ms.Position == null || ms.Position.Length != 2)) return $"sprite {ms.Segment}: 'position' must be [x, y]";
                    if (ms.Auto != null && (ms.Auto.Position == null || ms.Auto.Position.Length != 2 || ms.Auto.Taille == null || ms.Auto.Taille.Length != 2 || ms.Auto.Taille[0] < 1 || ms.Auto.Taille[1] < 1))
                        return $"sprite {ms.Segment}: 'auto' must have 'position' [x, y] and 'taille' [w, h] ≥ 1";
                }
            }
            return null;
        }

        // Chaque clé doit avoir `colonnes` valeurs (temps + valeurs) et les temps doivent être croissants.
        private static string ValiderCles(float[][] cles, int colonnes, string ou)
        {
            float precedent = float.NegativeInfinity;
            foreach (float[] k in cles)
            {
                if (k == null || k.Length != colonnes) return $"{ou}: each key must have {colonnes} values";
                if (k[0] < precedent) return $"{ou}: key times must be increasing";
                precedent = k[0];
            }
            return null;
        }

        // Instant à lire dans les clés, `ecoule` secondes après le démarrage. Sans boucle : le temps écoulé.
        // Avec boucle : après un premier passage de 0 à `duree`, on rejoue sans fin la partie [debutBoucle, duree].
        public float Temps(float ecoule)
        {
            if (!Boucle || ecoule < Duree) return ecoule;
            float periode = Duree - DebutBoucle;
            return DebutBoucle + (ecoule - DebutBoucle) % periode;
        }

        // Angle (en degrés, sens du personnage non compris) du segment i de la chaîne c à l'instant t.
        public float Angle(Chaine c, int i, float t)
        {
            AnimationSegment a = c.Angles[i];
            float angle = Interpoler(a.Cles, t, 1);
            Oscillation o = a.Oscillation;
            if (o != null && o.Amplitude != 0f && t >= o.Debut)
            {
                float env = c.Enveloppe != null ? Interpoler(c.Enveloppe, t, 1) : 1f;
                float amorce = o.Amorce > 0f ? Adoucir((t - o.Debut) / o.Amorce) : 1f;
                angle += env * o.Amplitude * (float)Math.Sin((t - o.Debut - o.Retard) * o.Frequence * 2.0 * Math.PI) * amorce;
            }
            return angle;
        }

        // Décalage (pixels, x vers l'avant, y vers le haut) du segment i de la chaîne c à l'instant t.
        public void Deplacement(Chaine c, int i, float t, out float dx, out float dy)
        {
            dx = 0f; dy = 0f;
            if (c.Decalages == null) return;
            Decalage d = c.Decalages[i];
            if (d == null) return;
            dx = Interpoler(d.Cles, t, 1);
            dy = Interpoler(d.Cles, t, 2);
        }

        // Interpolation en courbe douce entre deux clés ; `colonne` = index de la valeur dans la clé (0 = temps).
        // Avant la première / après la dernière clé : valeur fixe.
        public static float Interpoler(float[][] cles, float t, int colonne)
        {
            if (t <= cles[0][0]) return cles[0][colonne];
            for (int k = 1; k < cles.Length; k++)
            {
                if (t <= cles[k][0])
                {
                    float t0 = cles[k - 1][0], v0 = cles[k - 1][colonne];
                    float t1 = cles[k][0], v1 = cles[k][colonne];
                    float x = t1 > t0 ? (t - t0) / (t1 - t0) : 1f;
                    return v0 + (v1 - v0) * Adoucir(x);
                }
            }
            return cles[cles.Length - 1][colonne];
        }

        // Courbe en S (« smootherstep ») : 0 → 1 avec vitesse et accélération nulles aux deux bouts.
        public static float Adoucir(float x)
        {
            if (x < 0f) x = 0f; else if (x > 1f) x = 1f;
            return x * x * x * (x * (x * 6f - 15f) + 10f);
        }
    }
}
