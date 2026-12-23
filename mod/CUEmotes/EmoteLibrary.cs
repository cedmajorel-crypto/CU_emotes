using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using Newtonsoft.Json;
using UnityEngine;

namespace CUEmotes
{
    // Charge toutes les emotes (fichiers *.json du dossier emotes\ à côté du DLL) et leur touche de config.
    internal static class EmoteLibrary
    {
        public static readonly List<EmoteDefinition> Emotes = new List<EmoteDefinition>();
        public static string DossierEmotes { get; private set; }
        private static readonly Dictionary<string, ConfigEntry<KeyCode>> _touches = new Dictionary<string, ConfigEntry<KeyCode>>();
        private static string _dossierPlugin;
        private static ConfigFile _config;

        // Rechargement à chaud (config [Debug] HotReload) : relit tous les JSON. Une emote déjà en cours
        // garde son ancienne définition jusqu'à sa fin ; la suivante utilise la nouvelle.
        public static void Recharger(string touche)
        {
            if (_dossierPlugin == null || _config == null) return;
            int avant = Emotes.Count;
            Plugin.Logger.LogInfo($"Hot reload ({touche}): reading the emote JSON files again...");
            Charger(_dossierPlugin, _config);
            // La roue ne reconstruit sa page que si la page ou le nombre d'emotes change : sans cela, elle gardait les
            // anciennes définitions après F5 (constaté le 22/11/2026 : « ecart » du câlin resté à 0,85).
            EmoteWheel.Rafraichir();
            Plugin.Logger.LogInfo($"Hot reload ({touche}): {Emotes.Count} emote(s) loaded (before: {avant}); emotes already playing keep their old values until they end");
        }

        public static void Charger(string dossierPlugin, ConfigFile config)
        {
            _dossierPlugin = dossierPlugin;
            _config = config;
            Emotes.Clear();
            _touches.Clear();
            DossierEmotes = Path.Combine(dossierPlugin, "emotes");
            if (!Directory.Exists(DossierEmotes))
            {
                Plugin.Logger.LogError($"Emotes folder not found: {DossierEmotes}");
                return;
            }

            string[] fichiers = Directory.GetFiles(DossierEmotes, "*.json");
            Array.Sort(fichiers, StringComparer.OrdinalIgnoreCase);
            foreach (string f in fichiers)
            {
                try
                {
                    EmoteDefinition def = JsonConvert.DeserializeObject<EmoteDefinition>(File.ReadAllText(f));
                    // Valider() renvoie null quand tout va bien ; seul un fichier qui ne donne aucun objet est « vide ».
                    string erreur = def == null ? "empty file" : def.Valider();
                    if (erreur == null) erreur = VerifierImages(def);
                    if (erreur != null)
                    {
                        Plugin.Logger.LogError($"Emote skipped ({Path.GetFileName(f)}): {erreur}");
                        continue;
                    }
                    // Nom facultatif : à défaut, le nom du fichier sans « .json ».
                    def.NomParDefaut = Path.GetFileNameWithoutExtension(f);
                    if (_touches.ContainsKey(def.Id))
                    {
                        Plugin.Logger.LogError($"Emote skipped ({Path.GetFileName(f)}): id '{def.Id}' already used");
                        continue;
                    }
                    // Touche : valeur par défaut du JSON, modifiable dans la section [Keys] du fichier de config.
                    // Ordre d'affichage (Plugin.Desc) : celui de la roue (petit « ordre » = en premier), après DirectKeys.
                    ConfigEntry<KeyCode> touche = config.Bind("Keys", def.Id, ToucheParDefaut(def),
                        Plugin.Desc($"Key for the emote \"{def.Nom}\" (file {Path.GetFileName(f)}). None = disabled.", -def.Ordre));
                    _touches[def.Id] = touche;
                    Emotes.Add(def);
                    Plugin.Logger.LogInfo($"Emote loaded: {def.Id} (\"{def.Nom}\", {def.Duree:F1} s, {def.Chaines.Count} chain(s), {def.Images?.Count ?? 0} image(s), key {touche.Value}{(def.Boucle ? ", looping" : "")}{(def.ADeux ? ", two-player: makes an offer" : "")})");
                    string avert = def.AvertissementDuree();
                    if (avert != null) Plugin.Logger.LogWarning($"Emote {def.Id} ({Path.GetFileName(f)}): {avert}");
                    string avertSons = def.AvertissementSons();
                    if (avertSons != null) Plugin.Logger.LogWarning($"Emote {def.Id} ({Path.GetFileName(f)}): {avertSons}");
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogError($"Emote skipped ({Path.GetFileName(f)}): {ex.Message}");
                }
            }
            // Ordre de la roue : champ « ordre » du JSON, puis ordre des fichiers (tri stable).
            var rang = new Dictionary<EmoteDefinition, int>();
            for (int i = 0; i < Emotes.Count; i++) rang[Emotes[i]] = i;
            Emotes.Sort((a, b) => a.Ordre != b.Ordre ? a.Ordre.CompareTo(b.Ordre) : rang[a].CompareTo(rang[b]));
            if (Emotes.Count == 0) Plugin.Logger.LogError("No emote loaded.");
        }

        // Les PNG référencés doivent exister dans le dossier emotes\.
        private static string VerifierImages(EmoteDefinition def)
        {
            if (def.Images == null) return null;
            foreach (EmoteDefinition.Image im in def.Images)
                if (!File.Exists(CheminImage(im))) return $"image not found: {im.Fichier}";
            return null;
        }

        public static string CheminImage(EmoteDefinition.Image im) => Path.Combine(DossierEmotes, im.Fichier);

        private static KeyCode ToucheParDefaut(EmoteDefinition def)
        {
            if (!string.IsNullOrWhiteSpace(def.Touche) && Enum.TryParse(def.Touche.Trim(), true, out KeyCode k)) return k;
            return KeyCode.None;
        }

        public static EmoteDefinition Trouver(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            foreach (EmoteDefinition d in Emotes) if (d.Id == id) return d;
            return null;
        }

        public static KeyCode ToucheDe(EmoteDefinition def)
        {
            return _touches.TryGetValue(def.Id, out ConfigEntry<KeyCode> t) ? t.Value : KeyCode.None;
        }
    }
}
