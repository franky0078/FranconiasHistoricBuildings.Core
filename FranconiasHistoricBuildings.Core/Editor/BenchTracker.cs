using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings
{
    internal sealed class BenchTracker
    {
        internal readonly struct Seat
        {
            internal readonly ObjectSubObjectInfo Item;
            internal readonly ObjectPrefab Kind;
            internal readonly float3 Point;
            internal readonly int3 Key;
            internal readonly int Id;

            internal Seat(ObjectSubObjectInfo item, int id)
            {
                Item = item;
                Kind = item.m_Object;
                Point = item.m_Position;
                Key = BenchWeights.Key(Point);
                Id = id;
            }
        }

        private readonly List<ObjectSubObjectInfo> scan = new();
        private readonly HashSet<int3> keys = new();
        internal readonly List<Seat> Seats = new();
        private int lastId;
        internal int Revision { get; private set; }

        private static bool IsBench(ObjectSubObjectInfo item) =>
            item.m_Probability > 0 && item.m_Object != null &&
            item.m_Object.TryGet<ActivityLocation>(out var activity) && activity != null && HasSeat(activity);

        private static bool HasSeat(ActivityLocation activity)
        {
            if (!activity.active || activity.m_RequireAuthorization || activity.m_Locations == null) return false;
            foreach (var slot in activity.m_Locations)
            {
                var types = slot?.m_Activity?.m_Activities;
                if (types != null && Array.IndexOf(types, ActivityType.BenchSitting) >= 0) return true;
            }
            return false;
        }

        internal bool Scan(BuildingPrefab asset)
        {
            if (!asset.TryGet<ObjectSubObjects>(out var group) || group?.m_SubObjects == null) return false;
            return Update(group.m_SubObjects, IsBench);
        }

        internal bool Update(ObjectSubObjectInfo[] items, Func<ObjectSubObjectInfo, bool> isBench)
        {
            scan.Clear();
            keys.Clear();
            bool changed = false;
            foreach (var item in items)
            {
                if (item == null || !isBench(item) || !math.all(math.isfinite(item.m_Position)) ||
                    math.any(math.abs(item.m_Position) > 10000f) || !keys.Add(BenchWeights.Key(item.m_Position))) continue;
                if (!changed && scan.Count < Seats.Count)
                {
                    var old = Seats[scan.Count];
                    changed = !ReferenceEquals(old.Item, item) || !ReferenceEquals(old.Kind, item.m_Object) ||
                        !old.Point.Equals(item.m_Position);
                }
                scan.Add(item);
            }
            if (!changed && scan.Count == Seats.Count) return false;

            // Die Objektreferenz folgt auch dann der Bank, wenn zwei Bänke ihre Plätze tauschen.
            var used = new bool[Seats.Count];
            var ids = new int[scan.Count];
            for (int pass = 0; pass < 2; ++pass)
                for (int i = 0; i < scan.Count; ++i)
                {
                    if (ids[i] != 0) continue;
                    var item = scan[i];
                    for (int j = 0; j < Seats.Count; ++j)
                    {
                        var old = Seats[j];
                        if (used[j] || !ReferenceEquals(old.Kind, item.m_Object)) continue;
                        if (pass == 0 ? !ReferenceEquals(old.Item, item) : !old.Key.Equals(BenchWeights.Key(item.m_Position))) continue;
                        ids[i] = old.Id;
                        used[j] = true;
                        break;
                    }
                }
            // Manche Editoraktionen ersetzen genau einen Eintrag statt ihn zu bewegen.
            if (scan.Count == Seats.Count)
            {
                int i = Array.IndexOf(ids, 0);
                if (i >= 0 && !used[i] && Array.LastIndexOf(ids, 0) == i && ReferenceEquals(Seats[i].Kind, scan[i].m_Object))
                    ids[i] = Seats[i].Id;
            }
            changed = Seats.Count != scan.Count;
            for (int i = 0; i < scan.Count; ++i)
            {
                var seat = new Seat(scan[i], ids[i] == 0 ? ++lastId : ids[i]);
                if (i < Seats.Count)
                {
                    changed |= Seats[i].Id != seat.Id || !Seats[i].Point.Equals(seat.Point);
                    Seats[i] = seat;
                }
                else Seats.Add(seat);
            }
            if (Seats.Count > scan.Count) Seats.RemoveRange(scan.Count, Seats.Count - scan.Count);
            if (!changed) return false;
            Revision++;
            return true;
        }

        internal bool ContainsAll(Dictionary<int3, int> weights)
        {
            if (weights != null)
                foreach (var key in weights.Keys) if (!keys.Contains(key)) return false;
            return true;
        }
    }
}
