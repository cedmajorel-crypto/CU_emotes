using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CUEmotes
{
    // Remplace, pendant une emote, le sprite d'un membre par une copie retouchée (ex. la main avec un pouce levé).
    //
    // Comment le jeu gère le sprite d'un membre : chaque Limb a un SpriteRenderer avec un sprite fixe (découpé dans
    // un atlas, ici 6×4 px à 8 px/unité pour la main) et, depuis Limb.Awake, SON PROPRE matériau (copie du matériau
    // du préfab) dont le shader calcule la couleur finale (peau, sang, saleté, infection, douleur, prothèse...) à
    // partir des pixels du sprite. Le jeu ne réaffecte pas le sprite des membres pendant la partie (seuls les
    // vêtements créent des renderers à part). Donc : on garde le renderer et son matériau, on change seulement
    // `sr.sprite` ; la copie passe par exactement le même rendu que l'original, et on surveille à chaque image.
    internal static class SpriteModifier
    {
        internal sealed class Etat
        {
            public Limb Limb;
            public SpriteRenderer Sr;
            public Sprite Original;
            public Sprite Modifie;
            public EmoteDefinition.ModifSprite Spec;
            public bool Abandonne;   // le sprite a été changé par autre chose que nous pendant l'emote : on n'y touche plus
        }

        // Cache : sprite d'origine (id d'instance) + spécification + compteur de mises à jour de la planche → copie retouchée.
        // Le compteur (Texture.updateCount) augmente quand la planche est modifiée sur place (ex. skin rechargé à la même
        // taille) : la copie est alors refaite à partir des nouveaux pixels. Vidé à la fin de la partie.
        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, uint> _dernierCompteur = new Dictionary<string, uint>();
        private static readonly List<UnityEngine.Object> _crees = new List<UnityEngine.Object>();
        private static readonly HashSet<string> _exportes = new HashSet<string>();

        // ------------------------------------------------------------------
        // Application / maintien / restauration
        // ------------------------------------------------------------------

        // `decalages` : par segment de la définition, (x, y) en pixels du sprite à ajouter aux positions de la retouche
        // (membres de rechange d'un repli) ; null = aucun.
        public static List<Etat> Appliquer(EmoteDefinition def, Dictionary<string, Limb> membres, Dictionary<string, float[]> decalages = null)
        {
            var actifs = new List<Etat>();
            if (def.Sprites == null) return actifs;
            foreach (EmoteDefinition.ModifSprite specJson in def.Sprites)
            {
                EmoteDefinition.ModifSprite spec = specJson;
                if (decalages != null && decalages.TryGetValue(specJson.Segment, out float[] d) && d != null && d.Length == 2 && (d[0] != 0f || d[1] != 0f))
                {
                    // Copie décalée de la spécification (la clé du cache en tient compte : une copie par position).
                    spec = new EmoteDefinition.ModifSprite
                    {
                        Segment = specJson.Segment,
                        Fichier = specJson.Fichier,
                        Position = specJson.Position != null && specJson.Position.Length == 2 ? new[] { specJson.Position[0] + d[0], specJson.Position[1] + d[1] } : specJson.Position,
                        Auto = specJson.Auto == null ? null : new EmoteDefinition.PouceAuto
                        {
                            Position = specJson.Auto.Position != null && specJson.Auto.Position.Length == 2 ? new[] { specJson.Auto.Position[0] + d[0], specJson.Auto.Position[1] + d[1] } : specJson.Auto.Position,
                            Taille = specJson.Auto.Taille,
                        },
                    };
                    Plugin.Logger.LogInfo($"Sprite {spec.Segment}: modification shifted by ({d[0]:0.#};{d[1]:0.#}) px for the fallback limb");
                }
                if (!membres.TryGetValue(spec.Segment, out Limb limb) || limb == null)
                {
                    Plugin.Logger.LogWarning($"Sprite {spec.Segment}: limb not in the emote, skipped");
                    continue;
                }
                var sr = limb.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) { Plugin.Logger.LogWarning($"Sprite {spec.Segment}: no sprite on this limb"); continue; }
                if (Compat.EstProthese(limb))
                {
                    // Le shader plaque une texture de prothèse sur les coordonnées du sprite d'origine : on ne touche pas.
                    Plugin.Logger.LogInfo($"Sprite {spec.Segment}: prosthetic, sprite left as is");
                    continue;
                }
                if (limb.dismembered)
                {
                    Plugin.Logger.LogInfo($"Sprite {spec.Segment}: limb missing, nothing to modify");
                    continue;
                }
                if (EmotePlayer.MainTientObjet(limb))
                {
                    // Un objet est dans cette main : on ne dessine pas le pouce par-dessus, le geste du bras suffit.
                    Plugin.Logger.LogInfo($"Sprite {spec.Segment} ({limb.name}): the hand is holding an item, sprite left as is");
                    continue;
                }
                if (!MainAttendue(sr.sprite, out string trouve, out string attendu))
                {
                    // Skin qui remplace la main (autre taille ou autre planche) : le pouce, découpé et placé au pixel près, tomberait à côté.
                    Plugin.Logger.LogWarning($"Sprite {spec.Segment} ({limb.name}): hand texture not the expected one ('{sr.sprite.name}', found {trouve}, expected {attendu}), thumb not drawn (the gesture continues)");
                    continue;
                }
                var etat = new Etat { Limb = limb, Sr = sr, Original = sr.sprite, Spec = spec };
                etat.Modifie = Obtenir(etat.Original, spec, limb);
                if (etat.Modifie == null) continue;
                sr.sprite = etat.Modifie;
                actifs.Add(etat);
                Plugin.Logger.LogInfo($"Sprite of {limb.name} replaced: '{etat.Original.name}' {etat.Original.rect.width}×{etat.Original.rect.height} px → copy {etat.Modifie.rect.width}×{etat.Modifie.rect.height} px");
            }
            return actifs;
        }

        // À chaque image (Postfix) : règle défensive. Si le sprite du membre n'est plus notre copie, c'est que
        // quelque chose d'autre l'a changé pendant l'emote (le jeu, ou un mod de skins qui réaffecte les sprites).
        // On ne se bat pas avec lui : le sprite retouché est abandonné pour cette emote (le geste du bras continue),
        // et on l'écrit une seule fois au journal. Réappliquer la copie à chaque image ferait clignoter la main
        // et écrirait une ligne par image.
        public static void Maintenir(List<Etat> actifs)
        {
            if (actifs == null) return;
            foreach (Etat e in actifs)
            {
                if (e.Abandonne || e.Sr == null || e.Sr.sprite == e.Modifie) continue;
                e.Abandonne = true;
                string actuel = e.Sr.sprite != null ? e.Sr.sprite.name : "none";
                string qui = e.Sr.sprite == e.Original ? "reset to the original" : $"replaced by '{actuel}'";
                Plugin.Logger.LogInfo($"Sprite of {e.Limb.name} {qui} by something other than the mod during the emote: modified sprite dropped for this emote (the gesture continues)");
            }
        }

        public static void Restaurer(List<Etat> actifs, string raison)
        {
            if (actifs == null) return;
            foreach (Etat e in actifs)
            {
                if (e.Sr == null) continue;
                if (e.Abandonne)
                {
                    // Le sprite en place n'est pas le nôtre : celui qui l'a posé en reste maître.
                    Plugin.Logger.LogInfo($"Sprite of {e.Limb.name} left as is (dropped during the emote) — {raison}");
                    continue;
                }
                e.Sr.sprite = e.Original;
                Plugin.Logger.LogInfo($"Sprite of {e.Limb.name} restored ('{e.Original.name}') — {raison}");
            }
            actifs.Clear();
        }

        // Tailles des mains du jeu (px), relevées dans les préfabs le 17/11/2026 (jeu complet 1.0.2, [Debug] LogLimbs) :
        // SAW-01 avant 6×4 / arrière 5×4, SAW-03 avant 6×4 / arrière 5×4, SAW-12 avant 6×6 / arrière 6×6. La démo n'a que SAW-01.
        private static readonly Vector2Int[] TaillesMain = { new Vector2Int(6, 4), new Vector2Int(6, 6), new Vector2Int(5, 4) };

        // Vrai si la main est celle du jeu : taille connue, et planche (atlas) encore à la taille qu'elle avait quand le
        // sprite a été découpé. Un skin qui recharge la planche à une autre taille décale nos coordonnées en pixels :
        // les UV du sprite (proportions, 0 à 1) × la taille actuelle de la planche ne retombent plus sur sa zone en pixels.
        private static bool MainAttendue(Sprite s, out string trouve, out string attendu)
        {
            int w = Mathf.RoundToInt(s.rect.width), h = Mathf.RoundToInt(s.rect.height);
            trouve = $"{w}×{h} px"; attendu = "6×4, 6×6 or 5×4 px";
            if (Array.IndexOf(TaillesMain, new Vector2Int(w, h)) < 0) return false;
            try
            {
                Texture2D t = s.texture; Rect r = s.textureRect;
                Vector2 uvMin = Vector2.one, uvMax = Vector2.zero;
                foreach (Vector2 uv in s.uv) { uvMin = Vector2.Min(uvMin, uv); uvMax = Vector2.Max(uvMax, uv); }
                trouve = $"atlas {t.width}×{t.height} px";
                attendu = uvMax.x > 0f && uvMax.y > 0f ? $"atlas about {Mathf.RoundToInt(r.xMax / uvMax.x)}×{Mathf.RoundToInt(r.yMax / uvMax.y)} px" : "the hand area inside the atlas";
                return uvMin.x * t.width >= r.xMin - 0.5f && uvMax.x * t.width <= r.xMax + 0.5f
                    && uvMin.y * t.height >= r.yMin - 0.5f && uvMax.y * t.height <= r.yMax + 0.5f;
            }
            catch (Exception) { trouve = "unreadable hand texture"; attendu = "a hand cut from the game atlas"; return false; }
        }

        // Fin de partie (scène déchargée) : on libère les textures et sprites créés.
        public static void Vider()
        {
            int n = _crees.Count;
            foreach (UnityEngine.Object o in _crees) if (o != null) UnityEngine.Object.Destroy(o);
            _crees.Clear();
            _cache.Clear();
            _dernierCompteur.Clear();
            if (n > 0) Plugin.Logger.LogInfo($"Modified sprite cache cleared ({n} object(s) released)");
        }

        // ------------------------------------------------------------------
        // Fabrication de la copie
        // ------------------------------------------------------------------

        private static Sprite Obtenir(Sprite original, EmoteDefinition.ModifSprite spec, Limb limb)
        {
            string base_ = original.GetInstanceID() + "|" + spec.Segment + "|" + spec.Fichier + "|" + Decrire(spec);
            uint compteur = original.texture != null ? original.texture.updateCount : 0u;
            string cle = base_ + "|u" + compteur;
            if (_cache.TryGetValue(cle, out Sprite s) && s != null) return s;
            if (_dernierCompteur.TryGetValue(base_, out uint ancien) && ancien != compteur)
                Plugin.Logger.LogInfo($"Sprite of {limb.name}: atlas '{original.texture?.name}' changed since the last copy (updateCount {ancien} → {compteur}), new copy built from the current pixels");
            try
            {
                s = Fabriquer(original, spec, limb);
                if (s != null) { _cache[cle] = s; _dernierCompteur[base_] = compteur; }
                return s;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"Sprite of {limb.name}: copy failed ({ex.Message})");
                return null;
            }
        }

        private static string Decrire(EmoteDefinition.ModifSprite spec)
        {
            if (spec.Auto != null) return $"auto({spec.Auto.Position[0]};{spec.Auto.Position[1]};{spec.Auto.Taille[0]}x{spec.Auto.Taille[1]})";
            return spec.Position != null ? $"pos({spec.Position[0]};{spec.Position[1]})" : "";
        }

        private static Sprite Fabriquer(Sprite original, EmoteDefinition.ModifSprite spec, Limb limb)
        {
            // 1) Pixels du sprite d'origine (découpé dans un atlas non lisible → copie via RenderTexture, sans conversion de couleur).
            Color32[] src = LirePixels(original, out int wo, out int ho);

            // 2) Le bloc à coller : PNG s'il existe, sinon pouce dessiné avec les couleurs relevées sur la main.
            Color32[] patch; int wp, hp, px, py; string source;
            string chemin = spec.Fichier != null ? Path.Combine(EmoteLibrary.DossierEmotes, spec.Fichier) : null;
            if (chemin != null && File.Exists(chemin))
            {
                patch = LirePng(chemin, out wp, out hp);
                px = Mathf.RoundToInt(spec.Position[0]); py = Mathf.RoundToInt(spec.Position[1]);
                source = spec.Fichier;
            }
            else if (spec.Auto != null)
            {
                wp = Mathf.RoundToInt(spec.Auto.Taille[0]); hp = Mathf.RoundToInt(spec.Auto.Taille[1]);
                px = Mathf.RoundToInt(spec.Auto.Position[0]); py = Mathf.RoundToInt(spec.Auto.Position[1]);
                patch = DessinerPouce(src, wo, ho, wp, hp, px, out Color32 contour, out Color32 remplissage);
                source = $"auto thumb {wp}×{hp} (outline {contour}, fill {remplissage})";
            }
            else
            {
                Plugin.Logger.LogWarning($"Sprite of {limb.name}: file {spec.Fichier} missing and no automatic drawing");
                return null;
            }

            // 3) Nouvelle texture = boîte englobante de l'original et du bloc ; l'original est recopié tel quel.
            int minX = Mathf.Min(0, px), minY = Mathf.Min(0, py);
            int maxX = Mathf.Max(wo, px + wp), maxY = Mathf.Max(ho, py + hp);
            int W = maxX - minX, H = maxY - minY;
            var pixels = new Color32[W * H]; // transparent par défaut
            for (int y = 0; y < ho; y++)
                for (int x = 0; x < wo; x++)
                    pixels[(y - minY) * W + (x - minX)] = src[y * wo + x];
            for (int y = 0; y < hp; y++)
                for (int x = 0; x < wp; x++)
                {
                    Color32 c = patch[y * wp + x];
                    if (c.a > 127) pixels[(y + py - minY) * W + (x + px - minX)] = c; // collage simple, pas de demi-transparence
                }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
            tex.name = original.name + "_CUEmotes";
            tex.filterMode = original.texture != null ? original.texture.filterMode : FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _crees.Add(tex);

            // 4) Même pivot à l'écran : le pivot d'origine (en px depuis le coin bas-gauche) est décalé de l'agrandissement.
            Vector2 pivotPx = new Vector2(original.pivot.x - minX, original.pivot.y - minY);
            var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(pivotPx.x / W, pivotPx.y / H), original.pixelsPerUnit, 0u, SpriteMeshType.FullRect);
            sprite.name = original.name + "_CUEmotes";
            _crees.Add(sprite);

            Plugin.Logger.LogInfo($"Copy of sprite '{original.name}' built: {wo}×{ho} → {W}×{H} px, pivot ({original.pivot.x};{original.pivot.y}) → ({pivotPx.x};{pivotPx.y}), {original.pixelsPerUnit} px/unit, block = {source} at ({px};{py}), color space {QualitySettings.activeColorSpace}, atlas {original.texture?.format}");
            Exporter(original, src, wo, ho, pixels, W, H);
            return sprite;
        }

        // Pouce automatique : bloc de `remplissage` entouré de `contour` sur les bords qui ne touchent pas la main.
        // contour = pixel opaque le plus sombre de la main, remplissage = couleur opaque la plus fréquente.
        private static Color32[] DessinerPouce(Color32[] src, int wo, int ho, int wp, int hp, int px, out Color32 contour, out Color32 remplissage)
        {
            var comptes = new Dictionary<uint, int>();
            contour = new Color32(0, 0, 0, 255); float lumMin = float.MaxValue;
            foreach (Color32 c in src)
            {
                if (c.a < 128) continue;
                float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                if (lum < lumMin) { lumMin = lum; contour = c; }
                uint k = ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;
                comptes[k] = comptes.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            remplissage = contour; int max = -1;
            foreach (KeyValuePair<uint, int> kv in comptes)
            {
                var c = new Color32((byte)(kv.Key >> 16), (byte)(kv.Key >> 8), (byte)kv.Key, 255);
                bool estContour = c.r == contour.r && c.g == contour.g && c.b == contour.b;
                if (!estContour && kv.Value > max) { max = kv.Value; remplissage = c; }
            }
            // Le bord du bloc qui regarde la main n'a pas de contour : collé ou chevauchant d'un pixel, il se fond dans la main.
            bool aDroite = px + wp / 2f > wo / 2f;   // bloc plutôt à droite de la main → pas de contour à gauche, et inversement
            var patch = new Color32[wp * hp];
            for (int y = 0; y < hp; y++)
                for (int x = 0; x < wp; x++)
                {
                    bool bord = y == 0 || y == hp - 1 || (x == 0 && !aDroite) || (x == wp - 1 && aDroite);
                    patch[y * wp + x] = bord ? contour : remplissage;
                }
            return patch;
        }

        // ------------------------------------------------------------------
        // Lecture de pixels
        // ------------------------------------------------------------------

        // Copie GPU → CPU des pixels du sprite (sa zone dans l'atlas). RenderTexture en lecture/écriture « Default »
        // et Texture2D non linéaire : dans l'espace de couleur du jeu, aucune conversion n'est appliquée.
        internal static Color32[] LirePixels(Sprite sprite, out int w, out int h)
        {
            Texture2D atlas = sprite.texture;
            Rect r = sprite.textureRect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            w = Mathf.RoundToInt(r.width); h = Mathf.RoundToInt(r.height);
            RenderTexture rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prec = RenderTexture.active;
            try
            {
                Graphics.Blit(atlas, rt);
                RenderTexture.active = rt;
                var copie = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                copie.ReadPixels(new Rect(x0, y0, w, h), 0, 0);
                copie.Apply();
                Color32[] px = copie.GetPixels32();
                UnityEngine.Object.Destroy(copie);
                return px;
            }
            finally
            {
                RenderTexture.active = prec;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static Color32[] LirePng(string chemin, out int w, out int h)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!tex.LoadImage(File.ReadAllBytes(chemin))) throw new Exception("Unreadable PNG: " + chemin);
            w = tex.width; h = tex.height;
            Color32[] px = tex.GetPixels32();
            UnityEngine.Object.Destroy(tex);
            return px;
        }

        // ------------------------------------------------------------------
        // Image de comparaison (dossier de la config [Debug] HandExportFolder, vide = désactivé)
        // ------------------------------------------------------------------

        private static void Exporter(Sprite original, Color32[] src, int wo, int ho, Color32[] mod, int W, int H)
        {
            string dossier = Plugin.DossierExportMains?.Value;
            if (string.IsNullOrWhiteSpace(dossier)) return;
            string nom = $"main_{original.name}_{wo}x{ho}_vers_{W}x{H}.png";
            if (!_exportes.Add(nom)) return; // une fois par sprite et par partie
            try
            {
                const int Z = 16, Gap = 16;
                int outW = (wo + W) * Z + Gap, outH = Mathf.Max(ho, H) * Z;
                var outPx = new Color32[outW * outH];
                var fond = new Color32(255, 0, 255, 255); // magenta = transparent, pour voir les bords
                for (int i = 0; i < outPx.Length; i++) outPx[i] = fond;
                Coller(outPx, outW, src, wo, ho, 0, Z);
                Coller(outPx, outW, mod, W, H, wo * Z + Gap, Z);
                var tex = new Texture2D(outW, outH, TextureFormat.RGBA32, false, false);
                tex.SetPixels32(outPx);
                tex.Apply();
                Directory.CreateDirectory(dossier);
                string chemin = Path.Combine(dossier, nom);
                File.WriteAllBytes(chemin, tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                Plugin.Logger.LogInfo($"Comparison image written: {chemin} (zoom ×{Z}, left = original, right = copy)");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Comparison image failed: {ex.Message}");
            }
        }

        private static void Coller(Color32[] dst, int dstW, Color32[] srcPx, int w, int h, int offX, int zoom)
        {
            for (int y = 0; y < h * zoom; y++)
                for (int x = 0; x < w * zoom; x++)
                {
                    Color32 c = srcPx[(y / zoom) * w + (x / zoom)];
                    if (c.a > 0) dst[y * dstW + offX + x] = c;
                }
        }
    }
}
