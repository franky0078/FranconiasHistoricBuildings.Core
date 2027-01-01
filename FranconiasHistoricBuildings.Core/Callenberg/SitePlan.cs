using Unity.Mathematics;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal static class SitePlan
    {
        public const int Width = 9, Depth = 9, Capacity = 80, Attractiveness = 85;
        public const int Cost = 220000, Upkeep = 14500;
        public const string Id = "FrankysSchlossCallenberg", Title = "Schloss Callenberg", Model = "CallenbergHof";
        public const string AssetGuid = "6032cee99c894ed7951c7e695faf75eb";
        public static float3[] Route(int side)
        {
            float x = 9.25f * side;
            return new[]
            {
                new float3(x, 0, Depth * 4f - .055f),
                new float3(x, .081f, 27.5f),
                new float3(x, .081f, 20.60f),
                new float3(x, .573f, 19.16f)
            };
        }
    }
}
