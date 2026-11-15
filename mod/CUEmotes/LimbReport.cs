using System.Text;
using UnityEngine;

namespace CUEmotes
{
    // Étape 2 : décrit chaque membre du personnage dans le journal, pour savoir
    // lesquels sont des bras (isArm), en combien de segments, et de quel côté.
    internal static class LimbReport
    {
        public static void Dump(Body body)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== Character limbs ({body.limbs.Length}) — isRight={body.isRight}, standing={body.standing} ===");
            sb.AppendLine("idx | name | isArm | isLegLimb | isHead | isAbdomen | parent | attached to (joint) | connected limbs | localPos (x;y) | sorting order | animated bone (animLimb) | bone parent");
            for (int i = 0; i < body.limbs.Length; i++)
            {
                Limb l = body.limbs[i];
                if (l == null) { sb.AppendLine($"{i} | (null)"); continue; }

                string parent = l.transform.parent ? l.transform.parent.name : "-";
                string jointTo = (l.joint && l.joint.connectedBody) ? l.joint.connectedBody.name : "-";
                string connected = "-";
                if (l.connectedLimbs != null && l.connectedLimbs.Length > 0)
                {
                    var names = new StringBuilder();
                    foreach (Limb c in l.connectedLimbs) names.Append(c ? c.name : "null").Append(',');
                    connected = names.ToString().TrimEnd(',');
                }
                var sr = l.GetComponent<SpriteRenderer>();
                string order = sr ? sr.sortingOrder.ToString() : "-";
                string anim = l.animLimb ? l.animLimb.name : "-";
                string animParent = (l.animLimb && l.animLimb.parent) ? l.animLimb.parent.name : "-";
                Vector3 p = l.transform.localPosition;

                sb.AppendLine($"{i} | {l.name} | {l.isArm} | {l.isLegLimb} | {l.isHead} | {l.isAbdomen} | {parent} | {jointTo} | {connected} | ({p.x:F2};{p.y:F2}) | {order} | {anim} | {animParent}");
            }
            sb.AppendLine($"limbs[1] (arm pivot in HandleVisuals) = {body.limbs[1].name} ; limbs[2] (body pivot) = {body.limbs[2].name} ; baseLimb = {(body.baseLimb ? body.baseLimb.name : "-")}");
            Plugin.Logger.LogInfo(sb.ToString());
        }
    }
}
