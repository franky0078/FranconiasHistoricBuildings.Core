using System;
using System.Collections.Generic;
using Colossal.Logging;
using Colossal.Mathematics;
using Game;
using Game.Common;
using Game.Pathfind;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Simulation;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;
using B = Game.Buildings;
using C = Game.Citizens;
using O = Game.Objects;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class WalkingDistances
    {
        private readonly List<(float3 Point, float Meters, int Slot)> places = new List<(float3, float, int)>();
        private readonly float3 door;
        private readonly float entrance;
        private readonly int[] weights;
        internal readonly bool Custom;
        internal readonly int Count;

        private readonly Func<float3, float2> measure;
        private readonly Dictionary<int3, int> benchWeights;
        private readonly Dictionary<int3, float2> benchDistances = new Dictionary<int3, float2>();

        public WalkingDistances(VisitorPlan plan, string layout = null)
        {
            // Der gemeinsame Abschnitt bis zur Gabelung am Prunktor fällt beim Vergleich weg.
            var distances = new float[plan.Nodes.Count];
            for (int i = 0; i < distances.Length; i++) distances[i] = float.PositiveInfinity;
            distances[3] = 0;
            var lengths = new float[plan.Links.Count];
            for (int i = 0; i < lengths.Length; i++) lengths[i] = MathUtils.Length(plan.Links[i].Curve);
            for (int pass = 1; pass < distances.Length; pass++)
            {
                bool changed = false;
                for (int i = 0; i < lengths.Length; i++)
                {
                    var pair = plan.Links[i].Ends;
                    int a = pair.x, b = pair.y;
                    if (distances[a] > distances[b]) (a, b) = (b, a);
                    float next = distances[a] + lengths[i];
                    if (next >= distances[b]) continue;
                    distances[b] = next;
                    changed = true;
                }
                if (!changed) break;
            }

            float2 Measure(float3 point)
            {
                bool approach = false;
                float best = float.PositiveInfinity, walk = float.PositiveInfinity;
                foreach (var (ends, curve) in plan.Links)
                {
                    float gap = MathUtils.Distance(curve, point, out float t);
                    if (gap >= best) continue;
                    best = gap;
                    approach = ends.x < 3 || ends.y < 3;
                    walk = math.min(
                        distances[ends.x] + MathUtils.Length(MathUtils.Cut(curve, new float2(0, t))),
                        distances[ends.y] + MathUtils.Length(MathUtils.Cut(curve, new float2(t, 1))));
                }
                return new float2(approach ? -walk : walk, best);
            }

            float Along(float3 point) => math.csum(math.abs(Measure(point)));

            Custom = plan.Custom;
            Count = plan.Stops.Count + 1;
            measure = Measure;
            BenchWeights.TryRead(layout, out benchWeights);
            weights = plan.Weights;
            door = plan.Door;
            entrance = Along(door);
            for (int i = 0; i < plan.Stops.Count; i++)
            {
                var point = plan.Stops[i].Point;
                places.Add((point, Along(point), !Custom && i < plan.FormerCourt.Length ? i : -1));
            }
            if (Custom)
            {
                foreach (var old in new VisitorPlan(plan.Side).Stops)
                    places.Add((old.Point, -Along(old.Point), -1));
            }
            // Alte Spielstandziele bleiben erreichbar, werden aber nicht mehr bevorzugt.
            for (int i = 0; i < plan.FormerCourt.Length; i++)
            {
                var point = plan.FormerCourt[i].Point;
                places.Add((point, -Along(point), i + plan.FormerCourt.Length));
            }
            places.Add((plan.PreviousMuseumStop, -Along(plan.PreviousMuseumStop), plan.MuseumStop + plan.FormerCourt.Length));
            foreach (var stop in plan.FormerStops) places.Add((stop.Point, -Along(stop.Point), -1));
        }

        internal float2 Bench(float3 local, out int weight)
        {
            var key = BenchWeights.Key(local);
            weight = BenchWeights.Get(benchWeights, local);
            if (!benchDistances.TryGetValue(key, out float2 distance))
            {
                distance = measure(local);
                benchDistances[key] = distance;
            }
            return distance;
        }

        public bool Match(float3 local, bool onLane, out float meters, out int slot)
            => MatchWeighted(local, onLane, out meters, out slot, out _);

        internal bool MatchWeighted(float3 local, bool onLane, out float meters, out int slot, out int weight)
        {
            weight = weights == null ? StopLayout.DefaultWeight : weights[weights.Length - 1];
            slot = -1;
            meters = entrance;
            if (!onLane) return math.distancesq(local, door) < .36f;
            float nearest = .36f;
            bool matched = false;
            for (int i = 0; i < places.Count; i++)
            {
                var place = places[i];
                if (matched && meters > 0 && place.Meters < 0) break;
                float gap = math.distancesq(local, place.Point);
                if (!(gap < nearest)) continue;
                nearest = gap;
                meters = place.Meters;
                weight = meters < 0 ? 0 : weights?[i] ?? StopLayout.DefaultWeight;
                slot = place.Slot;
                matched = true;
            }
            return matched;
        }
    }

    internal sealed class VisitTargets
    {
        public readonly Dictionary<Entity, float> Distance = new Dictionary<Entity, float>();
        public readonly HashSet<Entity> Lanes = new HashSet<Entity>();
        public int Sections;
        public int LiveEdges;
        public int Outdoor;
        public bool Ready(int liveEdges)
        {
            LiveEdges = liveEdges;
            return LiveEdges > 0 && Active >= 2;
        }
        private Dictionary<Entity, int> overrides;
        private HashSet<Entity> seen;
        public bool BonusActive;
        public PathfindCosts Walking;
        public int Active;

        private const int Moved = VisitorPlan.WestMoves + VisitorPlan.UpperMoves;
        private uint connected;
        public int West => math.countbits(connected & ((1u << VisitorPlan.WestMoves) - 1));
        public int Upper => math.countbits((connected >> VisitorPlan.WestMoves) & ((1u << VisitorPlan.UpperMoves) - 1));
        public int Old => math.countbits(connected >> Moved);

        public void Add(Entity marker, float meters, int slot = -1, bool terrace = false, int weight = StopLayout.DefaultWeight)
        {
            if (!math.isfinite(meters) || meters == 0 || Distance.ContainsKey(marker)) return;
            Distance.Add(marker, meters);
            if (meters > 0 && weight != StopLayout.DefaultWeight)
            {
                overrides ??= new Dictionary<Entity, int>();
                overrides.Add(marker, weight);
            }
            if ((uint)slot < 2 * Moved) connected |= 1u << slot;
            if (meters > 0)
            {
                Active++;
                if (terrace) Outdoor++;
            }
        }

        private Dictionary<Entity, float2> benchPaths;
        internal int BenchCount => benchPaths?.Count ?? 0;
        internal int DisabledBenches { get; private set; }

        private static bool Connected(EntityManager em, Entity lane) =>
            lane != Entity.Null && em.Exists(lane) && em.HasComponent<Game.Net.PedestrianLane>(lane)
                && !em.HasComponent<Deleted>(lane) && !em.HasComponent<Game.Tools.Temp>(lane);

        internal void ReadBenches(EntityManager em, Entity building, WalkingDistances plan)
        {
            if (!em.HasBuffer<B.SpawnLocationElement>(building) || !em.HasComponent<O.Transform>(building)) return;
            var inverse = O.ObjectUtils.InverseTransform(em.GetComponentData<O.Transform>(building));
            uint sitting = new ActivityMask(ActivityType.BenchSitting).m_Mask;
            foreach (var spawn in em.GetBuffer<B.SpawnLocationElement>(building, true))
            {
                if (spawn.m_Type != B.SpawnLocationType.SpawnLocation && spawn.m_Type != B.SpawnLocationType.HangaroundLocation) continue;
                var marker = spawn.m_SpawnLocation;
                if (marker == Entity.Null || Distance.ContainsKey(marker) || !em.Exists(marker) ||
                    em.HasComponent<Deleted>(marker) || em.HasComponent<Game.Tools.Temp>(marker) ||
                    !em.HasComponent<O.SpawnLocation>(marker) || !em.HasComponent<PrefabRef>(marker) ||
                    !em.HasComponent<O.Transform>(marker)) continue;
                var key = em.GetComponentData<PrefabRef>(marker).m_Prefab;
                if (!em.HasComponent<SpawnLocationData>(key)) continue;
                var info = em.GetComponentData<SpawnLocationData>(key);
                if (info.m_ConnectionType != RouteConnectionType.Pedestrian || info.m_RequireAuthorization ||
                    (info.m_ActivityMask.m_Mask & sitting) == 0) continue;
                var point = em.GetComponentData<O.SpawnLocation>(marker);
                if (!Connected(em, point.m_ConnectedLane1) && !Connected(em, point.m_ConnectedLane2)) continue;
                var local = O.ObjectUtils.WorldToLocal(inverse, em.GetComponentData<O.Transform>(marker).m_Position);
                if (!math.all(math.isfinite(local))) continue;
                var path = plan.Bench(local, out int weight);
                if (!math.all(math.isfinite(path))) continue;
                Add(marker, math.max(.01f, math.csum(math.abs(path))), weight: weight);
                overrides ??= new Dictionary<Entity, int>();
                benchPaths ??= new Dictionary<Entity, float2>();
                benchPaths.Add(marker, path);
                if (weight == 0) DisabledBenches++;
            }
        }

        // Vor dem Tor verkürzt eine Bank den normalen Zugang. Nur der Weg dahinter erhält den Hofbonus.
        private float Travel(Entity marker, float meters, float rate, float normal)
        {
            if (!benchPaths.TryGetValue(marker, out var path)) return rate * math.abs(meters);
            return rate * math.max(0, path.x) + normal * (math.min(0, path.x) + path.y);
        }

        // Pro Besuchsanfrage bekommt jeder angebotene Punkt genau ein Los mit seinem Gewicht.
        private int Draw(UnsafeList<PathTarget> targets, int begin, int end, Entity owner, float best)
        {
            seen ??= new HashSet<Entity>();
            seen.Clear();
            var site = targets[begin].m_Target;
            uint seed = math.hash(new uint4((uint)owner.Index, (uint)owner.Version, (uint)site.Index, math.asuint(best)));
            var roll = new Unity.Mathematics.Random(seed == 0 ? 1u : seed);
            int total = 0, choice = -1;
            for (int j = begin; j < end; j++)
            {
                var t = targets[j];
                if (!math.isfinite(t.m_Cost) || (t.m_Flags & EdgeFlags.Secondary) != 0 ||
                    !Distance.TryGetValue(t.m_Entity, out float meters) || meters <= 0) continue;
                if (!seen.Add(t.m_Entity))
                {
                    if (choice >= 0 && targets[choice].m_Entity == t.m_Entity && t.m_Cost < targets[choice].m_Cost)
                        choice = j;
                    continue;
                }
                if (!overrides.TryGetValue(t.m_Entity, out int weight)) weight = StopLayout.DefaultWeight;
                if (weight <= 0) continue;
                total += weight;
                if (roll.NextInt(total) < weight) choice = j;
            }
            return choice;
        }

        // Der günstigste Preis bleibt erhalten, auch bei erneutem Prüfen derselben Anfrage.
        public bool Balance(UnsafeList<PathTarget> targets, int begin, int end, in PathfindParameters parameters, Entity owner)
        {
            if (end - begin < 2 || Active < 2) return false;
            float best = float.PositiveInfinity, length = 0;
            Entity preferred = Entity.Null;
            int equal = 0;
            var random = new Unity.Mathematics.Random(math.hash(new uint2((uint)owner.Index, (uint)owner.Version)) | 1u);
            for (int j = begin; j < end; j++)
            {
                var t = targets[j];
                if (t.m_Cost > best || !math.isfinite(t.m_Cost) || (t.m_Flags & EdgeFlags.Secondary) != 0 ||
                    !Distance.TryGetValue(t.m_Entity, out float meters) || meters <= 0) continue;
                if (t.m_Cost < best) equal = 1;
                else if (random.NextInt(++equal) != 0) continue;
                best = t.m_Cost;
                length = meters;
                preferred = t.m_Entity;
            }
            if (preferred == Entity.Null || !math.isfinite(parameters.m_WalkSpeed.x)) return false;
            float speed = math.min(parameters.m_WalkSpeed.x, 5.555556f);
            if (speed <= .01f) return false;
            var costs = Walking.m_Value;
            costs.x += 1f / speed;
            // Bei bestätigter Kostenreduktion bleibt nur der Komfortanteil für die Zielauswahl.
            float rate = BonusActive ? costs.w * parameters.m_Weights.m_Value.w : math.dot(costs, parameters.m_Weights.m_Value);
            if (!math.isfinite(rate) || rate < 0 || (rate == 0 && !BonusActive)) return false;
            bool adjusted = false;
            if (overrides != null)
            {
                int choice = Draw(targets, begin, end, owner, best);
                if (choice < 0) return false;
                var winner = targets[choice];
                preferred = winner.m_Entity;
                length = Distance[preferred];
                if (winner.m_Cost > best)
                {
                    winner.m_Cost = best;
                    targets[choice] = winner;
                    adjusted = true;
                }
            }
            float normal = BonusActive && benchPaths != null ? math.dot(costs, parameters.m_Weights.m_Value) : rate;
            float trip = benchPaths == null ? 0f : Travel(preferred, length, rate, normal);
            for (int j = begin; j < end; j++)
            {
                var t = targets[j];
                if (t.m_Entity == preferred || !math.isfinite(t.m_Cost) || (t.m_Flags & EdgeFlags.Secondary) != 0 ||
                    !Distance.TryGetValue(t.m_Entity, out float meters)) continue;
                // Kleine Reserve für die Abweichung zwischen Wegmitte und erzeugter Spielspur.
                float difference = length - math.abs(meters) + (meters < 0 ? 14f : 5f);
                if (difference <= 0 && !BonusActive && overrides == null) continue;
                float floor = best + rate * math.max(0, difference);
                if (BonusActive || overrides != null) floor = math.max(floor, best + (meters < 0 ? 1f : .025f));
                if (benchPaths != null && math.isfinite(normal) && normal >= 0)
                {
                    float delta = trip - Travel(t.m_Entity, meters, rate, normal);
                    floor = math.max(floor, best + math.max(0, delta) + 5f * rate + .025f);
                }
                if (t.m_Cost >= floor || !math.isfinite(floor)) continue;
                t.m_Cost = floor;
                targets[j] = t;
                adjusted = true;
            }
            return adjusted;
        }
    }

    public partial class VisitorRouting : GameSystemBase
    {
        private readonly Dictionary<Entity, VisitTargets> sites = new Dictionary<Entity, VisitTargets>();
        private PrefabSystem prefabs;
        private PathfindQueueSystem queue;
        private PathfindSetupSystem setup;
        private EntityQuery parks;
        private BuildingPrefab building;
        private WalkingDistances plan;
        internal bool Active => plan != null && !failed;
        private ILog log;
        private CourtyardBonus bonus;
        private CourtyardBonus restoring;
        private static readonly Dictionary<Entity, VisitTargets> NoSites = new();
        private float refreshAt, syncAt;
        private bool bonusFailed;
        private long checkedRoutes, adjustedRoutes, queuedRoutes;
        private int locationCount;
        private bool failed;

        internal string Summary => failed ? "Besucherwege · Standardauswahl nach Fehler" :
            plan == null ? "Besucherwege · Eigene Vorlage oder Editor" :
            $"Zielauswahl · {sites.Count} Anlagen · {locationCount} erkannte Ziele mit Eingang · {checkedRoutes} Zielvergleiche · {adjustedRoutes} mit Ausgleich" +
            Environment.NewLine + StopStatus() + Environment.NewLine + NetworkStatus() + Environment.NewLine + BonusStatus();

        private string NetworkStatus()
        {
            int inside = 0, outside = 0, edges = 0;
            foreach (var site in sites.Values)
            {
                edges += site.LiveEdges;
                outside += site.Outdoor;
                inside += site.Active - site.Outdoor - site.BenchCount;
            }
            return $"Wegprüfung · {edges} Abschnitte im Spiel · Hof mit Museum {inside} · Burgschänke {outside} · {queuedRoutes} vorbereitete Anfragen";
        }

        private string StopStatus()
        {
            if (sites.Count == 0) return "Besucherziele · Noch keine passende Anlage geprüft";
            if (plan != null && plan.Custom)
                return $"Eigener Hofplan · {locationCount}/{plan.Count * sites.Count} Ziele mit Eingang erkannt";
            int west = 0, upper = 0, old = 0;
            foreach (var site in sites.Values)
            {
                west += site.West;
                upper += site.Upper;
                old += site.Old;
            }
            return $"Versetzte Ziele · Westhof {west}/{VisitorPlan.WestMoves * sites.Count} · Hohe Bastei {upper}/{VisitorPlan.UpperMoves * sites.Count} · alte Hofpunkte {old}";
        }

        private string BonusStatus()
        {
            if (bonusFailed || bonus == null) return "Hofbonus · Prüfung fehlgeschlagen";
            if (sites.Count == 0) return "Hofbonus · Warte auf eine passende Veste";
            int active = 0, count = 0;
            foreach (var site in sites.Values)
            {
                if (site.BonusActive) active++;
                count += site.Sections;
            }
            return $"Hofbonus · {active}/{sites.Count} Anlagen aktiv · {count}/{bonus.InteriorCount * sites.Count} Innenabschnitte · " +
                $"{bonus.Confirmed}/{bonus.Requested} Fußspuren bestätigt · {bonus.Sent} Spuränderungen gesendet · {bonus.State}";
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
            queue = World.GetOrCreateSystemManaged<PathfindQueueSystem>();
            setup = World.GetOrCreateSystemManaged<PathfindSetupSystem>();
            parks = GetEntityQuery(ComponentType.ReadOnly<B.ParkVisitorCounter>(), ComponentType.ReadOnly<B.Building>(),
                ComponentType.ReadOnly<PrefabRef>(), ComponentType.ReadOnly<O.Transform>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Game.Tools.Temp>());
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            restoring = null;
            bonus = null;
            Bind(null, null, null);
        }

        internal void Bind(BuildingPrefab asset, VisitorPlan route, ILog logger, string layout = null)
        {
            ReleaseBonus();
            bonusFailed = false;
            checkedRoutes = adjustedRoutes = queuedRoutes = 0;
            locationCount = 0;
            refreshAt = syncAt = 0;
            failed = false;
            building = asset;
            log = logger;
            plan = null;
            if (route == null) return;
            try
            {
                plan = new WalkingDistances(route, layout);
                bonus = new CourtyardBonus(route);
            }
            catch (Exception ex) { Stop(ex); }
        }

        private void ReleaseBonus()
        {
            sites.Clear();
            if (bonus?.HasChanges == true) restoring = bonus;
            bonus = null;
        }

        // Ein laufender Schreibauftrag kann die Rücknahme verzögern. Auch beim schnellen
        // Wiedereinschalten erst die alten Spuren im regulären Wegfindungstakt freigeben.
        private bool RestoreBonus()
        {
            try
            {
                if (!restoring.Sync(EntityManager, queue, NoSites)) return false;
            }
            catch (Exception ex) { Mod.Log.Warn("Hofbonus wird beim nächsten Laden zurückgesetzt. " + ex.Message); }
            restoring = null;
            return true;
        }

        private void Refresh()
        {
            sites.Clear();
            locationCount = 0;
            if (!prefabs.TryGetEntity(building, out var key)) return;
            using var objects = parks.ToEntityArray(Allocator.Temp);
            foreach (var e in objects)
            {
                if (EntityManager.GetComponentData<PrefabRef>(e).m_Prefab != key) continue;
                var destinations = new VisitTargets();
                var stats = CourtyardStats.Read(EntityManager, e, plan, destinations);
                // Das Spiel teilt Wege beim Platzieren. Ausschlaggebend sind die angeschlossenen Ziele der eigenen Veste.
                if (!destinations.Ready(stats.Edges)) continue;
                sites.Add(e, destinations);
                locationCount += destinations.Active;
                destinations.ReadBenches(EntityManager, e, plan);
            }
        }

        internal string BenchStatus(Entity site) => sites.TryGetValue(site, out var targets)
            ? $"Sitzbänke am Fußweg · {targets.BenchCount} erkannt · {targets.DisabledBenches} mit Gewicht 0"
            : "Sitzbänke · Noch kein aktiver Hofplan für dieses Gebäude";

        internal static bool IsVisit(C.Purpose purpose) => purpose is C.Purpose.Leisure or C.Purpose.Sightseeing
            or C.Purpose.VisitAttractions or C.Purpose.Relaxing;

        private bool KnownVisit(Entity owner)
        {
            var em = EntityManager;
            if (!em.Exists(owner)) return false;
            if (em.HasComponent<Game.Creatures.Resident>(owner))
                owner = em.GetComponentData<Game.Creatures.Resident>(owner).m_Citizen;
            if (!em.Exists(owner)) return false;
            if (em.HasComponent<C.TravelPurpose>(owner))
            {
                var purpose = em.GetComponentData<C.TravelPurpose>(owner).m_Purpose;
                if (purpose != C.Purpose.None) return IsVisit(purpose);
            }
            if (!em.HasBuffer<C.TripNeeded>(owner)) return false;
            var trips = em.GetBuffer<C.TripNeeded>(owner, true);
            return trips.Length != 0 && IsVisit(trips[0].m_Purpose);
        }

        private void Process(in PathfindActionData data, Entity owner)
        {
            var parameters = data.m_Parameters;
            if (data.m_State != PathfindActionState.Pending || data.m_OriginType != SetupTargetType.CurrentLocation ||
                (parameters.m_Methods & PathMethod.Pedestrian) == 0 ||
                (parameters.m_PathfindFlags & (PathfindFlags.SkipPathfind | PathfindFlags.Simplified | PathfindFlags.IgnorePath)) != 0)
                return;
            bool direct = data.m_DestinationType == SetupTargetType.CurrentLocation;
            if (!direct && data.m_DestinationType != SetupTargetType.Leisure &&
                data.m_DestinationType != SetupTargetType.Attraction && data.m_DestinationType != SetupTargetType.Sightseeing) return;
            var ends = data.m_EndTargets;
            if (!ends.IsCreated || ends.Length < 2) return;
            for (int i = 0; i < ends.Length;)
            {
                Entity site = ends[i].m_Target;
                bool found = sites.TryGetValue(site, out var targets);
                int start = i++;
                while (i < ends.Length && ends[i].m_Target == site) i++;
                if (!found || i - start < 2 || (direct && !KnownVisit(owner))) continue;
                checkedRoutes++;
                if (targets.Balance(ends, start, i, in parameters, owner)) adjustedRoutes++;
            }
        }

        protected override void OnUpdate()
        {
            if (restoring == null && !Active) return;
            if (GameManager.instance?.gameMode != GameMode.Game || GameManager.instance.isGameLoading) return;
            if (restoring != null && !RestoreBonus()) return;
            if (!Active || building == null) return;
            try
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                bool refresh = now >= refreshAt;
                if (refresh)
                {
                    refreshAt = now + 4f;
                    Refresh();
                }
                if (!bonusFailed && (refresh || now >= syncAt))
                {
                    try
                    {
                        if (refresh)
                            foreach (var pair in sites) bonus.Collect(EntityManager, pair.Key, pair.Value);
                        syncAt = bonus.Sync(EntityManager, queue, sites) ? refreshAt : now + .25f;
                    }
                    catch (Exception ex)
                    {
                        bonusFailed = true;
                        log?.Warn("Hofbonus pausiert. Die bisherige Zielwahl bleibt verfügbar. " + ex.Message);
                        ReleaseBonus();
                        Refresh();
                    }
                }
                if (sites.Count == 0) return;
                // Auch bereits vorbereitete Anfragen vor dem Start der Wegsuche berücksichtigen.
                if (setup.pendingRequestCount > 0) setup.CompleteSetup();
                var batch = queue.GetPathfindActions();
                int start = batch.m_NextIndex;
                for (int i = start; i < batch.m_Items.Count; i++)
                {
                    var item = batch.m_Items[i];
                    if (item.m_Flags != PathFlags.Pending ||
                        !(item.m_System is ResidentAISystem || item.m_System is TripNeededSystem || item.m_System is LeisureSystem) ||
                        !item.m_Dependencies.IsCompleted) continue;
                    queuedRoutes++;
                    Process(in item.m_Action.data, item.m_Owner);
                }
            }
            catch (Exception ex) { Stop(ex); }
        }

        protected override void OnDestroy()
        {
            ReleaseBonus();
            if (restoring != null && GameManager.instance?.gameMode == GameMode.Game &&
                !GameManager.instance.isGameLoading) RestoreBonus();
            base.OnDestroy();
        }

        private void Stop(Exception ex)
        {
            failed = true;
            ReleaseBonus();
            log?.Warn("Wegausgleich für die Veste pausiert. Es gilt die normale Zielauswahl. " + ex.Message);
        }
    }
}
