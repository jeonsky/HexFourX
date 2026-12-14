using System.Collections.Generic;

namespace HexFourX.Core
{
    public struct VisionSource
    {
        public HexCoord Center;
        public int Radius;

        public VisionSource(HexCoord center, int radius)
        {
            Center = center;
            Radius = radius;
        }
    }

    /// <summary>
    /// 전장의 안개. 시야 원천(유닛, 도시)마다 반경 안의 타일을 밝히고,
    /// 한 번 밝힌 타일은 "탐색됨"으로 남는다.
    /// </summary>
    public static class FogOfWar
    {
        public static void Recalculate(GameMap map, IList<VisionSource> sources)
        {
            IList<HexTile> tiles = map.Tiles;

            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].Fog == FogState.Visible)
                {
                    tiles[i].Fog = FogState.Explored;
                }
            }

            for (int s = 0; s < sources.Count; s++)
            {
                VisionSource source = sources[s];
                foreach (HexCoord c in source.Center.Range(source.Radius))
                {
                    HexTile tile;
                    if (map.TryGetTile(c, out tile))
                    {
                        tile.Fog = FogState.Visible;
                    }
                }
            }
        }

        public static int CountExplored(GameMap map)
        {
            int count = 0;
            IList<HexTile> tiles = map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].Fog != FogState.Hidden) count++;
            }
            return count;
        }
    }
}
