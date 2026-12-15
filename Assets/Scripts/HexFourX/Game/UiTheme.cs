using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// HUD 테마: 색 팔레트 + 코드로 만드는 텍스처(둥근 패널·버튼, 픽셀 아이콘).
    /// 외부 에셋 없이 그레이박스에서도 "게임 UI"처럼 보이게 하는 용도.
    /// </summary>
    public static class UiTheme
    {
        // 팔레트 (다크 네이비 + 골드)
        public static readonly Color Gold = new Color(0.91f, 0.75f, 0.40f);
        public static readonly Color GoldDim = new Color(0.60f, 0.48f, 0.25f);
        public static readonly Color Ink = new Color(0.94f, 0.93f, 0.89f);
        public static readonly Color Muted = new Color(0.64f, 0.68f, 0.76f);
        public static readonly Color Bad = new Color(1.00f, 0.50f, 0.45f);
        public static readonly Color FoodColor = new Color(0.56f, 0.88f, 0.42f);
        public static readonly Color ProdColor = new Color(0.98f, 0.66f, 0.30f);
        public static readonly Color UnitColor = new Color(0.48f, 0.72f, 1.00f);
        public static readonly Color CityColor = new Color(0.92f, 0.90f, 0.84f);
        public static readonly Color ScoreColor = new Color(1.00f, 0.84f, 0.30f);

        public static Texture2D Food;
        public static Texture2D Prod;
        public static Texture2D Unit;
        public static Texture2D City;
        public static Texture2D Score;
        public static Texture2D Pill;
        public static Texture2D Circle;

        static readonly string[] AppleMask =
        {
            "......#.....",
            ".....#......",
            "..###.###...",
            ".#########..",
            "###########.",
            "###########.",
            "###########.",
            "###########.",
            ".#########..",
            "..#######...",
            "...##.##....",
            "............",
        };

        static readonly string[] HammerMask =
        {
            "..########..",
            ".#########..",
            "..########..",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            "....####....",
            "............",
        };

        static readonly string[] ShieldMask =
        {
            "############",
            "############",
            "############",
            "############",
            "############",
            ".##########.",
            ".##########.",
            "..########..",
            "..########..",
            "...######...",
            "....####....",
            ".....##.....",
        };

        static readonly string[] HouseMask =
        {
            ".....##.....",
            "....####....",
            "...######...",
            "..########..",
            ".##########.",
            "############",
            ".##########.",
            ".##########.",
            ".###....###.",
            ".###....###.",
            ".###....###.",
            "............",
        };

        static readonly string[] StarMask =
        {
            ".....##.....",
            ".....##.....",
            "....####....",
            "############",
            ".##########.",
            "..########..",
            "...######...",
            "...######...",
            "..###..###..",
            "..##....##..",
            ".##......##.",
            "............",
        };

        public static void Init()
        {
            if (Food != null) return;
            Food = Icon(AppleMask, FoodColor);
            Prod = Icon(HammerMask, ProdColor);
            Unit = Icon(ShieldMask, UnitColor);
            City = Icon(HouseMask, CityColor);
            Score = Icon(StarMask, ScoreColor);
            Pill = RoundedRect(Color.white, Color.white, 9f, 0f);
            Circle = MakeCircle(64);
        }

        /// <summary>둥근 사각형 텍스처 (GUIStyle.border = 10으로 9-slice 해서 쓴다).</summary>
        public static Texture2D RoundedRect(Color fill, Color border, float radius, float borderWidth)
        {
            const int size = 32;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 둥근 사각형의 부호 거리 (안쪽 음수)
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                    float alpha = Mathf.Clamp01(0.5f - d);
                    float edge = borderWidth > 0f ? Mathf.Clamp01(d + borderWidth + 0.5f) : 0f;
                    Color c = Color.Lerp(fill, border, edge);
                    c.a *= alpha;
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        /// <summary>안티에일리어싱된 원 (작은 점·체크·스위치 손잡이용).</summary>
        static Texture2D MakeCircle(int size)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - (c - 1f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d)));
                }
            }
            t.Apply();
            return t;
        }

        /// <summary>문자열 마스크로 픽셀 아이콘을 만든다 ('#' = 채움). 테두리에 어두운 외곽선을 넣는다.</summary>
        static Texture2D Icon(string[] rows, Color color)
        {
            int h = rows.Length;
            int w = rows[0].Length;
            Texture2D t = new Texture2D(w + 2, h + 2, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Point;

            Color outline = new Color(0.02f, 0.03f, 0.05f, 0.85f);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color light = Color.Lerp(color, Color.white, 0.35f);

            for (int ty = 0; ty < h + 2; ty++)
            {
                for (int tx = 0; tx < w + 2; tx++)
                {
                    int mx = tx - 1;
                    int my = h - ty; // 텍스처는 아래에서 위로
                    Color c;
                    if (Filled(rows, mx, my))
                    {
                        // 윗부분을 살짝 밝게 해서 입체감
                        c = Filled(rows, mx, my - 1) ? color : light;
                    }
                    else if (Filled(rows, mx - 1, my) || Filled(rows, mx + 1, my) || Filled(rows, mx, my - 1) || Filled(rows, mx, my + 1))
                    {
                        c = outline;
                    }
                    else
                    {
                        c = clear;
                    }
                    t.SetPixel(tx, ty, c);
                }
            }
            t.Apply();
            return t;
        }

        static bool Filled(string[] rows, int x, int y)
        {
            if (y < 0 || y >= rows.Length) return false;
            if (x < 0 || x >= rows[y].Length) return false;
            return rows[y][x] == '#';
        }
    }
}
