using System.Collections.Generic;
using Game.Common;
using Game.Rendering;
using Unity.Entities;
using Unity.Mathematics;
using B = Game.Buildings;

namespace FranconiasHistoricBuildings
{
    internal readonly struct NightTime
    {
        public readonly int Number, Minute;

        // Die Nacht bleibt über Mitternacht und den Jahreswechsel dieselbe.
        public NightTime(int year, int daysPerYear, float date, float time)
        {
            int days = math.max(1, daysPerYear);
            int day = (int)math.round(date * days - time);
            int minute = math.clamp((int)math.floor(time * 1440f), 0, 1439);
            Number = unchecked(year * days + day - (minute < 720 ? 1 : 0));
            Minute = (minute + 720) % 1440;
        }
    }

    // CS2 kann den Gebäudestatus zwischen beiden Renderphasen selbst aktualisieren.
    // Nur von uns gesetzte Werte zurücknehmen und die vierte Komponente unangetastet lassen.
    internal sealed class WindowOverrides
    {
        private readonly Dictionary<Entity, (float3 Original, float3 Written)> values = new();
        internal bool HasChanges => values.Count != 0;
        internal void Clear() => values.Clear();

        internal bool Apply(Entity entity, ref float4 state, float3 levels, bool restore)
        {
            bool ours = values.TryGetValue(entity, out var saved) && state.xyz.Equals(saved.Written);
            if (restore) return ours && WindowLight.Update(ref state, saved.Original);
            var original = ours ? saved.Original : state.xyz;
            if (levels.Equals(original)) values.Remove(entity);
            else values[entity] = (original, levels);
            return WindowLight.Update(ref state, levels);
        }
    }

    internal static class WindowLight
    {
        private static Unity.Mathematics.Random Sequence(uint key, int index, uint stream) =>
            new Unity.Mathematics.Random(math.max(1u, math.hash(new uint3(key, unchecked((uint)index), stream))));

        public static float3 Levels(LightingSystem.State sky, bool powered, bool inactive, B.CitizenPresence presence,
            PseudoRandomSeed seed, NightTime clock)
        {
            var native = BatchDataHelpers.GetBuildingState(seed, presence, 1f, inactive, powered);
            if (sky != LightingSystem.State.Night || !powered || inactive) return new float3(native.x, 0f, 0f);

            // Alle Darstellungen desselben Gebäudes verwenden dieselbe Auswahl für diese Nacht.
            var night = Sequence(seed.m_Seed, clock.Number, 1u);
            float layout = night.NextFloat();
            uint key = night.NextUInt();
            int slot = clock.Minute / 36;
            int shift = Sequence(key, slot, 2u).NextInt(5, 16);
            if (clock.Minute % 36 < shift) slot--;

            // In der Nacht ändert sich nur die Beleuchtungsschwelle des CS2-Fenstermaterials.
            float late = math.saturate((slot - 15) / 7f);
            float variation = Sequence(key, slot, 3u).NextInt(-2, 3) * .035f;
            float level = math.lerp(.32f, .15f, late) + variation + .1f * (native.y - .2f);
            return new float3(layout, math.clamp(level, .10f, .48f), native.z);
        }

        public static bool Update(ref float4 state, float3 levels)
        {
            if (state.xyz.Equals(levels)) return false;
            state.xyz = levels;
            return true;
        }
    }
}
