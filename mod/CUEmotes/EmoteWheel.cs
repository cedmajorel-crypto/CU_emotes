using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CUEmotes
{
    // Roue d'emotes. On maintient une touche (Y par défaut), la roue apparaît au même endroit que la roue
    // d'inventaire du jeu, on vise une part à la souris et on relâche la touche pour jouer l'emote.
    // Échap, ou relâcher au centre, annule.
    //
    // Apparence : reprise de la roue d'inventaire du jeu, à l'exécution — même cercle central (son image),
    // mêmes polices (ses textes sont clonés), même échelle (1 pixel dessiné = 3 unités d'interface), même
    // emplacement, même animation d'ouverture. Rien du jeu n'est copié dans les fichiers du mod.
    // Les parts du jeu sont 6 images fixes ; les nôtres sont dessinées par le code dans le même style
    // (contour blanc d'un pixel, fond noir), pour s'adapter au nombre d'emotes.
    //
    // La roue est seulement locale : elle appelle Commande.Demander, comme une touche directe.
    // Structure prévue pour la suite : un état (fermée / choix de l'emote) auquel on pourra ajouter
    // « choix du joueur » pour les emotes à deux, sans changer le reste.
    internal static class EmoteWheel
    {
        // Mesures en « pixels dessinés » (1 pixel = Echelle unités d'interface), relevées sur la roue du jeu.
        private const int Echelle = 3;
        private const int RayonExt = 94;      // bord extérieur de l'anneau (281 unités dans le jeu)
        private const int RayonInt = 51;      // bord intérieur de l'anneau (152 unités dans le jeu)
        private const int TailleTex = 2 * RayonExt + 2;
        private const float IconeMax = 80f;   // taille maximale d'une icône, comme les objets de la roue du jeu

        private static readonly Color FondNormal = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color FondVise = new Color(0.4f, 0.4f, 0.4f, 0.9f);       // couleur de survol du centre dans le jeu
        private static readonly Color ContourNormal = new Color(1f, 1f, 1f, 0.55f);
        private static readonly Color ContourVise = Color.white;
        private static readonly Color ContourEnCours = new Color(0.51f, 1f, 0.42f, 1f);   // vert des barres d'état du jeu
        // Part grisée (1.3) : emote que ce personnage ne peut pas faire du tout (S'ébrouer sans fourrure, Dune).
        private static readonly Color FondGrise = new Color(0f, 0f, 0f, 0.5f);
        private static readonly Color ContenuGrise = new Color(0.45f, 0.45f, 0.45f, 0.6f);

        private enum Etat { Fermee, ChoixEmote }
        private static Etat _etat = Etat.Fermee;
        private static bool _attendreRelachement;   // après Échap : on attend que la touche soit relâchée
        private static int _frameFermeture = -10;
        private static int _page;
        private static int _visee = -1;             // index de la part visée dans la page, -1 = centre

        // Appui court / appui long (1.4, [Wheel] QuickReplay et HoldTime, demande de vorpalvoid). La dernière emote demandée
        // par le joueur (roue ou touche directe, Commande.Demander) est gardée par son id jusqu'à la fermeture du jeu.
        // Pendant l'attente, le jeu n'est PAS bloqué (le personnage ne se fige pas à chaque appui) : seule la roue ouverte
        // suspend les commandes, comme avant.
        public static string DerniereEmote;          // id, null = aucune encore
        private static float _appuiDebut = -1f;     // Time.unscaledTime de l'appui en attente, -1 = pas d'attente
        private static int _frameAnnulationAppui = -10;   // Échap pendant l'attente : le menu pause ne s'ouvre pas cette image-là

        // Objets d'interface (détruits avec la scène, refabriqués au besoin)
        private static RectTransform _racine, _parts;
        private static TextMeshProUGUI _texteCentre;
        private static GameObject _modeleNom;
        private static readonly List<Image> _fonds = new List<Image>();
        private static readonly List<Image> _contours = new List<Image>();
        private static readonly List<Graphic> _contenus = new List<Graphic>();   // icône ou nom de chaque part (null si aucun)
        private static readonly List<EmoteDefinition> _emotesPage = new List<EmoteDefinition>();
        private static int _pageConstruite = -1, _nombreConstruit = -1;

        // Emotes montrées par la roue (1.4) : toutes, sauf les emotes à deux selon [Wheel] HideCoopEmotes :
        // WithoutTogether = Casualties Together absent ; WhenNoPartner = aucun autre joueur connu capable d'une emote à deux
        // (pas de Together, pas de session, hôte seul...). Recalculée à chaque ouverture : un ami qui arrive les fait apparaître
        // dès que son « hello » est reçu. Un ami parti ne les cache pas avant le retour au menu (non géré en 1.4).
        private static readonly List<EmoteDefinition> _emotesRoue = new List<EmoteDefinition>();
        private static string _cacheSignale;   // dernière raison écrite au journal (une ligne à chaque changement)

        // Raison pour laquelle les emotes à deux sont cachées, ou null si elles sont montrées.
        private static string RaisonCacherCoop()
        {
            // Les tests en solo des emotes à deux en ont besoin.
            if (Plugin.TestMannequin.Value || Plugin.TestCaresse.Value || Plugin.ModeBoucle.Value) return null;
            switch (Plugin.CacherEmotesCoop.Value)
            {
                case Plugin.CacherCoop.WithoutTogether:
                    return Plugin.TogetherPresent ? null : "Casualties: Together not loaded";
                case Plugin.CacherCoop.WhenNoPartner:
                    if (!Plugin.TogetherPresent) return "Casualties: Together not loaded";
                    return EmoteNet.NombrePartenairesDuo > 0 ? null : "no other player with CU Emotes in this game";
                default:
                    return null;
            }
        }

        private static void PreparerListe()
        {
            string raison = RaisonCacherCoop();
            bool cacher = raison != null;
            var liste = new List<EmoteDefinition>();
            foreach (EmoteDefinition d in EmoteLibrary.Emotes)
                if (!(cacher && d.ADeux)) liste.Add(d);
            if (!liste.SequenceEqual(_emotesRoue)) { _pageConstruite = -1; _nombreConstruit = -1; }   // contenu changé : reconstruire
            _emotesRoue.Clear();
            _emotesRoue.AddRange(liste);
            string etat = cacher ? raison : "shown";
            if (etat != _cacheSignale)
            {
                bool premier = _cacheSignale == null;
                _cacheSignale = etat;
                if (cacher)
                    Plugin.Logger.LogInfo($"Wheel: {raison}, {EmoteLibrary.Emotes.Count - liste.Count} two-player emote(s) hidden (setting [Wheel] HideCoopEmotes = {Plugin.CacherEmotesCoop.Value})");
                else if (!premier)
                    Plugin.Logger.LogInfo($"Wheel: two-player emotes shown again ({EmoteNet.NombrePartenairesDuo} player(s) able to do them, setting [Wheel] HideCoopEmotes = {Plugin.CacherEmotesCoop.Value})");
            }
        }

        // Textures des parts, gardées d'une partie à l'autre (clé : nombre de parts × 100 + index).
        private static readonly Dictionary<int, Sprite[]> _spritesParts = new Dictionary<int, Sprite[]>();

        public static bool Ouverte => _etat != Etat.Fermee;

        // Une icône vient d'être fabriquée : la page sera reconstruite à la prochaine ouverture.
        public static void Rafraichir() { _pageConstruite = -1; }
        // Les entrées du jeu restent suspendues une image de plus après la fermeture (sécurité).
        private static bool BloqueEntrees => Ouverte || Time.frameCount <= _frameFermeture + 1;
        private static bool EchapPendantAttente =>
            (_appuiDebut >= 0f || Time.frameCount <= _frameAnnulationAppui + 1)
            && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyBinds.GetBind("pause")));

        // ------------------------------------------------------------------
        // Blocage des entrées du jeu pendant que la roue est ouverte
        // ------------------------------------------------------------------

        // PlayerCamera.HandleInput gère la visée, la marche, le saut, l'attaque, le lancer, l'inventaire et la pause ;
        // PlayerCamera.HandleDragging gère le clic droit (prendre / poser un objet). On saute les deux.
        public static void Installer(Harmony harmony)
        {
            foreach (string nom in new[] { "HandleInput", "HandleDragging" })
            {
                try
                {
                    var methode = AccessTools.Method(typeof(PlayerCamera), nom);
                    if (methode == null) { Plugin.Logger.LogWarning($"Wheel: PlayerCamera.{nom} not found, game input not suspended for this session"); continue; }
                    harmony.Patch(methode, prefix: new HarmonyMethod(typeof(EmoteWheel), nom == "HandleInput" ? nameof(AvantHandleInput) : nameof(AvantHandleDragging)));
                }
                catch (Exception ex) { Plugin.Logger.LogWarning($"Wheel: could not block PlayerCamera.{nom} ({ex.Message})"); }
            }
        }

        // Renvoyer false = la fonction du jeu n'est pas exécutée pour cette image.
        private static bool AvantHandleInput(PlayerCamera __instance)
        {
            if (EchapPendantAttente) return false;   // Échap annule l'appui en attente, sans ouvrir le menu pause
            // Emote à deux : pendant le placement et le geste, le mod tient les commandes du joueur (marche, regard).
            if (!BloqueEntrees) return !EmoteDuo.ControlerEntrees(__instance);
            if (__instance.body != null) __instance.body.moveDir = Vector2.zero;   // le personnage s'arrête de marcher
            return false;
        }

        // Sauté aussi quand le curseur est sur l'icône d'une offre d'emote à deux : le clic droit sert alors à accepter,
        // il ne doit ni prendre un objet ni ouvrir le menu de Together (qui passe par cette même fonction).
        private static bool AvantHandleDragging() => !BloqueEntrees && !EmoteOffre.AvaleClicDroit;

        // ------------------------------------------------------------------
        // Boucle principale (appelée à chaque image pour le joueur local)
        // ------------------------------------------------------------------

        public static void Tick(Body joueur)
        {
            KeyCode touche = Plugin.ToucheRoue.Value;
            if (touche == KeyCode.None) return;

            try
            {
                if (_etat == Etat.Fermee)
                {
                    AnimerFermeture();
                    if (_attendreRelachement) { if (!Input.GetKey(touche)) _attendreRelachement = false; return; }
                    if (_appuiDebut >= 0f) { AttendreAppui(joueur, touche); return; }
                    if (Input.GetKeyDown(touche))
                    {
                        EmoteDefinition derniere = Plugin.RejouerDerniere.Value ? DerniereRejouable() : null;
                        if (derniere == null) Ouvrir(joueur);   // réglage coupé, ou pas encore de dernière emote : comme avant
                        else _appuiDebut = Time.unscaledTime;
                    }
                    return;
                }

                PlayerCamera cam = PlayerCamera.main;
                if (cam == null || _racine == null) { Fermer("game UI unavailable"); return; }
                if (!joueur.conscious) { Fermer("character unconscious"); return; }
                if (cam.radialOpen) { Fermer("inventory open"); return; }

                // Échap (ou la touche « pause » du jeu) annule ; le menu pause ne s'ouvre pas car les entrées sont suspendues.
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyBinds.GetBind("pause")))
                {
                    _attendreRelachement = true;
                    Fermer("cancelled (Esc)");
                    return;
                }

                // Molette : page suivante / précédente (le clic molette n'est jamais utilisé : il sert au « pointer » de Together).
                int pages = NombrePages();
                float molette = Input.mouseScrollDelta.y;
                if (pages > 1 && Mathf.Abs(molette) > 0.01f)
                    _page = ((_page + (molette < 0f ? 1 : -1)) % pages + pages) % pages;

                Construire(cam);
                Placer(cam);
                Viser();
                Colorer(joueur);

                if (!Input.GetKey(touche))
                {
                    EmoteDefinition choix = _visee >= 0 && _visee < _emotesPage.Count ? _emotesPage[_visee] : null;
                    Fermer(choix != null ? "selected: " + choix.Id : "cancelled (released in the center)");
                    if (choix != null) Commande.Demander(joueur, choix, "re-selected in the wheel");
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"Wheel: error, wheel closed ({ex.GetType().Name}: {ex.Message})");
                Fermer("error");
            }
        }

        // Touche de la roue enfoncée avec QuickReplay : relâchée avant HoldTime = dernière emote ; tenue = la roue s'ouvre.
        private static void AttendreAppui(Body joueur, KeyCode touche)
        {
            PlayerCamera cam = PlayerCamera.main;
            string annule = null;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyBinds.GetBind("pause"))) annule = "Esc";
            else if (!joueur.conscious) annule = "character unconscious";
            else if (cam != null && cam.radialOpen) annule = "inventory open";
            if (annule != null)
            {
                _appuiDebut = -1f;
                _frameAnnulationAppui = Time.frameCount;
                _attendreRelachement = true;
                Plugin.Detail($"Wheel key: press cancelled ({annule}), nothing played");
                return;
            }
            float tenu = Time.unscaledTime - _appuiDebut;
            if (!Input.GetKey(touche))
            {
                _appuiDebut = -1f;
                EmoteDefinition derniere = DerniereRejouable();
                if (derniere == null) { Ouvrir(joueur); return; }
                Plugin.Detail($"Wheel key: short press ({tenu:F2} s), quick replay of {derniere.Id}");
                Commande.Demander(joueur, derniere, "wheel key pressed again (quick replay)");
                return;
            }
            if (tenu >= Plugin.DelaiAppui.Value)
            {
                _appuiDebut = -1f;
                Ouvrir(joueur);
            }
        }

        // Dernière emote, si elle existe encore (rechargement à chaud) et si la roue la montrerait (emote à deux cachée par
        // HideCoopEmotes : null, la roue s'ouvre à la place).
        private static EmoteDefinition DerniereRejouable()
        {
            if (DerniereEmote == null) return null;
            EmoteDefinition def = EmoteLibrary.Emotes.Find(e => e.Id == DerniereEmote);
            if (def == null || (def.ADeux && RaisonCacherCoop() != null)) return null;
            return def;
        }

        private static void Ouvrir(Body joueur)
        {
            PlayerCamera cam = PlayerCamera.main;
            string refus = null;
            PreparerListe();
            if (_emotesRoue.Count == 0) refus = EmoteLibrary.Emotes.Count == 0 ? "no emote loaded" : "no emote to show";
            else if (cam == null || cam.radialMenu == null) refus = "game UI unavailable";
            else if (!joueur.conscious) refus = "character unconscious";
            else if (cam.radialOpen) refus = "inventory open";
            else if (cam.dragItem != null) refus = "item being dragged with the mouse";
            else if (MinigameBase.main != null && MinigameBase.main.currentMinigame) refus = "minigame in progress";
            if (refus != null) { Plugin.Detail($"Wheel: not opened ({refus})"); return; }

            _page = Mathf.Clamp(_page, 0, NombrePages() - 1);
            _visee = -1;
            _etat = Etat.ChoixEmote;
            Construire(cam);
            _racine.gameObject.SetActive(true);
            _racine.localScale = Vector3.one * 0.01f;   // grossit ensuite, comme la roue du jeu
            Placer(cam);
            Plugin.Detail($"Wheel: opened ({_emotesRoue.Count} emote(s), page {_page + 1}/{NombrePages()}, {_emotesPage.Count} slice(s))");
        }

        public static void Fermer(string raison)
        {
            if (_etat == Etat.Fermee) return;
            _etat = Etat.Fermee;
            _frameFermeture = Time.frameCount;
            Plugin.Detail($"Wheel: closed — {raison}");
        }

        // Fin de partie : l'interface a été détruite avec la scène.
        public static void Oublier()
        {
            _etat = Etat.Fermee;
            _attendreRelachement = false;
            _appuiDebut = -1f;   // la dernière emote, elle, est gardée d'une partie à l'autre
            _racine = null; _parts = null; _texteCentre = null; _modeleNom = null;
            _policeVerifiee = false;   // la langue a pu changer (le jeu recharge la scène)
            _fonds.Clear(); _contours.Clear(); _emotesPage.Clear();
            _pageConstruite = -1; _nombreConstruit = -1;
        }

        private static int NombrePages()
        {
            int parPage = Mathf.Clamp(Plugin.RoueParPage.Value, 4, 12);
            return Mathf.Max(1, (_emotesRoue.Count + parPage - 1) / parPage);
        }

        // Rétrécit puis cache la roue (même mouvement que la roue du jeu).
        private static void AnimerFermeture()
        {
            if (_racine == null || !_racine.gameObject.activeSelf) return;
            _racine.localScale = Vector3.Lerp(_racine.localScale, Vector3.one * 0.01f, Time.unscaledDeltaTime * 16f);
            if (_racine.localScale.x < 0.05f) _racine.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Fabrication de l'interface
        // ------------------------------------------------------------------

        private static void Construire(PlayerCamera cam)
        {
            if (_racine == null)
            {
                // Racine, à côté de la roue d'inventaire (même parent, donc même échelle d'interface).
                _racine = NouvelObjet("CUEmotes_Roue", cam.radialMenu.parent);
                _racine.sizeDelta = Vector2.one * (TailleTex * Echelle);
                _racine.SetAsLastSibling();
                _parts = NouvelObjet("Parts", _racine);

                // Cercle central : la même image que celui du jeu.
                RectTransform centre = NouvelObjet("Centre", _racine);
                var img = centre.gameObject.AddComponent<Image>();
                img.sprite = cam.radialCircle != null ? cam.radialCircle.sprite : null;
                img.color = new Color(0f, 0f, 0f, 0.66f);
                img.raycastTarget = false;
                centre.sizeDelta = cam.radialCircle != null ? cam.radialCircle.rectTransform.sizeDelta : new Vector2(270f, 273f);

                // Texte central : clone du texte « Inventaire » du jeu (même police, même taille).
                _texteCentre = ClonerTexte(cam.radialText != null ? cam.radialText.gameObject : null, centre, "Nom");
                if (_texteCentre != null) _texteCentre.rectTransform.sizeDelta = new Vector2(221f, 150f);
                VerifierPolice(_texteCentre, "wheel center");

                // Modèle pour les noms dans les parts : un des libellés extérieurs de la roue du jeu (police pixel).
                _modeleNom = null;
                foreach (Transform enfant in cam.radialMenu)
                    if (enfant.GetComponent<TextMeshProUGUI>() != null) { _modeleNom = enfant.gameObject; break; }
                if (_modeleNom == null && cam.radialText != null) _modeleNom = cam.radialText.gameObject;

                _pageConstruite = -1;
                Plugin.Logger.LogInfo("Wheel: UI built from the game's inventory wheel");
            }

            // Emotes de la page courante.
            int parPage = Mathf.Clamp(Plugin.RoueParPage.Value, 4, 12);
            int debut = _page * parPage;
            int n = Mathf.Min(parPage, _emotesRoue.Count - debut);
            if (_pageConstruite == _page && _nombreConstruit == n) return;
            _pageConstruite = _page;
            _nombreConstruit = n;

            _emotesPage.Clear();
            _fonds.Clear();
            _contours.Clear();
            _contenus.Clear();
            for (int i = _parts.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_parts.GetChild(i).gameObject);

            Sprite[] sprites = SpritesDesParts(n);
            float pas = 360f / n;
            for (int i = 0; i < n; i++)
            {
                EmoteDefinition def = _emotesRoue[debut + i];
                _emotesPage.Add(def);

                // Fond puis contour : deux images superposées, teintées séparément (survol, emote en cours).
                _fonds.Add(NouvelleImage("Fond " + def.Id, _parts, sprites[2 * i], Vector2.one * (TailleTex * Echelle)));
                _contours.Add(NouvelleImage("Contour " + def.Id, _parts, sprites[2 * i + 1], Vector2.one * (TailleTex * Echelle)));

                // Milieu de la part : la part 0 est en haut, les suivantes dans le sens des aiguilles d'une montre.
                float angle = (90f - i * pas) * Mathf.Deg2Rad;
                Vector2 milieu = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((RayonInt + RayonExt) * 0.5f * Echelle);

                Sprite icone = EmoteIcons.Obtenir(def);
                _contenus.Add(null);
                if (icone != null)
                {
                    // Agrandissement entier (×3) tant que l'icône tient dans la part, sinon réduite à la taille maximale.
                    Vector2 taille = icone.rect.size * Echelle;
                    float max = Mathf.Max(taille.x, taille.y);
                    if (max > IconeMax) taille *= IconeMax / max;
                    Image img = NouvelleImage("Icône " + def.Id, _parts, icone, taille);
                    img.rectTransform.anchoredPosition = milieu;
                    _contenus[i] = img;
                }
                else
                {
                    TextMeshProUGUI nom = ClonerTexte(_modeleNom, _parts, "Nom " + def.Id);
                    if (nom != null)
                    {
                        // Largeur limitée à celle de la part (corde au milieu de l'anneau, moins une marge) : à 12 parts,
                        // deux noms voisins de 120 de large se toucheraient en haut et en bas de la roue (corde 113).
                        float corde = 2f * (RayonInt + RayonExt) * 0.5f * Echelle * Mathf.Sin(Mathf.PI / n) - 6f;
                        nom.rectTransform.sizeDelta = new Vector2(Mathf.Min(120f, corde), 70f);
                        nom.rectTransform.anchoredPosition = milieu;
                        nom.fontSize = 12f;
                        nom.enableWordWrapping = true;
                        nom.text = def.Nom;
                        _contenus[i] = nom;
                    }
                }
            }
        }

        // La police du texte cloné (et ses polices de secours) contient-elle tous les caractères des textes du mod dans
        // la langue active ? Sinon ils s'afficheraient en carrés vides (risque surtout en chinois). Écrit au journal.
        private static bool _policeVerifiee;
        internal static void VerifierPolice(TextMeshProUGUI texte, string ou)
        {
            if (_policeVerifiee || texte == null || texte.font == null) return;
            _policeVerifiee = true;
            try
            {
                var echantillon = new System.Text.StringBuilder();
                foreach (string cle in new[] { "wheel_title", "wheel_stop", "wheel_offer", "wheel_cancel_offer", "wheel_page", "offer_accept_key" })
                    echantillon.Append(Textes.T(cle));
                foreach (EmoteDefinition d in EmoteLibrary.Emotes) echantillon.Append(d.Nom);
                bool complet = texte.font.HasCharacters(echantillon.ToString(), out uint[] manquantsPolice, true, false);
                // Les caractères absents de la police et de ses secours peuvent venir des polices de secours GLOBALES de
                // TextMeshPro (réglage du jeu) : c'est le cas du chinois (vérifié à l'écran le 14/11/2026).
                var restants = new List<uint>();
                if (!complet && manquantsPolice != null)
                    foreach (uint c in manquantsPolice)
                    {
                        bool trouve = false;
                        if (TMP_Settings.fallbackFontAssets != null)
                            foreach (TMP_FontAsset f in TMP_Settings.fallbackFontAssets)
                                if (f != null && f.HasCharacters(char.ConvertFromUtf32((int)c), out uint[] _, true, false)) { trouve = true; break; }
                        if (!trouve) restants.Add(c);
                    }
                uint[] manquants = restants.ToArray();
                complet = manquants.Length == 0;
                if (complet)
                    Plugin.Logger.LogInfo($"Font ({ou}): '{texte.font.name}' contains all the characters of the {Textes.Langue} texts");
                else
                {
                    var liste = new System.Text.StringBuilder();
                    for (int i = 0; i < manquants.Length && i < 20; i++) liste.Append(char.ConvertFromUtf32((int)manquants[i])).Append(' ');
                    Plugin.Logger.LogWarning($"Font ({ou}): '{texte.font.name}' lacks {manquants.Length} character(s) of the {Textes.Langue} texts: {liste}(they will show as empty boxes)");
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"Font ({ou}): check failed ({ex.Message})"); }
        }

        private static RectTransform NouvelObjet(string nom, Transform parent)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image NouvelleImage(string nom, Transform parent, Sprite sprite, Vector2 taille)
        {
            RectTransform rt = NouvelObjet(nom, parent);
            rt.sizeDelta = taille;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;   // la souris du jeu ne « voit » pas notre roue
            return img;
        }

        // Copie un texte du jeu pour garder sa police ; retire les scripts du jeu collés dessus (traduction automatique).
        internal static TextMeshProUGUI ClonerTexte(GameObject modele, Transform parent, string nom)
        {
            if (modele == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(modele, parent, false);
            go.name = nom;
            go.SetActive(true);
            foreach (MonoBehaviour script in go.GetComponents<MonoBehaviour>())
                if (script != null && !(script is TextMeshProUGUI)) UnityEngine.Object.DestroyImmediate(script);
            var texte = go.GetComponent<TextMeshProUGUI>();
            if (texte == null) { UnityEngine.Object.Destroy(go); return null; }
            texte.raycastTarget = false;
            texte.alignment = TextAlignmentOptions.Center;
            texte.color = Color.white;
            var rt = texte.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localEulerAngles = Vector3.zero;
            rt.localScale = Vector3.one;
            return texte;
        }

        // ------------------------------------------------------------------
        // Dessin des parts (textures fabriquées une fois par nombre de parts)
        // ------------------------------------------------------------------

        // Renvoie, pour chaque part i : [2i] = fond (blanc, teinté ensuite), [2i+1] = contour d'un pixel.
        // Chaque texture couvre toute la roue et la part y est dessinée à sa place définitive : aucune rotation
        // d'image, donc des pixels toujours droits.
        private static Sprite[] SpritesDesParts(int n)
        {
            if (_spritesParts.TryGetValue(n, out Sprite[] deja) && deja[0] != null) return deja;

            var sprites = new Sprite[2 * n];
            float demi = 180f / n;
            var dedans = new bool[TailleTex, TailleTex];
            for (int i = 0; i < n; i++)
            {
                float centre = 90f - i * (360f / n);
                for (int y = 0; y < TailleTex; y++)
                    for (int x = 0; x < TailleTex; x++)
                        dedans[x, y] = DansLaPart(x + 0.5f - TailleTex * 0.5f, y + 0.5f - TailleTex * 0.5f, centre, demi, n);

                var fond = new Color32[TailleTex * TailleTex];
                var contour = new Color32[TailleTex * TailleTex];
                var blanc = new Color32(255, 255, 255, 255);
                for (int y = 0; y < TailleTex; y++)
                    for (int x = 0; x < TailleTex; x++)
                    {
                        if (!dedans[x, y]) continue;
                        fond[y * TailleTex + x] = blanc;
                        bool bord = x == 0 || y == 0 || x == TailleTex - 1 || y == TailleTex - 1
                                    || !dedans[x - 1, y] || !dedans[x + 1, y] || !dedans[x, y - 1] || !dedans[x, y + 1];
                        if (bord) contour[y * TailleTex + x] = blanc;
                    }
                sprites[2 * i] = VersSprite(fond);
                sprites[2 * i + 1] = VersSprite(contour);
            }
            _spritesParts[n] = sprites;
            return sprites;
        }

        // Le pixel (x, y), compté depuis le centre de la roue, est-il dans la part ? Un pixel de vide sépare deux parts.
        private static bool DansLaPart(float x, float y, float centreDeg, float demiDeg, int n)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d < RayonInt || d > RayonExt) return false;
            if (n == 1) return true;
            float ecart = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(y, x) * Mathf.Rad2Deg, centreDeg));
            if (ecart > demiDeg) return false;
            // Distance du pixel aux deux bords droits de la part : au moins 1 pixel.
            for (int cote = -1; cote <= 1; cote += 2)
            {
                float a = (centreDeg + cote * demiDeg) * Mathf.Deg2Rad;
                if (Mathf.Abs(x * Mathf.Sin(a) - y * Mathf.Cos(a)) < 1f) return false;
            }
            return true;
        }

        private static Sprite VersSprite(Color32[] pixels)
        {
            var tex = new Texture2D(TailleTex, TailleTex, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, TailleTex, TailleTex), new Vector2(0.5f, 0.5f), 1f);
        }

        // ------------------------------------------------------------------
        // À chaque image : emplacement, part visée, couleurs, texte
        // ------------------------------------------------------------------

        // Même emplacement que la roue d'inventaire (entre le personnage et le centre de l'écran), recadré pour
        // rester entièrement visible, puis grossissement progressif.
        private static void Placer(PlayerCamera cam)
        {
            float echelleEcran = _racine.parent != null ? _racine.parent.lossyScale.x : 1f;
            float demi = (RayonExt * Echelle + 8f) * echelleEcran;
            Vector3 p = cam.radialMenu.position;
            if (Screen.width > 2f * demi) p.x = Mathf.Clamp(p.x, demi, Screen.width - demi);
            if (Screen.height > 2f * demi) p.y = Mathf.Clamp(p.y, demi, Screen.height - demi);
            _racine.position = p;
            _racine.localScale = Vector3.Lerp(_racine.localScale, Vector3.one, Time.unscaledDeltaTime * 8f);
        }

        // La direction de la souris depuis le centre choisit la part ; dans le cercle central, rien n'est visé.
        private static void Viser()
        {
            float echelleEcran = _racine.parent != null ? _racine.parent.lossyScale.x : 1f;
            Vector2 d = ((Vector2)Input.mousePosition - (Vector2)_racine.position) / Mathf.Max(0.01f, echelleEcran);
            int n = _emotesPage.Count;
            if (n == 0 || d.magnitude < RayonInt * Echelle * 0.85f) { _visee = -1; return; }
            float angle = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;   // 0° = haut, sens des aiguilles d'une montre
            if (angle < 0f) angle += 360f;
            float pas = 360f / n;
            _visee = Mathf.FloorToInt((angle + pas * 0.5f) / pas) % n;
        }

        // Emote impossible pour ce personnage quoi qu'il fasse (pas une gêne passagère comme l'eau) : part grisée.
        // Le clic reste possible et donne le message de refus habituel (EmoteActions.RaisonRefus).
        private static bool Grisee(EmoteDefinition def, Body joueur)
        {
            return def != null && joueur != null && def.Action == EmoteActions.Ebrouer && Compat.SansFourrure(joueur);
        }

        private static void Colorer(Body joueur)
        {
            EmoteDefinition enCours = EmotePlayer.EstActive(joueur) ? EmotePlayer.Courante(joueur) : null;
            EmoteDefinition offerte = EmoteOffre.OffreLocale;   // emote à deux actuellement offerte : marquée comme une emote en cours
            for (int i = 0; i < _fonds.Count; i++)
            {
                bool vise = i == _visee;
                bool grise = Grisee(_emotesPage[i], joueur);
                if (_fonds[i] != null) _fonds[i].color = vise ? FondVise : grise ? FondGrise : FondNormal;
                if (i < _contenus.Count && _contenus[i] != null) _contenus[i].color = grise ? ContenuGrise : Color.white;
                if (_contours[i] != null)
                    _contours[i].color = (_emotesPage[i] == enCours || _emotesPage[i] == offerte) ? ContourEnCours : (vise ? ContourVise : ContourNormal);
            }

            if (_texteCentre == null) return;
            string texte = Textes.T("wheel_title");
            if (_visee >= 0 && _visee < _emotesPage.Count)
            {
                EmoteDefinition v = _emotesPage[_visee];
                string action = v == enCours ? Textes.T("wheel_stop") : v == offerte ? Textes.T("wheel_cancel_offer") : v.ADeux ? Textes.T("wheel_offer") : "";
                texte = v.Nom + (action != "" ? $"\n<size=70%>{action}</size>" : "");
            }
            int pages = NombrePages();
            if (pages > 1) texte += "\n<size=70%>" + Textes.T("wheel_page", _page + 1, pages) + "</size>";
            _texteCentre.text = texte;
        }
    }
}
