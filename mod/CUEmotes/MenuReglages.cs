using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using CUCoreLib.Data;
using CUCoreLib.Registries;
using UnityEngine;

namespace CUEmotes
{
    // Onglet « CU Emotes » dans le menu Options du jeu (1.4), par CUCoreLib (ModOptionsRegistry, présent en 1.1 et 1.2,
    // même forme d'appel « legacy » : id, libellé, description, catégorie texte). Les réglages de développement (★)
    // restent seulement dans le .cfg.
    //
    // Le jeu garde sa propre copie de chaque réglage (settings.json) ; le .cfg de BepInEx fait foi :
    //  - menu → .cfg : la fonction « apply » de chaque réglage écrit la valeur dans le ConfigEntry ;
    //  - .cfg → menu : au démarrage (dès que les réglages du jeu sont chargés), puis à chaque changement du ConfigEntry
    //    (bloc-notes, relu par Plugin.Reglages), la valeur est recopiée dans le réglage du jeu.
    // Avant la première recopie, les « apply » sont ignorés : le jeu applique sa copie enregistrée au chargement, qui ne
    // doit pas écraser le .cfg.
    //
    // Identifiants « heuryus.cuemotes_<section>_<clé> » : CUCoreLib exige un point (« modid.setting », refus sinon,
    // test du 20/12/2026) et relie de lui-même une option à un réglage BepInEx de même nom (« Section.Clé », ou dont la
    // clé est ce qui suit le dernier point), tous mods confondus. Aucun réglage n'a pour section « heuryus » ni pour clé
    // « cuemotes_… » : ce lien automatique ne se fait jamais et ne peut pas toucher le réglage d'un autre mod
    // (CU Sandbox a lui aussi un [Debug] VerboseLog).
    internal static class MenuReglages
    {
        private const string Onglet = "CU Emotes";

        private sealed class Lien
        {
            public string Id;
            public ConfigEntryBase Entree;
        }

        private static readonly List<Lien> _liens = new List<Lien>();
        private static bool _synchronise;      // la première recopie .cfg → menu est faite
        private static bool _installe;

        public static void Installer(ConfigFile config)
        {
            try { Declarer(config); }
            catch (Exception ex)
            {
                // CUCoreLib trop ancien ou absent : les réglages restent dans le .cfg, rien d'autre ne change.
                Plugin.Logger.LogWarning($"Settings menu: tab not added, settings stay in the config file ({ex.GetType().Name}: {ex.Message})");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Declarer(ConfigFile config)
        {
            if (_installe) return;
            _installe = true;
            Ajouter(Plugin.ToucheRoue, "Emote wheel key");
            Ajouter(Plugin.RejouerDerniere, "Quick replay (short press)");
            Ajouter(Plugin.DelaiAppui, "Hold time before the wheel opens (s)");
            Ajouter(Plugin.RoueParPage, "Emotes per wheel page");
            Ajouter(Plugin.CacherEmotesCoop, "Hide two-player emotes");
            Ajouter(Plugin.TouchesDirectes, "Direct emote keys");
            foreach (EmoteDefinition def in EmoteLibrary.Emotes)
                if (config.TryGetEntry("Keys", def.Id, out ConfigEntry<KeyCode> touche))
                    Ajouter(touche, "Key: " + def.Nom);
            Ajouter(Plugin.ToucheAccepter, "Accept key (two-player emotes)");
            Ajouter(Plugin.ReposAssis, "Sit rest (stamina x2 while seated)");
            Ajouter(Plugin.SansAssiseAuto, "No automatic sitting");
            Ajouter(Plugin.MessagesEffets, "Effect messages");
            Ajouter(Plugin.JournalDetaille, "Verbose log (for bug reports)");
            Plugin.Logger.LogInfo($"Settings menu: {_liens.Count} setting(s) added to the \"{Onglet}\" tab of the game's options");
        }

        private static void Ajouter(ConfigEntryBase entree, string libelle)
        {
            if (entree == null) return;
            string id = "heuryus.cuemotes_" + entree.Definition.Section.ToLowerInvariant() + "_" + entree.Definition.Key.ToLowerInvariant();
            string desc = entree.Description?.Description ?? "";
            ModOptionDefinition option = Creer(id, libelle, desc, entree);
            if (option == null || !ModOptionsRegistry.Register(option)) return;
            _liens.Add(new Lien { Id = id, Entree = entree });
            entree.ConfigFile.SettingChanged += (_, e) => { if (e.ChangedSetting == entree) VersMenu(id, entree); };
        }

        private static ModOptionDefinition Creer(string id, string libelle, string desc, ConfigEntryBase e)
        {
            Type t = e.SettingType;
            if (t == typeof(bool))
                return ModOptionDefinition.Bool(id, libelle, desc, Onglet, (bool)e.DefaultValue, v => DepuisMenu(e, v));
            if (t == typeof(int))
            {
                var plage = e.Description?.AcceptableValues as AcceptableValueRange<int>;
                return ModOptionDefinition.Int(id, libelle, desc, Onglet, (int)e.DefaultValue, plage?.MinValue ?? 0, plage?.MaxValue ?? 100, v => DepuisMenu(e, v));
            }
            if (t == typeof(float))
            {
                var plage = e.Description?.AcceptableValues as AcceptableValueRange<float>;
                return ModOptionDefinition.Float(id, libelle, desc, Onglet, (float)e.DefaultValue, plage?.MinValue ?? 0f, plage?.MaxValue ?? 10f, v => DepuisMenu(e, v), v => v.ToString("0.00"));
            }
            if (t == typeof(KeyCode))
                return ModOptionDefinition.Keybind(id, libelle, desc, Onglet, (KeyCode)e.DefaultValue, v => DepuisMenu(e, v));
            if (t.IsEnum)
            {
                Array valeurs = Enum.GetValues(t);
                var choix = new ModDropdownChoice[valeurs.Length];
                int defaut = 0;
                for (int i = 0; i < valeurs.Length; i++)
                {
                    string nom = valeurs.GetValue(i).ToString();
                    choix[i] = new ModDropdownChoice(nom, nom);
                    if (Equals(valeurs.GetValue(i), e.DefaultValue)) defaut = i;
                }
                return ModOptionDefinition.Dropdown(id, libelle, desc, Onglet, defaut, choix, i =>
                {
                    if (i >= 0 && i < valeurs.Length) DepuisMenu(e, valeurs.GetValue(i));
                });
            }
            return null;
        }

        // Le joueur a changé la valeur dans le menu (ou le jeu applique ses réglages) : on l'écrit dans le .cfg.
        private static void DepuisMenu(ConfigEntryBase e, object valeur)
        {
            if (!_synchronise || valeur == null) return;
            // Curseur : le jeu envoie une valeur à chaque image pendant le glissement (0,9989257…). Arrondi au 0,05 :
            // une écriture du .cfg par cran, et une valeur lisible dans le fichier.
            if (valeur is float f) valeur = Mathf.Round(f * 20f) / 20f;
            if (Equals(e.BoxedValue, valeur)) return;
            Plugin.IgnorerRelecture();   // BepInEx va enregistrer le .cfg : ce n'est pas une modification au bloc-notes
            e.BoxedValue = valeur;   // SettingChanged → VersMenu (même valeur, sans effet) ; BepInEx enregistre le .cfg
            Plugin.Detail($"Settings menu: [{e.Definition.Section}] {e.Definition.Key} = {valeur}");
        }

        // Le .cfg a changé : la valeur est recopiée dans le réglage du jeu (affiché par le menu).
        private static void VersMenu(string id, ConfigEntryBase e)
        {
            try
            {
                Setting s = Settings.settings?.Find(x => x != null && x.name == id);
                if (s == null) return;
                object valeur = e.BoxedValue;
                // Liste de choix (HideCoopEmotes…) : le jeu garde la position du choix. Touche : le jeu garde le KeyCode
                // lui-même (SettingKeybind) ; la convertir en position affichait une fausse touche (« 77 ») et la recopiait
                // dans le .cfg à la fermeture des Options (test coop du 21/12/2026).
                if (e.SettingType.IsEnum && e.SettingType != typeof(KeyCode)) valeur = Array.IndexOf(Enum.GetValues(e.SettingType), valeur);
                if (!Equals(s.GetValue(), valeur)) s.SetValue(valeur);
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Settings menu: could not show the value of {e.Definition.Key} ({ex.Message})"); }
        }

        // Appelé à chaque image (Plugin.Update) jusqu'à la première recopie, dès que les réglages du jeu contiennent les nôtres.
        public static void Synchroniser()
        {
            if (_synchronise || _liens.Count == 0) return;
            try
            {
                if (Settings.settings == null || Settings.settings.Find(x => x != null && x.name == _liens[0].Id) == null) return;
                foreach (Lien l in _liens) VersMenu(l.Id, l.Entree);
                _synchronise = true;
                Plugin.Detail("Settings menu: values copied from the config file to the game's options");
            }
            catch (Exception ex)
            {
                _liens.Clear();
                Plugin.Logger.LogWarning($"Settings menu: sync stopped, use the config file ({ex.Message})");
            }
        }
    }
}
