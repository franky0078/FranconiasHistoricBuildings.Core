using System.Collections.Generic;
using Game.Common;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using B = Game.Buildings;
using N = Game.Net;
using O = Game.Objects;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class CourtyardStats
    {
        private readonly HashSet<Entity> lanes = new HashSet<Entity>();
        internal IEnumerable<Entity> Paths => lanes;
        private readonly HashSet<Entity> markers = new HashSet<Entity>();
        private readonly HashSet<Entity> targetLanes = new HashSet<Entity>();
        private O.Transform root;
        private bool placed;
        private int doors, stops, attached, localStops, localDoors, pedestrianEdges, laneStops;

        internal static string BuildingValues(EntityManager em, Entity prefab)
        {
            string values = "Gebäudevorlage · Geländeschalter nicht verfügbar";
            if (em.HasComponent<BuildingTerraformData>(prefab))
            {
                var land = em.GetComponentData<BuildingTerraformData>(prefab);
                values = $"Gebäudevorlage · Gelände nicht anheben {(land.m_DontRaise ? "An" : "Aus")} · Gelände nicht absenken {(land.m_DontLower ? "An" : "Aus")} · Höhenversatz {land.m_HeightOffset:F2} m";
            }
            if (em.HasComponent<AttractionData>(prefab))
                values += $" · Attraktivität {em.GetComponentData<AttractionData>(prefab).m_Attractiveness}";
            if (em.HasComponent<VisitLocationData>(prefab))
                values += $" · Besucherkapazität {em.GetComponentData<VisitLocationData>(prefab).m_Capacity}";
            if (em.HasComponent<LeisureProviderData>(prefab))
            {
                var leisure = em.GetComponentData<LeisureProviderData>(prefab);
                values += $" · Freizeit {leisure.m_LeisureType} · Effizienz {leisure.m_Efficiency}";
            }
            return values;
        }

        private string Position
        {
            get
            {
                if (!placed) return "Lage unbekannt";
                var up = math.rotate(root.m_Rotation, new float3(0, 1, 0));
                float tilt = math.degrees(math.atan2(math.length(up.xz), up.y));
                return $"Welthöhe {root.m_Position.y:F2} m · Neigung {tilt:F2}°";
            }
        }
        public int Edges { get; private set; }
        public int Connected { get; private set; }
        public bool HasList { get; private set; }

        public string Connections =>
            $"angebundene Eingänge {Connected}/{doors} · davon am Burgweg {localDoors} · Instanz · Netzabschnitte {Edges} · mit Fußgängerspur {pedestrianEdges} · angeschlossene Aktivitätspunkte {attached}/{stops} · davon am Burgweg {localStops}" +
            $" · flexible Wegziele {laneStops} · verschiedene Zielspuren {targetLanes.Count} · {Position}";

        public static CourtyardStats Read(EntityManager em, Entity building, WalkingDistances plan = null, VisitTargets targets = null)
        {
            var s = new CourtyardStats();
            s.placed = em.HasComponent<O.Transform>(building);
            if (s.placed) s.root = em.GetComponentData<O.Transform>(building);
            s.HasList = em.HasBuffer<B.LocationVisitor>(building);
            if (em.HasBuffer<N.SubNet>(building))
                foreach (var item in em.GetBuffer<N.SubNet>(building, true))
                {
                    var part = item.m_SubNet;
                    if (!em.Exists(part) || em.HasComponent<Deleted>(part)) continue;
                    bool edge = em.HasComponent<N.Edge>(part);
                    if (edge) s.Edges++;
                    if (!em.HasBuffer<N.SubLane>(part)) continue;
                    bool path = false;
                    foreach (var sub in em.GetBuffer<N.SubLane>(part, true))
                    {
                        if (!em.HasComponent<N.PedestrianLane>(sub.m_SubLane) || em.HasComponent<Deleted>(sub.m_SubLane)) continue;
                        path = true;
                        s.lanes.Add(sub.m_SubLane);
                    }
                    if (path && edge) s.pedestrianEdges++;
                }
            if (!em.HasBuffer<B.SpawnLocationElement>(building)) return s;
            var inverse = s.placed ? O.ObjectUtils.InverseTransform(s.root) : default;
            bool hasRate = false;
            foreach (var spawn in em.GetBuffer<B.SpawnLocationElement>(building, true))
            {
                if (spawn.m_Type != B.SpawnLocationType.SpawnLocation) continue;
                var marker = spawn.m_SpawnLocation;
                if (!em.Exists(marker) || em.HasComponent<Deleted>(marker) || !em.HasComponent<O.SpawnLocation>(marker) ||
                    !em.HasComponent<PrefabRef>(marker)) continue;
                var key = em.GetComponentData<PrefabRef>(marker).m_Prefab;
                if (!em.HasComponent<SpawnLocationData>(key)) continue;
                var data = em.GetComponentData<SpawnLocationData>(key);
                if (data.m_ConnectionType != RouteConnectionType.Pedestrian || !s.markers.Add(marker)) continue;
                var point = em.GetComponentData<O.SpawnLocation>(marker);
                bool attached = IsLane(em, point.m_ConnectedLane1) || IsLane(em, point.m_ConnectedLane2);
                bool internalPath = s.lanes.Contains(point.m_ConnectedLane1) || s.lanes.Contains(point.m_ConnectedLane2);
                if (internalPath && s.placed && plan != null && targets != null && !data.m_RequireAuthorization &&
                    data.m_ActivityMask.m_Mask == 0 && !em.HasComponent<O.ActivityLocation>(marker) && em.HasComponent<O.Transform>(marker))
                {
                    var local = O.ObjectUtils.WorldToLocal(inverse, em.GetComponentData<O.Transform>(marker).m_Position);
                    if (plan.MatchWeighted(local, data.m_HangaroundOnLane, out float meters, out int slot, out int weight))
                    {
                        targets.Add(marker, meters, slot, local.y < 12f, weight);
                        var lane = s.lanes.Contains(point.m_ConnectedLane1) ? point.m_ConnectedLane1 : point.m_ConnectedLane2;
                        if (!hasRate) hasRate = ReadWalkingCost(em, lane, targets);
                    }
                }
                if (em.HasComponent<O.ActivityLocation>(marker) || data.m_HangaroundOnLane || data.m_ActivityMask.m_Mask != 0)
                {
                    s.stops++;
                    if (attached) s.attached++;
                    if (internalPath) s.localStops++;
                    if (data.m_HangaroundOnLane)
                    {
                        s.laneStops++;
                        if (internalPath)
                            s.targetLanes.Add(s.lanes.Contains(point.m_ConnectedLane1) ? point.m_ConnectedLane1 : point.m_ConnectedLane2);
                    }
                }
                else
                {
                    s.doors++;
                    if (attached) s.Connected++;
                    if (internalPath) s.localDoors++;
                }
            }
            return s;
        }

        private static bool ReadWalkingCost(EntityManager em, Entity lane, VisitTargets targets)
        {
            if (!em.HasComponent<PrefabRef>(lane)) return false;
            var laneKey = em.GetComponentData<PrefabRef>(lane).m_Prefab;
            if (!em.HasComponent<NetLaneData>(laneKey)) return false;
            var profile = em.GetComponentData<NetLaneData>(laneKey).m_PathfindPrefab;
            if (profile == Entity.Null || !em.HasComponent<PathfindPedestrianData>(profile)) return false;
            targets.Walking = em.GetComponentData<PathfindPedestrianData>(profile).m_WalkingCost;
            return true;
        }

        private static bool IsLane(EntityManager em, Entity lane) =>
            lane != Entity.Null && em.Exists(lane) && !em.HasComponent<Deleted>(lane);

    }
}
