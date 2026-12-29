using System.Collections.Generic;
using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 판타지 UI 스킨 (금테 패널·카드·바·버튼).
    ///
    /// IMGUI 기본 9-slice는 테두리를 픽셀 그대로 그려서 화면 배율(Ui.S)이 바뀌면 테두리 두께가 달라진다.
    /// 여기서는 9조각을 직접 그려서 테두리도 배율에 맞춰 커지게 한다 (어느 해상도에서도 같은 모양).
    ///
    /// 텍스처는 Resources/HexArt/UI/*.png.bytes (PNG 원본을 그대로 읽어 압축·밉맵 없이 선명하게 쓴다).
    /// GUIStyle에 스킨을 등록해 두면 Ui.Box / Ui.Button이 알아서 스킨으로 그린다 → 호출하는 쪽 코드는 그대로.
    /// </summary>
    public static class UiSkin
    {
        public sealed class Skin
        {
            public Texture2D Normal, Hover, Active;
            public int TexBorder;      // 텍스처 안 테두리 폭 (px)
            public float DrawBorder;   // 화면에 그릴 테두리 폭 (가상 좌표, Ui.S가 곱해진다)
        }

        static readonly Dictionary<GUIStyle, Skin> skins = new Dictionary<GUIStyle, Skin>();
        public static bool Available { get; private set; }

        public static Texture2D Load(string name)
        {
            TextAsset ta = Resources.Load<TextAsset>("HexArt/UI/" + name);
            if (ta == null) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(ta.bytes);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.name = name;
            return t;
        }

        /// <summary>스타일에 스킨을 붙인다. 스타일 자체의 배경은 지워서 글자만 그리게 한다.</summary>
        public static bool Register(GUIStyle style, string normal, string hover, string active, int texBorder, float drawBorder)
        {
            Texture2D n = Load(normal);
            if (n == null) return false;
            Skin k = new Skin();
            k.Normal = n;
            k.Hover = hover != null ? (Load(hover) ?? n) : n;
            k.Active = active != null ? (Load(active) ?? n) : n;
            k.TexBorder = texBorder;
            k.DrawBorder = drawBorder;
            skins[style] = k;
            style.normal.background = null;
            style.hover.background = null;
            style.active.background = null;
            style.focused.background = null;
            Available = true;
            return true;
        }

        public static Skin Get(GUIStyle style)
        {
            Skin k;
            return style != null && skins.TryGetValue(style, out k) ? k : null;
        }

        /// <summary>9조각 그리기 (픽셀 좌표). 테두리는 상자 크기의 절반을 넘지 않게 줄인다.</summary>
        public static void NineSlice(Rect r, Texture2D tex, int texBorder, float border)
        {
            if (tex == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            float b = Mathf.Round(Mathf.Min(border, r.width * 0.5f, r.height * 0.5f));
            float tw = tex.width, th = tex.height;
            float u = texBorder / tw, v = texBorder / th;

            float[] xs = { r.x, r.x + b, r.xMax - b, r.xMax };
            float[] ys = { r.y, r.y + b, r.yMax - b, r.yMax };
            float[] us = { 0f, u, 1f - u, 1f };
            float[] vs = { 1f, 1f - v, v, 0f }; // 텍스처 v는 아래가 0

            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float w = xs[i + 1] - xs[i], h = ys[j + 1] - ys[j];
                    if (w <= 0.01f || h <= 0.01f) continue;
                    Rect coords = new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]);
                    GUI.DrawTextureWithTexCoords(new Rect(xs[i], ys[j], w, h), tex, coords, true);
                }
            }
        }
    }
}
