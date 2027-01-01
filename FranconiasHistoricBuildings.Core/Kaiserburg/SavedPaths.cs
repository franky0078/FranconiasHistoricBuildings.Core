using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Kaiserburg
{
    internal static class SavedPaths
    {
        private const int Well = 11;

        // CS2 fasst beim Speichern die fast geraden Abschnitte 11 und 12 zu 3 → 14
        // zusammen. Nur für diese Variante den unverzweigten Knoten 13 überspringen.
        private static void JoinWell(List<(int2 Ends, Bezier4x3 Curve)> links)
        {
            var first = links[Well];
            var second = links[Well + 1];
            var a = first.Curve.a;
            var d = second.Curve.d;
            links[Well] = (new int2(first.Ends.x, second.Ends.y),
                new Bezier4x3(a, math.lerp(a, d, 1f / 3), math.lerp(a, d, 2f / 3), d));
            links.RemoveAt(Well + 1);
        }

        // Nur das Wegenetz für die Laufstrecken und den Hofbonus verkürzen.
        // Die gespeicherten Hofziele behalten die 44 Abschnittsnummern des Editors.
        internal static void UseForRouting(VisitorPlan plan, Bezier4x3[] curves)
        {
            if (curves.Length == 43 && plan.Links.Count == 44) JoinWell(plan.Links);
            Network.UseForRouting(plan.Links, curves);
        }

        // Beim Hinzufügen eigener Bänke kann der Editor die Netzknoten neu nummerieren.
        // Nur eine eindeutige Umnummerierung zulassen. Kurven, Höhen und Anschlüsse
        // werden anschließend mit denselben Regeln wie bei der Originaldatei geprüft.
        internal static bool TryAlign(ObjectSubNetInfo[] saved, List<(int2 Ends, Bezier4x3 Curve)> plan,
            out Bezier4x3[] curves, out string reason)
        {
            if (saved?.Length == 43 && plan.Count == 44)
            {
                plan = new List<(int2, Bezier4x3)>(plan);
                JoinWell(plan);
            }
            if (Network.TryAlign(saved, plan, out curves, out reason)) return true;
            if (saved == null || saved.Length != plan.Count || saved.Length == 0) return false;
            var numbers = new Dictionary<int, int>();
            bool Match(int from, int to)
            {
                if (numbers.TryGetValue(from, out int seen)) return seen == to;
                if (from < 0 || numbers.ContainsValue(to)) return false;
                numbers.Add(from, to);
                return true;
            }
            var ordered = new ObjectSubNetInfo[plan.Count];
            foreach (var item in saved)
            {
                if (item == null) return false;
                var curve = item.m_BezierCurve;
                int index = plan.FindIndex(link => Network.Near(link.Curve.d, curve.d) &&
                    (link.Ends.x == 0 || Network.Near(link.Curve.a, curve.a)));
                if (index < 0 || ordered[index] != null) return false;
                var ends = plan[index].Ends;
                if (!Match(item.m_NodeIndex.x, ends.x) || !Match(item.m_NodeIndex.y, ends.y)) return false;
                ordered[index] = new ObjectSubNetInfo
                {
                    m_BezierCurve = curve, m_NodeIndex = ends,
                    m_NetPrefab = item.m_NetPrefab, m_ParentMesh = item.m_ParentMesh
                };
            }
            return Network.TryAlign(ordered, plan, out curves, out reason);
        }
    }
}
