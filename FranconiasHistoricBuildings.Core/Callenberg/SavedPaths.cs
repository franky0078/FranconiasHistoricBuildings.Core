using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Callenberg
{
    // Die beiden geraden, unverzweigten Achsen im Callenberger Profil können je ein Weg sein.
    // Die Anzahl wählt nur die zu prüfende Variante. Alle Kanten müssen eindeutig passen.
    internal static class SavedPaths
    {
        private const int EntranceEnd = 3, Garden = 20;

        private static bool JoinedEntrance(int count) => count == 19 || count == 20;
        private static bool JoinedGarden(int count) => count == 19 || count == 22;

        internal static bool TryAlign(ObjectSubNetInfo[] saved, List<(int2 Ends, Bezier4x3 Curve)> plan,
            out Bezier4x3[] curves, out string reason)
        {
            if (saved == null || plan.Count != 23 || (!JoinedEntrance(saved.Length) && !JoinedGarden(saved.Length)))
                return Network.TryAlign(saved, plan, out curves, out reason);

            curves = null;
            if (saved[0] == null)
            {
                reason = "Erster Fußweg fehlt.";
                return false;
            }
            var ordered = new Bezier4x3[saved.Length];
            var nodes = new Dictionary<int, int>();
            bool Connect(int logical, int physical)
            {
                if (nodes.TryGetValue(logical, out int id)) return id == physical;
                if (physical < 0 || nodes.ContainsValue(physical)) return false;
                nodes.Add(logical, physical);
                return true;
            }

            var used = new bool[saved.Length];
            for (int i = 0, index = 0; i < plan.Count; ++i, ++index)
            {
                int last = i == 0 && JoinedEntrance(saved.Length) ? EntranceEnd :
                    i == Garden && JoinedGarden(saved.Length) ? Garden + 1 : i;
                var start = plan[i].Curve.a;
                var end = plan[last].Curve.d;
                int found = -1;
                for (int j = 0; j < saved.Length; ++j)
                {
                    if (saved[j] == null || used[j]) continue;
                    var c = saved[j].m_BezierCurve;
                    if (!Network.Near(c.d, end) || !SameStart(c.a, start, i == 0)) continue;
                    if (found >= 0)
                    {
                        reason = $"Weg {i} ist nicht eindeutig.";
                        return false;
                    }
                    found = j;
                }
                if (found < 0)
                {
                    reason = $"Weg {i} bis {last} fehlt oder hat andere Endpunkte ({saved.Length} statt {plan.Count} Wege).";
                    return false;
                }
                var item = saved[found];
                if (!ReferenceEquals(item.m_NetPrefab, saved[0].m_NetPrefab) ||
                    !item.m_ParentMesh.Equals(new int2(i == 0 ? -1 : 0, 0)) ||
                    !Connect(plan[i].Ends.x, item.m_NodeIndex.x) || !Connect(plan[last].Ends.y, item.m_NodeIndex.y))
                {
                    reason = $"Weg {i} hat einen anderen Typ, Anschluss oder Elternknoten.";
                    return false;
                }
                var actual = item.m_BezierCurve;
                bool valid = i == last ? SameCurve(actual, plan[i].Curve) : Straight(actual, start, end);
                if (!valid)
                {
                    reason = $"Verlauf oder Höhe von Weg {i} bis {last} weicht ab.";
                    return false;
                }
                used[found] = true;
                ordered[index] = actual;
                i = last;
            }
            reason = null;
            curves = ordered;
            return true;
        }

        private static bool SameStart(float3 actual, float3 expected, bool street)
        {
            if (street && math.abs(actual.y - expected.y) <= .12f) expected.y = actual.y;
            return Network.Near(actual, expected);
        }

        // CS2 kann die Höhen der Kontrollpunkte zwischen den Enden neu interpolieren.
        private static bool SameCurve(Bezier4x3 actual, Bezier4x3 expected)
        {
            if (Network.Near(actual.b, expected.b) && Network.Near(actual.c, expected.c)) return true;
            return math.distancesq(actual.b.xz, expected.b.xz) <= .04f * .04f &&
                math.distancesq(actual.c.xz, expected.c.xz) <= .04f * .04f &&
                math.abs(actual.b.y - expected.b.y) <= .065f && math.abs(actual.c.y - expected.c.y) <= .065f &&
                LinearHeight(actual);
        }

        private static bool LinearHeight(Bezier4x3 c) =>
            math.abs(c.b.y - math.lerp(c.a.y, c.d.y, 1f / 3)) <= .01f &&
            math.abs(c.c.y - math.lerp(c.a.y, c.d.y, 2f / 3)) <= .01f;

        // Im Grundriss müssen beide Kontrollpunkte auf der Achse liegen und vorwärts laufen.
        // Der durchgehende Zugang hat keine eigene Schwelle mehr am früheren Torknoten.
        private static bool Straight(Bezier4x3 c, float3 start, float3 end)
        {
            var axis = end.xz - start.xz;
            float Project(float2 p) => math.dot(p - start.xz, axis) / math.lengthsq(axis);
            float first = Project(c.b.xz), second = Project(c.c.xz);
            return Project(c.a.xz) < first && first < second && second < Project(c.d.xz) && LinearHeight(c) &&
                math.distancesq(c.b.xz, start.xz + first * axis) <= .04f * .04f &&
                math.distancesq(c.c.xz, start.xz + second * axis) <= .04f * .04f;
        }

        // Erst nach dem Dekodieren der Hofziele. Für die Entfernungen bleibt das Tor der Nullpunkt.
        internal static void UseForRouting(VisitorPlan plan, Bezier4x3[] curves)
        {
            var links = plan.Links;
            if (JoinedGarden(curves.Length))
            {
                links[Garden] = (new int2(links[Garden].Ends.x, links[Garden + 1].Ends.y), default);
                links.RemoveAt(Garden + 1);
            }
            if (!JoinedEntrance(curves.Length))
            {
                Network.UseForRouting(links, curves);
                return;
            }
            // Nur virtuell teilen. Der gesamte Straßenanschluss bleibt vom Hofbonus ausgenommen.
            plan.FirstInterior = EntranceEnd + 1;
            float from = 0;
            for (int i = 0; i <= EntranceEnd; ++i)
            {
                float to = 1;
                if (i < EntranceEnd) MathUtils.Distance(curves[0].xz, links[i].Curve.d.xz, out to);
                links[i] = (links[i].Ends, MathUtils.Cut(curves[0], new float2(from, to)));
                from = to;
            }
            for (int i = EntranceEnd + 1; i < links.Count; ++i)
                links[i] = (links[i].Ends, curves[i - EntranceEnd]);
        }
    }
}
