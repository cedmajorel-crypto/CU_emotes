using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CUEmotes
{
    // Icônes de la roue. Une icône peut venir de deux sources, dans cet ordre :
    //  1. le code (Fournir) — prévu pour des icônes fabriquées au lancement, jamais livrées en fichiers ;
    //  2. un PNG du dossier emotes\, nommé par le champ « icone » du JSON.
    // Sans icône, la roue affiche le nom de l'emote dans la part.
    internal static class EmoteIcons
    {
        private static readonly Dictionary<string, Sprite> _fournies = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> _png = new Dictionary<string, Sprite>();   // null = déjà cherché, absent

        // Icône donnée par le code pour une emote (remplace le PNG éventuel).
        public static void Fournir(string idEmote, Texture2D texture)
        {
            if (string.IsNullOrEmpty(idEmote) || texture == null) return;
            _fournies[idEmote] = VersSprite(texture);
        }

        public static Sprite Obtenir(EmoteDefinition def)
        {
            if (_fournies.TryGetValue(def.Id, out Sprite s) && s != null) return s;
            if (string.IsNullOrWhiteSpace(def.Icone)) return null;
            if (_png.TryGetValue(def.Id, out s)) return s;

            s = null;
            try
            {
                string chemin = Path.Combine(EmoteLibrary.DossierEmotes, def.Icone);
                if (!File.Exists(chemin))
                    Plugin.Logger.LogWarning($"Wheel: icon not found for {def.Id} ({def.Icone}); the name will be shown instead");
                else
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(File.ReadAllBytes(chemin))) s = VersSprite(tex);
                    else Plugin.Logger.LogWarning($"Wheel: unreadable icon for {def.Id} ({def.Icone})");
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Wheel: could not load the icon of {def.Id} ({ex.Message})"); }
            _png[def.Id] = s;
            return s;
        }

        // Pixels nets (pas de lissage), comme les objets du jeu.
        private static Sprite VersSprite(Texture2D tex)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
