using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings
{
    internal static class Network
    {
        private const float BendTolerance = .09f;

        internal static bool Near(float3 a, float3 b) => math.distancesq(a, b) <= .04f * .04f;

        internal delegate bool Align(ObjectSubNetInfo[] saved, List<(int2 Ends, Bezier4x3 Curve)> plan,
            out Bezier4x3[] curves, out string reason);

        internal static int Side(ObjectSubNetInfo[] saved)
        {
            // Bei zusammengefassten Wegen können auch die Knoten neu nummeriert sein.
            // Bei mehreren Straßenanschlüssen bestimmt der mittlere Zugang
            // die Ausrichtung, auch wenn der Editor die Seitenwege voranstellt.
            ObjectSubNetInfo center = null;
            foreach (var item in saved)
                if (item != null && item.m_ParentMesh.Equals(new int2(-1, 0)) &&
                    (center == null || math.abs(item.m_BezierCurve.a.x) < math.abs(center.m_BezierCurve.a.x)))
                    center = item;
            return (center ?? saved[0]).m_BezierCurve.a.x < 0 ? -1 : 1;
        }

        internal static bool IsPedestrianPath(ObjectSubNetInfo[] saved) =>
            saved != null && saved.Length > 0 && saved[0]?.m_NetPrefab is PathwayPrefab route &&
            route.Has<MarkerNet>() && route.HasPedestrianLanes();

        // CS2 sortiert beim Speichern die Wege um. Die Nummern in Hofziele.txt folgen immer dem Profil.
        internal static bool TryAlign(ObjectSubNetInfo[] saved, List<(int2 Ends, Bezier4x3 Curve)> plan,
            out Bezier4x3[] curves, out string reason)
        {
            curves = null;
            if (saved == null || saved.Length == 0 || saved.Length != plan.Count)
            {
                reason = $"Weganzahl weicht ab (Asset {saved?.Length ?? 0}, Profil {plan.Count}).";
                return false;
            }
            var byEnds = new Dictionary<int2, ObjectSubNetInfo>(saved.Length);
            reason = "Fehlender, fremder oder doppelter Fußweg.";
            foreach (var item in saved)
            {
                if (item == null || !ReferenceEquals(item.m_NetPrefab, saved[0].m_NetPrefab) ||
                    byEnds.ContainsKey(item.m_NodeIndex)) return false;
                byEnds.Add(item.m_NodeIndex, item);
            }
            var ordered = new Bezier4x3[plan.Count];
            for (int i = 0; i < plan.Count; ++i)
            {
                if (!byEnds.TryGetValue(plan[i].Ends, out var item) ||
                    !item.m_ParentMesh.Equals(new int2(i == 0 ? -1 : 0, 0)))
                {
                    reason = $"Weg {i} fehlt oder ist falsch angeschlossen.";
                    return false;
                }
                ordered[i] = item.m_BezierCurve;
            }
            for (int i = 0; i < plan.Count; ++i)
            {
                var expected = plan[i].Curve;
                var actual = ordered[i];
                if (i == 0 && math.abs(expected.a.y - actual.a.y) <= .12f)
                {
                    float change = actual.a.y - expected.a.y;
                    expected.a.y += change;
                    expected.b.y += change * (2f/3f);
                    expected.c.y += change / 3f;
                }
                if (Near(actual.a, expected.a) && Near(actual.b, expected.b) &&
                    Near(actual.c, expected.c) && Near(actual.d, expected.d)) continue;
                if (!SameBend(plan, ordered, i))
                {
                    reason = $"Verlauf von Weg {i} weicht ab.";
                    return false;
                }
                ++i;
            }
            reason = null;
            curves = ordered;
            return true;
        }

        // Ein verschobener Teilungspunkt ist nur auf einem durchgehenden, unverzweigten Innenweg zulässig.
        private static bool SameBend(List<(int2 Ends, Bezier4x3 Curve)> plan, Bezier4x3[] saved, int i)
        {
            if (i < 3 || i + 1 >= plan.Count) return false;
            var (ends, first) = plan[i];
            var (next, second) = plan[i + 1];
            if (ends.y != next.x || !Near(first.a, saved[i].a) || !Near(second.d, saved[i + 1].d) ||
                !Near(saved[i].d, saved[i + 1].a) || Near(first.d, saved[i].d)) return false;
            for (int j = 0; j < plan.Count; ++j)
                if (j != i && j != i + 1 && math.any(plan[j].Ends == ends.y)) return false;

            var original = Sample(first, second);
            var edited = Sample(saved[i], saved[i + 1]);
            if (original == null || edited == null) return false;
            int last = original.Length - 1;
            if (math.abs(original[last].w - edited[last].w) > BendTolerance) return false;
            return Follows(original, edited) && Follows(edited, original);
        }

        private static float4[] Sample(Bezier4x3 first, Bezier4x3 second)
        {
            const int steps = 32;
            var points = new float4[2 * steps + 1];
            points[0] = new float4(first.a, 0);
            for (int i = 1; i < points.Length; ++i)
            {
                var point = i <= steps ? MathUtils.Position(first, (float)i / steps)
                    : MathUtils.Position(second, (float)(i - steps) / steps);
                var prev = points[i - 1];
                float length = math.distance(prev.xyz, point);
                if (!(length > 0) || !math.isfinite(length)) return null;
                points[i] = new float4(point, prev.w + length);
            }
            if (points[steps].w < .5f || points[2 * steps].w - points[steps].w < .5f) return null;
            return points;
        }

        // Gleiche relative Wegstrecke in beiden Richtungen vergleichen, unabhängig vom Kurvenparameter.
        private static bool Follows(float4[] a, float4[] b)
        {
            int last = a.Length - 1, j = 1;
            float ratio = b[last].w / a[last].w;
            for (int i = 1; i < last; ++i)
            {
                float distance = a[i].w * ratio;
                while (j < last && b[j].w < distance) ++j;
                float t = (distance - b[j - 1].w) / (b[j].w - b[j - 1].w);
                var point = math.lerp(b[j - 1].xyz, b[j].xyz, t);
                if (!(math.distancesq(a[i].xyz, point) <= BendTolerance * BendTolerance)) return false;
            }
            return true;
        }

        // Erst nach dem Lesen der Zielpositionen die geprüften Kurven für das Stadtspiel einsetzen.
        internal static void UseForRouting(List<(int2 Ends, Bezier4x3 Curve)> links, Bezier4x3[] curves)
        {
            for (int i = 0; i < links.Count; ++i) links[i] = (links[i].Ends, curves[i]);
        }
    }
}
