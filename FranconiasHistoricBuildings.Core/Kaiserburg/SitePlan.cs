// Aus wege.py zusammen mit FHB_Kaiserburg.Prefab erzeugt.
using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Kaiserburg
{
    internal static class SitePlan
    {
        internal const string Id = "FHB_Kaiserburg", Title = "Kaiserburg Nürnberg", Model = "KaiserburgHof";
        internal const int Capacity = 140, Attractiveness = 100, Width = 11, Depth = 19;
        internal const string AssetGuid = "5f226cfa841c5d20b9739cef05fa1843";
        internal const string Marker = "c0de37c90ff053088b5abed1e3623fa0";
        internal const string Layout = "4:585,5:486,6:456,7:518,8:475,9:525,10:486,11:514,12:465,13:585,14:550,15:467,16:508,18:465,19:478,20:529,21:440,22:472,23:485,24:536,26:483,27:510,31:477,32:513,33:495,34:510,35:445,36:475,37:490,40:525,41:518,42:531,43:545";
        internal static float3 Door(int side) => new float3(-7.644847f * side, 13.042f, -18.543652f);
        internal static float3 Facing(int side) => new float3(-0.925205f * side, 0, 0.379468f);
        internal static bool Passage(int i) => i is 0 or 1 or 2 or 3 or 29 or 30 or 38 or 39;

        internal static void Build(VisitorPlan plan)
        {
            float3 P(float x, float y, float z) => new float3(x * plan.Side, y, z);
            plan.Nodes.AddRange(new[] {
                P(24.32875f, 0f, 75.915f),
                P(22.1f, 0.042f, 67f),
                P(7.6f, 13.042f, 9f),
                P(0.42f, 13.042f, 7.3f),
                P(-3.06f, 13.042f, -0.14f),
                P(-10.66f, 13.042f, 0.93f),
                P(-10.72f, 13.042f, 14.56f),
                P(-18.08f, 13.042f, 5.33f),
                P(-19.68f, 13.042f, 14.74f),
                P(-15.2f, 13.042f, 21.12f),
                P(-9.83f, 13.042f, 20.91f),
                P(-9.4f, 13.042f, 30.41f),
                P(-8.52f, 13.042f, 41.19f),
                P(1.94f, 13.042f, 20.12f),
                P(3.13f, 13.042f, 30.29f),
                P(0.96f, 13.042f, 41.12f),
                P(0.12f, 13.042f, 48.81f),
                P(8.99f, 13.042f, 47.37f),
                P(6.78f, 13.042f, 35.56f),
                P(-12.37f, 13.042f, 43.59f),
                P(-12.78f, 13.042f, 31.53f),
                P(-7.15f, 13.042f, -13.64f),
                P(-8.893874f, 13.042f, -18.031371f),
                P(-13.63f, 13.042f, -28.81f),
                P(-19.56f, 13.042f, -31.31f),
                P(-26.12f, 13.042f, -31.81f),
                P(-13.79f, 13.042f, -22.3f),
                P(-26.6f, 13.042f, -22.57f),
                P(-26.01f, 13.042f, -11.87f),
                P(-17.5f, 13.042f, -14.26f),
                P(-11.06f, 13.042f, -12.43f),
            });
            // Aufgang und Himmelstor
            plan.Connect(0, 1, P(23.585833f, 0.014f, 72.943333f), P(22.842917f, 0.028f, 69.971667f));
            plan.Connect(1, 2, P(17.266667f, 4.375333f, 47.666667f), P(12.433333f, 8.708667f, 28.333333f));
            plan.Connect(2, 3, P(7.22f, 13.042f, 7.45f), P(4.14f, 13.042f, 7.21f));
            // Vorhof am Kastellanhaus
            plan.Connect(3, 4, P(0.12f, 13.042f, 4.06f), P(-0.91f, 13.042f, 1.91f));
            plan.Connect(4, 5, P(-5.593333f, 13.042f, 0.216667f), P(-8.126667f, 13.042f, 0.573333f));
            plan.Connect(5, 6, P(-10.68f, 13.042f, 5.473333f), P(-10.7f, 13.042f, 10.016667f));
            plan.Connect(5, 7, P(-13.89f, 13.042f, 1.47f), P(-16.46f, 13.042f, 2.42f));
            plan.Connect(7, 8, P(-18.613333f, 13.042f, 8.466667f), P(-19.146667f, 13.042f, 11.603333f));
            plan.Connect(8, 9, P(-19.72f, 13.042f, 18.58f), P(-18f, 13.042f, 20.18f));
            plan.Connect(9, 6, P(-13.706667f, 13.042f, 18.933333f), P(-12.213333f, 13.042f, 16.746667f));
            plan.Connect(6, 8, P(-13.706667f, 13.042f, 14.62f), P(-16.693333f, 13.042f, 14.68f));
            // Tiefer Brunnen und Badehaus
            plan.Connect(3, 13, P(0.926667f, 13.042f, 11.573333f), P(1.433333f, 13.042f, 15.846667f));
            plan.Connect(13, 14, P(2.336667f, 13.042f, 23.51f), P(2.733333f, 13.042f, 26.9f));
            plan.Connect(14, 15, P(2.406667f, 13.042f, 33.9f), P(1.683333f, 13.042f, 37.51f));
            plan.Connect(6, 10, P(-10.423333f, 13.042f, 16.676667f), P(-10.126667f, 13.042f, 18.793333f));
            plan.Connect(10, 11, P(-9.686667f, 13.042f, 24.076667f), P(-9.543333f, 13.042f, 27.243333f));
            plan.Connect(11, 12, P(-9.106667f, 13.042f, 34.003333f), P(-8.813333f, 13.042f, 37.596667f));
            plan.Connect(10, 9, P(-11.62f, 13.042f, 20.98f), P(-13.41f, 13.042f, 21.05f));
            plan.Connect(12, 15, P(-5.36f, 13.042f, 41.166667f), P(-2.2f, 13.042f, 41.143333f));
            // Sinwellturm und Finanzstadel
            plan.Connect(15, 16, P(0.68f, 13.042f, 43.683333f), P(0.4f, 13.042f, 46.246667f));
            plan.Connect(16, 17, P(3.07f, 13.042f, 49.96f), P(7.85f, 13.042f, 49.34f));
            plan.Connect(17, 18, P(9.79f, 13.042f, 44.43f), P(7.79f, 13.042f, 39.53f));
            plan.Connect(18, 14, P(5.563333f, 13.042f, 33.803333f), P(4.346667f, 13.042f, 32.046667f));
            plan.Connect(17, 15, P(6.313333f, 13.042f, 45.286667f), P(3.636667f, 13.042f, 43.203333f));
            plan.Connect(16, 12, P(-3.59f, 13.042f, 47.41f), P(-6.24f, 13.042f, 44.2f));
            plan.Connect(12, 19, P(-9.803333f, 13.042f, 41.99f), P(-11.086667f, 13.042f, 42.79f));
            plan.Connect(19, 20, P(-12.506667f, 13.042f, 39.57f), P(-12.643333f, 13.042f, 35.55f));
            plan.Connect(20, 9, P(-13.586667f, 13.042f, 28.06f), P(-14.393333f, 13.042f, 24.59f));
            plan.Connect(20, 11, P(-11.653333f, 13.042f, 31.156667f), P(-10.526667f, 13.042f, 30.783333f));
            // Inneres Burgtor und Palas
            plan.Connect(4, 21, P(-3.87f, 13.042f, -4.59f), P(-4.77f, 13.042f, -9.88f));
            plan.Connect(21, 22, P(-7.97f, 13.042f, -15.03f), P(-8.71f, 13.042f, -16.59f));
            plan.Connect(22, 23, P(-10.472583f, 13.042f, -21.624247f), P(-12.051291f, 13.042f, -25.217124f));
            plan.Connect(23, 24, P(-14.74f, 13.042f, -30.31f), P(-16.12f, 13.042f, -31.23f));
            plan.Connect(24, 25, P(-21.746667f, 13.042f, -31.476667f), P(-23.933333f, 13.042f, -31.643333f));
            plan.Connect(25, 27, P(-26.28f, 13.042f, -28.73f), P(-26.44f, 13.042f, -25.65f));
            plan.Connect(27, 28, P(-26.403333f, 13.042f, -19.003333f), P(-26.206667f, 13.042f, -15.436667f));
            plan.Connect(28, 29, P(-23.173333f, 13.042f, -12.666667f), P(-20.336667f, 13.042f, -13.463333f));
            plan.Connect(29, 30, P(-15.353333f, 13.042f, -13.65f), P(-13.206667f, 13.042f, -13.04f));
            plan.Connect(30, 21, P(-9.41f, 13.042f, -12.11f), P(-8.05f, 13.042f, -12.42f));
            plan.Connect(22, 26, P(-10.525916f, 13.042f, -19.454247f), P(-12.157958f, 13.042f, -20.877124f));
            plan.Connect(26, 23, P(-13.736667f, 13.042f, -24.47f), P(-13.683333f, 13.042f, -26.64f));
            plan.Connect(26, 29, P(-15.026667f, 13.042f, -19.62f), P(-16.263333f, 13.042f, -16.94f));
            plan.Connect(29, 27, P(-20.533333f, 13.042f, -17.03f), P(-23.566667f, 13.042f, -19.8f));
            plan.Connect(24, 27, P(-24.41f, 13.042f, -30.79f), P(-24.54f, 13.042f, -26.87f));
        }
    }
}
