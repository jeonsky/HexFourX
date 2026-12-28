using System.Collections.Generic;
using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// GameMap을 눈에 보이는 헥스 타일로 만들고, 안개 상태에 따라 색을 바꾼다.
    /// 에셋 없이 코드로 만든 메시를 쓴다 (나중에 Kenney Hexagon Kit 모델로 교체 가능).
    /// </summary>
    public sealed class HexMapView : MonoBehaviour
    {
        public const float HexSize = 1f;

        /// <summary>땅 타일 윗면의 높이 (아트 타일은 처음 만들 때 실제로 잰다).</summary>
        public float SurfaceY { get; private set; } = 0.02f;
        bool surfaceMeasured;
        const float TopScale = 0.93f;
        const float TopY = 0.02f;

        static readonly Color BorderColor = new Color(0.07f, 0.08f, 0.10f);
        static readonly Color HiddenColor = new Color(0.05f, 0.06f, 0.08f);
        static readonly Color DimColor = new Color(0.11f, 0.12f, 0.17f);
        static readonly Color HoverColor = new Color(1.00f, 0.90f, 0.25f);
        static readonly Color RangeColor = new Color(0.30f, 0.85f, 1.00f);
        static readonly Color AttackColor = new Color(1.00f, 0.25f, 0.20f);
        static readonly Color SiteColor = new Color(1.00f, 0.80f, 0.20f);
        static readonly Color SelectColor = new Color(1.00f, 1.00f, 1.00f);

        sealed class TileView
        {
            public HexTile Tile;
            public Material TopMat;
            public Material DecorMat;
            public GameObject[] Decor;
            public Color TopColor;
            public Color DecorColor;

            // 아트 모드 (KayKit)
            public bool Art;
            public GameObject Ground;
            public Renderer[] GroundR;
            public GameObject DecorRoot;
            public Renderer[] DecorR;
            public Vector3 DecorPos;
            public GameObject Cloud;
            public Renderer[] TreeR;
            public Renderer[] RockR;
        }

        // 룩뎁: 바다 물결 반짝임 + 흘러가는 구름
        public bool WaterFx = true;
        readonly List<Renderer[]> waterR = new List<Renderer[]>();
        readonly List<float> waterPhase = new List<float>();
        readonly List<Transform> clouds = new List<Transform>();
        readonly List<Vector3> cloudBase = new List<Vector3>();
        MaterialPropertyBlock waterBlock;

        void Update()
        {
            if (!ArtLibrary.Available) return;
            float time = Time.time;
            if (waterBlock == null) waterBlock = new MaterialPropertyBlock();
            Color glow = new Color(0.10f, 0.16f, 0.20f);
            for (int i = 0; i < waterR.Count; i++)
            {
                Renderer[] rs = waterR[i];
                if (rs == null) continue;
                waterBlock.Clear();
                waterBlock.SetColor("_BaseColor", Color.white);
                waterBlock.SetColor("_Color", Color.white);
                float w = WaterFx ? Mathf.Pow(0.5f + 0.5f * Mathf.Sin(time * 1.1f + waterPhase[i]), 3f) : 0f;
                waterBlock.SetColor("_EmissionColor", glow * w);
                for (int k = 0; k < rs.Length; k++) if (rs[k] != null) rs[k].SetPropertyBlock(waterBlock);
            }
            for (int i = 0; i < clouds.Count; i++)
            {
                if (clouds[i] == null) continue;
                float sp = 0.15f + (i % 5) * 0.04f;
                Vector3 off = WaterFx ? new Vector3(Mathf.Sin(time * sp * 0.3f + i) * 1.4f, Mathf.Sin(time * 0.4f + i * 1.7f) * 0.08f, Mathf.Cos(time * sp * 0.2f + i * 0.5f) * 0.6f) : Vector3.zero;
                clouds[i].localPosition = cloudBase[i] + off;
            }
        }

        /// <summary>물결 반짝임 대상 등록 (메인 화면 무대의 바다도 여기에 넣는다).</summary>
        public void RegisterWater(GameObject go, Vector3 pos) { AddWater(go, pos); }

        void AddWater(GameObject go, Vector3 pos)
        {
            if (go == null) return;
            waterR.Add(go.GetComponentsInChildren<Renderer>(true));
            // 대각선으로 퍼져 나가는 물결
            waterPhase.Add(-(pos.x * 0.55f + pos.z * 0.35f));
        }

        // 계절 풍경 (SeasonVisuals가 바꾼다)
        SeasonLook seasonLook = SeasonLook.Of(Season.Spring);

        public void SetSeasonLook(SeasonLook look)
        {
            seasonLook = look;
            if (ArtLibrary.Available) Refresh();
        }

        /// <summary>장식 렌더러를 나무 / 바위·산으로 나눈다 (가을 단풍은 나무에만).</summary>
        static void ClassifyDecor(TileView v)
        {
            List<Renderer> trees = new List<Renderer>();
            List<Renderer> rocks = new List<Renderer>();
            for (int k = 0; k < v.DecorRoot.transform.childCount; k++)
            {
                Transform child = v.DecorRoot.transform.GetChild(k);
                bool tree = child.name.ToLowerInvariant().Contains("tree");
                Renderer[] rs = child.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++) (tree ? trees : rocks).Add(rs[i]);
            }
            v.TreeR = trees.ToArray();
            v.RockR = rocks.ToArray();
        }

        static readonly Color ExploredTint = new Color(0.50f, 0.55f, 0.66f);

        static readonly string[] ForestDecor = { "nature/trees_A_large", "nature/trees_B_large", "nature/trees_A_medium", "nature/trees_B_medium", "nature/hills_A_trees", "nature/hills_B_trees" };
        static readonly string[] MountainDecor = { "nature/mountain_A", "nature/mountain_B", "nature/mountain_C", "nature/mountain_A_grass", "nature/mountain_C_grass", "nature/mountain_B_grass_trees" };

        readonly Dictionary<HexCoord, TileView> views = new Dictionary<HexCoord, TileView>();
        readonly List<GameObject> rangeRings = new List<GameObject>();
        readonly List<GameObject> attackRings = new List<GameObject>();
        readonly List<GameObject> siteRings = new List<GameObject>();
        GameObject selectRing;
        readonly HashSet<HexCoord> occupied = new HashSet<HexCoord>();
        readonly Dictionary<HexCoord, Color> highlights = new Dictionary<HexCoord, Color>();
        readonly Dictionary<HexCoord, GameObject> ruinViews = new Dictionary<HexCoord, GameObject>();
        readonly List<HexCoord> ruinRemove = new List<HexCoord>();

        // 칸 전체를 물들이는 강조색 (1보다 큰 값으로 밝게 빛나게)
        static readonly Color RangeGlow = new Color(0.70f, 1.20f, 1.55f);
        static readonly Color AttackGlow = new Color(1.60f, 0.62f, 0.55f);
        static readonly Color SiteGlow = new Color(1.55f, 1.30f, 0.55f);

        GameMap map;
        GameObject tilesRoot;
        GameObject hoverRing;
        Material borderMat;
        Material hoverMat;
        Material rangeMat;
        Material attackMat;
        Material siteMat;
        Material selectMat;
        Mesh borderMesh;
        Mesh topMesh;
        Mesh ringMesh;
        Mesh treeMesh;
        Mesh mountainMesh;
        Mesh peakMesh;

        public static Vector3 ToWorld(HexCoord coord)
        {
            float x, z;
            HexLayout.ToWorld(coord, HexSize, out x, out z);
            return new Vector3(x, 0f, z);
        }

        public static HexCoord FromWorld(Vector3 position)
        {
            return HexLayout.FromWorld(position.x, position.z, HexSize);
        }

        public void Build(GameMap newMap)
        {
            Clear();
            EnsureAssets();
            occupied.Clear();
            highlights.Clear();
            ruinViews.Clear();

            map = newMap;
            tilesRoot = new GameObject("Tiles");
            tilesRoot.transform.SetParent(transform, false);

            IList<HexTile> list = map.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                CreateTile(list[i]);
            }

            waterR.Clear(); waterPhase.Clear(); clouds.Clear(); cloudBase.Clear();
            if (ArtLibrary.Available) CreateSurroundings();

            Refresh();
        }

        /// <summary>타일의 안개 상태(HexTile.Fog)를 색에 반영한다.</summary>
        public void Refresh()
        {
            foreach (TileView v in views.Values)
            {
                bool occ = occupied.Contains(v.Tile.Coord);
                if (v.Art)
                {
                    ApplyArt(v, occ);
                    continue;
                }
                ApplyFog(v);
                if (occ) SetDecorActive(v, false);
            }
        }

        /// <summary>
        /// 남아 있는 유적 표시 (아트 모드: 무너진 건물 모델). 유적 칸은 원래 장식 대신 유적이 보이고,
        /// 획득되면 사라진다. 안개 속에 있으면 장식과 함께 숨는다.
        /// </summary>
        public void SetRuins(ICollection<HexCoord> ruins)
        {
            if (!ArtLibrary.Available) return;

            bool changed = false;
            foreach (HexCoord c in ruins) if (!ruinViews.ContainsKey(c) && views.ContainsKey(c)) changed = true;
            if (!changed && ruins.Count == ruinViews.Count) return;

            ruinRemove.Clear();
            foreach (KeyValuePair<HexCoord, GameObject> kv in ruinViews)
            {
                if (!ruins.Contains(kv.Key)) ruinRemove.Add(kv.Key);
            }
            for (int i = 0; i < ruinRemove.Count; i++)
            {
                HexCoord c = ruinRemove[i];
                if (ruinViews[c] != null) Destroy(ruinViews[c]);
                ruinViews.Remove(c);
                TileView tv;
                if (views.TryGetValue(c, out tv) && tv.Art)
                {
                    // 원래 장식 다시 보이기
                    for (int k = 0; k < tv.DecorRoot.transform.childCount; k++) tv.DecorRoot.transform.GetChild(k).gameObject.SetActive(true);
                    tv.DecorR = tv.DecorRoot.GetComponentsInChildren<Renderer>(true);
                    ClassifyDecor(tv);
                }
            }

            foreach (HexCoord c in ruins)
            {
                if (ruinViews.ContainsKey(c)) continue;
                TileView tv;
                if (!views.TryGetValue(c, out tv) || !tv.Art) continue;

                // 기존 장식은 숨기고 유적을 올린다
                for (int k = 0; k < tv.DecorRoot.transform.childCount; k++) tv.DecorRoot.transform.GetChild(k).gameObject.SetActive(false);
                GameObject ruin = ArtLibrary.Spawn("buildings/building_destroyed", tv.DecorRoot.transform, Vector3.zero, 0.75f, (TileHash(c) % 6) * 60f, false);
                if (ruin == null) continue;
                ruinViews[c] = ruin;
                tv.DecorR = tv.DecorRoot.GetComponentsInChildren<Renderer>(true);
                ClassifyDecor(tv);
            }
            Refresh();
        }

        /// <summary>이동(파랑)·공격(빨강)·도시 후보(금색) 칸을 칸 전체 색으로 강조 (아트 모드).</summary>
        public void SetHighlights(List<HexCoord> range, List<HexCoord> attack, List<HexCoord> sites)
        {
            highlights.Clear();
            for (int i = 0; i < range.Count; i++) highlights[range[i]] = RangeGlow;
            for (int i = 0; i < sites.Count; i++) highlights[sites[i]] = SiteGlow;
            for (int i = 0; i < attack.Count; i++) highlights[attack[i]] = AttackGlow;
            if (ArtLibrary.Available) Refresh();
        }

        /// <summary>유닛·도시가 서 있는 칸 (그 칸의 나무·산 장식을 숨겨서 말이 파묻히지 않게 한다).</summary>
        public void SetOccupied(List<HexCoord> coords)
        {
            occupied.Clear();
            for (int i = 0; i < coords.Count; i++) occupied.Add(coords[i]);
            Refresh();
        }

        public void SetHover(bool has, HexCoord coord)
        {
            if (hoverRing == null) return;
            hoverRing.SetActive(has);
            if (has)
            {
                Vector3 p = ToWorld(coord);
                p.y = 0.06f;
                hoverRing.transform.position = p;
            }
        }

        public void ShowRange(List<HexCoord> coords)
        {
            ShowRings(rangeRings, rangeMat, coords, 0.05f);
        }

        public void ShowAttack(List<HexCoord> coords)
        {
            ShowRings(attackRings, attackMat, coords, 0.055f);
        }

        public void ShowSites(List<HexCoord> coords)
        {
            ShowRings(siteRings, siteMat, coords, 0.052f);
        }

        public void SetSelection(bool has, HexCoord coord)
        {
            if (selectRing == null) return;
            selectRing.SetActive(has);
            if (has)
            {
                Vector3 p = ToWorld(coord);
                p.y = 0.07f;
                selectRing.transform.position = p;
            }
        }

        void ShowRings(List<GameObject> pool, Material material, List<HexCoord> coords, float y)
        {
            while (pool.Count < coords.Count)
            {
                pool.Add(AddMesh(gameObject, "Ring", ringMesh, material, Vector3.zero));
            }

            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < coords.Count;
                pool[i].SetActive(on);
                if (on)
                {
                    Vector3 p = ToWorld(coords[i]);
                    p.y = y;
                    pool[i].transform.position = p;
                }
            }
        }

        /// <summary>맵 전체를 감싸는 x, z 범위 (카메라 이동 한계에 쓴다).</summary>
        public void GetBounds(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, 0f, float.MaxValue);
            max = new Vector3(float.MinValue, 0f, float.MinValue);
            IList<HexTile> list = map.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                Vector3 p = ToWorld(list[i].Coord);
                if (p.x < min.x) min.x = p.x;
                if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x;
                if (p.z > max.z) max.z = p.z;
            }
        }

        void EnsureAssets()
        {
            if (borderMesh != null) return;

            borderMesh = MeshFactory.Hex(HexSize);
            topMesh = MeshFactory.Hex(HexSize * TopScale);
            ringMesh = MeshFactory.Ring(0.96f, 0.84f);
            treeMesh = MeshFactory.Cone(0.20f, 0.55f, 6);
            mountainMesh = MeshFactory.Cone(0.55f, 0.85f, 7);
            peakMesh = MeshFactory.Cone(0.32f, 0.50f, 6);

            borderMat = Mats.Create(BorderColor);
            hoverMat = Mats.Create(HoverColor);
            rangeMat = Mats.Create(RangeColor);
            attackMat = Mats.Create(AttackColor);
            siteMat = Mats.Create(SiteColor);
            selectMat = Mats.Create(SelectColor);

            selectRing = AddMesh(gameObject, "SelectRing", ringMesh, selectMat, Vector3.zero);
            selectRing.SetActive(false);

            hoverRing = AddMesh(gameObject, "HoverRing", ringMesh, hoverMat, Vector3.zero);
            hoverRing.SetActive(false);
        }

        void Clear()
        {
            foreach (TileView v in views.Values)
            {
                if (v.TopMat != null) Destroy(v.TopMat);
                if (v.DecorMat != null) Destroy(v.DecorMat);
            }
            views.Clear();

            if (tilesRoot != null)
            {
                Destroy(tilesRoot);
                tilesRoot = null;
            }
        }

        void CreateTile(HexTile tile)
        {
            GameObject go = new GameObject("Tile " + tile.Coord);
            go.transform.SetParent(tilesRoot.transform, false);
            go.transform.localPosition = ToWorld(tile.Coord);

            if (ArtLibrary.Available)
            {
                CreateArtTile(go, tile);
                return;
            }

            AddMesh(go, "Border", borderMesh, borderMat, Vector3.zero);

            TileView v = new TileView();
            v.Tile = tile;
            v.TopColor = TopColorOf(tile.Terrain);
            v.TopMat = Mats.Create(v.TopColor);
            AddMesh(go, "Top", topMesh, v.TopMat, new Vector3(0f, TopY, 0f));

            if (tile.Terrain == TerrainType.Forest)
            {
                v.DecorColor = new Color(0.10f, 0.33f, 0.14f);
                v.DecorMat = Mats.Create(v.DecorColor);
                v.Decor = new GameObject[]
                {
                    AddMesh(go, "Tree", treeMesh, v.DecorMat, new Vector3(-0.30f, TopY, -0.12f)),
                    AddMesh(go, "Tree", treeMesh, v.DecorMat, new Vector3(0.22f, TopY, -0.24f)),
                    AddMesh(go, "Tree", treeMesh, v.DecorMat, new Vector3(0.02f, TopY, 0.28f)),
                };
            }
            else if (tile.Terrain == TerrainType.Mountain)
            {
                v.DecorColor = new Color(0.42f, 0.38f, 0.36f);
                v.DecorMat = Mats.Create(v.DecorColor);
                v.Decor = new GameObject[]
                {
                    AddMesh(go, "Mountain", mountainMesh, v.DecorMat, new Vector3(-0.05f, TopY, 0f)),
                    AddMesh(go, "Peak", peakMesh, v.DecorMat, new Vector3(0.34f, TopY, -0.20f)),
                };
            }

            views.Add(tile.Coord, v);
        }

        static void ApplyFog(TileView v)
        {
            switch (v.Tile.Fog)
            {
                case FogState.Hidden:
                    v.TopMat.color = HiddenColor;
                    SetDecorActive(v, false);
                    break;

                case FogState.Explored:
                    v.TopMat.color = Color.Lerp(v.TopColor, DimColor, 0.6f);
                    if (v.DecorMat != null) v.DecorMat.color = Color.Lerp(v.DecorColor, DimColor, 0.6f);
                    SetDecorActive(v, true);
                    break;

                default:
                    v.TopMat.color = v.TopColor;
                    if (v.DecorMat != null) v.DecorMat.color = v.DecorColor;
                    SetDecorActive(v, true);
                    break;
            }
        }

        // ───────────────────────── 아트 모드 (KayKit 모델) ─────────────────────────

        int TileHash(HexCoord c)
        {
            int seed = map != null ? map.Seed : 0;
            unchecked
            {
                int h = c.Q * 73856093 ^ c.R * 19349663 ^ seed * 83492791;
                h ^= h >> 13;
                h *= 1274126177;
                return h & 0x7fffffff;
            }
        }

        void CreateArtTile(GameObject go, HexTile tile)
        {
            int h = TileHash(tile.Coord);

            TileView v = new TileView();
            v.Tile = tile;
            v.Art = true;
            v.Ground = ArtLibrary.Spawn("tiles/hex_grass", go.transform, Vector3.zero, 1f, 0f, true);
            v.GroundR = v.Ground != null ? v.Ground.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            if (!surfaceMeasured && v.Ground != null)
            {
                // 땅 타일 윗면 높이 (영토 경계선·표시를 그 위에 얹는다)
                SurfaceY = ArtLibrary.BoundsOf(v.Ground).max.y - go.transform.position.y;
                surfaceMeasured = true;
            }

            v.DecorRoot = new GameObject("Decor");
            v.DecorRoot.transform.SetParent(go.transform, false);
            float yaw = (h % 6) * 60f;
            switch (tile.Terrain)
            {
                case TerrainType.Forest:
                    ArtLibrary.Spawn(ForestDecor[h % ForestDecor.Length], v.DecorRoot.transform, Vector3.zero, 1f, yaw, false);
                    break;
                case TerrainType.Mountain:
                    ArtLibrary.Spawn(MountainDecor[h % MountainDecor.Length], v.DecorRoot.transform, Vector3.zero, 0.95f, yaw, false);
                    break;
                default:
                    int roll = (h / 7) % 10;
                    if (roll < 2) ArtLibrary.Spawn("nature/tree_single_B", v.DecorRoot.transform, new Vector3(0.45f, 0f, 0.35f), 0.8f, yaw, false);
                    else if (roll == 2) ArtLibrary.Spawn("nature/rock_single_A", v.DecorRoot.transform, new Vector3(-0.4f, 0f, 0.3f), 1.4f, yaw, false);
                    else if (roll == 3) ArtLibrary.Spawn("nature/hill_single_A", v.DecorRoot.transform, new Vector3(0.3f, 0f, 0.45f), 0.6f, yaw, false);
                    else if (roll == 4) ArtLibrary.Spawn("nature/trees_A_small", v.DecorRoot.transform, new Vector3(-0.35f, 0f, 0.4f), 0.55f, yaw, false);
                    else if (roll == 5) ArtLibrary.Spawn("nature/rock_single_C", v.DecorRoot.transform, new Vector3(0.5f, 0f, -0.1f), 1.3f, yaw, false);
                    else if (roll == 6) ArtLibrary.Spawn("nature/tree_single_A", v.DecorRoot.transform, new Vector3(-0.5f, 0f, -0.05f), 0.75f, yaw, false);
                    break;
            }
            v.DecorPos = Vector3.zero;
            v.DecorR = v.DecorRoot.GetComponentsInChildren<Renderer>(true);
            ClassifyDecor(v);

            v.Cloud = ArtLibrary.Spawn((h % 3 == 0) ? "nature/cloud_big" : "nature/cloud_small", go.transform,
                new Vector3(0f, 0.05f, 0f), (h % 3 == 0) ? 0.42f : 0.62f, (h % 360), false);

            views.Add(tile.Coord, v);
        }

        void ApplyArt(TileView v, bool occupiedTile)
        {
            bool hidden = v.Tile.Fog == FogState.Hidden;
            if (v.Ground != null) v.Ground.SetActive(!hidden);
            v.DecorRoot.SetActive(!hidden);
            if (v.Cloud != null) v.Cloud.SetActive(hidden);
            if (hidden) return;

            Color tint = v.Tile.Fog == FogState.Visible ? Color.white : ExploredTint;
            Color glow;
            if (highlights.TryGetValue(v.Tile.Coord, out glow))
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f);
                tint = new Color(tint.r * Mathf.Lerp(1f, glow.r, pulse), tint.g * Mathf.Lerp(1f, glow.g, pulse), tint.b * Mathf.Lerp(1f, glow.b, pulse));
            }
            float addScale = v.Tile.Fog == FogState.Visible ? 1f : 0.5f;
            SeasonLook sl = seasonLook;
            ArtLibrary.Tint(v.GroundR, tint * sl.GroundMul, sl.GroundAdd * addScale);
            ArtLibrary.Tint(v.TreeR, tint * sl.TreeMul, sl.TreeAdd * addScale);
            ArtLibrary.Tint(v.RockR, tint * sl.RockMul, sl.RockAdd * addScale);

            // 유닛·도시가 있으면 지형 장식을 작게 줄여 뒤쪽으로 (지형은 알아볼 수 있게 남긴다)
            if (occupiedTile)
            {
                v.DecorRoot.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
                v.DecorRoot.transform.localPosition = new Vector3(0.30f, 0f, 0.52f);
            }
            else
            {
                v.DecorRoot.transform.localScale = Vector3.one;
                v.DecorRoot.transform.localPosition = v.DecorPos;
            }
        }

        /// <summary>맵 바깥: 물 타일 두 겹 + 아래쪽 구름 (장식용).</summary>
        void CreateSurroundings()
        {
            GameObject root = new GameObject("Surroundings");
            root.transform.SetParent(tilesRoot.transform, false);

            HashSet<HexCoord> water = new HashSet<HexCoord>();
            IList<HexTile> list = map.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                foreach (HexCoord c in list[i].Coord.Range(2))
                {
                    if (!map.Contains(c)) water.Add(c);
                }
            }

            System.Random deco = new System.Random(map.Seed * 31 + 7);
            foreach (HexCoord c in water)
            {
                // 땅과 맞닿은 방향(0~5, 60도 단위)을 모아 해안선 타일을 고른다
                int mask = 0;
                int count = 0;
                Vector3 here = ToWorld(c);
                foreach (HexCoord n in c.Neighbors())
                {
                    if (!map.Contains(n)) continue;
                    Vector3 d = ToWorld(n) - here;
                    int dir = Mathf.RoundToInt(Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg / 60f);
                    dir = ((dir % 6) + 6) % 6;
                    mask |= 1 << dir;
                    count++;
                }

                string coast = null;
                float yaw = 0f;
                if (count == 1) coast = FindCoast("tiles/hex_coast_C", new[] { 240f }, mask, out yaw);
                else if (count == 2) coast = FindCoast("tiles/hex_coast_B", new[] { 240f, 300f }, mask, out yaw);
                else if (count >= 3) coast = FindCoast("tiles/hex_coast_B", new[] { 240f, 300f }, mask, out yaw, true);

                if (coast != null)
                {
                    AddWater(ArtLibrary.Spawn(coast, root.transform, here, 1f, yaw, true), here);
                }
                else
                {
                    AddWater(ArtLibrary.Spawn("tiles/hex_water", root.transform, here, 1f, 0f, true), here);
                    if (count == 0 && deco.NextDouble() < 0.22)
                    {
                        string plant = deco.NextDouble() < 0.5 ? "nature/waterlily_A" : (deco.NextDouble() < 0.5 ? "nature/waterplant_A" : "nature/waterlily_B");
                        Vector3 off = new Vector3((float)deco.NextDouble() - 0.5f, -0.2f, (float)deco.NextDouble() - 0.5f) * 0.9f;
                        off.y = -0.2f * ArtLibrary.Scale;
                        ArtLibrary.Spawn(plant, root.transform, here + off, 1f, (float)deco.NextDouble() * 360f, false);
                    }
                }
            }

            // 구름 바다
            Vector3 min, max;
            GetBounds(out min, out max);
            System.Random rng = new System.Random(map.Seed);
            for (int i = 0; i < 26; i++)
            {
                float x = Mathf.Lerp(min.x - 7f, max.x + 7f, (float)rng.NextDouble());
                float z = Mathf.Lerp(min.z - 6f, max.z + 7f, (float)rng.NextDouble());
                bool inside = x > min.x - 3.5f && x < max.x + 3.5f && z > min.z - 3.5f && z < max.z + 3.5f;
                if (inside) continue;
                // 구름은 작고 더 아래로: 화면 가장자리에서 시선을 뺏지 않게
                GameObject cloud = ArtLibrary.Spawn("nature/cloud_big", root.transform, new Vector3(x, -2.4f - (float)rng.NextDouble(), z),
                    0.7f + 0.5f * (float)rng.NextDouble(), (float)rng.NextDouble() * 360f, false);
                if (cloud != null)
                {
                    clouds.Add(cloud.transform);
                    cloudBase.Add(cloud.transform.localPosition);
                }
            }
        }

        /// <summary>
        /// 해안선 타일 회전 찾기: 원본에서 땅이 있는 방향(landAngles)을 돌렸을 때
        /// 실제 땅 방향 마스크와 정확히 일치하는 yaw를 찾는다. 없으면 null.
        /// </summary>
        static string FindCoast(string path, float[] landAngles, int mask, out float yaw, bool allowSubset = false)
        {
            yaw = 0f;
            if (!ArtLibrary.Has(path)) return null;
            for (int r = 0; r < 6; r++)
            {
                float y = r * 60f;
                int m = 0;
                for (int i = 0; i < landAngles.Length; i++)
                {
                    int dir = Mathf.RoundToInt(ArtLibrary.WorldAngle(landAngles[i], y) / 60f) % 6;
                    m |= 1 << dir;
                }
                if (m == mask || (allowSubset && (m & mask) == m))
                {
                    yaw = y;
                    return path;
                }
            }
            return null;
        }

        static void SetDecorActive(TileView v, bool active)
        {
            if (v.Decor == null) return;
            for (int i = 0; i < v.Decor.Length; i++)
            {
                v.Decor[i].SetActive(active);
            }
        }

        static Color TopColorOf(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return new Color(0.22f, 0.50f, 0.25f);
                case TerrainType.Mountain: return new Color(0.56f, 0.52f, 0.47f);
                default: return new Color(0.60f, 0.78f, 0.36f);
            }
        }

        static GameObject AddMesh(GameObject parent, string name, Mesh mesh, Material material, Vector3 localPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
