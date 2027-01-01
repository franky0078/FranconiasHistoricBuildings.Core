using System;
using System.Collections.Generic;
using System.IO;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings
{
    internal static class CourtChanges
    {
        // Nur Marker der zum Profil gehörenden Vorlage austauschen. Fremde Objekte und Eingänge bleiben bestehen.
        internal static ObjectSubObjectInfo[] Replace(ObjectSubObjectInfo[] before, ObjectPrefab marker,
            List<(float3 Point, float3 Face)> goals)
        {
            int index = 0;
            var result = new List<ObjectSubObjectInfo>(before.Length);
            ObjectSubObjectInfo Create()
            {
                var target = goals[index++];
                foreach (var existing in before)
                    if (existing != null && ReferenceEquals(existing.m_Object, marker) &&
                        math.distancesq(existing.m_Position, target.Point) <= .04f * .04f) return existing;
                return new ObjectSubObjectInfo
                {
                    m_Object = marker, m_Position = target.Point, m_ParentMesh = 0, m_GroupIndex = 0, m_Probability = 100,
                    m_Rotation = quaternion.LookRotationSafe(target.Face, new float3(0, 1, 0))
                };
            }
            foreach (var item in before)
            {
                if (item == null || !ReferenceEquals(item.m_Object, marker)) result.Add(item);
                else if (index < goals.Count) result.Add(Create());
            }
            while (index < goals.Count) result.Add(Create());
            return result.ToArray();
        }

        internal static void Commit(ObjectSubObjects objects, ObjectSubObjectInfo[] next, Action notify, Action save)
        {
            var before = objects.m_SubObjects;
            try
            {
                objects.m_SubObjects = next;
                notify();
                save();
            }
            catch
            {
                objects.m_SubObjects = before;
                notify();
                throw;
            }
        }

        internal static string Apply(BuildingPrefab asset, CourtPlan plan, CourtLayout current,
            CourtLayout next, string root, Action notify)
        {
            if (!plan.ReadAsset(asset, out var saved) || !NativeStops.Matches(saved, current.Goals)) return "stale";
            if (NativeStops.Matches(saved, next.Goals))
            {
                plan.Save(root, next.Raw);
                return "saved";
            }
            if (asset.isReadOnly) return "locked";
            if (!asset.TryGet<ObjectSubObjects>(out var group) || group.m_SubObjects == null) return "stale";
            var id = Colossal.Hash128.Parse(plan.MarkerId);
            var first = Array.Find(group.m_SubObjects, item => item?.m_Object is MarkerObjectPrefab marker &&
                marker != null && marker.asset != null && marker.asset.id.guid.Equals(id));
            if (first == null || Array.FindAll(group.m_SubObjects, item =>
                ReferenceEquals(item?.m_Object, first.m_Object)).Length != saved.Count) return "stale";
            var changed = Replace(group.m_SubObjects, first.m_Object, next.Goals);
            Commit(group, changed, notify, () =>
            {
                if (!plan.ReadAsset(asset, out var after) || !NativeStops.Matches(after, next.Goals))
                    throw new InvalidDataException("Geänderte Zielmarker stimmen nicht mit dem Hofplan überein.");
                plan.Save(root, next.Raw);
            });
            return "applied";
        }
    }
}
