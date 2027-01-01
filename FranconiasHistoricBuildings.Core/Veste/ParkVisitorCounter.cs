using System.Collections.Generic;
using Colossal.Collections;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Creatures;
using Game.Net;
using Game.Objects;
using Game.Tools;
using Unity.Entities;

namespace FranconiasHistoricBuildings.Veste
{
    internal static class ParkVisitorCounter
    {
        private const double RefreshSeconds = 0.25;
        private static readonly HashSet<Entity> Visitors = new HashSet<Entity>();
        private static readonly HashSet<Entity> Lanes = new HashSet<Entity>();
        private static (ulong World, Entity Building, int Original, int Count, double Until) s_First, s_Second;

        internal static void Reset()
        {
            Visitors.Clear();
            Lanes.Clear();
            s_First = s_Second = default;
        }

        internal static int Count(World world, Entity building, int original)
        {
            EntityManager entities = world.EntityManager;
            if (!entities.HasComponent<Park>(building) || entities.HasComponent<Deleted>(building)
                || entities.HasComponent<Temp>(building))
                return original;

            double now = UnityEngine.Time.unscaledTimeAsDouble;
            ulong id = world.SequenceNumber;
            if (s_Second.World == id && s_Second.Building == building)
                (s_First, s_Second) = (s_Second, s_First);
            if (s_First.World == id && s_First.Building == building && s_First.Original == original && now < s_First.Until)
                return s_First.Count;

            Visitors.Clear();
            Lanes.Clear();
            Entity location = LeisureUtils.GetVisitLocation(entities, building);
            int baseline = 0;
            if (entities.TryGetBuffer(location, true, out DynamicBuffer<LocationVisitor> registered))
            {
                baseline = registered.Length;
                foreach (var entry in registered)
                    Visitors.Add(entry.m_Visitor);
            }

            // Die Warteschlange zählt nur außerhalb der Besucherliste.
            if (entities.TryGetBuffer(location, true, out DynamicBuffer<RideVisitors> queue))
                foreach (var rider in queue)
                    if (!Visitors.Contains(rider.m_Visitor))
                        baseline++;

            // Bereits angepasste Zahlen anderer Mods haben Vorrang.
            if (baseline != original)
                return original;

            if (registered.IsCreated)
                foreach (var entry in registered)
                {
                    Entity person = entry.m_Visitor;
                    if (!IsLiveCitizen(entities, person)
                        || (entities.TryGetComponent(person, out CurrentBuilding current) && current.m_CurrentBuilding != location)
                        || (entities.HasComponent<CurrentVisit>(person) && !entities.IsComponentEnabled<CurrentVisit>(person)))
                        Visitors.Remove(person);
                }
            if (queue.IsCreated)
                foreach (var rider in queue)
                    if (IsLiveCitizen(entities, rider.m_Visitor))
                        Visitors.Add(rider.m_Visitor);

            ScanSite(world, building, location);
            if (location != building)
                ScanSite(world, location, location);
            if (entities.TryGetBuffer(building, true, out DynamicBuffer<InstalledUpgrade> upgrades))
                foreach (var upgrade in upgrades)
                    ScanSite(world, upgrade.m_Upgrade, location);

            if (s_First.World != id || s_First.Building != building)
                s_Second = s_First;
            s_First = (id, building, original, Visitors.Count, now + RefreshSeconds);
            return Visitors.Count;
        }

        private static void ScanSite(World world, Entity site, Entity location)
        {
            EntityManager entities = world.EntityManager;
            if (site == Entity.Null || !entities.Exists(site) || entities.HasComponent<Deleted>(site)
                || entities.HasComponent<Temp>(site))
                return;

            ScanActivities(world, site, location);
            ScanPaths(entities, site, location);
            if (entities.TryGetBuffer(site, true, out DynamicBuffer<SubNet> network))
                foreach (var part in network)
                    ScanPaths(entities, part.m_SubNet, location);

            if (entities.TryGetBuffer(site, true, out DynamicBuffer<SpawnLocationElement> markers))
                foreach (var marker in markers)
                {
                    if (marker.m_Type == SpawnLocationType.ParkingLane)
                        continue;
                    Entity point = marker.m_SpawnLocation;
                    if (point == Entity.Null || entities.HasComponent<Deleted>(point) || entities.HasComponent<Temp>(point))
                        continue;
                    ScanLane(entities, point, location);
                    ScanPaths(entities, point, location);
                    if (entities.TryGetComponent(point, out SpawnLocation spawn))
                    {
                        ScanLane(entities, spawn.m_ConnectedLane1, location);
                        ScanLane(entities, spawn.m_ConnectedLane2, location);
                    }
                }
        }

        // CS2 führt Gäste an Aktivitäten neben dem Weg in einem eigenen Index.
        private static void ScanActivities(World world, Entity site, Entity location)
        {
            EntityManager entities = world.EntityManager;
            if (!entities.TryGetComponent(site, out Transform transform)
                || !entities.TryGetComponent(site, out Game.Prefabs.PrefabRef prefab)
                || !entities.TryGetComponent(prefab.m_Prefab, out Game.Prefabs.BuildingData data))
                return;

            var search = world.GetExistingSystemManaged<Game.Objects.SearchSystem>();
            if (search == null)
                return;
            var tree = search.GetMovingSearchTree(true, out var dependencies);
            dependencies.Complete();
            var iterator = new ActivityGuests
            {
                Entities = entities,
                Location = location,
                Bounds = MathUtils.Bounds(BuildingUtils.CalculateCorners(transform, data.m_LotSize)).xz,
            };
            tree.Iterate(ref iterator);
        }

        private struct ActivityGuests : INativeQuadTreeIterator<Entity, QuadTreeBoundsXZ>
        {
            public EntityManager Entities;
            public Entity Location;
            public Bounds2 Bounds;

            public bool Intersect(QuadTreeBoundsXZ bounds) => MathUtils.Intersect(bounds.m_Bounds.xz, Bounds);

            public void Iterate(QuadTreeBoundsXZ bounds, Entity body)
            {
                if (Intersect(bounds))
                    CheckGuest(Entities, body, Location, Entity.Null);
            }
        }

        private static void ScanPaths(EntityManager entities, Entity owner, Entity location)
        {
            if (owner == Entity.Null || entities.HasComponent<Deleted>(owner) || entities.HasComponent<Temp>(owner))
                return;
            if (entities.TryGetBuffer(owner, true, out DynamicBuffer<SubLane> paths))
                foreach (var path in paths)
                    if (entities.HasComponent<PedestrianLane>(path.m_SubLane))
                        ScanLane(entities, path.m_SubLane, location);
            if (entities.TryGetBuffer(owner, true, out DynamicBuffer<ConnectedActivityLocation> activities))
                foreach (var activity in activities)
                    ScanLane(entities, activity.m_ActivityLocation, location);
        }

        private static void ScanLane(EntityManager entities, Entity lane, Entity location)
        {
            if (lane == Entity.Null || !Lanes.Add(lane) || entities.HasComponent<Deleted>(lane)
                || entities.HasComponent<Temp>(lane) || !entities.TryGetBuffer(lane, true, out DynamicBuffer<LaneObject> objects))
                return;

            foreach (var item in objects)
                CheckGuest(entities, item.m_LaneObject, location, lane);
        }

        private static void CheckGuest(EntityManager entities, Entity body, Entity location, Entity lane)
        {
            if (!entities.TryGetComponent(body, out Resident resident)
                || (resident.m_Flags & (ResidentFlags.InVehicle | ResidentFlags.DummyTraffic)) != 0
                || (resident.m_Flags & (ResidentFlags.Hangaround | ResidentFlags.Arrived)) == 0
                || Visitors.Contains(resident.m_Citizen) || entities.HasComponent<Deleted>(body)
                || entities.HasComponent<Temp>(body) || !entities.TryGetComponent(body, out HumanCurrentLane path)
                || (lane != Entity.Null && path.m_Lane != lane))
                return;

            if (IsGuest(entities, body, resident.m_Citizen, location))
                Visitors.Add(resident.m_Citizen);
        }

        private static bool IsLiveCitizen(EntityManager entities, Entity person) =>
            person != Entity.Null && entities.HasComponent<Citizen>(person) && !entities.HasComponent<Deleted>(person)
            && !entities.HasComponent<Temp>(person)
            && (!entities.TryGetComponent(person, out HealthProblem health) || (health.m_Flags & HealthProblemFlags.Dead) == 0);

        private static bool IsGuest(EntityManager entities, Entity body, Entity person, Entity location)
        {
            if (!IsLiveCitizen(entities, person) || !entities.TryGetComponent(person, out CurrentBuilding current)
                || current.m_CurrentBuilding != location
                || (entities.TryGetComponent(body, out Target target) && target.m_Target != Entity.Null && target.m_Target != location))
                return false;

            if (entities.TryGetComponent(person, out TravelPurpose trip) && trip.m_Purpose != Purpose.None)
                return trip.m_Purpose == Purpose.VisitAttractions || trip.m_Purpose == Purpose.Leisure
                    || trip.m_Purpose == Purpose.Sightseeing || trip.m_Purpose == Purpose.Relaxing;

            // Der Reisezweck kann bereits vor dem Verlassen des Hofs enden.
            return (entities.GetComponentData<Citizen>(person).m_State & CitizenFlags.Tourist) != 0
                || (entities.HasComponent<CurrentVisit>(person) && entities.IsComponentEnabled<CurrentVisit>(person));
        }
    }
}
