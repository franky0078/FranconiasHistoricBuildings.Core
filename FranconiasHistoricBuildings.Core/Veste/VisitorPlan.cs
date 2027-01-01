using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class VisitorPlan
    {
        public readonly List<float3> Nodes = new List<float3>();
        public readonly List<(int2 Ends, Bezier4x3 Curve)> Links = new List<(int2, Bezier4x3)>();
        public readonly List<(float3 Point, float3 Face)> Stops = new List<(float3, float3)>();
        public readonly List<(float3 Point, float3 Face)> FormerStops = new List<(float3, float3)>();
        public const int WestMoves = 4, UpperMoves = 6;
        public readonly (float3 Point, float3 Face)[] FormerCourt;
        public readonly float3 Door, Out;
        public const int PreviousLinkCount = 48;
        public readonly float3 PreviousMuseumStop, PreviousMuseumFace;
        public readonly int MuseumStop;
        public float3 PreviousDoor => Point(-25.68f, 30.35f);
        private readonly int side;
        internal int Side => side;
        internal int[] Weights { get; set; }
        internal bool Custom { get; set; }

        public VisitorPlan(int sign)
        {
            side = sign;
            Nodes.AddRange(SitePlan.Route(side));

            // Gewölbe und Aufgang vom Prunktor in den östlichen Hof.
            Nodes.Add(Point(35.15f, -30.37f, 9.65f));
            Nodes.Add(Point(31.763f, -20.961f, 11.36f));
            Nodes.Add(Point(28.037f, -10.611f, 17.86f));

            // Östlicher Rundweg zwischen Kemenate, Fürstenbau und Lutherkapelle.
            Nodes.Add(Point(26.65f, -6.25f));
            Nodes.Add(Point(19.65f, -4.2f));
            Nodes.Add(Point(18.14f, 5.94f));
            Nodes.Add(Point(19.18f, 14.4f));
            Nodes.Add(Point(20.45f, 20.45f));
            Nodes.Add(Point(30f, 19.5f));
            Nodes.Add(Point(40.1f, 18f));
            Nodes.Add(Point(48.1f, 15f));
            Nodes.Add(Point(49.03f, 7f));
            Nodes.Add(Point(49.06f, 1.3f));
            Nodes.Add(Point(43f, -3.3f));
            Nodes.Add(Point(34f, -5.7f));

            // Der überdachte Durchgang verbindet die Höfe ohne offenes Wegende.
            Nodes.Add(Point(10.3f, -2.84f));
            Nodes.Add(Point(2.8f, -3.22f));
            Nodes.Add(Point(1.72f, -5.8f));
            Nodes.Add(Point(-4.4f, -5.56f));
            Nodes.Add(Point(-6.48f, -4.22f));

            // Westlicher Umgang am Carl-Eduard-Bau, Herzoginbau und Hohen Haus.
            Nodes.Add(Point(-7.78f, 0.6f));
            Nodes.Add(Point(-10.35f, 5.38f));
            Nodes.Add(Point(-10.4f, 8.52f));
            Nodes.Add(Point(-6.9f, 16.3f));
            Nodes.Add(Point(-7.5f, 23.5f));
            Nodes.Add(Point(-15.53f, 24.7f));
            Nodes.Add(Point(-25.93f, 29.03f));
            Nodes.Add(Point(-37f, 26.8f));
            Nodes.Add(Point(-48f, 26.82f));
            Nodes.Add(Point(-59.7f, 22.37f));
            Nodes.Add(Point(-65.25f, 10.25f));
            Nodes.Add(Point(-66.8f, 0.4f));
            Nodes.Add(Point(-62.25f, -6.68f));
            Nodes.Add(Point(-53.13f, -8.7f));
            Nodes.Add(Point(-42.48f, -12.7f));
            Nodes.Add(Point(-31.8f, -15.86f));
            Nodes.Add(Point(-24.65f, -15.65f));
            Nodes.Add(Point(-16.2f, -8.65f));
            Nodes.Add(Point(-10.2f, -5.6f));

            // Zweiter Weg zwischen den Rasenflächen.
            Nodes.Add(Point(-18f, 9.34f));
            Nodes.Add(Point(-29.1f, 14.64f));
            Nodes.Add(Point(-32.44f, 21.5f));

            Link(0, 1);
            Link(1, 2);
            Link(2, 3);
            Link(3, 4);
            Link(4, 5);
            Link(5, 6);
            Link(6, 7);
            Link(7, 8, Point(24.4f, -5.22f), Point(22f, -4.2f));
            Link(8, 9, Point(20.07f, -1f), Point(18.12f, 2.4f));
            Rest(0.49f, true);
            Link(9, 10, Point(18.12f, 8.6f), Point(18.78f, 12.3f));
            Rest(0.42f, true);
            Link(10, 11, Point(19.49f, 17.1f), Point(19.52f, 20.04f));
            Rest(0.54f, true);
            Link(11, 12);
            Rest(0.58f, true);
            Link(12, 13);
            // Die Aufstellfläche vor der Museumstür bleibt frei.
            PreviousMuseumStop = MathUtils.Position(Links[Links.Count - 1].Curve, .45f);
            PreviousMuseumFace = math.normalizesafe(Point(33f, 7f) - PreviousMuseumStop);
            MuseumStop = Stops.Count;
            Rest(0.77f, true);
            Link(13, 14);
            Rest(0.49f, true);
            Link(14, 15, Point(48.21f, 12.8f), Point(47.96f, 9.52f));
            Rest(0.42f, true);
            Link(15, 16);
            Rest(0.54f, true);
            Link(16, 17, Point(48.5f, -1.11f), Point(45.57f, -2.6f));
            Rest(0.58f, true);
            Link(17, 18);
            Rest(0.45f, true);
            Link(18, 7);
            Link(8, 19, Point(16.15f, -3f), Point(14.07f, -2.85f));
            Link(19, 20);
            Link(20, 21);
            Link(21, 22);
            Link(22, 23);
            Link(23, 24);
            Link(24, 25, Point(-8.46f, 2.36f), Point(-10.01f, 3.54f));
            Link(25, 26);
            Rest(0.54f, false);
            Link(26, 27, Point(-8.15f, 10.7f), Point(-6.98f, 12.98f));
            Link(27, 28);
            Rest(0.45f, false);
            Link(28, 29);
            Rest(0.49f, false);
            Link(29, 30);
            Link(30, 31);
            Rest(0.54f, false);
            Link(31, 32);
            Rest(0.58f, false);
            Link(32, 33, Point(-52.9f, 26.76f), Point(-56.38f, 25.46f));
            Rest(0.45f, false);
            Link(33, 34);
            Rest(0.49f, false);
            Link(34, 35, Point(-66.5f, 6.1f), Point(-67f, 3.2f));
            Rest(0.42f, false);
            Link(35, 36, Point(-66.8f, -2.5f), Point(-65f, -5.26f));
            Rest(0.54f, false);
            Link(36, 37);
            Rest(0.58f, false);
            Link(37, 38);
            Rest(0.45f, false);
            Link(38, 39);
            Rest(0.49f, false);
            Link(39, 40, Point(-28.75f, -17.18f), Point(-27.26f, -17.1f));
            Link(40, 41);
            Rest(0.54f, false);
            Link(41, 42);
            Link(42, 23);
            Link(26, 43, Point(-13f, 8.1f), Point(-15.53f, 8.22f));
            Link(43, 44);
            Rest(0.49f, false);
            Link(44, 45, Point(-31.89f, 16.25f), Point(-32.8f, 18.55f));
            Rest(0.42f, false);
            Link(45, 31);

            // Der Haupteingang am Fürstenbau liegt direkt vor der Verbindung 12–13.
            Door = Point(33.98f, 20.56f);
            Out = math.normalizesafe(Point(33.9f, 18.92f) - Door);

            Bastion();
            Tavern();

            // Die ersten zehn Plätze waren bis 1.3.4 am mittleren Rasen. Ihre Reihenfolge bleibt für Spielstände stabil.
            FormerCourt = Stops.GetRange(0, WestMoves + UpperMoves).ToArray();
            Move(0, 31, 32, .11f, -36f, 5f);
            Move(1, 32, 33, .09f, -36f, 5f);
            Move(2, 34, 35, .9f, -36f, 5f);
            Move(3, 36, 37, .1f, -36f, 5f);
            Move(4, 59, 60, .09f, 87f, 46f);
            Move(5, 58, 59, .055f, 101f, 45f);
            Move(6, 57, 58, .034f, 109f, 36f);
            Move(7, 56, 57, .042f, 108f, 24f);
            Move(8, 55, 56, .09f, 102f, 12f);
            Move(9, 54, 55, .08f, 92f, 2f);
        }

        private void Move(int slot, int from, int to, float fraction, float x, float y)
        {
            int index = Links.FindIndex(link => link.Ends.x == from && link.Ends.y == to);
            var point = MathUtils.Position(Links[index].Curve, fraction);
            Stops[slot] = (point, math.normalizesafe(Point(x, y, point.y) - point));
        }

        private void Bastion()
        {
            // Der Rundgang ab Knoten 14 verbindet die beiden Treppen über den Wall.
            Nodes.Add(Point(55.65f, 15.16f));
            Nodes.Add(Point(62.45f, 16.3f));
            Nodes.Add(Point(63.12f, 19.38f));
            Nodes.Add(Point(64.85f, 19.38f, 17.91f));
            Nodes.Add(Point(80.35f, 19.38f, 22.86f));
            Nodes.Add(Point(81.94f, 16.48f, 22.96f));
            Nodes.Add(Point(80.4f, 11.02f, 22.94f));
            Nodes.Add(Point(81.3f, 6.6f, 22.86f));
            Nodes.Add(Point(88.88f, 8.16f, 22.86f));
            Nodes.Add(Point(96.8f, 15.23f, 22.86f));
            Nodes.Add(Point(101.91f, 24.85f, 22.86f));
            Nodes.Add(Point(103.26f, 32.95f, 22.86f));
            Nodes.Add(Point(98.28f, 39.16f, 22.86f));
            Nodes.Add(Point(88.85f, 40.22f, 22.86f));
            Nodes.Add(Point(80.64f, 39.34f, 22.86f));
            Nodes.Add(Point(80.29f, 35.16f, 22.96f));
            Nodes.Add(Point(79.28f, 30.79f, 22.86f));
            Nodes.Add(Point(63.8f, 30.79f, 17.91f));
            Nodes.Add(Point(62.97f, 27.56f));
            Nodes.Add(Point(63.02f, 23.21f));

            Link(14, 46, Point(50.5f, 15f), Point(53.54f, 15.16f));
            Rest(0.59f, Point(54f, 6.6f));
            Link(46, 47, Point(59f, 15.15f), Point(61.6f, 14.68f));
            Link(47, 48, Point(62.98f, 17.34f), Point(63.12f, 18.1f));
            Link(48, 49);
            Link(49, 50);
            Link(50, 51, Point(82.2f, 19.38f, 22.86f), Point(82f, 18f, 22.96f));
            Link(51, 52, Point(81.88f, 14.27f, 22.96f), Point(80.45f, 13.21f, 22.94f));
            Link(52, 53, Point(80.34f, 8.5f, 22.94f), Point(79.5f, 6.48f, 22.86f));
            Link(53, 54, Point(84.35f, 6.47f, 22.86f), Point(86.57f, 6.89f, 22.86f));
            Rest(0.49f, Point(86f, 0f));
            Link(54, 55, Point(91.71f, 9.7f, 22.86f), Point(95.07f, 12.61f, 22.86f));
            Rest(0.5f, Point(99.5f, 10f));
            Link(55, 56, Point(98.99f, 18.56f, 22.86f), Point(100.41f, 21.82f, 22.86f));
            Rest(0.56f, Point(105f, 19.45f));
            Link(56, 57, Point(103.34f, 27.7f, 22.86f), Point(103.63f, 30f, 22.86f));
            Rest(0.53f, Point(108f, 30f));
            Link(57, 58, Point(102.97f, 35.18f, 22.86f), Point(100.33f, 37.83f, 22.86f));
            Rest(0.53f, Point(105f, 39f));
            Link(58, 59, Point(96.06f, 40.46f, 22.86f), Point(92.3f, 39.9f, 22.86f));
            Rest(0.51f, Point(95f, 46f));
            Link(59, 60, Point(85.05f, 40.41f, 22.86f), Point(80.61f, 40.57f, 22.86f));
            Rest(0.5f, Point(85f, 46f));
            Link(60, 61, Point(80.8f, 38.2f, 22.86f), Point(80.05f, 37.04f, 22.96f));
            Link(61, 62, Point(80.55f, 33.32f, 22.96f), Point(81.8f, 30.77f, 22.86f));
            Link(62, 63);
            Link(63, 64, Point(62.49f, 30.79f, 17.91f), Point(62.94f, 30.1f));
            Link(64, 65, Point(62.98f, 26.75f), Point(63.09f, 25.24f));
            Rest(0.46f, Point(59f, 25f));
            Link(65, 48);
        }

        private void Tavern()
        {
            // Vor dem Prunktor führt die Gasse zwischen den Tischen auf die Terrasse.
            Nodes.Add(Point(40.69f, -35.49f, 9.65f));
            Nodes.Add(Point(43.22f, -35.574f, 9.65f));
            Nodes.Add(Point(44.48f, -33.5f, 9.65f));
            Nodes.Add(Point(46.85f, -31.44f, 9.65f));
            Nodes.Add(Point(53.35f, -29.57f, 9.65f));
            Nodes.Add(Point(61.8f, -27.58f, 9.65f));
            Nodes.Add(Point(65.64f, -29.72f, 9.65f));
            Nodes.Add(Point(72.44f, -31.78f, 9.65f));
            Nodes.Add(Point(79.62f, -33.77f, 9.65f));
            Nodes.Add(Point(84.64f, -31.9f, 9.65f));
            Nodes.Add(Point(84.88f, -26.75f, 9.65f));
            Nodes.Add(Point(82.39f, -24.76f, 9.65f));
            Nodes.Add(Point(80.33f, -30.74f, 9.65f));

            Link(3, 66, Point(38.3f, -35.5f, 9.65f), Point(39f, -35.47f, 9.65f));
            Link(66, 67, Point(41.66f, -35.49f, 9.65f), Point(42.7f, -35.74f, 9.65f));
            Link(67, 68, Point(44.38f, -35.19f, 9.65f), Point(44.41f, -34.69f, 9.65f));
            Link(68, 69, Point(44.6f, -31.97f, 9.65f), Point(45.31f, -31.88f, 9.65f));
            Link(69, 70);
            Former(0.65f, Point(51.25f, -32f));
            Link(70, 71, Point(56.65f, -28.61f, 9.65f), Point(60.26f, -26.17f, 9.65f));
            Former(0.66f, Point(61.7f, -30.9f));
            Link(71, 72, Point(63.5f, -29.12f, 9.65f), Point(63.48f, -29.09f, 9.65f));
            Link(72, 73);
            Former(0.53f, Point(70f, -26.2f));
            Link(73, 74, Point(75.08f, -32.6f, 9.65f), Point(77.35f, -33.67f, 9.65f));
            Former(0.55f, Point(75.2f, -28.6f));
            Link(74, 75, Point(82.11f, -33.85f, 9.65f), Point(84.42f, -34.01f, 9.65f));
            Rest(0.52f, Point(84f, -36.92f));
            Link(75, 76, Point(84.8f, -30.2f, 9.65f), Point(84.88f, -28.1f, 9.65f));
            Rest(0.57f, Point(81f, -29.5f));
            Link(76, 77, Point(84.93f, -24.44f, 9.65f), Point(83.49f, -23.48f, 9.65f));
            Rest(0.44f, Point(81f, -21.5f));
            Link(77, 78, Point(81.13f, -26.67f, 9.65f), Point(80.27f, -28.64f, 9.65f));
            Rest(0.38f, Point(78.39f, -26.59f));
            Link(78, 74);
        }

        private float3 Point(float x, float y, float height = 17.84f) => new float3(x * side, height, -y);

        private void Rest(float fraction, bool east) =>
            Rest(fraction, east ? Point(33f, 7f) : Point(-36f, 5f));

        private void Rest(float fraction, float3 toward) => Stops.Add(Locate(fraction, toward));

        // Die vier früheren Halte auf dem Zuweg nur für die Übernahme aus 1.3.1 erkennen.
        private void Former(float fraction, float3 toward) => FormerStops.Add(Locate(fraction, toward));

        private (float3, float3) Locate(float fraction, float3 toward)
        {
            var point = MathUtils.Position(Links[Links.Count - 1].Curve, fraction);
            toward.y = point.y;
            return (point, math.normalizesafe(toward - point));
        }

        private void Link(int from, int to)
        {
            var a = Nodes[from];
            var d = Nodes[to];
            Link(from, to, math.lerp(a, d, 1f / 3), math.lerp(a, d, 2f / 3));
        }

        private void Link(int from, int to, float3 b, float3 c) =>
            Links.Add((new int2(from, to), new Bezier4x3(Nodes[from], b, c, Nodes[to])));
    }
}
