using System;
using System.Collections.Generic;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal sealed class Castle : Profile
    {
        private const string MarkerId = "c73464e54d6349da987e448f966c2410";
        internal const string Layout =
            "10:905,11:630,12:480,13:540,14:460,15:500,18:720,19:460,20:680,21:460,22:480," +
            "8:915:20~-1429:5:2084:10,-443:710:76:30,-445:5:2107:10,-922:710:-561:30";

        private NightWindows windows;
        private VisitorRouting routing;
        protected override bool RoutingActive => routing.Active;

        internal Castle() : base(SitePlan.Id, SitePlan.AssetGuid, SitePlan.Model) { }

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
            "Callenberg", SitePlan.Id, MarkerId, StopLayout.Header, Layout, plan.Side, plan.Door,
            plan.Links, StopLayout.Range,
            raw => StopLayout.DecodeWeighted(plan, raw, out var goals, out var weights)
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

        internal static bool CountsAtHeight(float height) => math.isfinite(height) && height > 6.75f;

        protected override IDisposable Attach(PrefabSystem prefabs, BuildingPrefab building, int side)
        {
            windows.Bind(building);
            var plan = new VisitorPlan(side);
            if (Describe(plan).ReadPathsAndStops(building, out var curves, out var saved, out var reason) &&
                SelectPlan(plan, saved, out var layout, CourtPlan.DataRoot))
            {
                SavedPaths.UseForRouting(plan, curves);
                routing.Bind(building, plan, layout);
            }
            else Mod.Log.Warn(SitePlan.Model + " verwendet die Wegfindung des Spiels. " +
                (reason ?? "Hofzielpositionen passen zu keinem Hofplan."));
            return VisitorDisplay.Attach(prefabs, building, CountsAtHeight);
        }

        protected override void Unbind()
        {
            if (routing?.World?.IsCreated == true) routing.Bind(null, null);
            if (windows?.World?.IsCreated == true) windows.Bind(null);
        }
    }
}
