using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Veste
{
    internal static class SitePlan
    {
        public const int Width = 34, Depth = 18, Capacity = 240, Attractiveness = 100;
        public const int Cost = 450000, Upkeep = 28000;
        public const string Id = "FrankysVestePur", Title = "Veste Coburg", Model = "VesteHof133";
        public const string AssetGuid = "321813db46bc4252a456c7639d2c17af";
        public static float3[] Route(int side)
        {
            return new[]
            {
                new float3(50.116f * side, 0, Depth * 4f - 0.055f),
                new float3(48.212f * side, 0.06f, 66.658f),
                new float3(42.474f * side, 9.65f, 50.723f),
                new float3(36.81f * side, 9.65f, 34.99f)
            };
        }
    }
}
