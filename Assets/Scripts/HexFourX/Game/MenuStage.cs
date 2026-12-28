using System.Collections.Generic;
using HexFourX.Core;
using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 메인 화면 키아트 무대 (엔진 안에서 연출하는 키 비주얼).
    /// 맵 남쪽 바다에 작은 섬을 띄우고, 세 종족 영웅을 각자의 선호 지형 소품과 함께 세운다.
    /// 카메라는 낮은 눈높이에서 영웅 너머로 맵 전체를 바라보며 천천히 다가간다.
    ///
    /// 나중에 캐릭터를 직접 만든 모델로 바꿀 때는 SpawnHero()의 모델 생성 한 줄만 바꾸면 된다.
    /// </summary>
    public sealed class MenuStage : MonoBehaviour
    {
        GameObject root;
        Vector3 origin;
        float time;

        readonly List<Renderer> groundR = new List<Renderer>();
        readonly List<Renderer> treeR = new List<Renderer>();
        readonly List<Renderer> rockR = new List<Renderer>();
        Renderer[] groundArr, treeArr, rockArr;

        readonly List<CharacterAnimator> heroes = new List<CharacterAnimator>();
        float nextCheer;
        int cheerIndex;

        public Vector3 Origin { get { return origin; } }
        public bool Active { get { return root != null && root.activeSelf; } }

        /// <summary>메뉴용 맵이 만들어진 뒤 호출. 맵 남쪽 바깥에 무대를 짓는다.</summary>
        public void Build(GameMap map, HexMapView view, Vector3 min, Vector3 max)
        {
            Clear();
            if (!ArtLibrary.Available) return;

            root = new GameObject("MenuStage");
            root.transform.SetParent(transform, false);
            float cx = (min.x + max.x) * 0.5f;
            origin = new Vector3(cx, 0f, min.z - 8.2f);

            // ── 섬과 바다: 무대 섬 19칸 + 맵 해안선까지 이어지는 바다 ──
            HashSet<HexCoord> ring = new HashSet<HexCoord>();
            IList<HexTile> tiles = map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                foreach (HexCoord c in tiles[i].Coord.Range(2)) ring.Add(c);
            }

            HexCoord center = HexMapView.FromWorld(origin);
            origin = HexMapView.ToWorld(center);
            HashSet<HexCoord> island = new HashSet<HexCoord>(center.Range(2));

            HashSet<HexCoord> done = new HashSet<HexCoord>();
            for (float z = origin.z - 5f; z <= min.z; z += 0.75f)
            {
                for (float x = cx - 17f; x <= cx + 17f; x += 0.75f)
                {
                    HexCoord c = HexMapView.FromWorld(new Vector3(x, 0f, z));
                    if (!done.Add(c) || ring.Contains(c) || map.Contains(c)) continue;
                    Vector3 p = HexMapView.ToWorld(c);
                    if (island.Contains(c))
                    {
                        GameObject g = ArtLibrary.Spawn("tiles/hex_grass", root.transform, p, 1f, 0f, true);
                        Collect(g, groundR);
                    }
                    else
                    {
                        view.RegisterWater(ArtLibrary.Spawn("tiles/hex_water", root.transform, p, 1f, 0f, true), p);
                    }
                }
            }

            // ── 영웅 세 명: 인간(평지) · 엘프(숲) · 드워프(산) ──
            Vector3 camPos = CameraPose(0f, out _);
            SpawnHero(Race.Human, new Vector3(-1.25f, 0f, 0.05f), camPos);
            SpawnHero(Race.Elf, new Vector3(0f, 0f, 0.45f), camPos);
            SpawnHero(Race.Dwarf, new Vector3(1.25f, 0f, 0.05f), camPos);

            // ── 종족별 소품: 선호 지형이 한눈에 보이게 ──
            // 인간: 풍차 + 파란 깃발 (평지·농경)
            Prop("buildings/building_windmill_blue", new Vector3(-2.75f, 0f, 1.55f), 0.95f, 25f, null);
            Prop("props/flag_blue", new Vector3(-1.85f, 0f, 0.85f), 1.0f, 200f, null);
            Prop("props/sack", new Vector3(-2.05f, 0f, -0.35f), 1.0f, 30f, null);
            // 엘프: 숲
            Prop("nature/trees_A_medium", new Vector3(0.15f, 0f, 2.15f), 1.0f, 40f, treeR);
            Prop("nature/tree_single_B", new Vector3(-0.85f, 0f, 1.65f), 1.0f, 110f, treeR);
            Prop("nature/tree_single_A", new Vector3(0.95f, 0f, 1.75f), 0.9f, 200f, treeR);
            // 드워프: 산 + 빨간 깃발 + 돌무더기
            Prop("nature/mountain_C_grass", new Vector3(2.85f, 0f, 1.75f), 0.75f, 300f, rockR);
            Prop("props/flag_red", new Vector3(1.85f, 0f, 0.85f), 1.0f, 160f, null);
            Prop("props/resource_stone", new Vector3(2.15f, 0f, -0.3f), 1.0f, 200f, rockR);
            // 앞쪽 소품
            Prop("props/barrel", new Vector3(-0.75f, 0f, -0.75f), 0.9f, 15f, null);
            Prop("props/crate_A_small", new Vector3(0.8f, 0f, -0.8f), 0.9f, 35f, null);
            Prop("nature/rock_single_A", new Vector3(-2.6f, 0f, 0.45f), 1.0f, 0f, rockR);

            groundArr = groundR.ToArray();
            treeArr = treeR.ToArray();
            rockArr = rockR.ToArray();
            time = 0f;
            nextCheer = 3.5f;
        }

        void SpawnHero(Race race, Vector3 local, Vector3 camPos)
        {
            GameObject holder = new GameObject("Hero " + race);
            holder.transform.SetParent(root.transform, false);
            holder.transform.position = origin + local;

            // ★ 직접 만든 캐릭터로 바꿀 때는 이 한 줄만 교체
            GameObject model = ArtLibrary.SpawnUnitModel(race, GameData.UniqueUnit(race), holder.transform, 1.05f);
            if (model == null) return;

            // 모델은 안쪽에서 이미 180° 돌아가 있다(PieceViews와 같은 규칙: 홀더는 바라볼 방향의 "반대"를 향한다)
            Vector3 look = holder.transform.position - camPos;
            look.y = 0f;
            // 카메라를 정면으로 보지 않고 살짝 비껴 서야 "포즈" 같다
            float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg + (local.x < -0.1f ? 14f : local.x > 0.1f ? -14f : 0f);
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            CharacterAnimator anim = model.GetComponent<CharacterAnimator>();
            if (anim != null) heroes.Add(anim);
        }

        void Prop(string path, Vector3 local, float scale, float yaw, List<Renderer> into)
        {
            GameObject go = ArtLibrary.Spawn(path, root.transform, origin + local, scale, yaw, false);
            if (go != null && into != null) Collect(go, into);
        }

        static void Collect(GameObject go, List<Renderer> into)
        {
            if (go == null) return;
            into.AddRange(go.GetComponentsInChildren<Renderer>(true));
        }

        /// <summary>
        /// 카메라 위치·시선. 처음 7초 동안 천천히 다가가고(돌리 인), 그 뒤엔 아주 느리게 좌우로 흔들린다.
        /// </summary>
        public Vector3 CameraPose(float t, out Quaternion rotation)
        {
            float intro = Mathf.Clamp01(t / 7f);
            intro = 1f - Mathf.Pow(1f - intro, 3f);
            float dist = Mathf.Lerp(9.2f, 7.2f, intro);
            float sway = Mathf.Sin(t * 0.11f) * 0.7f;
            // 왼쪽은 메뉴 자리라서, 카메라를 왼쪽으로 옮겨 영웅들이 화면 가운데~오른쪽에 오게 한다
            const float compose = -1.6f;
            Vector3 pos = origin + new Vector3(compose + sway, Mathf.Lerp(3.0f, 2.35f, intro) + Mathf.Sin(t * 0.17f) * 0.08f, -dist);
            Vector3 target = origin + new Vector3(compose + sway * 0.35f, 1.05f, 3.2f);
            rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            return pos;
        }

        /// <summary>메뉴 화면 동안 매 프레임 호출: 카메라 연출 + 영웅 환호 + 계절 색.</summary>
        public void Tick(float dt, Camera cam, SeasonVisuals fx)
        {
            if (!Active) return;
            time += dt;

            if (cam != null)
            {
                Quaternion rot;
                cam.transform.position = CameraPose(time, out rot);
                cam.transform.rotation = rot;
            }

            if (heroes.Count > 0 && time >= nextCheer)
            {
                CharacterAnimator a = heroes[cheerIndex % heroes.Count];
                if (a != null) a.Cheer();
                cheerIndex += 1 + Random.Range(0, 2);
                nextCheer = time + Random.Range(4.5f, 8f);
            }

            if (fx != null)
            {
                SeasonLook l = fx.Current;
                ArtLibrary.Tint(groundArr, l.GroundMul, l.GroundAdd);
                ArtLibrary.Tint(treeArr, l.TreeMul, l.TreeAdd);
                ArtLibrary.Tint(rockArr, l.RockMul, l.RockAdd);
            }
        }

        /// <summary>처음부터 다시 연출 (타이틀로 돌아올 때).</summary>
        public void Restart()
        {
            time = 0f;
            nextCheer = 3.5f;
        }

        public void Show(bool on)
        {
            if (root != null) root.SetActive(on);
        }

        public void Clear()
        {
            if (root != null) Destroy(root);
            root = null;
            groundR.Clear(); treeR.Clear(); rockR.Clear();
            heroes.Clear();
        }
    }
}
