using System.Text;
using System.Collections.Generic;
using Game.Common;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using B = Game.Buildings;
using C = Game.Citizens;
using N = Game.Net;
using O = Game.Objects;
using R = Game.Creatures;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal readonly struct VisitorTotal
    {
        public readonly int Registered, Extra;
        public int Total => Registered + Extra;

        public VisitorTotal(int registered, int extra)
        {
            Registered = registered;
            Extra = extra;
        }
    }

    internal sealed class GardenStats
    {
        private readonly HashSet<Entity> lanes = new HashSet<Entity>();
        private readonly HashSet<Entity> markers = new HashSet<Entity>();
        private readonly HashSet<Entity> resting = new HashSet<Entity>();
        private O.Transform root;
        private bool placed, hasList;
        private int listed;

        // Nur Callenberg hat einen erhöhten Garten. Die Ehrenburg liegt auf Platzniveau.
        private readonly System.Func<float, bool> countsAtHeight;

        private GardenStats(System.Func<float, bool> filter) => countsAtHeight = filter;

        public static GardenStats Read(EntityManager em, Entity building, System.Func<float, bool> filter)
        {
            var s = new GardenStats(filter);
            s.placed = em.HasComponent<O.Transform>(building);
            if (s.placed) s.root = em.GetComponentData<O.Transform>(building);
            s.hasList = em.HasBuffer<B.LocationVisitor>(building);
            if (s.hasList) s.listed = em.GetBuffer<B.LocationVisitor>(building, true).Length;
            if (!s.placed || !s.hasList) return s;
            if (em.HasBuffer<N.SubNet>(building))
                foreach (var item in em.GetBuffer<N.SubNet>(building, true))
                {
                    var part = item.m_SubNet;
                    if (!em.Exists(part) || em.HasComponent<Deleted>(part)) continue;
                    if (!em.HasBuffer<N.SubLane>(part)) continue;
                    foreach (var sub in em.GetBuffer<N.SubLane>(part, true))
                    {
                        if (!em.HasComponent<N.PedestrianLane>(sub.m_SubLane) || em.HasComponent<Deleted>(sub.m_SubLane)) continue;
                        s.lanes.Add(sub.m_SubLane);
                    }
                }
            if (!em.HasBuffer<B.SpawnLocationElement>(building)) return s;
            foreach (var spawn in em.GetBuffer<B.SpawnLocationElement>(building, true))
            {
                if (spawn.m_Type != B.SpawnLocationType.SpawnLocation) continue;
                var marker = spawn.m_SpawnLocation;
                if (!em.Exists(marker) || em.HasComponent<Deleted>(marker) || !em.HasComponent<O.SpawnLocation>(marker) ||
                    !em.HasComponent<PrefabRef>(marker)) continue;
                var key = em.GetComponentData<PrefabRef>(marker).m_Prefab;
                if (!em.HasComponent<SpawnLocationData>(key)) continue;
                var data = em.GetComponentData<SpawnLocationData>(key);
                if (data.m_ConnectionType == RouteConnectionType.Pedestrian) s.markers.Add(marker);
            }
            return s;
        }

        private static string Activities(uint mask)
        {
            if (mask == 0) return "";
            var names = new List<string>();
            for (int i = 1; mask != 0; i++, mask >>= 1)
                if ((mask & 1u) != 0) names.Add(((ActivityType)i).ToString());
            return " · " + string.Join(", ", names);
        }

        // Der Weganschluss kann unter dem dargestellten Objekt liegen.
        private string LaneHeight(EntityManager em, Entity lane, float t)
        {
            if (!lanes.Contains(lane) || !em.HasComponent<N.Curve>(lane) || !math.isfinite(t)) return "";
            var curve = em.GetComponentData<N.Curve>(lane).m_Bezier;
            return $" · Weghöhe {Local(Colossal.Mathematics.MathUtils.Position(curve, t)).y:F2} m";
        }

        internal string Connections(EntityManager em, VisitorPlan plan, PrefabSystem prefabs, Entity building)
        {
            var ends = new Dictionary<Entity, int>();
            var walkers = PathReport(em, building, ends, out int onPath, out int approaching);
            var details = new StringBuilder();
            int museum = 0, activity = 0, other = 0, stops = 0;
            int toMuseum = 0, toActivity = 0, toOther = 0;
            foreach (var marker in markers)
            {
                if (em.HasComponent<Game.Tools.Temp>(marker)) continue;
                var spawn = em.GetComponentData<O.SpawnLocation>(marker);
                if (!lanes.Contains(spawn.m_ConnectedLane1) && !lanes.Contains(spawn.m_ConnectedLane2)) continue;
                var key = em.GetComponentData<PrefabRef>(marker).m_Prefab;
                var info = em.GetComponentData<SpawnLocationData>(key);
                ends.TryGetValue(marker, out int count);
                if (info.m_HangaroundOnLane)
                {
                    stops++;
                    onPath += count;
                    continue;
                }
                bool positioned = em.HasComponent<O.Transform>(marker);
                var p = positioned ? Local(em.GetComponentData<O.Transform>(marker).m_Position) : default;
                string kind;
                if (em.HasComponent<O.ActivityLocation>(marker) || info.m_ActivityMask.m_Mask != 0)
                {
                    kind = "Aktivitätsobjekt";
                    activity++;
                    toActivity += count;
                }
                else if (positioned && plan != null && !info.m_RequireAuthorization && math.distancesq(p, plan.Door) < .36f)
                {
                    kind = "Museumstür";
                    museum++;
                    toMuseum += count;
                }
                else
                {
                    kind = info.m_RequireAuthorization ? "Beschränkter Zugang" : "Sonstiger Marker";
                    other++;
                    toOther += count;
                }
                details.AppendLine().Append("  ").Append(kind).Append(" · ").Append(prefabs.GetPrefabName(key));
                if (em.HasComponent<Owner>(marker))
                {
                    var owner = em.GetComponentData<Owner>(marker).m_Owner;
                    if (owner != building && em.HasComponent<PrefabRef>(owner))
                        details.Append(" an ").Append(prefabs.GetPrefabName(em.GetComponentData<PrefabRef>(owner).m_Prefab));
                }
                details.Append(Activities(info.m_ActivityMask.m_Mask));
                details.Append(positioned ? $" · lokal (X {p.x:F2} / Y {p.y:F2} / Z {p.z:F2})" : " · Position fehlt");
                details.Append(LaneHeight(em, spawn.m_ConnectedLane1, spawn.m_CurvePosition1));
                details.Append(LaneHeight(em, spawn.m_ConnectedLane2, spawn.m_CurvePosition2));
                details.Append(" · Ziel von ").Append(count);
            }
            int unknown = approaching - onPath - toMuseum - toActivity - toOther;
            return new StringBuilder($"Museumstür {museum} · Aktivitätsobjekte {activity} · sonstige Marker {other} · angeschlossene Wegziele {stops}")
                .Append(details).AppendLine().AppendLine(walkers)
                .Append($"Unterwegs zum Schloss {approaching} · Wegziel {onPath} · Museum {toMuseum} · Aktivität {toActivity} · sonstige Marker {toOther} · offen {unknown}")
                .ToString();
        }

        // CS2 ersetzt das Wegziel bei der Wegplanung durch eine Spur mit Aufenthaltskennzeichen.
        private string PathReport(EntityManager em, Entity building, Dictionary<Entity, int> ends, out int onPath, out int approaching)
        {
            var people = new HashSet<Entity>();
            int lingering = 0;
            onPath = approaching = 0;
            foreach (var lane in lanes)
            {
                if (!em.HasBuffer<N.LaneObject>(lane)) continue;
                foreach (var item in em.GetBuffer<N.LaneObject>(lane, true))
                {
                    var body = item.m_LaneObject;
                    if (!em.HasComponent<R.Resident>(body) || em.HasComponent<Deleted>(body) ||
                        em.HasComponent<Game.Tools.Temp>(body) || !em.HasComponent<R.HumanCurrentLane>(body) ||
                        em.GetComponentData<R.HumanCurrentLane>(body).m_Lane != lane) continue;
                    var person = em.GetComponentData<R.Resident>(body);
                    if (person.m_Citizen == Entity.Null || (person.m_Flags & (R.ResidentFlags.InVehicle | R.ResidentFlags.DummyTraffic)) != 0 ||
                        !people.Add(person.m_Citizen)) continue;
                    if ((person.m_Flags & R.ResidentFlags.Hangaround) != 0) lingering++;
                    if ((person.m_Flags & (R.ResidentFlags.Hangaround | R.ResidentFlags.Arrived)) != 0 ||
                        !em.HasComponent<Target>(body) || em.GetComponentData<Target>(body).m_Target != building) continue;
                    approaching++;
                    if (!em.HasBuffer<Game.Pathfind.PathElement>(body)) continue;
                    var path = em.GetBuffer<Game.Pathfind.PathElement>(body, true);
                    if (path.Length == 0) continue;
                    var last = path[path.Length - 1];
                    if (lanes.Contains(last.m_Target) && (last.m_Flags & Game.Pathfind.PathElementFlags.Hangaround) != 0)
                        onPath++;
                    else if (markers.Contains(last.m_Target))
                    {
                        ends.TryGetValue(last.m_Target, out int count);
                        ends[last.m_Target] = count + 1;
                    }
                }
            }
            return $"Personen auf erfassten Fußwegen inkl. Zugang {people.Count} · davon verweilend {lingering}";
        }

        private float3 Local(float3 world) =>
            math.rotate(math.inverse(root.m_Rotation), world - root.m_Position);

        // Auch Personen erfassen, deren Freizeitauftrag beim Erreichen des Ziels schon endete.
        public void ReadLocalWalkers(EntityManager em)
        {
            foreach (var lane in lanes)
                if (em.HasBuffer<N.LaneObject>(lane))
                    foreach (var item in em.GetBuffer<N.LaneObject>(lane, true))
                        Walker(em, item.m_LaneObject);
        }

        // Der Reisezweck kann bereits vor dem Ende eines Gartenbesuchs verschwinden.
        internal VisitorTotal CountVisitors(EntityManager em, Entity building)
        {
            if (!hasList || resting.Count == 0) return new VisitorTotal(listed, 0);
            var seen = new HashSet<Entity>();
            foreach (var guest in em.GetBuffer<B.LocationVisitor>(building, true)) seen.Add(guest.m_Visitor);
            int additional = 0;
            foreach (var body in resting)
            {
                var person = em.GetComponentData<R.Resident>(body).m_Citizen;
                if (person == Entity.Null || !em.Exists(person) || em.HasComponent<Deleted>(person) ||
                    !em.HasComponent<C.Citizen>(person) || !em.HasComponent<C.CurrentBuilding>(person) ||
                    em.GetComponentData<C.CurrentBuilding>(person).m_CurrentBuilding != building ||
                    (em.GetComponentData<C.Citizen>(person).m_State & C.CitizenFlags.Tourist) == 0) continue;
                if (em.HasComponent<Target>(body))
                {
                    var target = em.GetComponentData<Target>(body).m_Target;
                    if (target != Entity.Null && target != building) continue;
                }
                if (seen.Add(person)) additional++;
            }
            return new VisitorTotal(listed, additional);
        }

        private void Walker(EntityManager em, Entity body)
        {
            if (!placed || body == Entity.Null || !em.Exists(body) || em.HasComponent<Deleted>(body) ||
                !em.HasComponent<R.Resident>(body) || !em.HasComponent<R.HumanCurrentLane>(body) ||
                !em.HasComponent<O.Transform>(body)) return;
            var resident = em.GetComponentData<R.Resident>(body);
            if (resident.m_Citizen == Entity.Null || (resident.m_Flags & R.ResidentFlags.InVehicle) != 0 ||
                (resident.m_Flags & R.ResidentFlags.Hangaround) == 0) return;
            var lane = em.GetComponentData<R.HumanCurrentLane>(body).m_Lane;
            if (!lanes.Contains(lane) && !markers.Contains(lane)) return;
            if (countsAtHeight(Local(em.GetComponentData<O.Transform>(body).m_Position).y)) resting.Add(body);
        }
    }
}
