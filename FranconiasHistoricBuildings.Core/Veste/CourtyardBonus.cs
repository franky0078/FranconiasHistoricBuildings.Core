using System.Collections.Generic;
using Game.Common;
using Game.Pathfind;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using N = Game.Net;
using O = Game.Objects;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class CourtyardBonus
    {
        private const int Gate = 3;
        private const EdgeFlags Both = EdgeFlags.FreeForward | EdgeFlags.FreeBackward;
        private const EdgeFlags Directions = EdgeFlags.Forward | EdgeFlags.Backward;
        private const EdgeFlags Excluded = EdgeFlags.OutsideConnection | EdgeFlags.RequireAuthorization |
            EdgeFlags.Secondary | EdgeFlags.ParkPath | EdgeFlags.SingleOnly;
        private const N.PedestrianLaneFlags UnsafeLane = N.PedestrianLaneFlags.Crosswalk | N.PedestrianLaneFlags.Unsafe |
            N.PedestrianLaneFlags.SideConnection | N.PedestrianLaneFlags.OnWater | N.PedestrianLaneFlags.ForbidTransitTraffic;

        private readonly VisitorPlan plan;
        private readonly HashSet<Entity> owned = new HashSet<Entity>();
        private readonly HashSet<Entity> wanted = new HashSet<Entity>();
        private readonly HashSet<Entity> confirmed = new HashSet<Entity>();
        private readonly List<UpdateActionData> changes = new List<UpdateActionData>();
        private readonly HashSet<int> sections = new HashSet<int>();
        private readonly HashSet<Entity> edges = new HashSet<Entity>();
        private readonly HashSet<Entity> nodes = new HashSet<Entity>();
        private readonly List<Piece> pieces = new List<Piece>();

        private struct Piece
        {
            public int Index;
            public Entity Part, From, To;
            public float Start, End;
        }

        internal CourtyardBonus(VisitorPlan layout) => plan = layout;
        internal int InteriorCount => plan.Links.Count - Gate;
        internal bool HasChanges => owned.Count != 0;
        internal int Confirmed => confirmed.Count;
        internal int Requested => wanted.Count;
        internal int Sent { get; private set; }
        internal string State { get; private set; } = "Warte auf Wegnetz";

        // Die drei gemeinsamen Abschnitte von der Straße bis zur Gabelung bleiben regulär.
        internal int Section(float3 a, float3 b)
        {
            static bool Near(float3 p, float3 q) => math.distancesq(p.xz, q.xz) < 1f;
            bool Matches(float3 from, float3 to) =>
                (Near(a, from) && Near(b, to)) || (Near(a, to) && Near(b, from));
            for (int i = Gate; i < plan.Links.Count; i++)
            {
                var (ends, curve) = plan.Links[i];
                // Bereits gebaute Exemplare können noch die ursprünglichen Knoten haben.
                if (Matches(curve.a, curve.d) || Matches(plan.Nodes[ends.x], plan.Nodes[ends.y])) return i;
            }
            return -1;
        }

        private static bool Valid(EntityManager em, Entity entity) => entity != Entity.Null && em.Exists(entity)
            && !em.HasComponent<Deleted>(entity) && !em.HasComponent<Game.Tools.Temp>(entity);

        private static bool AddLanes(EntityManager em, Entity part, HashSet<Entity> lanes)
        {
            if (!em.HasBuffer<N.SubLane>(part)) return false;
            bool found = false;
            foreach (var item in em.GetBuffer<N.SubLane>(part, true))
            {
                var lane = item.m_SubLane;
                if (!Valid(em, lane) || !em.HasComponent<N.PedestrianLane>(lane) || !em.HasComponent<N.Lane>(lane) ||
                    !em.HasComponent<N.Curve>(lane) || !(em.GetComponentData<N.Curve>(lane).m_Length > 0) ||
                    (em.GetComponentData<N.PedestrianLane>(lane).m_Flags & UnsafeLane) != 0 ||
                    (em.HasComponent<Owner>(lane) && em.GetComponentData<Owner>(lane).m_Owner != part)) continue;
                lanes.Add(lane);
                found = true;
            }
            return found;
        }

        // Nur zusammenhängende Teilstücke derselben geplanten Kurve zulassen.
        private void SplitCandidate(Entity part, N.Edge edge, float2 a, float2 b)
        {
            for (int i = Gate; i < plan.Links.Count; i++)
            {
                if (sections.Contains(i)) continue;
                var c = plan.Links[i].Curve.xz;
                var min = math.min(math.min(c.a, c.b), math.min(c.c, c.d)) - .65f;
                var max = math.max(math.max(c.a, c.b), math.max(c.c, c.d)) + .65f;
                if (math.any(math.min(a, b) < min) || math.any(math.max(a, b) > max)) continue;
                if (Colossal.Mathematics.MathUtils.Distance(c, a, out float first) >= .65f ||
                    Colossal.Mathematics.MathUtils.Distance(c, b, out float last) >= .65f ||
                    !(math.abs(first - last) > .005f)) continue;
                pieces.Add(new Piece { Index = i, Part = part,
                    From = first < last ? edge.m_Start : edge.m_End, To = first < last ? edge.m_End : edge.m_Start,
                    Start = math.min(first, last), End = math.max(first, last) });
                return;
            }
        }

        private void JoinParts(EntityManager em, VisitTargets site)
        {
            pieces.Sort((a, b) => a.Index != b.Index ? a.Index.CompareTo(b.Index) : a.Start.CompareTo(b.Start));
            for (int start = 0; start < pieces.Count;)
            {
                int i = pieces[start].Index, end = start + 1;
                bool valid = !sections.Contains(i) && pieces[start].Start <= .015f;
                while (end < pieces.Count && pieces[end].Index == i)
                {
                    if (pieces[end - 1].To != pieces[end].From) valid = false;
                    end++;
                }
                if (valid && end - start >= 2 && pieces[end - 1].End >= .985f)
                {
                    for (int j = start; j < end; j++)
                    {
                        var p = pieces[j];
                        if (!AddLanes(em, p.Part, site.Lanes)) { valid = false; break; }
                        edges.Add(p.Part);
                        nodes.Add(p.From);
                        nodes.Add(p.To);
                    }
                    if (valid) sections.Add(i);
                }
                start = end;
            }
        }

        internal void Collect(EntityManager em, Entity building, VisitTargets site)
        {
            site.Lanes.Clear();
            site.BonusActive = false;
            sections.Clear();
            pieces.Clear();
            edges.Clear();
            nodes.Clear();
            var inverse = O.ObjectUtils.InverseTransform(em.GetComponentData<O.Transform>(building));
            foreach (var item in em.GetBuffer<N.SubNet>(building, true))
            {
                Entity part = item.m_SubNet;
                if (!Valid(em, part) || !em.HasComponent<N.Edge>(part) ||
                    (em.HasComponent<Owner>(part) && em.GetComponentData<Owner>(part).m_Owner != building)) continue;
                var edge = em.GetComponentData<N.Edge>(part);
                if (!Valid(em, edge.m_Start) || !Valid(em, edge.m_End) ||
                    !em.HasComponent<N.Node>(edge.m_Start) || !em.HasComponent<N.Node>(edge.m_End)) continue;
                float3 a = O.ObjectUtils.WorldToLocal(inverse, em.GetComponentData<N.Node>(edge.m_Start).m_Position);
                float3 b = O.ObjectUtils.WorldToLocal(inverse, em.GetComponentData<N.Node>(edge.m_End).m_Position);
                int index = Section(a, b);
                if (index < 0)
                {
                    SplitCandidate(part, edge, a.xz, b.xz);
                    continue;
                }
                if (sections.Contains(index) || !AddLanes(em, part, site.Lanes)) continue;
                sections.Add(index);
                edges.Add(part);
                nodes.Add(edge.m_Start);
                nodes.Add(edge.m_End);
            }
            if (pieces.Count != 0 && sections.Count < InteriorCount) JoinParts(em, site);
            site.Sections = sections.Count;
            if (site.Sections != InteriorCount)
            {
                site.Lanes.Clear();
                return;
            }

            // Mischknoten am Eingang und an fremden Anschlüssen nicht verbilligen.
            foreach (var node in nodes)
            {
                if (!em.HasBuffer<N.ConnectedEdge>(node)) continue;
                var connected = em.GetBuffer<N.ConnectedEdge>(node, true);
                bool inside = connected.Length != 0;
                foreach (var entry in connected)
                    if (!edges.Contains(entry.m_Edge)) { inside = false; break; }
                if (inside) AddLanes(em, node, site.Lanes);
            }
            site.BonusActive = site.Lanes.IsSubsetOf(confirmed);
        }

        internal static bool Eligible(in PathSpecification spec) =>
            spec.m_Methods == PathMethod.Pedestrian && (spec.m_Flags & (Directions | Excluded)) == Directions &&
            spec.m_Rules == 0 && math.isfinite(spec.m_Length) && spec.m_Length > 0;

        internal static bool Toggle(ref PathSpecification spec, bool enable)
        {
            if (enable ? !Eligible(in spec) : spec.m_Methods != PathMethod.Pedestrian) return false;
            if ((spec.m_Flags & Both) != (enable ? 0 : Both)) return false;
            spec.m_Flags ^= Both;
            return true;
        }

        private static bool SameNode(in UnsafePathfindData graph, NodeID id, PathNode node) =>
            graph.m_PathNodes.TryGetValue(id, out var key) && key.EqualsIgnoreCurvePos(node);

        private static bool Matches(in UnsafePathfindData graph, in Edge edge, in N.Lane lane, bool secondary)
        {
            var flags = edge.m_Specification.m_Flags;
            return edge.m_StartCurvePos == lane.m_StartNode.GetCurvePos() && edge.m_EndCurvePos == lane.m_EndNode.GetCurvePos() &&
                SameNode(in graph, edge.m_StartID, new PathNode(lane.m_StartNode, secondary && (flags & EdgeFlags.SecondaryStart) != 0)) &&
                SameNode(in graph, edge.m_EndID, new PathNode(lane.m_EndNode, secondary && (flags & EdgeFlags.SecondaryEnd) != 0)) &&
                ((flags & EdgeFlags.AllowMiddle) == 0 || SameNode(in graph, edge.m_MiddleID, new PathNode(lane.m_MiddleNode, secondary)));
        }

        private bool Prepare(EntityManager em, in UnsafePathfindData graph, Entity id, bool enable)
        {
            if (!Valid(em, id) || !em.HasComponent<N.Lane>(id) || !em.HasComponent<N.PedestrianLane>(id) ||
                !graph.GetEdge(id, out var primary)) return false;
            var edge = graph.GetEdge(primary);
            if (edge.m_Owner != id || (enable && !Eligible(in edge.m_Specification))) return false;
            if (enable && (edge.m_Specification.m_Flags & Both) == Both)
            {
                confirmed.Add(id);
                return true;
            }
            if (!Toggle(ref edge.m_Specification, enable)) return false;
            var lane = em.GetComponentData<N.Lane>(id);
            if (em.HasComponent<N.LaneConnection>(id))
            {
                var link = em.GetComponentData<N.LaneConnection>(id);
                if (em.HasComponent<N.Lane>(link.m_StartLane))
                    lane.m_StartNode = new PathNode(em.GetComponentData<N.Lane>(link.m_StartLane).m_MiddleNode, link.m_StartPosition);
                if (em.HasComponent<N.Lane>(link.m_EndLane))
                    lane.m_EndNode = new PathNode(em.GetComponentData<N.Lane>(link.m_EndLane).m_MiddleNode, link.m_EndPosition);
            }
            if (!Matches(in graph, in edge, in lane, false)) return false;
            var change = new UpdateActionData
            {
                m_Owner = id, m_StartNode = lane.m_StartNode, m_MiddleNode = lane.m_MiddleNode, m_EndNode = lane.m_EndNode,
                m_Location = edge.m_Location, m_Specification = edge.m_Specification
            };
            // CS2 schreibt bei einem Update auch die zweite Spur. Ihre Daten unverändert mitgeben.
            bool hasBike = graph.GetSecondaryEdge(id, out var secondary);
            if (hasBike != ((em.GetComponentData<N.PedestrianLane>(id).m_Flags & N.PedestrianLaneFlags.AllowBicycle) != 0)) return false;
            if (hasBike)
            {
                var bike = graph.GetEdge(secondary);
                if (bike.m_Owner != id || bike.m_Specification.m_Methods != PathMethod.Bicycle ||
                    !Matches(in graph, in bike, in lane, true)) return false;
                var location = edge.m_Location;
                if ((bike.m_Specification.m_Flags & EdgeFlags.SecondaryStart) != 0) location.m_Line.a.y += 1f;
                if ((bike.m_Specification.m_Flags & EdgeFlags.SecondaryEnd) != 0) location.m_Line.b.y += 1f;
                if (!location.m_Line.a.Equals(bike.m_Location.m_Line.a) || !location.m_Line.b.Equals(bike.m_Location.m_Line.b)) return false;
                change.m_SecondaryStartNode = lane.m_StartNode;
                change.m_SecondaryEndNode = lane.m_EndNode;
                change.m_SecondarySpecification = bike.m_Specification;
            }
            changes.Add(change);
            return true;
        }

        // Nur vor einem Schreibauftrag auf konkurrierende Änderungen derselben Spuren prüfen.
        private bool Pending<T, D>(PathfindQueueSystem.ActionList<T> list, System.Func<T, NativeArray<D>> entries,
            System.Func<D, Entity> owner) where T : struct, System.IDisposable where D : unmanaged
        {
            int budget = 2048;
            for (int i = list.m_NextIndex; i < list.m_Items.Count; i++)
            {
                var item = list.m_Items[i];
                if (!item.m_Dependencies.IsCompleted) return true;
                item.m_Dependencies.Complete();
                var data = entries(item.m_Action);
                budget -= data.Length;
                if (budget < 0) return true;
                for (int j = 0; j < data.Length; j++)
                {
                    Entity id = owner(data[j]);
                    if (wanted.Contains(id) || owned.Contains(id)) return true;
                }
            }
            return false;
        }

        internal bool Sync(EntityManager em, PathfindQueueSystem queue, Dictionary<Entity, VisitTargets> sites)
        {
            wanted.Clear();
            foreach (var site in sites.Values) wanted.UnionWith(site.Lanes);
            if (wanted.Count == 0 && owned.Count == 0)
            {
                State = "Warte auf vollständiges Wegnetz";
                confirmed.Clear();
                return true;
            }
            State = "Warte auf Pfaddaten";
            var data = queue.GetDataContainer(out var writer);
            if (!data.IsCreated || !writer.IsCompleted) return false;
            writer.Complete();
            var graph = data.GetReadOnlyData();
            changes.Clear();
            confirmed.Clear();
            int blocked = 0;
            foreach (var site in sites.Values)
            {
                int begin = changes.Count;
                site.BonusActive = false;
                if (site.Lanes.Count == 0) continue;
                bool valid = true;
                foreach (var id in site.Lanes)
                    if (!Prepare(em, in graph, id, true)) { valid = false; break; }
                if (valid) site.BonusActive = begin == changes.Count;
                else
                {
                    // Pro Veste nur einen vollständigen Satz von Spuren einreihen.
                    changes.RemoveRange(begin, changes.Count - begin);
                    wanted.ExceptWith(site.Lanes);
                    confirmed.ExceptWith(site.Lanes);
                    blocked++;
                }
            }
            foreach (var id in owned)
                if (!wanted.Contains(id)) Prepare(em, in graph, id, false);
            // Ein bereits eingereihter Bonus kann im Graphen noch unsichtbar sein.
            if (changes.Count > 0 || (wanted.Count == 0 && owned.Count > 0))
            {
                State = "Warte auf Netzänderungen";
                if (Pending(queue.GetCreateActions(), x => x.m_CreateData, x => x.m_Owner) ||
                    Pending(queue.GetUpdateActions(), x => x.m_UpdateData, x => x.m_Owner) ||
                    Pending(queue.GetDeleteActions(), x => x.m_DeleteData, x => x.m_Owner)) return false;
            }
            if (changes.Count > 0)
            {
                var update = new UpdateAction(changes.Count, Allocator.Persistent);
                try
                {
                    for (int i = 0; i < changes.Count; i++) update.m_UpdateData[i] = changes[i];
                    queue.Enqueue(update, default);
                }
                catch { update.Dispose(); throw; }
                Sent += changes.Count;
                foreach (var change in changes)
                    if (wanted.Contains(change.m_Owner)) owned.Add(change.m_Owner);
            }
            if (wanted.Count > 0 || changes.Count == 0) owned.IntersectWith(wanted);
            State = changes.Count != 0 ? "Warte auf Bestätigung" : blocked != 0 ? $"Unpassende Spuren in {blocked} Anlagen"
                : wanted.Count > 0 ? "Beide Richtungen" : "Warte auf vollständiges Wegnetz";
            return changes.Count == 0;
        }
    }
}
