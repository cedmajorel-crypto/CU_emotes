using System.Reflection;

namespace CUEmotes
{
    // Différences entre la démo (jeu 7.0.1) et le jeu complet (v1.0).
    // Deux membres utilisés par le mod n'existent que dans le jeu complet. On les lit par réflexion (recherche par nom
    // à l'exécution) : s'ils sont absents, la valeur est simplement « faux », et le même DLL marche sur les deux jeux.
    internal static class Compat
    {
        private const BindingFlags Tous = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly FieldInfo _forceNoMovement = typeof(Body).GetField("forceNoMovement", Tous);
        private static readonly FieldInfo _prostheticInfo = typeof(Limb).GetField("prostheticInfo", Tous);
        private static readonly FieldInfo _hasProsthetic = _prostheticInfo?.FieldType.GetField("hasProsthetic", Tous);
        private static readonly FieldInfo _hasFur = typeof(Body).GetField("hasFur", Tous);

        // Body.hasFur (jeu complet) : faux = personnage sans fourrure, qui ne s'ébroue pas. Absent (démo) = fourrure.
        public static bool SansFourrure(Body b)
        {
            return _hasFur != null && !(bool)_hasFur.GetValue(b);
        }

        // Body.forceNoMovement (jeu complet) : mouvement bloqué par le jeu.
        public static bool MouvementForceBloque(Body b)
        {
            return _forceNoMovement != null && (bool)_forceNoMovement.GetValue(b);
        }

        // Limb.prostheticInfo.hasProsthetic (jeu complet) : le membre est une prothèse.
        public static bool EstProthese(Limb l)
        {
            if (_prostheticInfo == null || _hasProsthetic == null) return false;
            object info = _prostheticInfo.GetValue(l);
            return info != null && (bool)_hasProsthetic.GetValue(info);
        }

        public static string Decrire()
        {
            return $"Body.forceNoMovement {(_forceNoMovement != null ? "present" : "absent")}, Limb.prostheticInfo {(_hasProsthetic != null ? "present" : "absent")}, Body.hasFur {(_hasFur != null ? "present" : "absent")}";
        }
    }
}
