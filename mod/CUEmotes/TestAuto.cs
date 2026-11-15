using UnityEngine;

namespace CUEmotes
{
    // Test automatique (config [Debug] AutoTest, désactivé par défaut) : 5 s après l'apparition du joueur,
    // joue chaque emote chargée à la suite, par le même chemin qu'une touche (refus, réseau, lecteur).
    // Sert à vérifier une installation en lisant seulement le journal, sans appuyer sur les touches.
    internal static class TestAuto
    {
        private static int _body = -1;     // personnage pour lequel la séquence est en cours
        private static int _index;         // prochaine emote à jouer
        private static int _essais;        // refus consécutifs pour l'emote courante
        private static float _prochain;    // Time.time du prochain essai
        private static float _arretBoucle; // Time.time où arrêter l'emote en boucle lancée par le test

        public static void Tick(Body b)
        {
            if (_body != b.GetInstanceID())
            {
                _body = b.GetInstanceID();
                _index = 0;
                _essais = 0;
                _prochain = Time.time + 5f;
                Plugin.Logger.LogInfo($"Auto test: {EmoteLibrary.Emotes.Count} emote(s) to play, starting in 5 s");
            }
            // Une emote en boucle ne finit pas seule : le test l'arrête après l'entrée et deux tours.
            EmoteDefinition enCours = EmotePlayer.Courante(b);
            if (enCours != null && enCours.Boucle && Time.time >= _arretBoucle)
                EmotePlayer.Arreter(b, "auto test: loop stopped after two cycles");
            if (_index >= EmoteLibrary.Emotes.Count || Time.time < _prochain || EmotePlayer.EstActive(b)) return;

            EmoteDefinition def = EmoteLibrary.Emotes[_index];
            if (def.ADeux)
            {
                Plugin.Logger.LogInfo($"Auto test: {def.Id} skipped (two-player emote, nothing to play alone)");
                _index++;
                return;
            }
            string refus = EmotePlayer.RaisonRefus(b, def, out string detail);
            if (refus != null)
            {
                _essais++;
                if (_essais == 1 || _essais % 10 == 0)
                    Plugin.Logger.LogInfo($"Auto test: {def.Id} refused ({refus} | {detail}), attempt {_essais}");
                if (_essais >= 40)
                {
                    Plugin.Logger.LogWarning($"Auto test: giving up, {def.Id} refused 40 times ({refus})");
                    _index = EmoteLibrary.Emotes.Count;
                }
                _prochain = Time.time + 1f;
                return;
            }

            Plugin.Logger.LogInfo($"Auto test: starting {def.Id} ({_index + 1}/{EmoteLibrary.Emotes.Count})");
            EmoteNet.Declencher(b, def);
            _index++;
            _essais = 0;
            float jeu = def.Boucle ? def.Duree + (def.Duree - def.DebutBoucle) : def.Duree;   // boucle : entrée + deux tours
            _arretBoucle = Time.time + jeu;
            _prochain = Time.time + jeu + 1f;
            if (_index >= EmoteLibrary.Emotes.Count) Plugin.Logger.LogInfo("Auto test: last emote started, sequence finished");
        }
    }
}
