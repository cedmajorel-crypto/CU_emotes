using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace CUEmotes
{
    // Patches Harmony : du code à nous exécuté juste avant (Prefix) ou juste après (Postfix)
    // une méthode du jeu, sans modifier le DLL du jeu.
    internal static class Patches
    {
        // Body.WaterShake : l'ébrouement du jeu (coroutine). Chaque lancement, automatique ou par l'emote, est noté :
        // il ouvre le délai de 12 s de l'emote « s'ébrouer ».
        [HarmonyPatch(typeof(Body), nameof(Body.WaterShake))]
        internal static class WaterShakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Body __instance) => EmoteActions.Noter(__instance);
        }

        // Body.HandleBody (jeu complet et démo) : le calcul des besoins du corps, dont la seule remontée d'endurance du jeu.
        // Option [Gameplay] SitRest : endurance notée avant, gain doublé après si le corps est assis (EmoteActions).
        [HarmonyPatch(typeof(Body), nameof(Body.HandleBody))]
        internal static class HandleBodyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Body __instance, out float __state) => __state = __instance.stamina;

            [HarmonyPostfix]
            private static void Postfix(Body __instance, float __state) => EmoteActions.DoublerEndurance(__instance, __state);
        }

        // Body.HandleVisuals est la méthode privée, appelée par Body.Update à chaque image, qui recopie
        // la pose animée sur les membres visibles. Elle tourne pour chaque personnage (joueur local, joueurs distants, PNJ).
        // TailScript.Update : le jeu oriente la queue chaque image. Pendant une emote qui l'anime, on lui rend son propre
        // angle avant son calcul et on impose le nôtre après (EmotePlayer.QueueAvant / QueueApres). Sinon, rien ne change.
        [HarmonyPatch(typeof(TailScript), "Update")]
        internal static class TailScriptPatch
        {
            [HarmonyPrefix]
            private static void Prefix(TailScript __instance) => EmotePlayer.QueueAvant(__instance.transform);

            [HarmonyPostfix]
            private static void Postfix(TailScript __instance) => EmotePlayer.QueueApres(__instance.transform);
        }

        [HarmonyPatch(typeof(Body), nameof(Body.HandleVisuals))]
        internal static class HandleVisualsPatch
        {
            // Bodies déjà vus (pour n'écrire la ligne de description qu'une fois par personnage).
            private static readonly HashSet<int> _vus = new HashSet<int>();
            private static bool _renduDecrit;

            private static bool EstLeJoueur(Body b) => PlayerCamera.main != null && PlayerCamera.main.body == b;

            // AVANT que le jeu pose les membres : surveillance des interruptions (tout personnage), touches (joueur local).
            [HarmonyPrefix]
            private static void Prefix(Body __instance)
            {
                int id = __instance.GetInstanceID();
                if (_vus.Add(id))
                {
                    DecrirePersonnage(__instance);
                    if (Plugin.JournalMembres.Value) LimbReport.Dump(__instance);
                }

                // Chaque machine applique ses propres règles d'interruption au corps qu'elle affiche.
                EmotePlayer.Suivre(__instance);
                // Ébrouement sans séchage (humidité ≤ 30) : l'humidité de départ est maintenue pendant 1 s.
                EmoteActions.Tick(__instance);
                // Option « pas d'assise automatique » : le jeu voit 11,9 s d'inactivité pendant son calcul (rendu au Postfix).
                EmoteActions.MasquerAssise(__instance);
                // Cible d'une emote à deux : yeux fermés, pas d'assise.
                EmoteDuo.SuivreCorps(__instance);

                if (!EstLeJoueur(__instance)) return;
                if (!_renduDecrit) { _renduDecrit = true; DecrireRendu(); }

                // Repos assis : message en bas de l'écran quand le joueur s'assoit (si l'option s'applique à lui).
                EmoteActions.SuivreReposLocal(__instance);

                // Arrivée dans la partie : on annonce qu'on a le mod (une fois par personnage de joueur).
                EmoteNet.AnnoncerArrivee(__instance);

                // Offres d'emote à deux : expiration, fins anticipées, icônes au-dessus des offreurs.
                EmoteOffre.Tick(__instance);

                // Emote à deux : placement de l'offreur, puis surveillance de la paire.
                EmoteDuo.Tick(__instance);

                // Emote demandée en l'air : elle part à l'atterrissage.
                Commande.Tick(__instance);

                // Test automatique (config [Debug] AutoTest) : joue les emotes à la suite sans appui de touche.
                if (Plugin.TestAuto.Value) TestAuto.Tick(__instance);

                // Relevé de la roue d'inventaire du jeu (config [Debug] LogInventoryWheel) : une seule fois, à sa première ouverture.
                if (Plugin.JournalRoue.Value) WheelReport.Tick();

                // Touches ignorées si le jeu est en pause ou si la console du jeu est ouverte pour taper du texte.
                if (PauseHandler.paused || (ConsoleScript.instance != null && ConsoleScript.instance.active))
                {
                    EmoteWheel.Fermer("pause or console");
                    return;
                }

                // Rechargement à chaud des JSON (config [Debug] HotReload), jamais pendant que la roue est ouverte.
                if (Plugin.RechargementAChaud.Value && !EmoteWheel.Ouverte)
                {
                    KeyCode recharge = Plugin.ToucheRechargement.Value;
                    if (recharge != KeyCode.None && Input.GetKeyDown(recharge)) EmoteLibrary.Recharger(recharge.ToString());
                }

                // Roue d'emotes (touche maintenue) : elle déclenche une emote exactement comme une touche directe.
                EmoteWheel.Tick(__instance);
                if (EmoteWheel.Ouverte || !Plugin.TouchesDirectes.Value) return;

                foreach (EmoteDefinition def in EmoteLibrary.Emotes)
                {
                    KeyCode touche = EmoteLibrary.ToucheDe(def);
                    if (touche == KeyCode.None || !Input.GetKeyDown(touche)) continue;
                    Commande.Demander(__instance, def, "key pressed again");
                    return;
                }
            }

            // APRÈS que le jeu a posé les membres : on superpose la pose de l'emote (local ou distant).
            [HarmonyPostfix]
            private static void Postfix(Body __instance)
            {
                EmoteActions.RendreAssise(__instance);
                EmotePlayer.JournalJambes(__instance);   // diagnostic, seulement avec [Debug] LogAngles = true
                if (EmotePlayer.NombreActives > 0) EmotePlayer.AppliquerPose(__instance);
            }

            // Option « rendu pixel » du jeu : PlayerCamera active/désactive le composant PixelPerfectCamera (réglage "pixelate").
            // Lu par réflexion pour ne pas dépendre du package. Les sprites, retouchés ou non, passent tous par cette caméra.
            private static void DecrireRendu()
            {
                try
                {
                    Component ppc = null;
                    foreach (Component c in PlayerCamera.main.GetComponents<Component>())
                        if (c != null && c.GetType().Name == "PixelPerfectCamera") { ppc = c; break; }
                    if (ppc == null) { Plugin.Logger.LogInfo("Rendering: PixelPerfectCamera component not found by the diagnostic (no conclusion to draw)"); return; }
                    System.Type t = ppc.GetType();
                    object Lire(string nom) { var p = t.GetProperty(nom); return p != null ? p.GetValue(ppc) : "?"; }
                    Plugin.Logger.LogInfo($"Rendering: PixelPerfectCamera enabled={Lire("enabled")} assetsPPU={Lire("assetsPPU")} refResolution={Lire("refResolutionX")}×{Lire("refResolutionY")} upscaleRT={Lire("upscaleRT")} pixelSnapping={Lire("pixelSnapping")} cropFrame={Lire("cropFrameX")}/{Lire("cropFrameY")} ; color space {QualitySettings.activeColorSpace}");
                }
                catch (System.Exception ex) { Plugin.Logger.LogWarning("Rendering: diagnostic failed (" + ex.Message + ")"); }
            }

            // Une ligne par personnage rencontré : type, nombre et noms des membres (pour vérifier les squelettes).
            private static void DecrirePersonnage(Body b)
            {
                var sb = new StringBuilder();
                sb.Append($"Character seen: Body '{b.name}' charType={b.charType} player={EstLeJoueur(b)} standing={b.standing} limbs=");
                if (b.limbs == null) sb.Append("null");
                else
                {
                    sb.Append(b.limbs.Length).Append(" [");
                    for (int i = 0; i < b.limbs.Length; i++) sb.Append(i > 0 ? "," : "").Append(b.limbs[i] ? b.limbs[i].name : "null");
                    sb.Append(']');
                }
                Plugin.Logger.LogInfo(sb.ToString());
            }
        }
    }
}
