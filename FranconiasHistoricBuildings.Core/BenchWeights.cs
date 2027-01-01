using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings
{
    internal static class BenchWeights
    {
        internal const int Default = 50;

        private static bool Weight(string text, out int weight) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out weight) && weight <= 100;

        // Eine feste Position im Asset bleibt auch beim Einfügen weiterer Bänke und Drehen des Gebäudes gleich.
        internal static int3 Key(float3 local) => (int3)math.round(local * 100f);

        private static bool Coordinate(string token, out int value)
        {
            value = 0;
            return token.Length <= 8 && int.TryParse(token, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out value) && value >= -1000000 && value <= 1000000
                && token == value.ToString(CultureInfo.InvariantCulture);
        }

        internal static bool TryRead(string raw, out Dictionary<int3, int> entries)
        {
            entries = null;
            if (string.IsNullOrEmpty(raw)) return true;
            if (raw.Length > 65000) return false;
            int index = raw.IndexOf('~');
            if (index < 0) return true;
            var parsed = new Dictionary<int3, int>();
            foreach (var row in raw.Substring(index + 1).Split(','))
            {
                var cells = row.Split(':');
                if (cells.Length != 4 || !Coordinate(cells[0], out int x) || !Coordinate(cells[1], out int y) ||
                    !Coordinate(cells[2], out int z) || !Weight(cells[3], out int weight) ||
                    cells[3] != weight.ToString(CultureInfo.InvariantCulture)) return false;
                var key = new int3(x, y, z);
                if (parsed.ContainsKey(key)) return false;
                parsed.Add(key, weight);
            }
            entries = parsed;
            return true;
        }

        internal static int Get(Dictionary<int3, int> weights, float3 local)
        {
            if (weights == null) return Default;
            if (weights.TryGetValue(Key(local), out int exact)) return exact;
            // Kleine Rundungsfehler der Rücktransformation an der Zentimetergrenze abfangen.
            float best = .025f * .025f;
            int result = Default;
            foreach (var item in weights)
            {
                float gap = math.distancesq(local, (float3)item.Key * .01f);
                if (gap >= best) continue;
                best = gap;
                result = item.Value;
            }
            return result;
        }
    }
}
