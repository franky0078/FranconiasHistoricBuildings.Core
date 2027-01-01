using System.Collections.Generic;
using Game.Prefabs;
using Unity.Mathematics;
using Key = Colossal.Hash128;

namespace FranconiasHistoricBuildings
{
    internal static class NativeStops
    {
        internal static bool Read(BuildingPrefab building, string id, out List<float3> saved)
        {
            saved = new List<float3>();
            if (!building.TryGet<ObjectSubObjects>(out var objects) || objects.m_SubObjects == null) return false;
            var expected = Key.Parse(id);
            foreach (var item in objects.m_SubObjects)
            {
                if (!(item?.m_Object is MarkerObjectPrefab marker) || marker == null ||
                    marker.asset == null || !expected.Equals(marker.asset.id.guid)) continue;
                if (item.m_ParentMesh != 0 || item.m_GroupIndex != 0 || item.m_Probability != 100 ||
                    !marker.TryGet<SpawnLocation>(out var spawn) || !spawn.active ||
                    spawn.m_ConnectionType != RouteConnectionType.Pedestrian || !spawn.m_HangaroundOnLane ||
                    spawn.m_RequireAuthorization || spawn.m_RoadTypes != 0) return false;
                saved.Add(item.m_Position);
            }
            return true;
        }

        // Der Editor darf die Reihenfolge der Unterobjekte beim Speichern ändern.
        internal static bool Matches(List<float3> saved, List<(float3 Point, float3 Face)> plan)
        {
            if (saved.Count != plan.Count) return false;
            var used = new bool[saved.Count];
            foreach (var goal in plan)
            {
                bool found = false;
                for (int i = 0; i < saved.Count; ++i)
                {
                    if (used[i] || !(math.distancesq(saved[i], goal.Point) <= .04f * .04f)) continue;
                    used[i] = found = true;
                    break;
                }
                if (!found) return false;
            }
            return true;
        }
    }
}
