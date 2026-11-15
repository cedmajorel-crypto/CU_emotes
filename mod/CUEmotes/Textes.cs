using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace CUEmotes
{
    // Textes affichés au joueur, dans la langue du jeu (anglais, français, chinois simplifié ; anglais par défaut).
    //
    // Les traductions sont dans Locales\<langue>-heuryus.cuemotes.json, à côté du DLL. Ce n'est pas le mod qui les
    // charge dans le jeu : c'est CUCoreLib, qui fusionne au chargement de la langue les fichiers « <langue>-<GUID>.json »
    // trouvés dans le dossier Locales des plugins (l'anglais d'abord, puis la langue choisie). Le mod relit ensuite
    // ses textes dans la langue active du jeu (Locale.currentLang, section « other », clés « cuemotes_… »).
    // Le fichier anglais est aussi lu ici, comme filet si la fusion n'a pas eu lieu.
    //
    // Raisons (refus, interruptions) : le code ne manipule que des CODES (« in_air », « missing:front_arm »,
    // « wait:3 », plusieurs séparés par « , »). Ils voyagent tels quels sur le réseau et chaque machine les traduit
    // dans sa propre langue au moment de l'affichage.
    internal static class Textes
    {
        private const string Prefixe = "cuemotes_";
        private static Dictionary<string, string> _anglais = new Dictionary<string, string>();

        // Code de la langue active du jeu : « EN », « fr-FR », « zh-CN »...
        public static string Langue
        {
            get
            {
                try { return string.IsNullOrWhiteSpace(Locale.currentLangName) ? "EN" : Locale.currentLangName; }
                catch { return "EN"; }
            }
        }

        public static void Charger(string dossierPlugin)
        {
            string fichier = Path.Combine(dossierPlugin, "Locales", "EN-" + Plugin.ModGUID + ".json");
            try
            {
                JObject racine = JObject.Parse(File.ReadAllText(fichier));
                if (racine["other"] is JObject other)
                    foreach (JProperty p in other.Properties()) _anglais[p.Name] = (string)p.Value;
                Plugin.Logger.LogInfo($"Texts: {_anglais.Count} English texts read from {Path.GetFileName(fichier)}");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Texts: English file unreadable ({fichier}: {ex.Message}); text keys will be shown instead");
            }
            EmoteDefinition.Langue = () => Langue;
        }

        // Texte de la clé dans la langue du jeu, avec ses paramètres {0}, {1}... (string.Format).
        public static string T(string cle, params object[] args)
        {
            string t = Lire(cle);
            if (t == null) return cle;
            if (args == null || args.Length == 0) return t;
            try { return string.Format(t, args); }
            catch { return t; }
        }

        private static string Lire(string cle)
        {
            string t = null;
            try
            {
                Language langue = Locale.currentLang;
                if (langue != null && langue.other != null) langue.other.TryGetValue(Prefixe + cle, out t);
            }
            catch { t = null; }
            if (string.IsNullOrEmpty(t)) _anglais.TryGetValue(Prefixe + cle, out t);
            return string.IsNullOrEmpty(t) ? null : t;
        }

        // Traduit un code de raison : « in_air » → « en l'air », « missing:front_arm » → « membre manquant : bras avant »,
        // « wait:3 » → « attends encore 3 s ». Un texte qui n'est pas un code connu est rendu tel quel.
        public static string Raison(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            var morceaux = code.Split(new[] { ", " }, StringSplitOptions.None);
            var sortie = new List<string>();
            foreach (string m in morceaux)
            {
                int i = m.IndexOf(':');
                string cle = i < 0 ? m : m.Substring(0, i);
                string arg = i < 0 ? null : m.Substring(i + 1);
                if (Lire("reason_" + cle) == null) { sortie.Add(m); continue; }
                if (arg == null) { sortie.Add(T("reason_" + cle)); continue; }
                sortie.Add(T("reason_" + cle, Lire("part_" + arg) ?? arg));
            }
            return string.Join(", ", sortie);
        }

        // Ce qu'a fait l'autre joueur quand il interrompt une emote à deux : « jumped » → « l'autre joueur a sauté ».
        public static string Autre(string code)
        {
            return Lire("other_" + code) ?? code;
        }
    }
}
