using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace CUEmotes.Validate
{
    // Usage : CUEmotes.Validate.exe <dossier emotes>
    // Charge chaque *.json avec la même classe EmoteDefinition que le mod, vérifie les images référencées,
    // affiche un résumé et renvoie 1 si quelque chose est rejeté (ce qui fait échouer la compilation du mod).
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string dossier = args.Length > 0 ? args[0] : "emotes";
            if (!Directory.Exists(dossier))
            {
                Console.Error.WriteLine($"CUEmotes.Validate: folder not found: {dossier}");
                return 1;
            }

            string[] fichiers = Directory.GetFiles(dossier, "*.json");
            Array.Sort(fichiers, StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int ok = 0, rejets = 0;
            foreach (string f in fichiers)
            {
                string nom = Path.GetFileName(f);
                string erreur;
                EmoteDefinition def = null;
                try
                {
                    def = JsonConvert.DeserializeObject<EmoteDefinition>(File.ReadAllText(f));
                    erreur = def == null ? "empty file" : def.Valider();
                }
                catch (Exception ex)
                {
                    erreur = "invalid JSON: " + ex.Message;
                }
                if (erreur == null && def.Images != null)
                {
                    foreach (EmoteDefinition.Image im in def.Images)
                        if (!File.Exists(Path.Combine(dossier, im.Fichier))) { erreur = $"image not found: {im.Fichier}"; break; }
                }
                if (erreur == null && !ids.Add(def.Id)) erreur = $"id '{def.Id}' already used";

                if (erreur != null)
                {
                    Console.Error.WriteLine($"CUEmotes.Validate: {nom} REJECTED: {erreur}");
                    rejets++;
                }
                else
                {
                    Console.WriteLine($"CUEmotes.Validate: {nom} OK — {def.Id} ({def.Duree:F1} s, {def.Chaines.Count} chain(s), {def.Images?.Count ?? 0} image(s), key {def.Touche}{(def.Boucle ? $", looping: {def.Duree - def.DebutBoucle:F2} s per cycle" : "")}{(def.ADeux ? ", two-player" : "")})");
                    string avert = def.AvertissementDuree();
                    if (avert != null) Console.WriteLine($"CUEmotes.Validate: {nom} WARNING — {avert}");
                    string avertFormat = def.AvertissementFormat();
                    if (avertFormat != null) Console.WriteLine($"CUEmotes.Validate: {nom} WARNING — {avertFormat}");
                    string avertSons = def.AvertissementSons();
                    if (avertSons != null) Console.WriteLine($"CUEmotes.Validate: {nom} WARNING — {avertSons}");
                    ok++;
                }
            }

            if (ok == 0)
            {
                Console.Error.WriteLine("CUEmotes.Validate: no valid emote.");
                return 1;
            }
            Console.WriteLine($"CUEmotes.Validate: {ok} valid emote(s), {rejets} rejected.");
            return rejets > 0 ? 1 : 0;
        }
    }
}
