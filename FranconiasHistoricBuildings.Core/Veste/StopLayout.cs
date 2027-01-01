using System.IO;
using System;
using System.Collections.Generic;
using System.Globalization;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Veste
{
    internal static class StopLayout
    {
        internal const string Header = "VesteHof133/1|";
        internal const int DefaultWeight = BenchWeights.Default;
        internal const int Limit = 240;

        // Nur flache Besucherwege, keine Brücke, Torbögen, Treppen oder Schankengasse.
        internal static bool Allowed(int i) => (i >= 8 && i <= 17) || (i >= 24 && i <= 49)
            || (i >= 56 && i <= 62) || i == 67 || (i >= 78 && i <= 82);

        internal static string Defaults(VisitorPlan plan)
        {
            var entries = new List<string>();
            foreach (var stop in plan.Stops)
            {
                float best = float.MaxValue;
                int index = -1, pos = 0;
                for (int i = 0; i < plan.Links.Count; i++)
                {
                    if (!Allowed(i)) continue;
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
                    !Allowed(i) || value < 30 || value > 970) return false;
                var c = plan.Links[i].Curve;
                float t = .001f * value;
                var point = MathUtils.Position(c, t);
                foreach (var other in places)
                    if (math.distancesq(other.Point, point) < 1.5f * 1.5f) return false;
                var target = i >= 78 ? new float3(78.4f, point.y, 26.6f)
                    : i >= 56 && i <= 62 ? new float3(91f, point.y, -24f)
                    : i >= 24 && i <= 47 ? new float3(-36f, point.y, -5f) : new float3(33f, point.y, -7f);
                target.x *= plan.Side;
                var face = math.normalizesafe(target - point, new float3(0, 0, 1));
                if (i >= 56 && i <= 62) face = -face;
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
