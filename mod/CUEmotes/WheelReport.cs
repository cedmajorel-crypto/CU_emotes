using System;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace CUEmotes
{
    // Diagnostic (config [Debug] LogInventoryWheel, désactivé par défaut) : la première fois que la roue d'inventaire
    // du jeu est ouverte, écrit dans le journal la liste de ses éléments (nom, position, taille, image, couleur,
    // police). Sert à savoir comment elle est construite avant de fabriquer la roue d'emotes sur le même modèle.
    // Lecture seule : rien n'est modifié dans le jeu, aucune image n'est copiée.
    // Les composants d'interface (Image, texte, Canvas) sont lus « par leur nom » (réflexion), pour ne pas
    // ajouter de dépendance au projet.
    internal static class WheelReport
    {
        private const int MaxLignes = 500;
        private static bool _fait;
        private static int _lignes;

        // Appelé à chaque image pour le joueur local.
        public static void Tick()
        {
            if (_fait) return;
            try
            {
                PlayerCamera cam = PlayerCamera.main;
                if (cam == null || cam.radialMenu == null) return;
                // On attend que la roue soit ouverte et presque à sa taille finale.
                if (!cam.radialMenu.gameObject.activeInHierarchy || cam.radialMenu.localScale.x < 0.95f) return;
                _fait = true;

                var sb = new StringBuilder();
                sb.AppendLine("=== Game inventory wheel (one-time report) ===");
                sb.AppendLine($"Screen {Screen.width}×{Screen.height} ; PlayerCamera.uiScale={PlayerCamera.uiScale} ; wheel screen position=({cam.radialMenu.position.x:F0};{cam.radialMenu.position.y:F0})");
                DecrireCanvas(cam.radialMenu, sb);
                // Ces champs sont des types d'interface : on les lit par leur nom pour ne pas dépendre de UnityEngine.UI.
                var bords = Lire(cam, "radialEdgeImages") as Array;
                sb.AppendLine($"radialCircle = {Chemin(Lire(cam, "radialCircle") as Component, cam.radialMenu)} ; radialText = {Chemin(Lire(cam, "radialText") as Component, cam.radialMenu)} ; radialEdgeImages = {(bords == null ? 0 : bords.Length)}");
                if (bords != null)
                    foreach (object b in bords) sb.AppendLine($"  edge: {Chemin(b as Component, cam.radialMenu)}");
                sb.AppendLine("level | name | active | tag | anchored pos (x;y) | size (w×h) | rotation z | scale | components and details");
                _lignes = 0;
                Parcourir(cam.radialMenu, 0, sb);
                if (_lignes >= MaxLignes) sb.AppendLine($"(report cut at {MaxLignes} lines)");
                Plugin.Logger.LogInfo(sb.ToString());
            }
            catch (Exception ex)
            {
                _fait = true;
                Plugin.Logger.LogWarning($"Wheel report failed ({ex.GetType().Name}: {ex.Message})");
            }
        }

        private static void Parcourir(Transform t, int niveau, StringBuilder sb)
        {
            if (_lignes >= MaxLignes) return;
            _lignes++;
            var rt = t as RectTransform;
            string pos = rt != null ? $"({rt.anchoredPosition.x:F0};{rt.anchoredPosition.y:F0})" : $"({t.localPosition.x:F1};{t.localPosition.y:F1})";
            string taille = rt != null ? $"{rt.rect.width:F0}×{rt.rect.height:F0}" : "-";
            sb.Append($"{niveau} | {new string(' ', niveau * 2)}{t.name} | {t.gameObject.activeSelf} | {t.tag} | {pos} | {taille} | {t.localEulerAngles.z:F0}° | {t.localScale.x:F2} |");
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.Append(' ').Append(Decrire(c)).Append(" ;");
            }
            sb.AppendLine();
            for (int i = 0; i < t.childCount; i++) Parcourir(t.GetChild(i), niveau + 1, sb);
        }

        // Décrit un composant d'après son type (lu par son nom).
        private static string Decrire(Component c)
        {
            string type = c.GetType().Name;
            try
            {
                if (type == "Image")
                {
                    var sprite = Lire(c, "sprite") as Sprite;
                    var mat = Lire(c, "material") as Material;
                    string s = sprite == null ? "no sprite"
                        : $"sprite '{sprite.name}' {sprite.rect.width:F0}×{sprite.rect.height:F0} px (texture '{(sprite.texture ? sprite.texture.name : "-")}' {(sprite.texture ? sprite.texture.width + "×" + sprite.texture.height : "-")}, {sprite.pixelsPerUnit:F0} px/unit, border {sprite.border})";
                    return $"Image[{s}, type={Lire(c, "type")}, fill={Lire(c, "fillMethod")} {Lire(c, "fillAmount")}, color={Couleur(Lire(c, "color"))}, material='{(mat ? mat.name : "-")}', click={Lire(c, "raycastTarget")}]";
                }
                if (type.StartsWith("TextMeshPro") || type == "Text")
                {
                    object police = Lire(c, "font");
                    string nomPolice = police is UnityEngine.Object o && o ? o.name : "-";
                    string texte = (Lire(c, "text") as string ?? "").Replace("\n", "\\n");
                    if (texte.Length > 40) texte = texte.Substring(0, 40) + "…";
                    return $"{type}[font='{nomPolice}', size={Lire(c, "fontSize")}, color={Couleur(Lire(c, "color"))}, alignment={Lire(c, "alignment")}, text=\"{texte}\"]";
                }
                if (type == "InvButton")
                {
                    var b = (InvButton)c;
                    return $"InvButton[slot={b.slot}, centerButtons={b.centerButtons}, woundView={b.woundView}, maxImageSize={b.maxImageSize}, normal='{(b.normalSprite ? b.normalSprite.name : "-")}', muted='{(b.mutedSprite ? b.mutedSprite.name : "-")}']";
                }
                if (type == "CanvasGroup") return $"CanvasGroup[alpha={Lire(c, "alpha")}]";
            }
            catch (Exception ex) { return $"{type}[unreadable: {ex.Message}]"; }
            return type;
        }

        // Canvas parent : mode d'affichage et échelle, pour reproduire les mêmes tailles.
        private static void DecrireCanvas(Transform t, StringBuilder sb)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                foreach (Component c in p.GetComponents<Component>())
                {
                    if (c == null) continue;
                    string type = c.GetType().Name;
                    if (type == "Canvas")
                        sb.AppendLine($"Canvas '{p.name}': mode={Lire(c, "renderMode")}, scale={Lire(c, "scaleFactor")}, pixelPerfect={Lire(c, "pixelPerfect")}, sorting order={Lire(c, "sortingOrder")}");
                    else if (type == "CanvasScaler")
                        sb.AppendLine($"CanvasScaler '{p.name}': mode={Lire(c, "uiScaleMode")}, reference resolution={Lire(c, "referenceResolution")}, scale={Lire(c, "scaleFactor")}, reference px/unit={Lire(c, "referencePixelsPerUnit")}");
                }
            }
            var chemin = new StringBuilder();
            for (Transform p = t; p != null; p = p.parent) chemin.Insert(0, "/" + p.name);
            sb.AppendLine($"Wheel path in the scene: {chemin}");
        }

        // Lit une propriété ou un champ public par son nom ; « ? » si absent.
        private static object Lire(object o, string nom)
        {
            if (o == null) return "?";
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;
            PropertyInfo p = o.GetType().GetProperty(nom, f);
            if (p != null) return p.GetValue(o, null);
            FieldInfo fi = o.GetType().GetField(nom, f);
            return fi != null ? fi.GetValue(o) : "?";
        }

        private static string Couleur(object c)
        {
            if (c is Color col) return $"({col.r:F2};{col.g:F2};{col.b:F2};{col.a:F2})";
            return c?.ToString() ?? "?";
        }

        private static string Chemin(Component c, Transform racine)
        {
            if (c == null) return "(absent)";
            var sb = new StringBuilder(c.name);
            for (Transform p = c.transform.parent; p != null && p != racine.parent; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}
