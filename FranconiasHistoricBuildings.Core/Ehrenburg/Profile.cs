using System;
using System.Collections.Generic;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Unity.Mathematics;
using Shared = FranconiasHistoricBuildings.Callenberg;

namespace FranconiasHistoricBuildings.Ehrenburg
{
    // One instance per profile keeps light overrides and pending lane changes separate.
    public partial class VisitorRouting : Shared.PalaceRouting { }

    public partial class NightWindows : Shared.PalaceWindows
    {
        protected override string Model => SitePlan.Model;
    }

    public partial class FinishNightWindows : GameSystemBase
    {
        private NightWindows control;
        protected override void OnCreate()
        {
            base.OnCreate();
            control = World.GetOrCreateSystemManaged<NightWindows>();
        }
        protected override void OnUpdate() => control.Finish();
    }

    internal sealed class VisitorPlan : Shared.VisitorPlan
    {
        internal override int EntranceNode => 1;
        internal override bool IsSideEntrance(int node) => node >= SitePlan.FirstSideNode && node < Nodes.Count;
        internal override Shared.VisitorPlan Original() => new VisitorPlan(Side);

        public VisitorPlan(int side) : base(side, SitePlan.Door(side), new float3(side, 0, 0))
        {
            FirstInterior = 1;
            SitePlan.Build(this);
            if (!Shared.StopLayout.Decode(this, SitePlan.Layout, out var goals))
                throw new InvalidOperationException("Ungültiger Ausgangsplan der Ehrenburg.");
            Stops.AddRange(goals);
        }

        internal void Connect(int a, int b) => Link(a, b);
        internal void Connect(int a, int b, float3 p, float3 q) => Link(a, b, p, q);

        // Die Mittelachse, beide seitlichen Hofzugänge und die Doppelarkade bleiben frei.
        internal override int2 Range(int i)
        {
            if (i <= 0 || i >= SitePlan.FirstSidePath || i >= Links.Count || i == 21 || (i >= 33 && i <= 36) ||
                i == 42 || i == 43 || i == 60 || i == 61) return default;
            if (i >= 9 && i <= 16) return new int2(180, 820);
            if (i <= 8 || i >= 44)
            {
                // Bei kurzen Teilstücken am Rondell und auf dem Platz Abstand zum Abzweig halten.
                var curve = Links[i].Curve;
                float length = math.distance(curve.a, curve.d);
                if (length <= 3f) return default;
                int margin = math.max(90, 5 * (int)math.ceil(300f / length));
                return new int2(margin, 1000 - margin);
            }
            return new int2(90, 910);
        }

        internal override float3 Facing(float3 point, bool lower)
        {
            var target = point.z > 18f
                ? new float3(3.6f * Side, point.y, 52.9f)
                : new float3(-3f * Side, point.y, point.z < -52f ? -68f : -18f);
            return math.normalizesafe(target - point, new float3(0, 0, 1));
        }
    }

    internal sealed class Palace : Profile
    {
        internal const string Layout = SitePlan.Layout;
        private NightWindows windows;
        private VisitorRouting routing;
        protected override bool RoutingActive => routing.Active;
        internal Palace() : base(SitePlan.Id, SitePlan.AssetGuid, SitePlan.Model) { }

        internal override void Register(UpdateSystem updates)
        {
            updates.UpdateBefore<NightWindows, BatchDataSystem>(SystemUpdatePhase.Rendering);
            updates.UpdateBefore<FinishNightWindows, BatchUploadSystem>(SystemUpdatePhase.Cleanup);
            updates.UpdateBefore<VisitorRouting, Game.Pathfind.PathfindQueueSystem>(SystemUpdatePhase.MainLoop);
            windows = updates.World.GetOrCreateSystemManaged<NightWindows>();
            routing = updates.World.GetOrCreateSystemManaged<VisitorRouting>();
        }

        internal override CourtPlan OpenCourt(int side) => Describe(new VisitorPlan(side));

        private static CourtPlan Describe(VisitorPlan plan) => new CourtPlan(
            "Ehrenburg", SitePlan.Id, SitePlan.Marker, "EhrenburgHof/1|", Layout, plan.Side, plan.Door,
            plan.Links, plan.Range,
            raw => Shared.StopLayout.DecodeWeighted(plan, raw, out var goals, out var weights)
                ? new CourtLayout(raw, goals, weights) : null, SavedPaths.TryAlign);

        internal static bool SelectPlan(VisitorPlan plan, List<float3> saved, out string layout, string dataRoot)
        {
            layout = null;
            if (saved.Count == 0) return true;
            var current = Describe(plan).Load(saved, dataRoot);
            if (current == null) return false;
            plan.Stops.Clear();
            plan.Stops.AddRange(current.Goals);
            plan.Weights = current.Weights;
            plan.Custom = true;
            layout = current.Raw;
            return true;
        }

        internal static bool CountsAtHeight(float height) => math.isfinite(height);

        protected override IDisposable Attach(PrefabSystem prefabs, BuildingPrefab building, int side)
        {
            windows.Bind(building);
            var plan = new VisitorPlan(side);
            if (Describe(plan).ReadPathsAndStops(building, out var curves, out var saved, out var reason) &&
                SelectPlan(plan, saved, out var layout, CourtPlan.DataRoot))
            {
                SavedPaths.UseForRouting(plan, curves);
                Mod.Log.Info($"{SitePlan.Model} · {curves.Length} Fußwege und {plan.Stops.Count} Hofziele für die Besucherverteilung erkannt.");
                routing.Bind(building, plan, layout);
            }
            else Mod.Log.Warn(SitePlan.Model + " verwendet die Wegfindung des Spiels. " +
                (reason ?? "Hofzielpositionen passen zu keinem Hofplan."));
            return Shared.VisitorDisplay.Attach(prefabs, building, CountsAtHeight);
        }

        protected override void Unbind()
        {
            if (routing?.World?.IsCreated == true) routing.Bind(null, null);
            if (windows?.World?.IsCreated == true) windows.Bind(null);
        }
    }
}
