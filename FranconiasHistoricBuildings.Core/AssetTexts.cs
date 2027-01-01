using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace FranconiasHistoricBuildings
{
    internal static class AssetTexts
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Locales = Load();

        private static Dictionary<string, Dictionary<string, string>> Load()
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            using var stream = typeof(AssetTexts).Assembly.GetManifestResourceStream("FranconiasHistoricBuildings.AssetTexts.tsv");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            reader.ReadLine(); // Locale, unveränderlicher Prefab-Name, Anzeigename und Beschreibung
            while (reader.ReadLine() is string line)
            {
                if (line.Length == 0) continue;
                var cells = line.Split('\t');
                if (cells.Length != 4 || Array.Exists(cells, string.IsNullOrWhiteSpace))
                    throw new InvalidDataException("AssetTexts.tsv");
                if (!result.TryGetValue(cells[0], out var entries))
                    result.Add(cells[0], entries = new Dictionary<string, string>());
                entries.Add("Assets.NAME[" + cells[1] + "]", cells[2]);
                entries.Add("Assets.DESCRIPTION[" + cells[1] + "]", cells[3]);
            }
            return result;
        }

        internal static IReadOnlyDictionary<string, string> For(string locale) =>
            Locales.TryGetValue(locale, out var texts) ? texts : Locales["en-US"];

        internal static string Name(string locale, string prefab) => For(locale)["Assets.NAME[" + prefab + "]"];
    }
}
