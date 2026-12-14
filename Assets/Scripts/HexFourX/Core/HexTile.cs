namespace HexFourX.Core
{
    public enum TerrainType
    {
        Plains = 0,
        Forest = 1,
        Mountain = 2,
    }

    public static class TerrainInfo
    {
        public static string KoreanName(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Plains: return "평지";
                case TerrainType.Forest: return "숲";
                case TerrainType.Mountain: return "산";
                default: return "?";
            }
        }
    }

    /// <summary>미탐색 / 탐색됨(지금은 안 보임) / 시야 안.</summary>
    public enum FogState
    {
        Hidden = 0,
        Explored = 1,
        Visible = 2,
    }

    public sealed class HexTile
    {
        public readonly HexCoord Coord;
        public TerrainType Terrain;
        public FogState Fog;

        public HexTile(HexCoord coord, TerrainType terrain)
        {
            Coord = coord;
            Terrain = terrain;
            Fog = FogState.Hidden;
        }
    }
}
