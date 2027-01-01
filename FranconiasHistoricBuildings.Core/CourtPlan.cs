using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Colossal.Mathematics;
using Colossal.PSI.Environment;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings
{
    internal sealed class CourtLayout
    {
        internal readonly string Raw;
        internal readonly List<(float3 Point, float3 Face)> Goals;
        internal readonly int[] Weights;
        internal readonly Dictionary<int3, int> Benches;

        internal CourtLayout(string raw, List<(float3 Point, float3 Face)> goals, int[] weights)
        {
            Raw = raw;
            Goals = goals;
            Weights = weights;
            if (!BenchWeights.TryRead(raw, out Benches)) throw new InvalidDataException("Hofziele.txt");
        }
    }

    internal sealed class CourtPlan
    {
        internal static string DataRoot => Path.Combine(EnvPath.kUserDataPath, "ModsData");
        internal readonly string Name, MarkerId, Standard;
        internal readonly int Side;
        internal readonly float3 Door;
        internal readonly List<(int2 Ends, Bezier4x3 Curve)> Links;
        internal readonly Func<int, int2> Range;
        internal readonly Func<string, CourtLayout> Decode;
        private readonly Network.Align align;
        private readonly string header, legacy;
        internal bool Fallback { get; private set; }

        internal CourtPlan(string name, string legacy, string markerId, string header, string standard,
            int side, float3 door, List<(int2 Ends, Bezier4x3 Curve)> links, Func<int, int2> range,
            Func<string, CourtLayout> decode, Network.Align align = null)
        {
            Name = name;
            this.legacy = legacy;
            MarkerId = markerId;
            this.header = header;
            Standard = standard;
            Side = side;
            Door = door;
            Links = links;
            Range = range;
            Decode = decode;
            this.align = align ?? Network.TryAlign;
        }

        internal string FileName(string root) =>
            Path.Combine(root, "FranconiasHistoricBuildings.Core", Name, "Hofziele.txt");

        internal bool ReadAsset(BuildingPrefab building, out List<float3> saved) =>
            ReadPathsAndStops(building, out _, out saved, out _) && saved.Count > 0;

        // Editor und Stadtspiel prüfen dasselbe Netz. Nur das Stadtspiel unterstützt alte Pläne ohne Marker.
        internal bool ReadPathsAndStops(BuildingPrefab building, out Bezier4x3[] curves,
            out List<float3> saved, out string reason)
        {
            curves = null;
            saved = null;
            reason = "Kein gültiger Fußweg mit MarkerNet.";
            if (building == null || !building.TryGet<ObjectSubNets>(out var nets) ||
                !Network.IsPedestrianPath(nets.m_SubNets)) return false;
            if (!align(nets.m_SubNets, Links, out curves, out reason)) return false;
            if (NativeStops.Read(building, MarkerId, out saved)) return true;
            reason = "Ungültige Hofzielmarker oder fehlende Unterobjekte.";
            return false;
        }

        internal CourtLayout Load(List<float3> saved, string root)
        {
            Fallback = false;
            CourtLayout Match(string raw)
            {
                var layout = Decode(raw);
                return layout != null && NativeStops.Matches(saved, layout.Goals) ? layout : null;
            }
            if (root == null) return Match(Standard);
            string file = FileName(root);
            bool own = File.Exists(file);
            // Alte Dateien nur lesen, solange es noch keinen eigenen Core-Plan gibt.
            foreach (string path in own ? new[] { file, file + ".bak" } :
                new[] { Path.Combine(root, legacy, "Hofziele.txt") })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    if (new FileInfo(path).Length <= 65536)
                    {
                        string text = File.ReadAllText(path, Encoding.UTF8).TrimEnd('\r', '\n');
                        if (text.StartsWith(header, StringComparison.Ordinal))
                        {
                            string raw = text.Substring(header.Length);
                            var selected = Match(raw == "standard" ? Standard : raw);
                            if (selected != null) return selected;
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Mod.Log.Warn(Name + " · Hofplan konnte nicht gelesen werden. " + ex.Message);
                }
                if (own) Fallback = true;
            }
            return Match(Standard);
        }

        internal void Save(string root, string raw)
        {
            if (Decode(raw) == null) throw new InvalidDataException("Hofziele.txt");
            string file = FileName(root);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string text = header + raw;
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (!string.Equals(File.ReadAllText(temp, Encoding.UTF8), text, StringComparison.Ordinal))
                    throw new IOException("Hofziele.txt konnte nicht geprüft werden.");
                if (File.Exists(file)) File.Replace(temp, file, file + (Fallback ? ".rejected" : ".bak"));
                else File.Move(temp, file);
                Fallback = false;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
