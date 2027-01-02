// Aus wege.py zusammen mit FHB_Ehrenburg.Prefab erzeugt.
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Ehrenburg
{
    internal static class SitePlan
    {
        internal const string Id = "FHB_Ehrenburg", Title = "Schloss Ehrenburg", Model = "EhrenburgHof";
        internal const int Capacity = 100, Attractiveness = 95, Width = 12, Depth = 24;
        internal const int FirstSidePath = 75, FirstSideNode = 56;
        internal const string AssetGuid = "00deb0a880445b00ba0298fa8f0974da";
        internal const string Marker = "58b52500f3ef5e2b83ae1f288a0f963a";
        internal const string Layout = "1:850,2:500,3:500,4:300,5:625,6:250,7:800,8:850,9:500,11:500,13:500,15:500,17:465,18:465,19:465,20:465,22:560,23:485,25:420,26:535,29:490,30:615,31:470,32:540,37:550,38:480,39:450,40:540,41:500,50:500,57:500,62:500,63:500,66:500,67:500,73:500";
        internal static float3 Door(int side) => new float3(-16.7f * side, 0.047f, -16.51f);

        internal static void Build(VisitorPlan plan)
        {
            float3 P(float x, float y, float z) => new float3(x * plan.Side, y, z);
            plan.Nodes.AddRange(new[] {
                P(4.85508f, 0f, 95.945f),
                P(4.85508f, 0.047f, 91.85f),
                P(4.85508f, 0.047f, 86.17634f),
                P(-19.04245f, 0.047f, 77.3174f),
                P(-29.67634f, 0.047f, 54.15508f),
                P(-20.8174f, 0.047f, 30.25755f),
                P(2.34492f, 0.047f, 19.62366f),
                P(26.24245f, 0.047f, 28.4826f),
                P(36.87634f, 0.047f, 51.64492f),
                P(28.0174f, 0.047f, 75.54245f),
                P(3.84876f, 0.047f, 59.49531f),
                P(-0.88769f, 0.047f, 57.73949f),
                P(-2.99531f, 0.047f, 53.14876f),
                P(-1.23949f, 0.047f, 48.41231f),
                P(3.35124f, 0.047f, 46.30469f),
                P(8.08769f, 0.047f, 48.06051f),
                P(10.19531f, 0.047f, 52.65124f),
                P(8.43949f, 0.047f, 57.38769f),
                P(-1.93f, 0.047f, 3.6f),
                P(-2.84f, 0.047f, -14.23f),
                P(8.27f, 0.047f, -2.35f),
                P(-11.62f, 0.047f, -2.35f),
                P(-15.62f, 0.047f, -16.51f),
                P(7.65f, 0.047f, -16.51f),
                P(-12.85f, 0.047f, -31.18f),
                P(6.98f, 0.047f, -31.18f),
                P(-0.745f, 0.047f, -33.04f),
                P(-5.255f, 0.047f, -33.04f),
                P(0.12196f, 0.047f, 11.29136f),
                P(-0.745f, 0.047f, -61.17f),
                P(-5.255f, 0.047f, -61.17f),
                P(10.82f, 0.047f, -64.25f),
                P(-15.4f, 0.047f, -64.14f),
                P(10.16f, 0.047f, -74.52f),
                P(-14.55f, 0.047f, -73.48f),
                P(-10.09634f, 0.047f, 83.25296f),
                P(-15.1431f, 0.047f, 25.37558f),
                P(22.1176f, 0.047f, 25.22334f),
                P(31.80359f, 0.047f, 35.19539f),
                P(33.54717f, 0.047f, 67.46229f),
                P(15.378f, 0.047f, 84.04756f),
                P(34.55f, 0.047f, 22.2f),
                P(26.34f, 0.047f, 15.76f),
                P(20.9f, 0.047f, 11.34f),
                P(12.67f, 0.047f, 11.31f),
                P(-13.22f, 0.047f, 11.29f),
                P(-29.48f, 0.047f, 11.55f),
                P(-30f, 0.047f, 15.82f),
                P(-33.55f, 0.047f, 40.54f),
                P(-35.62f, 0.047f, 64.26f),
                P(-40.07f, 0.047f, 64.22f),
                P(-43.55f, 0.047f, 83.7f),
                P(-23.26f, 0.047f, 91.98f),
                P(-11.61f, 0.047f, 89.65f),
                P(22.2f, 0.047f, 90.08f),
                P(40.99f, 0.047f, 80.98f),
                P(22.2f, 0f, 95.945f),
                P(-23.26f, 0f, 95.945f),
            });
            // Straßenanschluss
            plan.Connect(0, 1);
            // Schlossplatz
            plan.Connect(2, 35, P(-0.33635f, 0.047f, 86.37215f), P(-5.44846f, 0.047f, 85.35012f));
            plan.Connect(3, 4, P(-25.51835f, 0.047f, 71.31225f), P(-29.34347f, 0.047f, 62.98051f));
            plan.Connect(4, 5, P(-30.00921f, 0.047f, 45.32965f), P(-26.82255f, 0.047f, 36.73345f));
            plan.Connect(36, 6, P(-10.01095f, 0.047f, 21.88095f), P(-3.95896f, 0.047f, 19.86142f));
            plan.Connect(6, 37, P(9.40526f, 0.047f, 19.35736f), P(16.3189f, 0.047f, 21.34357f));
            plan.Connect(38, 8, P(34.8804f, 0.047f, 40.0971f), P(36.65443f, 0.047f, 45.7613f));
            plan.Connect(8, 39, P(37.08438f, 0.047f, 57.16081f), P(35.91761f, 0.047f, 62.58716f));
            plan.Connect(9, 40, P(24.48496f, 0.047f, 79.3518f), P(20.14747f, 0.047f, 82.24393f));
            // Herzog-Ernst-Denkmal
            plan.Connect(10, 11, P(2.09957f, 0.047f, 59.56128f), P(0.39582f, 0.047f, 58.9297f));
            plan.Connect(11, 12, P(-2.1712f, 0.047f, 56.54928f), P(-2.92934f, 0.047f, 54.89795f));
            plan.Connect(12, 13, P(-3.06128f, 0.047f, 51.39957f), P(-2.4297f, 0.047f, 49.69582f));
            plan.Connect(13, 14, P(-0.04928f, 0.047f, 47.1288f), P(1.60205f, 0.047f, 46.37066f));
            plan.Connect(14, 15, P(5.10043f, 0.047f, 46.23872f), P(6.80418f, 0.047f, 46.8703f));
            plan.Connect(15, 16, P(9.3712f, 0.047f, 49.25072f), P(10.12934f, 0.047f, 50.90205f));
            plan.Connect(16, 17, P(10.26128f, 0.047f, 54.40043f), P(9.6297f, 0.047f, 56.10418f));
            plan.Connect(17, 10, P(7.24928f, 0.047f, 58.6712f), P(5.59795f, 0.047f, 59.42934f));
            // Vier Zugänge
            plan.Connect(3, 11);
            plan.Connect(5, 13);
            plan.Connect(7, 15);
            plan.Connect(9, 17);
            // Ehrenhof
            plan.Connect(6, 28);
            plan.Connect(18, 20);
            plan.Connect(18, 21);
            plan.Connect(18, 19);
            plan.Connect(20, 23);
            plan.Connect(21, 22);
            plan.Connect(23, 19);
            plan.Connect(19, 22);
            plan.Connect(23, 25);
            plan.Connect(22, 24);
            plan.Connect(25, 26);
            plan.Connect(27, 24);
            plan.Connect(26, 27);
            // Doppelarkade
            plan.Connect(26, 29);
            plan.Connect(27, 30);
            // Alter Schlosshof
            plan.Connect(29, 30);
            plan.Connect(29, 31);
            plan.Connect(30, 32);
            plan.Connect(31, 33);
            plan.Connect(32, 34);
            plan.Connect(33, 34);
            // Mittelachse
            plan.Connect(1, 2);
            plan.Connect(28, 18);
            // Bögen am Rondell
            plan.Connect(35, 3, P(-13.34986f, 0.047f, 81.78494f), P(-16.3759f, 0.047f, 79.79011f));
            plan.Connect(5, 36, P(-19.10164f, 0.047f, 28.40729f), P(-17.19596f, 0.047f, 26.77343f));
            plan.Connect(37, 7, P(23.56728f, 0.047f, 26.19328f), P(24.94727f, 0.047f, 27.28157f));
            plan.Connect(7, 38, P(28.40108f, 0.047f, 30.48432f), P(30.26519f, 0.047f, 32.74454f));
            plan.Connect(39, 9, P(32.12491f, 0.047f, 70.38736f), P(30.26933f, 0.047f, 73.11399f));
            plan.Connect(40, 2, P(12.03938f, 0.047f, 85.3101f), P(8.48908f, 0.047f, 86.03928f));
            // Querweg vor dem Schloss
            plan.Connect(38, 41, P(32.8f, 0.047f, 29.9f), P(35.25f, 0.047f, 23.1f));
            plan.Connect(41, 42, P(33.68f, 0.047f, 20.8f), P(29.02f, 0.047f, 18.1f));
            plan.Connect(42, 43, P(23.99f, 0.047f, 13.95f), P(22.44f, 0.047f, 11.34f));
            plan.Connect(42, 37, P(24.4f, 0.047f, 18.39f), P(22.86f, 0.047f, 20.86f));
            plan.Connect(43, 44, P(18.15667f, 0.047f, 11.33f), P(15.41333f, 0.047f, 11.32f));
            plan.Connect(44, 28, P(8.48732f, 0.047f, 11.30379f), P(4.30464f, 0.047f, 11.29757f));
            plan.Connect(28, 45, P(-4.32536f, 0.047f, 11.29091f), P(-8.77268f, 0.047f, 11.29045f));
            plan.Connect(45, 46, P(-18.25f, 0.047f, 11.29f), P(-28.79f, 0.047f, 10.88f));
            plan.Connect(46, 47, P(-30f, 0.047f, 12.18f), P(-29.74f, 0.047f, 14.12f));
            plan.Connect(47, 36, P(-24.4f, 0.047f, 18.19f), P(-19.36f, 0.047f, 23.52f));
            // Seitliche Zugänge in den Ehrenhof
            plan.Connect(44, 20, P(10.5f, 0.047f, 6.05f), P(6.82f, 0.047f, 4.1f));
            plan.Connect(45, 21, P(-12.23f, 0.047f, 7.45f), P(-9.57f, 0.047f, 3.81f));
            // Äußere Platzwege
            plan.Connect(47, 48, P(-31.1f, 0.047f, 23.35f), P(-32.4f, 0.047f, 32.91f));
            plan.Connect(48, 49, P(-34.45f, 0.047f, 48.72f), P(-34.29f, 0.047f, 64.24f));
            plan.Connect(49, 50, P(-37.10333f, 0.047f, 64.24667f), P(-38.58667f, 0.047f, 64.23333f));
            plan.Connect(50, 51, P(-43.18f, 0.047f, 64.19f), P(-44.25f, 0.047f, 74.41f));
            plan.Connect(51, 52, P(-43.05f, 0.047f, 91.36f), P(-39f, 0.047f, 92.03f));
            plan.Connect(52, 50, P(-33.4f, 0.047f, 83.7f), P(-38.12f, 0.047f, 73.44f));
            plan.Connect(52, 53, P(-17.4f, 0.047f, 91.96f), P(-14.78f, 0.047f, 92.23f));
            plan.Connect(53, 35, P(-10.49f, 0.047f, 88.41f), P(-10.86f, 0.047f, 85.64f));
            plan.Connect(53, 1, P(-6.42f, 0.047f, 92.14f), P(-0.76f, 0.047f, 91.93f));
            plan.Connect(1, 54, P(10.93f, 0.047f, 91.76f), P(16.55f, 0.047f, 89.95f));
            plan.Connect(54, 40, P(19.42f, 0.047f, 88.29f), P(17.51f, 0.047f, 85.78f));
            plan.Connect(54, 55, P(27.2f, 0.047f, 90.5f), P(40.5f, 0.047f, 85f));
            plan.Connect(55, 39, P(41.5f, 0.047f, 76f), P(36f, 0.047f, 74f));
            // Seitliche Straßenanschlüsse
            plan.Connect(56, 54, P(22.2f, 0.01567f, 93.99f), P(22.2f, 0.03133f, 92.035f));
            plan.Connect(57, 52, P(-23.26f, 0.01567f, 94.62333f), P(-23.26f, 0.03133f, 93.30167f));
        }
    }
}
