using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal class VisitorPlan
    {
        public readonly List<float3> Nodes = new List<float3>();
        public readonly List<(int2 Ends, Bezier4x3 Curve)> Links = new List<(int2, Bezier4x3)>();
        public readonly List<(float3 Point, float3 Face)> Stops = new List<(float3, float3)>();
        public readonly float3 Door, Out;
        private readonly int side;
        internal int Side => side;
        internal int FirstInterior { get; set; } = CourtyardBonus.Gate;
        internal int[] Weights { get; set; }
        internal bool Custom { get; set; }
        internal virtual int EntranceNode => CourtyardBonus.Gate;
        internal virtual bool IsSideEntrance(int node) => false;
        internal virtual int2 Range(int index) => StopLayout.Range(index);
        internal virtual VisitorPlan Original() => new VisitorPlan(Side);

        protected VisitorPlan(int sign, float3 door, float3 facing)
        {
            side = sign;
            Door = door;
            Out = facing;
        }

        internal virtual float3 Facing(float3 point, bool lower) =>
            math.normalizesafe(G(lower ? 18f : 0f, 0f, point.y) - point, new float3(0, 0, 1));
        internal static readonly float3 StairFoot = GardenPoint(12.157f, 8.241f, .171f);
        internal static readonly float3 StairTop = GardenPoint(12.157f, -6.448f, 7.17f);
        internal static readonly float3 OldBenchEnd = GardenPoint(8.14f, 10.74f, 7.128f);

        public VisitorPlan(int sign)
        {
            side = sign;
            foreach (var point in SitePlan.Route(side)) Nodes.Add(point);
            Link(0, 1);
            Link(1, 2);
            Link(2, 3);

            // Die Mittelachse der Tore liegt zwischen den beiden Hoffenstern.
            int yard = Add(new float3(side * 9.25f, .084f, 7.42f));
            int foot = Add(Orient(StairFoot));
            int top = Add(Orient(StairTop));
            int landing = Garden(10.03f, -7.997f);
            Link(3, yard, new float3(9.25f * side, .57f, 15.9f), new float3(9.25f * side, .084f, 13.95f));
            Link(yard, foot, new float3(7.10f * side, .084f, 7.39f), new float3(2.26f * side, .083f, 7.96f));
            Link(foot, top);
            Link(top, landing, G(12.157f, -7.96f), G(11.44f, -7.997f));

            // Gartenachsen relativ zur Mitte des Vierpassbrunnens.
            int northEast = Garden(3.18f, -9.34f);
            int northWest = Garden(-3.18f, -9.34f);
            int bastion = Garden(-9.18f, -9.08f);
            int west = Garden(-11.48f, 0);
            int westCourt = Garden(-11.48f, 9.99f, 7.128f);
            int left = Garden(-3.18f, 0);
            int right = Garden(3.18f, 0);
            int southWest = Garden(-3.18f, 9.16f, 7.143f);
            int southEast = Garden(3.18f, 9.16f, 7.143f);
            int portico = Garden(0, 11.08f, 7.128f);
            int northTower = Garden(2.12f, -11.62f, 7.119f);
            int outer = Garden(-11.5f, -3.4f);
            Link(landing, northEast, G(6.39f, -8.01f), G(8.01f, -9.56f));

            // Die Mauerrundung ist Teil des Rundwegs. Niemand erhält die kurze Zufahrt als Standplatz.
            Link(northEast, northTower, G(3.18f, -10.57f), G(3.08f, -11.62f, 7.119f));
            Link(northTower, northWest, G(.72f, -11.62f, 7.119f), G(.90f, -9.34f));
            Rest(.69f);
            Link(northWest, bastion);
            Rest(.55f);
            Link(bastion, outer, G(-9.9f, -7.43f), G(-11.49f, -5.76f));
            Rest(.49f);
            Link(outer, west);
            Rest(.48f);
            Link(west, westCourt);
            Rest(.54f);
            Link(westCourt, southWest, G(-8.1f, 9.76f, 7.128f), G(-6.19f, 9.11f, 7.128f));
            Rest(.46f);
            // Oben keine offenen Wegenden, die CS2 mit dem tiefer liegenden Hof verbinden kann.
            Link(southWest, southEast, G(-1.06f, 9.16f, 7.128f), G(1.06f, 9.16f, 7.128f));
            Rest(.50f);
            Link(southWest, portico, G(-3.18f, 11.24f, 7.143f), G(-2.75f, 11.08f, 7.128f));
            Link(portico, southEast, G(2.75f, 11.08f, 7.128f), G(3.18f, 11.24f, 7.143f));
            Link(northWest, left);
            Rest(.52f);
            Link(left, southWest);
            Rest(.46f);
            Link(northEast, right);
            Rest(.64f);
            Link(right, southEast);
            Rest(.46f);
            Link(west, left);
            Rest(.48f);
            Door = G(0, 12.26f, 7.128f);
            Out = math.normalizesafe(Nodes[portico] - Door);
        }

        private static float3 GardenPoint(float u, float v, float h) =>
            new float3(-.8f + .8f * u - .6f * v, h, -8.435f + .6f * u + .8f * v);

        private float3 Orient(float3 p) => new float3(side * p.x, p.y, p.z);

        private float3 G(float u, float v, float h = 7.102f) => Orient(GardenPoint(u, v, h));

        private int Garden(float u, float v, float h = 7.102f) => Add(G(u, v, h));

        private int Add(float3 point)
        {
            Nodes.Add(point);
            return Nodes.Count - 1;
        }

        // Der Marker wählt die Wegspur. CS2 bestimmt die genaue Position auf dieser Spur.
        private void Rest(float t)
        {
            var c = Links[Links.Count - 1].Curve;
            var point = MathUtils.Position(c, t);
            Stops.Add((point, Facing(point, false)));
        }

        protected void Link(int from, int to)
        {
            var a = Nodes[from];
            var d = Nodes[to];
            Link(from, to, math.lerp(a, d, 1f / 3), math.lerp(a, d, 2f / 3));
        }

        protected void Link(int from, int to, float3 b, float3 c) =>
            Links.Add((new int2(from, to), new Bezier4x3(Nodes[from], b, c, Nodes[to])));
    }
}
