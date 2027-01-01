using System.IO;
using System;
using System.Collections.Generic;
using System.Globalization;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal static class StopLayout
    {
        internal const string Header = "CallenbergHof/1|";
        internal const int DefaultWeight = BenchWeights.Default;
        // Die Formatgrenze bestehender Hofpläne ist unabhängig von der Besucherkapazität.
        internal const int Limit = 120;

        // Durchgang, Treppe, oberer Absatz und die beiden Bögen vor der Museumstür bleiben frei.
        internal static int2 Range(int i)
        {
            if (i == 4) return new int2(135, 790);
            if ((i >= 7 && i <= 15) || (i >= 18 && i <= 22)) return new int2(30, 970);
            return default;
        }

        internal static bool Allowed(int i) => Range(i).y > 0;

        internal static string Defaults(VisitorPlan plan)
        {
            var entries = new List<string>();
            foreach (var stop in plan.Stops)
            {
                float best = float.MaxValue;
                int index = -1, pos = 0;
                for (int i = 0; i < plan.Links.Count; i++)
                {
                    if (plan.Range(i).y == 0) continue;
                    float gap = MathUtils.Distance(plan.Links[i].Curve, stop.Point, out float fraction);
                    if (gap >= best) continue;
                    best = gap;
                    index = i;
                    pos = (int)math.round(fraction * 1000f);
                }
                if (best > .05f) throw new InvalidDataException("Wegziel außerhalb des Hofplans.");
                entries.Add(FormattableString.Invariant($"{index}:{pos}"));
            }
            return string.Join(",", entries);
        }

        // Der gespeicherte Wert ist ein Anteil der Kurve. Höhe und Ausrichtung folgen dem Modell.
        internal static bool Decode(VisitorPlan plan, string raw, out List<(float3 Point, float3 Face)> places)
            => DecodeWeighted(plan, raw, out places, out _);

        private static bool Weight(string text, out int weight) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out weight) && weight <= 100;

        // Alte Pläne ohne Gewichtsangaben behalten ihre bisherige Zielwahl. Der letzte Wert gehört zum Museum.
        internal static bool DecodeWeighted(VisitorPlan plan, string raw,
            out List<(float3 Point, float3 Face)> places, out int[] weights)
        {
            places = new List<(float3, float3)>();
            weights = null;
            if (string.IsNullOrEmpty(raw) || !BenchWeights.TryRead(raw, out _)) return false;
            int suffix = raw.IndexOf('~');
            if (suffix >= 0) raw = raw.Substring(0, suffix);
            if (raw.Length > Limit * 11 + 4) return false;
            foreach (char ch in raw)
                if ((ch < '0' || ch > '9') && ch != ':' && ch != ',' && ch != '|') return false;
            var parts = raw.Split('|');
            int museum = DefaultWeight;
            if (parts.Length > 2 || (parts.Length == 2 && !Weight(parts[1], out museum))) return false;
            var rows = parts[0].Split(',');
            if (rows.Length > Limit) return false;
            var result = new int[rows.Length + 1];
            result[rows.Length] = museum;
            bool enabled = museum > 0;
            foreach (var entry in rows)
            {
                var cells = entry.Split(':');
                int weight = DefaultWeight;
                if ((cells.Length != 2 && cells.Length != 3) ||
                    (cells.Length == 3 && !Weight(cells[2], out weight)) ||
                    !int.TryParse(cells[0], NumberStyles.None, CultureInfo.InvariantCulture, out int i) ||
                    !int.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                    plan.Range(i).y == 0 || value < plan.Range(i).x || value > plan.Range(i).y) return false;
                var c = plan.Links[i].Curve;
                float t = .001f * value;
                var point = MathUtils.Position(c, t);
                foreach (var other in places)
                    if (math.distancesq(other.Point, point) < 1.5f * 1.5f) return false;
                var face = plan.Facing(point, i == 4);
                foreach (var original in plan.Stops)
                    if (math.distancesq(original.Point, point) < .0004f)
                    {
                        point = original.Point;
                        face = original.Face;
                        break;
                    }
                result[places.Count] = weight;
                enabled |= weight > 0;
                places.Add((point, face));
            }
            if (!enabled) return false;
            weights = result;
            return true;
        }
    }
}
