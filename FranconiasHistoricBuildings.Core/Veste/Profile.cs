using System;
using System.Collections.Generic;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class Fortress : Profile
    {
        private const string MarkerId = "20743224e04a4b268bd2885827dcd196";
        internal const string Layout =
            "32:110,33:90,35:900,37:100,62:90,61:55,60:34,59:42,58:90,57:80,26:540,28:450,29:490,31:540," +
            "32:580,33:450,34:490,35:420,36:540,37:580,38:450,39:490,41:540,45:490,46:420,49:100,56:490," +
            "57:500,58:560,59:530,60:530,61:510,62:500,67:460,78:520,79:570,80:440,81:380,9:870:20," +
            "16:410:20";

        private NightWindows windows;
        private VisitorRouting routing;
        protected override bool RoutingActive => routing.Active;

        internal Fortress() : base(SitePlan.Id, SitePlan.AssetGuid, SitePlan.Model) { }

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
            "Veste", SitePlan.Id, MarkerId, StopLayout.Header, Layout, plan.Side, plan.Door,
            plan.Links, i => StopLayout.Allowed(i) ? new int2(30, 970) : default,
            raw => StopLayout.DecodeWeighted(plan, raw, out var goals, out var weights)
                ? new CourtLayout(raw, goals, weights) : null);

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

        protected override IDisposable Attach(PrefabSystem prefabs, BuildingPrefab building, int side)
        {
            windows.Bind(building, Mod.Log);
            var plan = new VisitorPlan(side);
            if (Describe(plan).ReadPathsAndStops(building, out var curves, out var saved, out var reason) &&
                SelectPlan(plan, saved, out var layout, CourtPlan.DataRoot))
            {
                Network.UseForRouting(plan.Links, curves);
                routing.Bind(building, plan, Mod.Log, layout);
            }
            else Mod.Log.Warn(SitePlan.Model + " verwendet die Wegfindung des Spiels. " +
                (reason ?? "Hofzielpositionen passen zu keinem Hofplan."));
            return VisitorDisplay.Attach(prefabs, building, Mod.Log);
        }

        protected override void Unbind()
        {
            if (routing?.World?.IsCreated == true) routing.Bind(null, null, Mod.Log);
            if (windows?.World?.IsCreated == true) windows.Bind(null, Mod.Log);
        }
    }
}
