using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CUEmotes
{
    // Images collées sur un membre pendant une emote (effets à venir : larme, cœur, point d'exclamation...).
    // Même méthode que les sprites temporaires du jeu : un objet enfant du membre avec un SpriteRenderer,
    // même matériau, ordre de tri du membre + 2. Enfant du membre, il suit sa position, sa rotation et le sens
    // du personnage (retourné par localScale.x = -1 sur le corps) sans code supplémentaire.
    internal static class EmoteOverlay
    {
        private static readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

        // Crée les images d'une emote sur un personnage et renvoie les objets créés (à détruire à l'arrêt).
        public static List<GameObject> Creer(EmoteDefinition def, Dictionary<string, Limb> membres)
        {
            var actifs = new List<GameObject>();
            if (def.Images == null) return actifs;
            foreach (EmoteDefinition.Image im in def.Images)
            {
                if (!membres.TryGetValue(im.Segment, out Limb limb) || limb == null)
                {
                    Plugin.Logger.LogWarning($"Image {im.Fichier}: segment '{im.Segment}' missing from the emote, image skipped");
                    continue;
                }
                SpriteRenderer srMembre = limb.GetComponent<SpriteRenderer>();
                float ppu = PixelsParUnite(srMembre);
                Sprite sprite = ObtenirSprite(EmoteLibrary.CheminImage(im), ppu);
                if (sprite == null) continue;

                var go = new GameObject("CUEmotes_" + Path.GetFileNameWithoutExtension(im.Fichier), typeof(SpriteRenderer));
                go.transform.SetParent(limb.transform, false);
                float dx = im.Decalage != null ? im.Decalage[0] / ppu : 0f;
                float dy = im.Decalage != null ? im.Decalage[1] / ppu : 0f;
                go.transform.localPosition = new Vector3(dx, dy, 0f);
                go.transform.localEulerAngles = new Vector3(0f, 0f, im.Rotation);
                go.transform.localScale = Vector3.one;

                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sprite;
                if (srMembre != null)
                {
                    sr.sortingLayerID = srMembre.sortingLayerID;
                    sr.sortingOrder = srMembre.sortingOrder + im.Devant;
                    if (srMembre.sharedMaterial != null) sr.sharedMaterial = srMembre.sharedMaterial;
                }
                sr.color = Color.white; // la couleur finale est calculée par le shader du membre (comme pour la main retouchée)
                actifs.Add(go);
                Plugin.Logger.LogInfo($"Image {im.Fichier} attached to {limb.name} ({sprite.rect.width}×{sprite.rect.height} px, {ppu} px/unit)");
            }
            return actifs;
        }

        public static void Detruire(List<GameObject> actifs)
        {
            if (actifs == null) return;
            foreach (GameObject go in actifs) if (go != null) Object.Destroy(go);
            actifs.Clear();
        }

        // Taille d'un pixel du jeu : lue sur le sprite du membre (8 par défaut si inconnu, valeur relevée sur la main).
        public static float PixelsParUnite(SpriteRenderer sr)
        {
            return (sr != null && sr.sprite != null) ? sr.sprite.pixelsPerUnit : 8f;
        }

        // Sprite créé à partir du PNG avec la même densité de pixels que le membre : 1 px du PNG = 1 px du jeu, sans flou.
        private static Sprite ObtenirSprite(string chemin, float ppu)
        {
            string cle = chemin + "|" + ppu;
            if (_sprites.TryGetValue(cle, out Sprite s) && s != null) return s;
            Texture2D tex = ObtenirTexture(chemin);
            if (tex == null) return null;
            s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0u, SpriteMeshType.FullRect);
            _sprites[cle] = s;
            return s;
        }

        private static Texture2D ObtenirTexture(string chemin)
        {
            if (_textures.TryGetValue(chemin, out Texture2D t) && t != null) return t;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(chemin)))
                {
                    Plugin.Logger.LogError($"Unreadable image: {chemin}");
                    return null;
                }
                tex.filterMode = FilterMode.Point;   // pas de lissage : pixels nets
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply(false, false);
                _textures[chemin] = tex;
                return tex;
            }
            catch (System.Exception ex)
            {
                Plugin.Logger.LogError($"Image {chemin}: {ex.Message}");
                return null;
            }
        }
    }
}
