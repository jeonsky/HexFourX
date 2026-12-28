using System.Collections.Generic;
using HexFourX.Core;
using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 영토 경계선 (문명 스타일).
    /// 도시가 자원을 거두는 범위(도시 + 주변 1칸)를 그 진영의 영토로 보고,
    /// 다른 진영·무주지와 맞닿는 변에만 팀 컬러 띠를 그린다. 띠 안쪽으로 은은한 빛이 번지고, 영토 전체엔 아주 옅은 색이 깔린다.
    ///
    /// 영토가 겹치면 먼저 세운 도시가 가져간다. 적 영토는 내가 탐험한 칸만 보인다(안개 속 정보가 새지 않게).
    /// 메쉬 하나 + 정점 색(Sprites/Default)이라 진영이 몇이든 드로우콜 1회.
    /// </summary>
    public sealed class TerritoryView : MonoBehaviour
    {
        // 팀 컬러 (유닛 원판·깃발과 같은 계열)
        public static readonly Color MineColor = new Color(0.32f, 0.64f, 1.00f);
        public static readonly Color EnemyColor = new Color(1.00f, 0.36f, 0.30f);

        const float Outer = 0.965f;   // 띠 바깥 (헥스 반지름 대비)
        const float Inner = 0.885f;   // 띠 안쪽
        const float Glow = 0.70f;     // 안쪽 빛 번짐 끝
        const float BandAlpha = 0.95f;
        const float GlowAlpha = 0.38f;
        const float FillAlpha = 0.07f;

        Mesh mesh;
        MeshRenderer meshRenderer;
        int signature = int.MinValue;
        float surfaceY = 0.05f;

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> tris = new List<int>();
        readonly Dictionary<HexCoord, int> owner = new Dictionary<HexCoord, int>();
        readonly Dictionary<HexCoord, int> ownerDist = new Dictionary<HexCoord, int>();

        public void Init(float surface)
        {
            surfaceY = surface;
            if (mesh != null) return;
            mesh = new Mesh();
            mesh.name = "Territory";
            MeshFilter mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            m.renderQueue = 3010;
            meshRenderer.sharedMaterial = m;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        public void Clear()
        {
            signature = int.MinValue;
            if (mesh != null) mesh.Clear();
        }

        /// <summary>도시·소유자·탐험 범위가 바뀌었을 때만 다시 만든다.</summary>
        public void Sync(GameState s)
        {
            if (mesh == null || s == null) return;
            PlayerState viewer = s.Players[GameState.ViewerPlayer];
            int sig = 17;
            for (int i = 0; i < s.Cities.Count; i++)
            {
                HexCity c = s.Cities[i];
                sig = sig * 31 + c.Id;
                sig = sig * 31 + c.Owner;
                sig = sig * 31 + c.Pos.GetHashCode();
            }
            sig = sig * 31 + viewer.Explored.Count;
            if (sig == signature) return;
            signature = sig;
            Rebuild(s, viewer);
        }

        void Rebuild(GameState s, PlayerState viewer)
        {
            owner.Clear();
            ownerDist.Clear();
            for (int i = 0; i < s.Cities.Count; i++)
            {
                HexCity c = s.Cities[i];
                foreach (HexCoord t in c.Pos.Range(1))
                {
                    if (!s.Map.Contains(t)) continue;
                    int d = t.Equals(c.Pos) ? 0 : 1;
                    int prev;
                    // 더 가까운 도시가 가져가고, 같으면 먼저 세운 도시 유지
                    if (ownerDist.TryGetValue(t, out prev) && prev <= d) continue;
                    owner[t] = c.Owner;
                    ownerDist[t] = d;
                }
            }

            verts.Clear(); colors.Clear(); tris.Clear();
            float y = surfaceY + 0.012f;

            foreach (KeyValuePair<HexCoord, int> kv in owner)
            {
                HexCoord c = kv.Key;
                int own = kv.Value;
                bool mine = own == GameState.ViewerPlayer;
                if (!mine && !viewer.Explored.Contains(c)) continue;

                Color team = mine ? MineColor : EnemyColor;
                Vector3 center = HexMapView.ToWorld(c);
                center.y = y;

                // 옅은 바닥 색
                AddFan(center, 1f, Alpha(team, FillAlpha));

                for (int e = 0; e < 6; e++)
                {
                    Vector3 a = Corner(e), b = Corner((e + 1) % 6);
                    Vector3 mid = (a + b) * 0.5f;
                    HexCoord nb = HexMapView.FromWorld(new Vector3(center.x + mid.x * 2f, 0f, center.z + mid.z * 2f));
                    int other;
                    bool sameSide = owner.TryGetValue(nb, out other) && other == own;
                    if (sameSide) continue;

                    // 띠 (바깥~안쪽, 진한 팀 컬러)
                    Quad(center, a, b, Outer, Inner, Alpha(team, BandAlpha), Alpha(team, BandAlpha));
                    // 안쪽 빛 번짐
                    Quad(center, a, b, Inner, Glow, Alpha(team, GlowAlpha), Alpha(team, 0f));
                }
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        static Color Alpha(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        static Vector3 Corner(int i)
        {
            float x, z;
            HexLayout.Corner(i, HexMapView.HexSize, out x, out z);
            return new Vector3(x, 0f, z);
        }

        void AddFan(Vector3 center, float radius, Color col)
        {
            int start = verts.Count;
            verts.Add(center);
            colors.Add(col);
            for (int i = 0; i < 6; i++)
            {
                verts.Add(center + Corner(i) * radius);
                colors.Add(col);
            }
            for (int i = 0; i < 6; i++)
            {
                tris.Add(start);
                tris.Add(start + 1 + (i + 1) % 6);
                tris.Add(start + 1 + i);
            }
        }

        /// <summary>한 변을 따라 바깥 반지름 r0 ~ 안쪽 r1 사이 사다리꼴 (이웃 변과 모서리가 자연스럽게 맞물린다).</summary>
        void Quad(Vector3 center, Vector3 a, Vector3 b, float r0, float r1, Color c0, Color c1)
        {
            int i = verts.Count;
            verts.Add(center + a * r0); colors.Add(c0);
            verts.Add(center + b * r0); colors.Add(c0);
            verts.Add(center + b * r1); colors.Add(c1);
            verts.Add(center + a * r1); colors.Add(c1);
            // Sprites/Default는 양면(Cull Off)이라 한 번만 그린다 (두 번 그리면 투명도가 겹쳐 진해짐)
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
        }
    }
}
