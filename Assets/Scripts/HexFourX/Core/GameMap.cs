using System;
using System.Collections.Generic;

namespace HexFourX.Core
{
    /// <summary>
    /// 직사각형 헥스맵. 시드가 같으면 항상 같은 지형이 만들어진다.
    /// </summary>
    public sealed class GameMap
    {
        readonly Dictionary<HexCoord, HexTile> tiles = new Dictionary<HexCoord, HexTile>();
        readonly List<HexTile> tileList = new List<HexTile>();
        readonly IList<HexTile> tileView;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int Seed { get; private set; }

        /// <summary>플레이어와 상대의 시작 위치 (항상 평지).</summary>
        public HexCoord StartA { get; private set; }
        public HexCoord StartB { get; private set; }

        public int Count
        {
            get { return tileList.Count; }
        }

        public IList<HexTile> Tiles
        {
            get { return tileView; }
        }

        public GameMap(int width, int height, int seed)
        {
            if (width < 4) width = 4;
            if (height < 4) height = 4;
            Width = width;
            Height = height;
            Seed = seed;
            tileView = tileList.AsReadOnly();
            Generate();
        }

        public bool Contains(HexCoord coord)
        {
            return tiles.ContainsKey(coord);
        }

        public bool TryGetTile(HexCoord coord, out HexTile tile)
        {
            return tiles.TryGetValue(coord, out tile);
        }

        public HexTile GetTile(HexCoord coord)
        {
            HexTile tile;
            return tiles.TryGetValue(coord, out tile) ? tile : null;
        }

        void Generate()
        {
            Random rng = new Random(Seed);

            for (int row = 0; row < Height; row++)
            {
                for (int col = 0; col < Width; col++)
                {
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    HexTile tile = new HexTile(coord, RollTerrain(rng));
                    tiles.Add(coord, tile);
                    tileList.Add(tile);
                }
            }

            // 이웃 다수결로 지형을 뭉쳐서 숲과 산이 덩어리로 보이게 한다.
            for (int pass = 0; pass < 2; pass++)
            {
                Smooth(rng);
            }

            StartA = HexCoord.FromOffset(1, 1);
            StartB = HexCoord.FromOffset(Width - 2, Height - 2);
            tiles[StartA].Terrain = TerrainType.Plains;
            tiles[StartB].Terrain = TerrainType.Plains;
        }

        static TerrainType RollTerrain(Random rng)
        {
            double roll = rng.NextDouble();
            // 평지 36% / 숲 32% / 산 32% (스무딩 후 평균 약 39/30/31%, 시작 타일 2곳이 평지로 고정됨)
            if (roll < 0.36) return TerrainType.Plains;
            if (roll < 0.68) return TerrainType.Forest;
            return TerrainType.Mountain;
        }

        void Smooth(Random rng)
        {
            TerrainType[] next = new TerrainType[tileList.Count];
            int[] counts = new int[3];

            for (int i = 0; i < tileList.Count; i++)
            {
                HexTile tile = tileList[i];
                counts[0] = 0;
                counts[1] = 0;
                counts[2] = 0;

                foreach (HexCoord n in tile.Coord.Neighbors())
                {
                    HexTile neighbor;
                    if (tiles.TryGetValue(n, out neighbor))
                    {
                        counts[(int)neighbor.Terrain]++;
                    }
                }

                int best = (int)tile.Terrain;
                for (int k = 0; k < 3; k++)
                {
                    if (counts[k] > counts[best]) best = k;
                }

                // 이웃 6칸 중 4칸 이상이 같은 지형일 때만 50% 확률로 따라간다 (한 지형 쏠림 방지)
                if (counts[best] >= 4 && rng.NextDouble() < 0.5)
                {
                    next[i] = (TerrainType)best;
                }
                else
                {
                    next[i] = tile.Terrain;
                }
            }

            for (int i = 0; i < tileList.Count; i++)
            {
                tileList[i].Terrain = next[i];
            }
        }
    }
}
