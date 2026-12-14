using System.Text.RegularExpressions;
using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// IMGUI 그리기 래퍼: 가상 좌표(1280x820 기준)를 받아 실제 픽셀로 바꿔서 그린다.
    /// GUI.matrix로 통째로 확대하면 글자가 뭉개지므로, 좌표와 글자 크기를 각각 배율만큼 키워
    /// 화면 해상도 그대로 선명하게 그린다.
    /// </summary>
    public static class Ui
    {
        public static float S = 1f;

        /// <summary>주아 폰트엔 가운뎃점(·)·곱셈 기호(×)가 없어서 이 폰트로 그릴 땐 바꿔 쓴다.</summary>
        public static Font DisplayFont;

        static string Glyphs(string text, GUIStyle style)
        {
            if (DisplayFont == null || style.font != DisplayFont || string.IsNullOrEmpty(text)) return text;
            return text.Replace("·", " ").Replace("×", "x").Replace("÷", "/");
        }

        static readonly Regex SizeTag = new Regex(@"<size=(\d+)>");

        static Rect R(Rect r)
        {
            return new Rect(Mathf.Round(r.x * S), Mathf.Round(r.y * S), Mathf.Round(r.width * S), Mathf.Round(r.height * S));
        }

        static string T(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<size=") < 0) return text;
            return SizeTag.Replace(text, m => "<size=" + Mathf.RoundToInt(int.Parse(m.Groups[1].Value) * S) + ">");
        }

        static int Push(GUIStyle style)
        {
            int f = style.fontSize;
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt((f > 0 ? f : 14) * S));
            return f;
        }

        public static void Label(Rect r, string text, GUIStyle style)
        {
            int f = Push(style);
            GUI.Label(R(r), T(Glyphs(text, style)), style);
            style.fontSize = f;
        }

        public static void Label(Rect r, GUIContent content, GUIStyle style)
        {
            Label(r, content.text, style);
        }

        public static void Box(Rect r, GUIContent content, GUIStyle style)
        {
            GUI.Box(R(r), content, style);
        }

        public static bool Button(Rect r, string text, GUIStyle style)
        {
            int f = Push(style);
            bool clicked = GUI.Button(R(r), T(Glyphs(text, style)), style);
            style.fontSize = f;
            if (clicked) Sfx.Play(Sfx.Kind.Click);
            return clicked;
        }

        public static bool Button(Rect r, GUIContent content, GUIStyle style)
        {
            return Button(r, content.text ?? "", style);
        }

        public static void DrawTexture(Rect r, Texture tex)
        {
            GUI.DrawTexture(R(r), tex);
        }

        public static void DrawTexture(Rect r, Texture tex, ScaleMode mode)
        {
            GUI.DrawTexture(R(r), tex, mode);
        }
    }
}
