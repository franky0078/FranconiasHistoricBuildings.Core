using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Ehrenburg
{
    // Beim Speichern kann CS2 die vier unverzweigten Bogenpaare am Denkmal
    // verbinden und die Knoten des gesamten Gebäudes neu nummerieren.
    internal static class SavedPaths
    {
        private static int NextArc(int i) => i == 16 ? 9 : i + 1;

        private static bool Joined(Bezier4x3 first, Bezier4x3 second, Bezier4x3 actual)
        {
            // Der Editor ersetzt zwei 45°-Bögen durch eine einzige kubische
            // Kurve. Die gemessene maximale Abweichung beträgt 7,65 cm.
            for (int j = 1; j < 32; ++j)
            {
                float t = j / 32f;
                var point = t <= .5f ? MathUtils.Position(first, 2 * t)
                                     : MathUtils.Position(second, 2 * t - 1);
                var p = MathUtils.Position(actual, t);
                if (!(math.distancesq(point, p) <= .09f * .09f) || math.abs(point.y - p.y) > .04f) return false;
            }
            return true;
        }

        private static bool Start(float3 point, float3 expected, bool street)
        {
            if (street && math.abs(point.y - expected.y) <= .12f) expected.y = point.y;
            return Network.Near(point, expected);
        }

        internal static bool TryAlign(ObjectSubNetInfo[] saved, List<(int2 Ends, Bezier4x3 Curve)> plan,
            out Bezier4x3[] curves, out string reason)
        {
            if (Network.TryAlign(saved, plan, out curves, out reason)) return true;
            if (plan.Count != 75 || saved == null || saved.Length < 71 || saved.Length > 75 || saved[0] == null)
                return false;

            var nodes = new Dictionary<int, int>();
            bool Connect(int planned, int actual)
            {
                if (nodes.TryGetValue(planned, out int number)) return number == actual;
                if (actual < 0 || nodes.ContainsValue(actual)) return false;
                nodes.Add(planned, actual);
                return true;
            }

            var covered = new bool[plan.Count];
            var ordered = new SortedDictionary<int, Bezier4x3>();
            reason = "Abweichende Wege, Kurven oder Anschlüsse auf dem Schlossplatz.";
            foreach (var item in saved)
            {
                if (item == null || !ReferenceEquals(saved[0].m_NetPrefab, item.m_NetPrefab)) return false;
                var c = item.m_BezierCurve;
                int first = -1, last = -1;
                for (int i = 0; i < plan.Count; ++i)
                {
                    if (!Start(c.a, plan[i].Curve.a, i == 0)) continue;
                    int end = i;
                    if (!Network.Near(c.d, plan[i].Curve.d))
                    {
                        if (i < 10 || i > 16 || (i & 1) != 0) continue;
                        end = NextArc(i);
                        if (!Network.Near(c.d, plan[end].Curve.d)) continue;
                    }
                    if (first >= 0) return false;
                    first = i;
                    last = end;
                }
                if (first < 0 || covered[first] || covered[last] ||
                    !item.m_ParentMesh.Equals(new int2(first == 0 ? -1 : 0, 0)) ||
                    !Connect(plan[first].Ends.x, item.m_NodeIndex.x) ||
                    !Connect(plan[last].Ends.y, item.m_NodeIndex.y)) return false;
                var expected = plan[first].Curve;
                if (first == last)
                {
                    if (first == 0)
                    {
                        float delta = c.a.y - expected.a.y;
                        expected.b.y += delta * (2f/3f);
                        expected.c.y += delta / 3f;
                    }
                    if (!Network.Near(c.b, expected.b) || !Network.Near(c.c, expected.c)) return false;
                }
                else if (!Joined(expected, plan[last].Curve, c)) return false;
                covered[first] = covered[last] = true;
                ordered.Add(first, c);
            }
            foreach (bool found in covered) if (!found) return false;
            curves = new Bezier4x3[ordered.Count];
            ordered.Values.CopyTo(curves, 0);
            reason = null;
            return true;
        }

        // Der Hofeditor behält alle 75 Abschnitte für die Hofziele. Laufstrecken
        // und Hofbonus zählen genau die physisch vorhandenen Kanten.
        internal static void UseForRouting(VisitorPlan plan, Bezier4x3[] curves)
        {
            if (curves.Length == plan.Links.Count)
            {
                Network.UseForRouting(plan.Links, curves);
                return;
            }
            var links = plan.Links;
            links.Clear();
            for (int i = 0; i < curves.Length; ++i)
            {
                var c = curves[i];
                int a = i == 0 ? 0 : plan.Nodes.FindIndex(p => Network.Near(p, c.a));
                int b = plan.Nodes.FindIndex(p => Network.Near(p, c.d));
                links.Add((new int2(a, b), c));
            }
        }
    }
}
