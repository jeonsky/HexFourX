using System.Collections.Generic;
using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// HUD (IMGUI). 가상 좌표로 그리고 화면 크기에 맞춰 배율을 적용한다.
    /// 테마(색·텍스처·아이콘)는 UiTheme.cs.
    /// </summary>
    public sealed partial class GameController
    {
        struct UiLayout
        {
            public float S;
            public float W;
            public float H;
            public Rect Top;
            public Rect Left;
            public Rect Log;
            public Rect EndTurn;
            public Rect NextUnit;
            public Rect ZoomIn;
            public Rect ZoomOut;
            public Rect TileInfo;
        }

        const float TopH = 48f;

        Font font;
        Font displayFont;
        GUIStyle numberStyle;
        static GUIStyle pillBox;
        GUIStyle labelStyle;
        GUIStyle smallStyle;
        GUIStyle titleStyle;
        GUIStyle bigStyle;
        GUIStyle centerStyle;
        GUIStyle shadowStyle;
        GUIStyle panelStyle;
        GUIStyle barStyle;
        GUIStyle modalStyle;   // 큰 팝업(종족 선택·게임 방법·설정·제작진·결과): 모서리 장식이 있는 금테
        GUIStyle buttonStyle;
        GUIStyle primaryStyle;
        GUIStyle cardStyle;

        // 턴/계절 전환 배너
        string bannerTitle = "";
        string bannerSub = "";
        Color bannerColor = Color.white;
        float bannerTimer;
        int bannerTurn = -1;
        const float BannerDuration = 1.8f;

        static UiLayout MakeLayout()
        {
            UiLayout l = new UiLayout();
            l.S = Mathf.Clamp(Screen.height / 820f, 0.6f, 2.5f);
            l.W = Screen.width / l.S;
            l.H = Screen.height / l.S;
            l.Top = new Rect(8f, 8f, l.W - 16f, TopH);
            l.Left = new Rect(10f, l.H - 10f - 290f, 344f, 290f);
            l.Log = new Rect(l.W - 10f - 330f, TopH + 18f, 330f, 100f);
            // 웹(itch.io)은 오른쪽 아래 구석을 전체 화면 버튼이 가려서 오른쪽 버튼들을 조금 올린다
            float bottom = IsWeb ? 54f : 10f;
            l.EndTurn = new Rect(l.W - 10f - 220f, l.H - bottom - 64f, 220f, 64f);
            l.NextUnit = new Rect(l.W - 10f - 220f, l.H - bottom - 64f - 8f - 36f, 220f, 36f);
            l.ZoomOut = new Rect(l.NextUnit.x, l.NextUnit.y - 8f - 40f, 106f, 40f);
            l.ZoomIn = new Rect(l.NextUnit.x + 114f, l.NextUnit.y - 8f - 40f, 106f, 40f);
            l.TileInfo = new Rect((l.W - 460f) * 0.5f, l.H - 10f - 80f, 460f, 80f);
            return l;
        }

        /// <summary>마우스가 클릭 가능한 HUD 위에 있는지 (월드 클릭을 막는 데 쓴다).</summary>
        bool IsOverUi(Vector2 mouse)
        {
            if (mode != Mode.Playing) return true;
            if (state != null && state.GameOver) return true;

            UiLayout l = MakeLayout();
            Vector2 p = new Vector2(mouse.x / l.S, (Screen.height - mouse.y) / l.S);
            return l.Top.Contains(p) || leftRect.Contains(p) || advisorRect.Contains(p) || tutorialRect.Contains(p) || summaryRect.Contains(p) || l.EndTurn.Contains(p) || l.NextUnit.Contains(p) || l.ZoomIn.Contains(p) || l.ZoomOut.Contains(p);
        }

        void ShowBanner(string title, string sub, Color color)
        {
            bannerTitle = title;
            bannerSub = sub;
            bannerColor = color;
            bannerTimer = BannerDuration;
        }

        /// <summary>내 차례가 새로 시작되면 배너를 띄운다 (계절 첫 턴이면 계절 배너).</summary>
        void CheckTurnBanner()
        {
            if (state == null || state.GameOver || aiPending || !state.IsViewerTurn) return;
            if (bannerTurn == state.Turn) return;
            bannerTurn = state.Turn;

            SeasonStats ss = GameData.SeasonOf(state.CurrentSeason);
            bool seasonStart = (state.Turn - 1) % GameData.TurnsPerSeason == 0;
            Sfx.Play(seasonStart ? Sfx.Kind.Season : Sfx.Kind.Turn);
            bool seasonEnd = state.Turn % GameData.TurnsPerSeason == 0 && state.Turn < GameData.TotalTurns;
            if (seasonStart)
                ShowBanner(ss.Name + "이 왔습니다", "턴 " + state.Turn + "/" + GameData.TotalTurns + "  ·  " + ss.Description, SeasonColor(state.CurrentSeason));
            else if (seasonEnd)
            {
                Season next = (Season)((int)state.CurrentSeason + 1);
                SeasonStats ns = GameData.SeasonOf(next);
                ShowBanner("다음 턴부터 " + ns.Name, "턴 " + state.Turn + "/" + GameData.TotalTurns + "  ·  " + ns.Description + " · 미리 대비하세요", SeasonColor(next));
            }
            else
                ShowBanner("내 차례", "턴 " + state.Turn + "/" + GameData.TotalTurns + "  ·  " + ss.Name, UiTheme.Gold);
        }

        void OnGUI()
        {
            EnsureStyles();
            GUI.color = Color.white; // 팝업 페이드가 남긴 투명도가 다음 프레임에 새지 않게

            UiLayout l = MakeLayout();
            Ui.S = l.S;

            if (mode == Mode.Title)
            {
                DrawTitle(l);
                return;
            }
            if (mode == Mode.Menu)
            {
                DrawMenu(l);
                return;
            }
            if (state == null) return;

            DrawWorldLabels(l);
            DrawPopups(l);
            DrawTopBar(l);
            if (tutorialStep >= 0) DrawTutorial(l);
            else DrawAdvisor(l);
            DrawAiSummary(l);
            DrawPathPreview(l);
            DrawLeftPanel(l);
            DrawLog(l);
            DrawTileInfo(l);
            DrawEndTurn(l);

            if (aiPending) DrawAiIndicator(l);
            if (bannerTimer > 0f) DrawBanner(l);
            if (toastTimer > 0f) DrawToast(l);
            if (state.GameOver) DrawGameOver(l);
        }

        // ───────────────────────── 스타일 ─────────────────────────

        static GUIStyle BoxStyle(Texture2D tex)
        {
            GUIStyle s = new GUIStyle();
            s.normal.background = tex;
            s.border = new RectOffset(10, 10, 10, 10);
            return s;
        }

        static GUIStyle ButtonStyleOf(Font f, Color fill, Color hover, Color active, Color border, Color text)
        {
            GUIStyle s = new GUIStyle();
            s.font = f;
            s.fontSize = 14;
            s.fontStyle = FontStyle.Normal;
            s.richText = true;
            s.wordWrap = true;
            s.alignment = TextAnchor.MiddleCenter;
            s.border = new RectOffset(10, 10, 10, 10);
            s.normal.background = UiTheme.RoundedRect(fill, border, 8f, 1.3f);
            s.hover.background = UiTheme.RoundedRect(hover, Color.Lerp(border, Color.white, 0.4f), 8f, 1.3f);
            s.active.background = UiTheme.RoundedRect(active, border, 8f, 1.3f);
            s.focused.background = s.normal.background;
            s.normal.textColor = text;
            s.hover.textColor = text;
            s.active.textColor = text;
            s.focused.textColor = text;
            return s;
        }

        void EnsureStyles()
        {
            if (labelStyle != null) return;

            UiTheme.Init();
            // 본문: 나눔고딕 Bold / 제목·버튼·숫자: 주아 (둘 다 OFL, HexArt/Fonts). 없으면 OS 폰트.
            font = Resources.Load<Font>("HexArt/Fonts/NanumGothic-Bold");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Apple SD Gothic Neo", "Malgun Gothic", "NanumGothic", "Noto Sans CJK KR", "Arial" }, 16);
            }
            displayFont = Resources.Load<Font>("HexArt/Fonts/Jua-Regular");
            if (displayFont == null) displayFont = font;
            Ui.DisplayFont = displayFont != font ? displayFont : null;

            labelStyle = new GUIStyle();
            labelStyle.font = font;
            labelStyle.fontSize = 15;
            labelStyle.richText = true;
            labelStyle.wordWrap = false;
            labelStyle.alignment = TextAnchor.MiddleLeft;
            labelStyle.normal.textColor = UiTheme.Ink;

            smallStyle = new GUIStyle(labelStyle);
            smallStyle.fontSize = 13;
            smallStyle.alignment = TextAnchor.UpperLeft;
            smallStyle.normal.textColor = UiTheme.Muted;

            titleStyle = new GUIStyle(labelStyle);
            titleStyle.font = displayFont;
            titleStyle.fontSize = 19;
            titleStyle.normal.textColor = UiTheme.Gold;

            bigStyle = new GUIStyle(labelStyle);
            bigStyle.font = displayFont;
            bigStyle.fontSize = 38;
            bigStyle.alignment = TextAnchor.MiddleCenter;

            centerStyle = new GUIStyle(labelStyle);
            centerStyle.alignment = TextAnchor.MiddleCenter;

            numberStyle = new GUIStyle(labelStyle);
            numberStyle.font = displayFont;
            numberStyle.fontSize = 18;

            pillBox = new GUIStyle();
            pillBox.normal.background = UiTheme.Pill;
            pillBox.border = new RectOffset(9, 9, 9, 9);

            shadowStyle = new GUIStyle(labelStyle);
            shadowStyle.font = displayFont;
            shadowStyle.richText = false;
            shadowStyle.alignment = TextAnchor.MiddleCenter;

            panelStyle = BoxStyle(UiTheme.RoundedRect(new Color(0.07f, 0.085f, 0.125f, 0.92f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.55f), 9f, 1.3f));
            barStyle = BoxStyle(UiTheme.RoundedRect(new Color(0.05f, 0.06f, 0.09f, 0.94f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.40f), 9f, 1.3f));
            cardStyle = BoxStyle(UiTheme.RoundedRect(new Color(0.11f, 0.13f, 0.18f, 0.96f), new Color(1f, 1f, 1f, 0.12f), 9f, 1.3f));

            buttonStyle = ButtonStyleOf(displayFont,
                new Color(0.17f, 0.23f, 0.34f), new Color(0.24f, 0.32f, 0.47f), new Color(0.12f, 0.16f, 0.25f),
                UiTheme.GoldDim, UiTheme.Ink);
            primaryStyle = ButtonStyleOf(displayFont,
                new Color(0.60f, 0.43f, 0.15f), new Color(0.74f, 0.54f, 0.20f), new Color(0.48f, 0.34f, 0.12f),
                new Color(1f, 0.88f, 0.55f), Color.white);
            primaryStyle.fontSize = 17;
            modalStyle = BoxStyle(UiTheme.RoundedRect(new Color(0.07f, 0.085f, 0.125f, 0.95f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.7f), 9f, 1.5f));

            // ── 판타지 스킨 (텍스처가 있으면 위 단색 상자 대신 금테 9-slice로 그린다) ──
            UiSkin.Register(modalStyle, "ui_panel", null, null, 64, 26f);
            UiSkin.Register(panelStyle, "ui_frame", null, null, 48, 11f);
            UiSkin.Register(cardStyle, "ui_card", null, null, 48, 11f);
            UiSkin.Register(barStyle, "ui_bar", null, null, 48, 11f);
            if (UiSkin.Register(buttonStyle, "ui_btn_secondary_normal", "ui_btn_secondary_hover", "ui_btn_secondary_active", 28, 13f))
            {
                buttonStyle.padding = new RectOffset(14, 14, 2, 4);
            }
            if (UiSkin.Register(primaryStyle, "ui_btn_primary_normal", "ui_btn_primary_hover", "ui_btn_primary_active", 28, 13f))
            {
                // 밝은 금색 버튼엔 어두운 글자가 더 또렷하다
                Color ink = new Color(0.25f, 0.14f, 0.05f);
                primaryStyle.normal.textColor = ink;
                primaryStyle.hover.textColor = ink;
                primaryStyle.active.textColor = ink;
                primaryStyle.padding = new RectOffset(14, 14, 2, 4);
            }
        }

        static void Fill(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * prev.a); // 바깥 페이드(GUI.color 투명도)를 존중
            Ui.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        /// <summary>둥근 사각형 (9-slice라 길게 늘려도 모서리가 찌그러지지 않는다). 작은 건 원으로.</summary>
        static void PillRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * prev.a);
            if (pillBox == null || r.width < 20f || r.height < 20f) Ui.DrawTexture(r, UiTheme.Circle != null ? UiTheme.Circle : UiTheme.Pill);
            else Ui.Box(r, GUIContent.none, pillBox);
            GUI.color = prev;
        }

        static void IconAt(Rect r, Texture2D icon)
        {
            Ui.DrawTexture(r, icon);
        }

        void ShadowLabel(Rect r, string text, Color color, int size)
        {
            shadowStyle.fontSize = size;
            shadowStyle.fontStyle = FontStyle.Normal;
            shadowStyle.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.85f);
            Ui.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, shadowStyle);
            shadowStyle.normal.textColor = color;
            Ui.Label(r, text, shadowStyle);
        }

        /// <summary>아이콘 + 값 묶음. 그린 폭을 돌려준다.</summary>
        float Chip(float x, float y, Texture2D icon, string text)
        {
            IconAt(new Rect(x, y + 3f, 18f, 18f), icon);
            GUIContent c = new GUIContent(text);
            float w = numberStyle.CalcSize(c).x;
            Ui.Label(new Rect(x + 23f, y, w + 4f, 24f), c, numberStyle);
            return 23f + w + 4f;
        }

        void Panel(Rect r, string title)
        {
            Ui.Box(r, GUIContent.none, panelStyle);
            if (string.IsNullOrEmpty(title)) return;
            Ui.Label(new Rect(r.x + 14f, r.y + 8f, r.width - 28f, 24f), title, titleStyle);
            Fill(new Rect(r.x + 14f, r.y + 35f, r.width - 28f, 1f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.35f));
        }

        static string Hex(Color c)
        {
            return ColorUtility.ToHtmlStringRGB(c);
        }

        static Color SeasonColor(Season s)
        {
            switch (s)
            {
                case Season.Spring: return new Color(0.58f, 0.92f, 0.55f);
                case Season.Summer: return new Color(1.00f, 0.86f, 0.38f);
                case Season.Autumn: return new Color(1.00f, 0.60f, 0.30f);
                default: return new Color(0.68f, 0.84f, 1.00f);
            }
        }

        static float Pulse(float speed)
        {
            return 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);
        }

        // ───────────────────────── 상단 바 ─────────────────────────

        void DrawTopBar(UiLayout l)
        {
            Rect r = l.Top;
            Ui.Box(r, GUIContent.none, barStyle);

            Season season = state.CurrentSeason;
            SeasonStats ss = GameData.SeasonOf(season);
            Color sc = SeasonColor(season);

            // 계절 배지
            Rect badge = new Rect(r.x + 10f, r.y + 9f, 92f, 30f);
            PillRect(badge, sc);
            centerStyle.normal.textColor = new Color(0.08f, 0.09f, 0.12f);
            centerStyle.fontStyle = FontStyle.Normal;
            Ui.Label(badge, ss.Name, centerStyle);
            centerStyle.normal.textColor = UiTheme.Ink;
            centerStyle.fontStyle = FontStyle.Normal;

            // 턴 + 20칸 계절 진행 바
            float x = badge.xMax + 12f;
            Ui.Label(new Rect(x, r.y + 4f, 120f, 22f), "<b>턴 " + state.Turn + "</b><color=#" + Hex(UiTheme.Muted) + "> / " + GameData.TotalTurns + "</color>", labelStyle);
            float segW = 9f;
            float gap = 2f;
            for (int t = 1; t <= GameData.TotalTurns; t++)
            {
                Season st = (Season)((t - 1) / GameData.TurnsPerSeason);
                Color c = SeasonColor(st);
                Rect seg = new Rect(x + (t - 1) * (segW + gap) + ((t - 1) / GameData.TurnsPerSeason) * 3f, r.y + 30f, segW, 7f);
                if (t < state.Turn) c = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.9f);
                else if (t > state.Turn) c = new Color(c.r, c.g, c.b, 0.22f);
                if (t == state.Turn)
                {
                    Fill(new Rect(seg.x - 1f, seg.y - 2f, seg.width + 2f, seg.height + 4f), Color.white);
                }
                Fill(seg, c);
            }
            x += GameData.TotalTurns * (segW + gap) + 9f + 14f;

            // 계절 효과 (+ 계절 마지막 턴이면 다음 계절 예고)
            string seasonText = "<color=#" + Hex(sc) + ">" + ss.Description + "</color>";
            if (state.Turn % GameData.TurnsPerSeason == 0 && state.Turn < GameData.TotalTurns)
            {
                Season next = (Season)((int)season + 1);
                seasonText += "   <color=#" + Hex(SeasonColor(next)) + ">→ 다음 턴 " + GameData.SeasonOf(next).Name + "</color>";
            }
            Ui.Label(new Rect(x, r.y + 12f, 360f, 24f), seasonText, labelStyle);

            // 오른쪽 자원/상태 칩
            PlayerState me = state.Players[GameState.ViewerPlayer];
            Yield income = state.PlayerIncome(GameState.ViewerPlayer);
            ScoreBreakdown score = state.ScoreOf(GameState.ViewerPlayer);
            string food = me.Food + " <color=#" + Hex(UiTheme.FoodColor) + ">+" + income.Food + "</color>";
            string prod = me.Production + " <color=#" + Hex(UiTheme.ProdColor) + ">+" + income.Production + "</color>";
            string units = state.CountUnits(GameState.ViewerPlayer) + "/" + state.MaxUnits(GameState.ViewerPlayer);
            string cities = state.CitiesOf(GameState.ViewerPlayer).Count.ToString();

            float cx = r.xMax - 470f;
            float cy = r.y + 12f;
            cx += Chip(cx, cy, UiTheme.Food, food) + 16f;
            cx += Chip(cx, cy, UiTheme.Prod, prod) + 16f;
            cx += Chip(cx, cy, UiTheme.Unit, units) + 16f;
            cx += Chip(cx, cy, UiTheme.City, cities) + 16f;
            Chip(cx, cy, UiTheme.Score, "<b>" + score.Total + "</b>");
        }

        // ───────────────────────── 어드바이저 (다음 행동 안내) ─────────────────────────

        enum AdviceAction { None, SelectUnit, SelectCity, NextUnit }

        Rect advisorRect;
        string adviceText = "";
        AdviceAction adviceAction;
        HexUnit adviceUnit;
        HexCity adviceCity;
        int adviceTrain = -1;     // 강조할 훈련 버튼 (UnitType)
        int adviceBuild = -1;     // 강조할 건설 버튼 (BuildingType)

        /// <summary>규칙 기반 조언: 지금 가장 도움이 되는 행동 하나를 고른다.</summary>
        void ComputeAdvice()
        {
            adviceText = "";
            adviceAction = AdviceAction.None;
            adviceUnit = null;
            adviceCity = null;
            adviceTrain = -1;
            adviceBuild = -1;
            if (state == null || state.GameOver || aiPending || !state.IsViewerTurn) return;

            int me = GameState.ViewerPlayer;
            List<HexCity> cities = state.CitiesOf(me);
            List<HexUnit> settlers = state.UnitsOf(me, UnitType.Settler);
            string reason;

            // 1) 수도가 없으면 무조건 수도부터
            if (cities.Count == 0 && settlers.Count > 0)
            {
                Advise("개척자를 선택하고 <color=#ffd54a>F</color>로 수도를 세우세요", AdviceAction.SelectUnit, settlers[0], null);
                return;
            }

            // 2) 움직일 수 있는 개척자가 있으면 도시 건설로 유도
            for (int i = 0; i < settlers.Count; i++)
            {
                if (settlers[i].MovesLeft <= 0) continue;
                bool here = state.CanFoundCity(settlers[i], out reason);
                Advise(here ? "개척자가 도시를 세울 수 있어요! <color=#ffd54a>F</color>를 누르세요"
                            : "개척자를 <color=#ffd54a>금색 칸</color>으로 옮겨 새 도시를 세우세요",
                       AdviceAction.SelectUnit, settlers[i], null);
                return;
            }

            // 2.5) 이번 턴에 닿을 수 있는 유적
            if (state.Ruins.Count > 0)
            {
                foreach (HexUnit mu in state.MilitaryOf(me))
                {
                    if (mu.MovesLeft <= 0) continue;
                    foreach (HexCoord rc in state.Reachable(mu).Keys)
                    {
                        if (!state.Ruins.ContainsKey(rc) || !state.Players[me].Explored.Contains(rc)) continue;
                        Advise("<color=#ffd54a>유적</color>이 닿는 거리에 있어요! " + GameState.FixJosa(mu.Stats.Name + "을(를)") + " 보내 보상을 받으세요", AdviceAction.SelectUnit, mu, null);
                        return;
                    }
                }
            }

            // 3) 적이 도시 가까이 왔는데 성벽이 없으면 방어
            PlayerState viewer = state.Players[me];
            for (int c = 0; c < cities.Count; c++)
            {
                bool threat = false;
                for (int u = 0; u < state.Units.Count; u++)
                {
                    HexUnit e = state.Units[u];
                    if (e.Owner != me && GameData.IsMilitary(e.Type) && viewer.Visible.Contains(e.Pos) && HexCoord.Distance(e.Pos, cities[c].Pos) <= 2) threat = true;
                }
                if (threat && state.CanBuild(cities[c], BuildingType.Wall, out reason))
                {
                    adviceBuild = (int)BuildingType.Wall;
                    Advise("적이 <b>" + cities[c].Name + "</b> 근처에 있어요! 성벽을 지으세요", AdviceAction.SelectCity, null, cities[c]);
                    return;
                }
            }

            // 4) 확장: 개척자를 뽑을 수 있으면 (도시 4개까지, 15턴까지)
            if (cities.Count + settlers.Count < 4 && state.Turn <= 15)
            {
                for (int c = 0; c < cities.Count; c++)
                {
                    if (!state.CanTrain(cities[c], UnitType.Settler, out reason)) continue;
                    adviceTrain = (int)UnitType.Settler;
                    Advise("자원이 충분해요! <b>" + cities[c].Name + "</b>에서 개척자를 훈련해 영토를 넓히세요", AdviceAction.SelectCity, null, cities[c]);
                    return;
                }
            }

            // 5) 개발: 농장·작업장
            for (int c = 0; c < cities.Count; c++)
            {
                BuildingType[] order = { BuildingType.Farm, BuildingType.Workshop };
                for (int k = 0; k < order.Length; k++)
                {
                    if (!state.CanBuild(cities[c], order[k], out reason)) continue;
                    adviceBuild = (int)order[k];
                    Advise("<b>" + cities[c].Name + "</b>에 " + GameData.Building(order[k]).Name + "을 지어 수입을 늘리세요", AdviceAction.SelectCity, null, cities[c]);
                    return;
                }
            }

            // 6) 병력: 전사가 2명 미만이면
            if (state.CountMilitary(me) < 2)
            {
                for (int c = 0; c < cities.Count; c++)
                {
                    if (!state.CanTrain(cities[c], UnitType.Warrior, out reason)) continue;
                    adviceTrain = (int)UnitType.Warrior;
                    Advise("전사를 훈련해 탐험과 방어를 강화하세요", AdviceAction.SelectCity, null, cities[c]);
                    return;
                }
            }

            // 7) 움직일 유닛
            foreach (HexUnit u in state.UnitsOf(me))
            {
                if (u.MovesLeft > 0)
                {
                    Advise("움직일 수 있는 유닛이 있어요 · 구름을 걷어내며 탐험하세요", AdviceAction.NextUnit, null, null);
                    return;
                }
            }

            Advise("할 일을 다 했어요 · <color=#ffd54a>턴 종료 (Space)</color>", AdviceAction.None, null, null);
        }

        void Advise(string text, AdviceAction action, HexUnit unit, HexCity city)
        {
            adviceText = text;
            adviceAction = action;
            adviceUnit = unit;
            adviceCity = city;
        }

        void DrawAdvisor(UiLayout l)
        {
            ComputeAdvice();
            if (string.IsNullOrEmpty(adviceText))
            {
                advisorRect = new Rect(0f, 0f, 0f, 0f);
                return;
            }

            GUIContent content = new GUIContent(adviceText);
            float textW = labelStyle.CalcSize(content).x;
            Rect r = new Rect(10f, TopH + 18f, Mathf.Min(textW + 92f, l.W * 0.55f), 58f);
            advisorRect = r;

            float p = Pulse(3f);
            PillRect(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(1f, 0.82f, 0.35f, 0.10f + 0.20f * p));
            Ui.Box(r, GUIContent.none, panelStyle);

            Rect badge = new Rect(r.x + 12f, r.y + 15f, 28f, 28f);
            PillRect(badge, UiTheme.Gold);
            IconAt(new Rect(badge.x + 5f, badge.y + 5f, 18f, 18f), UiTheme.Score);

            Ui.Label(new Rect(r.x + 50f, r.y + 8f, 80f, 20f), "<color=#" + Hex(UiTheme.Gold) + ">조언</color>", smallStyle);
            Ui.Label(new Rect(r.x + 50f, r.y + 27f, r.width - 60f, 24f), content, labelStyle);

            if (adviceAction != AdviceAction.None && GUI.Button(new Rect(r.x * Ui.S, r.y * Ui.S, r.width * Ui.S, r.height * Ui.S), GUIContent.none, GUIStyle.none))
            {
                Sfx.Play(Sfx.Kind.Click);
                switch (adviceAction)
                {
                    case AdviceAction.SelectUnit:
                        if (adviceUnit != null) { SelectUnit(adviceUnit); camController.FocusOn(HexMapView.ToWorld(adviceUnit.Pos)); }
                        break;
                    case AdviceAction.SelectCity:
                        if (adviceCity != null) { SelectCity(adviceCity); camController.FocusOn(HexMapView.ToWorld(adviceCity.Pos)); }
                        break;
                    case AdviceAction.NextUnit:
                        SelectNextUnit();
                        break;
                }
            }
        }

        // ───────────────────────── 상대 턴 요약 ─────────────────────────

        Rect summaryRect;

        void DrawAiSummary(UiLayout l)
        {
            summaryRect = new Rect(0f, 0f, 0f, 0f);
            if (aiSummaryTimer <= 0f || aiSummary.Count == 0 || state.GameOver) return;

            float alpha = Mathf.Clamp01(aiSummaryTimer / 0.5f);
            float w = 440f;
            float hgt = 48f + aiSummary.Count * 24f;
            float top = TopH + 18f + (tutorialStep >= 0 ? tutorialRect.height + 10f : 0f);
            Rect r = new Rect((l.W - w) * 0.5f, top, w, hgt);
            summaryRect = r;

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Ui.Box(r, GUIContent.none, panelStyle);
            Ui.Label(new Rect(r.x + 14f, r.y + 10f, w - 28f, 24f), "상대 턴 요약", titleStyle);
            for (int i = 0; i < aiSummary.Count; i++)
            {
                Ui.Label(new Rect(r.x + 14f, r.y + 38f + i * 24f, w - 28f, 24f), aiSummary[i], labelStyle);
            }
            if (GUI.Button(new Rect(r.x * Ui.S, r.y * Ui.S, r.width * Ui.S, r.height * Ui.S), GUIContent.none, GUIStyle.none)) aiSummaryTimer = 0f;
            GUI.color = prev;
        }

        // ───────────────────────── 튜토리얼 ─────────────────────────

        Rect tutorialRect;
        static readonly string[] TutorialTexts =
        {
            "개척자가 선택돼 있어요. <color=#ffd54a>F</color>를 누르거나 <b>도시 건설</b> 버튼으로 수도를 세우세요",
            "수도가 생겼어요! <b>수도를 클릭</b>해 도시 메뉴를 여세요",
            "반짝이는 <b>전사 훈련</b> 버튼을 누르세요 · 새 유닛은 다음 턴부터 움직여요",
            "처음부터 있던 <b>전사를 클릭</b>하고, <color=#7fd4ff>파랗게 빛나는 칸</color>으로 옮겨 구름을 걷어내세요",
            "<color=#ffd54a>Space</color>(턴 종료)를 누르세요 · 상대 턴이 지나면 다음 턴이 와요",
            "좋아요! 이제 왼쪽 위 <b>조언</b>을 따라가 보세요 · 5턴마다 계절이 바뀌니 상단 바를 확인하세요",
        };

        void UpdateTutorial()
        {
            if (tutorialStep < 0 || state == null || state.GameOver) return;
            int me = GameState.ViewerPlayer;
            bool next = false;
            switch (tutorialStep)
            {
                case 0: next = state.CitiesOf(me).Count >= 1; break;
                case 1: next = selectedCity != null; break;
                case 2: next = state.CountMilitary(me) >= 2; break;
                case 3:
                    bool canMove = false;
                    foreach (HexUnit mu in state.MilitaryOf(me)) if (mu.MovesLeft > 0) canMove = true;
                    next = state.Players[me].Explored.Count > tutorialExploredBase || !canMove;
                    break;
                case 4: next = state.Turn >= 2 && state.IsViewerTurn && !aiPending; break;
            }
            if (next)
            {
                tutorialStep++;
                if (tutorialStep == 3) tutorialExploredBase = state.Players[me].Explored.Count;
                Sfx.Play(Sfx.Kind.Select);
            }
        }

        void DrawTutorial(UiLayout l)
        {
            UpdateTutorial();
            if (tutorialStep < 0 || tutorialStep >= TutorialTexts.Length) { tutorialStep = -1; tutorialRect = new Rect(0f, 0f, 0f, 0f); return; }

            // 문장 길이에 맞춰 상자 높이를 늘린다 (줄바꿈돼도 글자가 상자 밖으로 안 나가게)
            float w = 680f;
            float textW = w - 168f;
            labelStyle.wordWrap = true;
            float textH = Mathf.Max(24f, Ui.Height(TutorialTexts[tutorialStep], labelStyle, textW));
            labelStyle.wordWrap = false;
            float boxH = Mathf.Max(90f, 42f + textH + 16f);
            Rect r = new Rect((l.W - w) * 0.5f, TopH + 18f, w, boxH);
            tutorialRect = r;

            float p = Pulse(3f);
            PillRect(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0.45f, 0.75f, 1f, 0.12f + 0.2f * p));
            Ui.Box(r, GUIContent.none, panelStyle);
            Ui.Label(new Rect(r.x + 16f, r.y + 10f, 300f, 24f), "튜토리얼  " + (tutorialStep + 1) + " / " + TutorialTexts.Length, titleStyle);
            smallStyle.wordWrap = true;
            labelStyle.wordWrap = true;
            Ui.Label(new Rect(r.x + 16f, r.y + 40f, textW, textH + 4f), TutorialTexts[tutorialStep], labelStyle);
            labelStyle.wordWrap = false;
            smallStyle.wordWrap = false;

            bool last = tutorialStep == TutorialTexts.Length - 1;
            if (Ui.Button(new Rect(r.xMax - 130f, r.center.y - 19f, 112f, 38f), last ? "시작하기" : "건너뛰기", last ? primaryStyle : buttonStyle))
            {
                tutorialStep = -1;
                tutorialEnabled = false; // 다음 판부터는 끔
            }
        }

        // ───────────────────────── 이동 경로 미리보기 ─────────────────────────

        readonly List<Vector3> pathPoints = new List<Vector3>();

        void DrawPathPreview(UiLayout l)
        {
            if (hoverTile == null || selectedUnit == null || reach == null || aiPending || state.GameOver) return;
            if (!state.Units.Contains(selectedUnit) || !reach.ContainsKey(hoverTile.Coord)) return;

            // 도착 칸에서 부모를 따라 거슬러 올라간다
            pathPoints.Clear();
            HexCoord cur = hoverTile.Coord;
            int guard = 0;
            while (guard++ < 32)
            {
                pathPoints.Add(HexMapView.ToWorld(cur) + new Vector3(0f, 0.12f, 0f));
                if (cur == selectedUnit.Pos) break;
                HexCoord parent;
                if (!reachParents.TryGetValue(cur, out parent)) break;
                cur = parent;
            }
            if (pathPoints.Count < 2) return;

            // 점선
            for (int i = pathPoints.Count - 1; i > 0; i--)
            {
                Vector3 a = pathPoints[i];
                Vector3 b = pathPoints[i - 1];
                for (int k = 1; k <= 5; k++)
                {
                    float x, y;
                    if (!ToGui(l, Vector3.Lerp(a, b, k / 5f), out x, out y)) continue;
                    float size = k == 5 ? 12f : 7f;
                    PillRect(new Rect(x - size * 0.5f - 1f, y - size * 0.5f - 1f, size + 2f, size + 2f), new Color(0f, 0f, 0f, 0.5f));
                    PillRect(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), new Color(0.55f, 0.88f, 1f, 0.95f));
                }
            }

            // 남는 이동력
            float ex, ey;
            if (ToGui(l, pathPoints[0] + new Vector3(0f, 0.5f, 0f), out ex, out ey))
            {
                int left = Mathf.Max(0, selectedUnit.MovesLeft - reach[hoverTile.Coord]);
                Rect tag = new Rect(ex - 52f, ey - 30f, 104f, 24f);
                PillRect(tag, new Color(0.08f, 0.16f, 0.26f, 0.92f));
                Ui.Label(tag, "남는 이동력 " + left, centerStyle);
            }
        }

        // ───────────────────────── 왼쪽 패널 (선택 정보 / 명령) ─────────────────────────

        Rect leftRect;

        Rect LeftRect(UiLayout l, float h)
        {
            return new Rect(l.Left.x, l.H - 10f - h, l.Left.width, h);
        }

        void DrawLeftPanel(UiLayout l)
        {
            bool unit = selectedUnit != null && state.Units.Contains(selectedUnit);
            float h;
            if (unit) h = selectedUnit.Type == UnitType.Settler ? 200f : 196f;
            else if (selectedCity != null) h = 272f;
            else h = 64f;

            Rect r = LeftRect(l, h);
            leftRect = r;
            float x = r.x + 14f;
            float y = r.y + 44f;
            float w = r.width - 28f;

            if (unit)
            {
                Panel(r, "내 " + selectedUnit.Stats.Name);
                DrawUnitPanel(x, y, w);
            }
            else if (selectedCity != null)
            {
                Panel(r, selectedCity.Name + (selectedCity.IsCapital ? "  ★" : ""));
                DrawCityPanel(x, y, w);
            }
            else
            {
                Panel(r, null);
                DrawIdlePanel(r.x + 14f, r.y + 10f, w);
            }
        }

        void DrawIdlePanel(float x, float y, float w)
        {
            string hint;
            if (state.CitiesOf(GameState.ViewerPlayer).Count == 0)
                hint = "<b>개척자</b>를 선택하고 <color=#" + Hex(UiTheme.Gold) + "><b>F</b></color>로 수도 건설";
            else
                hint = "<b>유닛·도시</b>를 클릭해 명령";
            Ui.Label(new Rect(x, y, w, 22f), hint, labelStyle);
            Ui.Label(new Rect(x, y + 22f, w, 20f), "N 다음 유닛 · Space 턴 종료 · Esc 해제", smallStyle);
        }

        void ScoreBar(float x, ref float y, float w, string name, int value, Color color)
        {
            Ui.Label(new Rect(x, y, 44f, 20f), name, labelStyle);
            Rect track = new Rect(x + 48f, y + 6f, w - 48f - 36f, 9f);
            Fill(track, new Color(1f, 1f, 1f, 0.07f));
            float ratio = Mathf.Clamp01(value / 30f);
            if (ratio > 0f) Fill(new Rect(track.x, track.y, track.width * ratio, track.height), color);
            Ui.Label(new Rect(track.xMax + 8f, y, 30f, 20f), "<b>" + value + "</b>", labelStyle);
            y += 24f;
        }

        void HpBar(Rect r, int hp, int max)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.6f));
            float ratio = Mathf.Clamp01(hp / (float)max);
            Color c = Color.Lerp(new Color(0.95f, 0.28f, 0.22f), new Color(0.38f, 0.90f, 0.40f), ratio);
            Fill(new Rect(r.x + 1f, r.y + 1f, (r.width - 2f) * ratio, r.height - 2f), c);
        }

        void DrawUnitPanel(float x, float y, float w)
        {
            HexUnit u = selectedUnit;
            UnitStats st = u.Stats;
            RaceStats race = GameData.RaceOf(state.Players[u.Owner].Race);

            Ui.Label(new Rect(x, y, 60f, 20f), "체력", labelStyle);
            HpBar(new Rect(x + 48f, y + 5f, w - 48f - 52f, 11f), u.Hp, st.MaxHp);
            Ui.Label(new Rect(x + w - 48f, y, 48f, 20f), "<b>" + u.Hp + "/" + st.MaxHp + "</b>", labelStyle);
            y += 26f;

            Ui.Label(new Rect(x, y, w, 20f),
                "공격 <b>" + st.Attack + "</b>   방어 <b>" + st.Defense + "</b>   이동력 <b><color=#" + Hex(u.MovesLeft > 0 ? UiTheme.Gold : UiTheme.Muted) + ">" + u.MovesLeft + "</color></b>",
                labelStyle);
            y += 24f;

            HexTile tile;
            if (state.Map.TryGetTile(u.Pos, out tile))
            {
                string here = "위치: " + TerrainInfo.KoreanName(tile.Terrain);
                if (race.Favored == tile.Terrain) here += "  <color=#" + Hex(UiTheme.Gold) + ">★ 선호 지형 (공방 +25%)</color>";
                Ui.Label(new Rect(x, y, w, 20f), here, labelStyle);
                y += 26f;
            }

            if (GameData.IsMilitary(u.Type))
            {
                smallStyle.wordWrap = true;
                string extra = st.Range > 1 ? "사거리 " + st.Range + "칸 · " : "";
                Ui.Label(new Rect(x, y, w, 40f), extra + st.Description, smallStyle);
                smallStyle.wordWrap = false;
            }

            if (u.Type == UnitType.Settler)
            {
                string reason;
                bool ok = state.CanFoundCity(u, out reason);
                GUI.enabled = ok && !aiPending;
                string text = ok ? "도시 건설  (F)" : "<size=13>" + reason + "</size>";
                if (Ui.Button(new Rect(x, y, w, 46f), text, ok ? primaryStyle : buttonStyle)) DoFoundCity(u);
                GUI.enabled = true;
                Ui.Label(new Rect(x, y + 52f, w, 20f), "<color=#ffd54a>금색 링</color> = 도시를 세울 수 있는 칸", smallStyle);
            }
        }

        void DrawCityPanel(float x, float y, float w)
        {
            HexCity c = selectedCity;
            Yield inc = state.CityIncome(c);

            float cx = x;
            Ui.Label(new Rect(cx, y, 40f, 24f), "수입", labelStyle);
            cx += 40f;
            cx += Chip(cx, y, UiTheme.Food, "+" + inc.Food) + 12f;
            cx += Chip(cx, y, UiTheme.Prod, "+" + inc.Production) + 12f;

            // 건물 상태 배지
            float bx = x + w - 3f * 46f;
            BuildingBadge(new Rect(bx, y + 2f, 42f, 20f), "농장", c.Has(BuildingType.Farm), UiTheme.FoodColor);
            BuildingBadge(new Rect(bx + 46f, y + 2f, 42f, 20f), "작업", c.Has(BuildingType.Workshop), UiTheme.ProdColor);
            BuildingBadge(new Rect(bx + 92f, y + 2f, 42f, 20f), "성벽", c.Has(BuildingType.Wall), new Color(0.75f, 0.78f, 0.86f));
            y += 32f;

            float bw = (w - 8f) * 0.5f;
            float bh = 50f;
            TrainButton(new Rect(x, y, bw, bh), c, UnitType.Warrior);
            TrainButton(new Rect(x + bw + 8f, y, bw, bh), c, UnitType.Settler);
            y += bh + 7f;
            BuildButton(new Rect(x, y, bw, bh), c, BuildingType.Farm);
            BuildButton(new Rect(x + bw + 8f, y, bw, bh), c, BuildingType.Workshop);
            y += bh + 7f;
            BuildButton(new Rect(x, y, bw, bh), c, BuildingType.Wall);
            TrainButton(new Rect(x + bw + 8f, y, bw, bh), c, GameData.UniqueUnit(state.Players[c.Owner].Race));

        }

        void BuildingBadge(Rect r, string name, bool has, Color color)
        {
            PillRect(r, has ? color : new Color(1f, 1f, 1f, 0.08f));
            centerStyle.fontSize = 11;
            centerStyle.fontStyle = FontStyle.Normal;
            centerStyle.normal.textColor = has ? new Color(0.08f, 0.09f, 0.12f) : UiTheme.Muted;
            Ui.Label(r, name, centerStyle);
            centerStyle.fontSize = 14;
            centerStyle.fontStyle = FontStyle.Normal;
            centerStyle.normal.textColor = UiTheme.Ink;
        }

        /// <summary>버튼 + 제목 + (가능하면) 비용 아이콘, (불가능하면) 사유.</summary>
        bool ActionButton(Rect r, string title, int food, int prod, bool ok, string reason, bool recommended = false)
        {
            if (recommended && ok)
            {
                float p = Pulse(5f);
                PillRect(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), new Color(1f, 0.82f, 0.35f, 0.25f + 0.45f * p));
            }
            GUI.enabled = ok && !aiPending;
            bool clicked = Ui.Button(r, GUIContent.none, buttonStyle);
            GUI.enabled = true;

            Color prev = GUI.color;
            if (!ok) GUI.color = new Color(1f, 1f, 1f, 0.55f);

            Ui.Label(new Rect(r.x + 10f, r.y + 5f, r.width - 20f, 20f), "<b>" + title + "</b>", labelStyle);
            if (ok)
            {
                float cx = r.x + 10f;
                smallStyle.normal.textColor = UiTheme.Ink;
                IconAt(new Rect(cx, r.y + 29f, 14f, 14f), UiTheme.Food);
                Ui.Label(new Rect(cx + 17f, r.y + 27f, 30f, 18f), food.ToString(), smallStyle);
                cx += 46f;
                IconAt(new Rect(cx, r.y + 29f, 14f, 14f), UiTheme.Prod);
                Ui.Label(new Rect(cx + 17f, r.y + 27f, 30f, 18f), prod.ToString(), smallStyle);
                smallStyle.normal.textColor = UiTheme.Muted;
            }
            else
            {
                Ui.Label(new Rect(r.x + 10f, r.y + 27f, r.width - 20f, 18f), "<color=#" + Hex(UiTheme.Bad) + ">" + reason + "</color>", smallStyle);
            }
            GUI.color = prev;
            return clicked;
        }

        void TrainButton(Rect r, HexCity c, UnitType type)
        {
            UnitStats st = GameData.Unit(type);
            string reason;
            bool ok = state.CanTrain(c, type, out reason);
            bool rec = (adviceCity == c && adviceTrain == (int)type) || (tutorialStep == 2 && type == UnitType.Warrior);
            if (ActionButton(r, st.Name + " 훈련", st.FoodCost, st.ProductionCost, ok, reason, rec)) DoTrain(c, type);
        }

        void BuildButton(Rect r, HexCity c, BuildingType type)
        {
            BuildingStats b = GameData.Building(type);
            string reason;
            bool ok = state.CanBuild(c, type, out reason);
            bool rec = adviceCity == c && adviceBuild == (int)type;
            if (ActionButton(r, b.Name, b.FoodCost, b.ProductionCost, ok, c.Has(type) ? "건설 완료" : reason, rec)) DoBuild(c, type);
        }

        // ───────────────────────── 로그 / 타일 정보 / 버튼 ─────────────────────────

        void DrawLog(UiLayout l)
        {
            Rect r = l.Log;
            Ui.Box(r, GUIContent.none, panelStyle);
            Ui.Label(new Rect(r.x + 12f, r.y + 6f, 100f, 18f), "<b>전황 기록</b>", smallStyle);

            smallStyle.wordWrap = true;
            smallStyle.normal.textColor = UiTheme.Ink;
            float y = r.yMax - 8f;
            int shown = 0;
            for (int i = logLines.Count - 1; i >= 0; i--)
            {
                GUIContent content = new GUIContent(logLines[i]);
                float h = smallStyle.CalcHeight(content, r.width - 24f);
                y -= h;
                if (y < r.y + 26f) break;
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - shown * 0.15f));
                Ui.Label(new Rect(r.x + 12f, y, r.width - 24f, h), content, smallStyle);
                GUI.color = prev;
                shown++;
                y -= 2f;
            }
            smallStyle.normal.textColor = UiTheme.Muted;
            smallStyle.wordWrap = false;
        }

        static Color TerrainSwatch(TerrainType t)
        {
            switch (t)
            {
                case TerrainType.Plains: return new Color(0.60f, 0.80f, 0.40f);
                case TerrainType.Forest: return new Color(0.22f, 0.50f, 0.26f);
                default: return new Color(0.55f, 0.50f, 0.47f);
            }
        }

        void DrawTileInfo(UiLayout l)
        {
            if (hoverTile == null || hoverTile.Fog == FogState.Hidden || state.GameOver) return;

            Rect r = l.TileInfo;
            Ui.Box(r, GUIContent.none, panelStyle);
            float x = r.x + 14f;
            float y = r.y + 8f;

            Race race = state.Players[GameState.ViewerPlayer].Race;
            RaceStats rs = GameData.RaceOf(race);
            Yield yield = GameData.TileYield(race, hoverTile.Terrain);
            double def = GameData.TerrainDefenseMult(hoverTile.Terrain);
            bool favored = rs.Favored == hoverTile.Terrain;
            if (favored) def *= rs.CombatMult;

            PillRect(new Rect(x, y + 3f, 16f, 16f), TerrainSwatch(hoverTile.Terrain));
            float cx = x + 22f;
            Ui.Label(new Rect(cx, y, 60f, 22f), "<b>" + TerrainInfo.KoreanName(hoverTile.Terrain) + "</b>", labelStyle);
            cx += 50f;
            cx += Chip(cx, y, UiTheme.Food, yield.Food.ToString()) + 10f;
            cx += Chip(cx, y, UiTheme.Prod, yield.Production.ToString()) + 14f;
            Ui.Label(new Rect(cx, y, 120f, 22f), "방어 ×" + def.ToString("0.00"), labelStyle);
            if (favored) Ui.Label(new Rect(cx + 100f, y, 120f, 22f), "<color=#" + Hex(UiTheme.Gold) + ">★ 선호 지형</color>", labelStyle);
            y += 26f;

            if (state.Ruins.ContainsKey(hoverTile.Coord))
            {
                Ui.Label(new Rect(x, y, r.width - 28f, 22f), "<color=#" + Hex(UiTheme.Gold) + "><b>유적</b></color>  유닛이 들어가면 보상 (자원·용사·지도 중 하나)", labelStyle);
                y += 24f;
            }

            if (hoverTile.Fog == FogState.Visible)
            {
                HexUnit u = state.UnitAt(hoverTile.Coord);
                HexCity city = state.CityAt(hoverTile.Coord);
                string enemy = "<color=#" + Hex(PieceViews.EnemyColor) + ">적</color> ";
                string mine = "<color=#" + Hex(PieceViews.MineColor) + ">내</color> ";
                string line2 = "";
                if (city != null) line2 += (city.Owner == GameState.ViewerPlayer ? mine : enemy) + city.Name + (city.Has(BuildingType.Wall) ? " (성벽)" : "") + "    ";
                if (u != null) line2 += (u.Owner == GameState.ViewerPlayer ? mine : enemy) + u.Stats.Name + " 체력 " + u.Hp + "/" + u.Stats.MaxHp;
                if (line2.Length > 0) Ui.Label(new Rect(x, y, r.width - 28f, 22f), line2, labelStyle);
                y += 24f;

                if (u != null && u.Owner != GameState.ViewerPlayer && selectedUnit != null && state.Units.Contains(selectedUnit)
                    && attackBuffer.Contains(u.Pos))
                {
                    CombatPreview pv = Combat.Preview(state, selectedUnit, selectedUnit.Pos, u);
                    string pred = (GameData.Counters(selectedUnit.Type, u.Type) ? "<color=#9be58f>상성 유리</color>  " : (GameData.Counters(u.Type, selectedUnit.Type) ? "<color=#ff8a7a>상성 불리</color>  " : ""))
                                + "공격 예상:  적 <color=#ff8a7a><b>-" + pv.DamageToDefender + "</b></color>";
                    pred += pv.DefenderDies ? "  <color=#" + Hex(UiTheme.Gold) + "><b>처치!</b></color>"
                                            : "    아군 <color=#ffb36a><b>-" + pv.DamageToAttacker + "</b></color>" + (pv.AttackerDies ? "  <b>(전사)</b>" : "");
                    Ui.Label(new Rect(x, y, r.width - 28f, 22f), pred, labelStyle);
                }
            }
            else
            {
                Ui.Label(new Rect(x, y, r.width - 28f, 20f), "탐색했지만 지금은 보이지 않는 칸", smallStyle);
            }
        }

        void DrawEndTurn(UiLayout l)
        {
            if (state.GameOver) return;

            bool myTurn = state.IsViewerTurn && !aiPending;
            bool idle = false;
            foreach (HexUnit u in state.UnitsOf(GameState.ViewerPlayer))
            {
                if (u.MovesLeft > 0) idle = true;
            }

            // 줌 버튼 (트랙패드에서 줌이 어려울 때)
            if (Ui.Button(l.ZoomOut, "-  축소", buttonStyle)) camController.ZoomBy(4f);
            if (Ui.Button(l.ZoomIn, "+  확대", buttonStyle)) camController.ZoomBy(-4f);

            GUI.enabled = myTurn;
            if (Ui.Button(l.NextUnit, "다음 유닛  (N)", buttonStyle)) SelectNextUnit();

            // 할 일이 없으면 턴 종료 버튼이 금빛으로 깜빡인다.
            if (myTurn && !idle)
            {
                float p = Pulse(4f);
                Rect glow = new Rect(l.EndTurn.x - 4f, l.EndTurn.y - 4f, l.EndTurn.width + 8f, l.EndTurn.height + 8f);
                PillRect(glow, new Color(1f, 0.82f, 0.35f, 0.15f + 0.35f * p));
            }

            string text = myTurn ? "턴 종료" : "상대 턴...";
            if (myTurn) text += "\n<size=11>" + (idle ? "움직일 수 있는 유닛이 남아 있어요" : "Space") + "</size>";
            if (Ui.Button(l.EndTurn, text, primaryStyle)) EndPlayerTurn();
            GUI.enabled = true;
        }

        void DrawAiIndicator(UiLayout l)
        {
            Rect r = new Rect((l.W - 260f) * 0.5f, TopH + 18f, 260f, 34f);
            PillRect(r, new Color(0.55f, 0.18f, 0.16f, 0.92f));
            int dots = 1 + (int)(Time.unscaledTime * 3f) % 3;
            Ui.Label(r, "<b>상대 턴 진행 중" + new string('.', dots) + "</b>", centerStyle);
        }

        void DrawBanner(UiLayout l)
        {
            float t = BannerDuration - bannerTimer;
            float alpha = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01(bannerTimer / 0.45f));
            float slide = (1f - Mathf.Clamp01(t / 0.25f)) * 24f;

            Rect band = new Rect(0f, l.H * 0.30f - 52f, l.W, 104f);
            Fill(band, new Color(0f, 0f, 0f, 0.55f * alpha));
            Fill(new Rect(band.x, band.y, band.width, 2f), new Color(bannerColor.r, bannerColor.g, bannerColor.b, 0.8f * alpha));
            Fill(new Rect(band.x, band.yMax - 2f, band.width, 2f), new Color(bannerColor.r, bannerColor.g, bannerColor.b, 0.8f * alpha));

            Color c = bannerColor;
            c.a = alpha;
            ShadowLabel(new Rect(slide, band.y + 10f, l.W, 54f), bannerTitle, c, 36);
            ShadowLabel(new Rect(-slide, band.y + 64f, l.W, 28f), bannerSub, new Color(1f, 1f, 1f, 0.85f * alpha), 15);
        }

        /// <summary>알림: 글자 길이에 맞춘 패널 + 주황 아이콘, 아래에서 살짝 올라오며 나타났다 사라진다.</summary>
        void DrawToast(UiLayout l)
        {
            const float total = 2.2f;
            float age = total - toastTimer;
            float alpha = Mathf.Min(Mathf.Clamp01(age / 0.15f), Mathf.Clamp01(toastTimer / 0.35f));
            float rise = (1f - Mathf.Clamp01(age / 0.15f)) * 12f;

            GUIContent content = new GUIContent(toast);
            float textW = labelStyle.CalcSize(content).x;
            float w = textW + 72f;
            Rect r = new Rect((l.W - w) * 0.5f, l.H - 160f + rise, w, 44f);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Ui.Box(r, GUIContent.none, panelStyle);

            Rect badge = new Rect(r.x + 12f, r.y + 11f, 22f, 22f);
            GUI.color = new Color(1f, 0.62f, 0.25f, alpha);
            Ui.DrawTexture(badge, UiTheme.Pill);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            centerStyle.normal.textColor = new Color(0.12f, 0.08f, 0.04f);
            centerStyle.font = displayFont;
            Ui.Label(badge, "!", centerStyle);
            centerStyle.font = font;
            centerStyle.normal.textColor = UiTheme.Ink;

            Ui.Label(new Rect(r.x + 44f, r.y, textW + 20f, r.height), content, labelStyle);
            GUI.color = prev;
        }

        // ───────────────────────── 월드 위 표시 ─────────────────────────

        bool ToGui(UiLayout l, Vector3 world, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return false;
            x = sp.x / l.S;
            y = (Screen.height - sp.y) / l.S;
            return true;
        }

        void DrawWorldLabels(UiLayout l)
        {
            bool myTurn = state.IsViewerTurn && !aiPending;

            for (int i = 0; i < state.Cities.Count; i++)
            {
                HexCity c = state.Cities[i];
                bool known = c.Owner == GameState.ViewerPlayer || state.Players[GameState.ViewerPlayer].Explored.Contains(c.Pos);
                if (!known) continue;

                float x, y;
                if (!ToGui(l, HexMapView.ToWorld(c.Pos) + new Vector3(0f, 1.15f, 0f), out x, out y)) continue;
                Color col = c.Owner == GameState.ViewerPlayer ? PieceViews.MineColor : PieceViews.EnemyColor;
                string name = (c.IsCapital ? "★ " : "") + c.Name;
                float w = labelStyle.CalcSize(new GUIContent(name)).x + 20f;
                Rect r = new Rect(x - w * 0.5f, y - 11f, w, 22f);
                PillRect(r, new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.45f, 0.92f));
                PillRect(new Rect(r.x, r.yMax - 3f, r.width, 3f), col);
                Ui.Label(r, "<b>" + name + "</b>", centerStyle);
            }

            PlayerState viewerRuins = state.Players[GameState.ViewerPlayer];
            foreach (HexCoord rc in state.Ruins.Keys)
            {
                if (!viewerRuins.Explored.Contains(rc) || state.UnitAt(rc) != null) continue;
                float rx, ry;
                if (!ToGui(l, HexMapView.ToWorld(rc) + new Vector3(0f, 0.9f, 0f), out rx, out ry)) continue;
                float bob = Mathf.Sin(Time.unscaledTime * 3f + rc.Q) * 3f;
                Rect tagR = new Rect(rx - 30f, ry - 12f + bob, 60f, 22f);
                PillRect(tagR, new Color(0.45f, 0.33f, 0.10f, 0.92f));
                PillRect(new Rect(tagR.x, tagR.yMax - 3f, tagR.width, 3f), UiTheme.Gold);
                centerStyle.normal.textColor = UiTheme.Gold;
                Ui.Label(tagR, "<b>유적 ?</b>", centerStyle);
                centerStyle.normal.textColor = UiTheme.Ink;
            }

            for (int i = 0; i < state.Units.Count; i++)
            {
                HexUnit u = state.Units[i];
                Vector3 world;
                if (!pieces.TryGetUnitPosition(u.Id, out world)) continue;

                float x, y;
                if (!ToGui(l, world + new Vector3(0f, 0.95f, 0f), out x, out y)) continue;

                UnitStats st = u.Stats;
                bool mine = u.Owner == GameState.ViewerPlayer;
                Color col = mine ? PieceViews.MineColor : PieceViews.EnemyColor;

                Rect tag = new Rect(x - 22f, y - 20f, 44f, 17f);
                PillRect(tag, new Color(col.r * 0.4f, col.g * 0.4f, col.b * 0.4f, 0.9f));
                centerStyle.fontSize = 11;
                Ui.Label(tag, "<b>" + st.Short + " " + u.Hp + "</b>", centerStyle);
                centerStyle.fontSize = 14;

                HpBar(new Rect(x - 20f, y - 1f, 40f, 6f), u.Hp, st.MaxHp);

                if (myTurn && mine && u.MovesLeft > 0)
                {
                    float p = Pulse(5f);
                    PillRect(new Rect(x + 24f, y - 18f, 9f, 9f), new Color(1f, 0.86f, 0.25f, 0.6f + 0.4f * p));
                }
            }
        }

        void DrawPopups(UiLayout l)
        {
            for (int i = 0; i < popups.Count; i++)
            {
                Popup p = popups[i];
                float x, y;
                if (!ToGui(l, p.World + new Vector3(0f, p.Age * 0.7f, 0f), out x, out y)) continue;
                float alpha = Mathf.Clamp01(1.6f - p.Age);
                float pop = 1f + 0.4f * Mathf.Clamp01(1f - p.Age * 5f);
                Color c = p.Color;
                c.a = alpha;
                ShadowLabel(new Rect(x - 80f, y - 14f, 160f, 28f), p.Text, c, (int)(20f * pop));
            }
        }

        // ───────────────────────── 메뉴 / 결과 ─────────────────────────

        /// <summary>받침에 따라 "으로"/"로" (ㄹ 받침은 "로").</summary>
        static string EuroRo(string word)
        {
            if (string.IsNullOrEmpty(word)) return "로";
            char ch = word[word.Length - 1];
            if (ch < 0xAC00 || ch > 0xD7A3) return "로";
            int jong = (ch - 0xAC00) % 28;
            return (jong == 0 || jong == 8) ? "로" : "으로";
        }

        /// <summary>"난이도 [ 쉬움 | 보통 ]" — 선택된 쪽만 금색으로 채우고 체크 표시.</summary>
        void DrawDifficultyControl(Rect r)
        {
            Ui.Label(new Rect(r.x, r.y, 70f, r.height), "<color=#" + Hex(UiTheme.Muted) + ">난이도</color>", labelStyle);
            Rect box = new Rect(r.x + 66f, r.y, r.width - 66f, r.height);
            PillRect(box, new Color(0f, 0f, 0f, 0.35f));

            float half = (box.width - 6f) * 0.5f;
            Rect easy = new Rect(box.x + 3f, box.y + 3f, half, box.height - 6f);
            Rect normal = new Rect(easy.xMax, box.y + 3f, half, box.height - 6f);
            DifficultySegment(easy, "쉬움", easyMode);
            DifficultySegment(normal, "보통", !easyMode);

            if (GUI.Button(Scaled(easy), GUIContent.none, GUIStyle.none) && !easyMode) { easyMode = true; Sfx.Play(Sfx.Kind.Click); }
            if (GUI.Button(Scaled(normal), GUIContent.none, GUIStyle.none) && easyMode) { easyMode = false; Sfx.Play(Sfx.Kind.Click); }
        }

        void DifficultySegment(Rect r, string text, bool selected)
        {
            if (selected) PillRect(r, UiTheme.Gold);
            Color textColor = selected ? new Color(0.10f, 0.09f, 0.06f) : UiTheme.Muted;
            if (selected)
            {
                // 체크 표시 (글자 대신 도형)
                float cx = r.x + 18f;
                float cy = r.center.y;
                PillRect(new Rect(cx - 7f, cy - 7f, 14f, 14f), new Color(0.10f, 0.09f, 0.06f));
                PillRect(new Rect(cx - 3f, cy - 3f, 6f, 6f), UiTheme.Gold);
            }
            centerStyle.font = displayFont;
            centerStyle.fontSize = 16;
            centerStyle.normal.textColor = textColor;
            Ui.Label(r, text, centerStyle);
            centerStyle.font = font;
            centerStyle.fontSize = 14;
            centerStyle.normal.textColor = UiTheme.Ink;
        }

        /// <summary>"튜토리얼 (●━)" — 켜지면 금색 트랙에 손잡이가 오른쪽.</summary>
        void DrawTutorialSwitch(Rect r)
        {
            Ui.Label(new Rect(r.x, r.y, 90f, r.height), "<color=#" + Hex(UiTheme.Muted) + ">튜토리얼</color>", labelStyle);
            Rect track = new Rect(r.x + 82f, r.y + 6f, 52f, 24f);
            PillRect(track, tutorialEnabled ? UiTheme.Gold : new Color(1f, 1f, 1f, 0.18f));
            float knobX = tutorialEnabled ? track.xMax - 22f : track.x + 2f;
            Color prevK = GUI.color;
            GUI.color = Color.white;
            Ui.DrawTexture(new Rect(knobX, track.y + 2f, 20f, 20f), UiTheme.Circle);
            GUI.color = prevK;
            Ui.Label(new Rect(track.xMax + 10f, r.y, 40f, r.height), tutorialEnabled ? "<color=#" + Hex(UiTheme.Gold) + ">켬</color>" : "<color=#" + Hex(UiTheme.Muted) + ">끔</color>", labelStyle);

            if (GUI.Button(Scaled(new Rect(r.x, r.y, r.width, r.height)), GUIContent.none, GUIStyle.none))
            {
                tutorialEnabled = !tutorialEnabled;
                Sfx.Play(Sfx.Kind.Click);
            }
        }

        static Rect Scaled(Rect r)
        {
            return new Rect(r.x * Ui.S, r.y * Ui.S, r.width * Ui.S, r.height * Ui.S);
        }

        static Color RaceColor(Race r)
        {
            switch (r)
            {
                case Race.Elf: return new Color(0.40f, 0.86f, 0.50f);
                case Race.Dwarf: return new Color(0.90f, 0.66f, 0.40f);
                default: return new Color(0.96f, 0.84f, 0.42f);
            }
        }

        void DrawMenu(UiLayout l)
        {
            BeginFade("race");
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0.02f, 0.03f, 0.05f, 0.45f));

            Rect panel = new Rect((l.W - 800f) * 0.5f, (l.H - 560f) * 0.5f, 800f, 560f);
            Ui.Box(panel, GUIContent.none, modalStyle);

            if (Ui.Button(new Rect(panel.x + 16f, panel.y + 16f, 112f, 34f), "뒤로 (Esc)", buttonStyle))
            {
                Sfx.Play(Sfx.Kind.Click);
                GoToTitle();
                return;
            }

            ShadowLabel(new Rect(panel.x, panel.y + 16f, panel.width, 50f), "종족 선택", UiTheme.Gold, 36);
            Ui.Label(new Rect(panel.x, panel.y + 70f, panel.width, 22f), "선호 지형에서 강해지고, 종족마다 고유 유닛이 있어요", centerStyle);
            Fill(new Rect(panel.x + 200f, panel.y + 106f, panel.width - 400f, 1f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.5f));
            Ui.Label(new Rect(panel.x, panel.y + 116f, panel.width, 22f), "<color=#" + Hex(UiTheme.Muted) + ">상대 AI 종족은 자동 배정  ·  규칙은 타이틀의 '게임 방법'에서</color>", centerStyle);

            // 난이도: 세그먼트 컨트롤 (선택된 칸만 금색으로 채움) / 튜토리얼: 켜짐·꺼짐 스위치
            float rowW = 560f;
            float dx = panel.x + (panel.width - rowW) * 0.5f;
            float dy = panel.y + 140f;
            DrawDifficultyControl(new Rect(dx, dy, 330f, 36f));
            DrawTutorialSwitch(new Rect(dx + 360f, dy, 200f, 36f));

            float cw = 236f;
            float gap = 20f;
            float cx = panel.x + (panel.width - (cw * 3f + gap * 2f)) * 0.5f;
            float cy = panel.y + 188f;
            Race[] races = { Race.Human, Race.Elf, Race.Dwarf };
            for (int i = 0; i < races.Length; i++)
            {
                RaceStats rs = GameData.RaceOf(races[i]);
                Color rc = RaceColor(races[i]);
                Rect card = new Rect(cx + i * (cw + gap), cy, cw, 344f);
                Ui.Box(card, GUIContent.none, cardStyle);

                // 종족 초상화 (3D 모델 실시간 렌더). 아트가 없으면 글자 엠블럼.
                // 위아래 테두리선은 같은 모양(2px 직선, 종족 색)으로 초상화에 딱 붙인다.
                Rect portrait = new Rect(card.x + 10f, card.y + 10f, card.width - 20f, 134f);
                Texture tex = portraits != null ? portraits.Get(races[i]) : null;
                if (tex != null)
                {
                    Ui.DrawTexture(portrait, tex, ScaleMode.ScaleAndCrop);
                }
                else
                {
                    Fill(portrait, PortraitStudio.Backdrop(races[i]));
                    Rect emblem = new Rect(portrait.center.x - 34f, portrait.center.y - 34f, 68f, 68f);
                    PillRect(emblem, rc);
                    centerStyle.fontSize = 32;
                    centerStyle.fontStyle = FontStyle.Normal;
                    centerStyle.normal.textColor = new Color(0.08f, 0.09f, 0.12f);
                    Ui.Label(emblem, rs.Name.Substring(0, 1), centerStyle);
                    centerStyle.fontSize = 14;
                    centerStyle.fontStyle = FontStyle.Normal;
                    centerStyle.normal.textColor = UiTheme.Ink;
                }
                Fill(new Rect(portrait.x, portrait.y, portrait.width, 2f), rc);
                Fill(new Rect(portrait.x, portrait.yMax - 2f, portrait.width, 2f), rc);

                titleStyle.normal.textColor = rc;
                Ui.Label(new Rect(card.x + 14f, card.y + 152f, card.width - 28f, 24f), rs.Name, titleStyle);
                titleStyle.normal.textColor = UiTheme.Gold;
                Ui.Label(new Rect(card.x + 14f, card.y + 176f, card.width - 28f, 20f), "선호 지형  <b>" + TerrainInfo.KoreanName(rs.Favored) + "</b>", labelStyle);

                float by = card.y + 204f;
                PillRect(new Rect(card.x + 14f, by + 4f, 14f, 14f), TerrainSwatch(rs.Favored));
                string bonus = rs.BonusFood > 0 ? "식량 +" + rs.BonusFood : "생산 +" + rs.BonusProduction;
                Texture2D icon = rs.BonusFood > 0 ? UiTheme.Food : UiTheme.Prod;
                Ui.Label(new Rect(card.x + 34f, by, 90f, 22f), TerrainInfo.KoreanName(rs.Favored) + " 타일", labelStyle);
                Chip(card.x + 110f, by, icon, bonus);
                by += 26f;
                Ui.Label(new Rect(card.x + 14f, by, card.width - 28f, 22f), TerrainInfo.KoreanName(rs.Favored) + "에서 공격·방어 <color=#" + Hex(UiTheme.Gold) + "><b>+25%</b></color>", labelStyle);
                by += 26f;
                UnitStats uu = GameData.Unit(GameData.UniqueUnit(races[i]));
                Ui.Label(new Rect(card.x + 14f, by, card.width - 28f, 22f), "고유 유닛  <color=#" + Hex(rc) + "><b>" + uu.Name + "</b></color>", labelStyle);

                if (Ui.Button(new Rect(card.x + 14f, card.yMax - 56f, card.width - 28f, 42f), rs.Name + EuroRo(rs.Name) + " 시작", primaryStyle))
                {
                    StartGame(races[i]);
                    return;
                }
            }

        }

        // ───────────────────────── 타이틀 화면 ─────────────────────────

        static Texture2D shadeLeft, shadeBottom;

        static Texture2D Ramp(bool horizontal)
        {
            const int n = 128;
            Texture2D t = new Texture2D(horizontal ? n : 1, horizontal ? 1 : n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f);
                // 가로: 왼쪽이 진하고 오른쪽으로 사라짐 / 세로(텍스처 y=0이 아래): 아래가 진함
                float a = horizontal ? 1f - u : 1f - u;
                a = a * a * (3f - 2f * a);
                Color c = new Color(0.02f, 0.03f, 0.06f, a);
                if (horizontal) t.SetPixel(i, 0, c); else t.SetPixel(0, i, c);
            }
            t.Apply();
            return t;
        }

        void LeftLabel(Rect r, string text, Color color, int size, Font f)
        {
            GUIStyle st = new GUIStyle(shadowStyle);
            st.alignment = TextAnchor.MiddleLeft;
            st.font = f;
            st.fontSize = size;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            Ui.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
            st.normal.textColor = color;
            Ui.Label(r, text, st);
        }

        static Texture2D crestTex;

        /// <summary>헥스 문장: 금색 테두리 육각형 + 남색 속 + 안쪽 가는 금색 선 + 가운데 별 점.</summary>
        static Texture2D Crest()
        {
            const int n = 192;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color gold = new Color(0.93f, 0.78f, 0.42f, 1f);
            Color goldDark = new Color(0.62f, 0.47f, 0.22f, 1f);
            Color navy = new Color(0.10f, 0.13f, 0.22f, 0.96f);
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    // 꼭짓점이 위로 향한 육각형의 "거리" (1 = 가장자리)
                    float px = Mathf.Abs(x - c) / c, py = Mathf.Abs(y - c) / c;
                    float d = Mathf.Max(px * 0.8660254f + py * 0.5f, py);
                    float aa = 1.5f / c;
                    Color col = new Color(0, 0, 0, 0);
                    if (d < 1f)
                    {
                        if (d > 0.86f) col = Color.Lerp(goldDark, gold, (d - 0.86f) / 0.14f * 0.6f + 0.4f);
                        else col = navy;
                        if (Mathf.Abs(d - 0.74f) < 0.018f) col = gold;
                        // 가운데 별(마름모 두 개 겹침)
                        float sx = Mathf.Abs(x - c) / c, sy = Mathf.Abs(y - c) / c;
                        if (sx * 0.9f + sy * 0.28f < 0.30f && sy * 0.9f + sx * 0.28f < 0.30f) col = gold;
                        if (sx + sy < 0.36f && (sx < 0.07f || sy < 0.07f)) col = gold;
                        col.a *= Mathf.Clamp01((1f - d) / aa);
                    }
                    t.SetPixel(x, y, col);
                }
            }
            t.Apply();
            return t;
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        static readonly string[] MainMenuItemsAll = { "새 게임", "게임 방법", "설정", "제작진", "종료" };
        // 웹에서는 "종료"가 할 일이 없어서(탭을 닫으면 끝) 뺀다
        static readonly string[] MainMenuItems = IsWeb ? new[] { "새 게임", "게임 방법", "설정", "제작진" } : MainMenuItemsAll;

        void DrawTitle(UiLayout l)
        {
            if (shadeLeft == null) shadeLeft = Ramp(true);
            if (shadeBottom == null) shadeBottom = Ramp(false);
            if (crestTex == null) crestTex = Crest();

            if (waitClick)
            {
                DrawClickToStart(l);
                return;
            }

            float t = titleTime;
            bool modal = showHowTo || showSettings || showCredits;
            Color prev = GUI.color;

            // 왼쪽 메뉴 띠: 아래로 갈수록, 오른쪽으로 갈수록 투명해지는 어두운 배너
            GUI.color = new Color(1f, 1f, 1f, 0.78f * Smooth01(t / 1.2f));
            Ui.DrawTexture(new Rect(0f, 0f, 560f, l.H), shadeLeft);
            GUI.color = new Color(1f, 1f, 1f, 0.45f);
            Ui.DrawTexture(new Rect(0f, l.H - 110f, l.W, 110f), shadeBottom);
            GUI.color = prev;

            float cx = 250f; // 메뉴 띠 가운데
            // ── 로고 (문장 + 워드마크 + 장식선) ──
            float la = Smooth01((t - 0.5f) / 1.1f);
            float ly = l.H * 0.5f - 250f + (1f - la) * 14f;
            GUI.color = new Color(1f, 1f, 1f, la);
            Ui.DrawTexture(new Rect(cx - 38f, ly, 76f, 76f), crestTex);
            GUI.color = new Color(1f, 1f, 1f, la);
            ShadowLabel(new Rect(cx - 240f, ly + 78f, 480f, 96f), "HexFourX", UiTheme.Gold, 80);
            float lineW = 110f * Smooth01((t - 1.0f) / 0.8f);
            Color lc = new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.85f * la);
            Fill(new Rect(cx - 18f - lineW, ly + 182f, lineW, 2f), lc);
            Fill(new Rect(cx + 18f, ly + 182f, lineW, 2f), lc);
            GUI.color = new Color(1f, 1f, 1f, la);
            Ui.DrawTexture(new Rect(cx - 7f, ly + 176f, 14f, 14f), UiTheme.Circle);
            GUI.color = prev;

            // ── 메뉴 (동사만) ──
            float my = ly + 226f;
            Vector2 mouse = Event.current.mousePosition;
            int hovered = -1;
            for (int i = 0; i < MainMenuItems.Length; i++)
            {
                float ia = Smooth01((t - 1.5f - i * 0.12f) / 0.45f);
                if (ia <= 0f) continue;
                Rect r = new Rect(cx - 150f, my + i * 54f, 300f, 46f);
                bool hover = !modal && Scaled(r).Contains(mouse);
                if (hover) hovered = i;
                float slide = (1f - ia) * -24f;

                if (hover)
                {
                    // 호버: 양옆 금색 선 + 은은한 띠
                    Fill(new Rect(r.x + 20f, r.y + 4f, r.width - 40f, r.height - 8f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.10f));
                    Fill(new Rect(r.x + 34f, r.center.y - 1f, 26f, 2f), UiTheme.Gold);
                    Fill(new Rect(r.xMax - 60f, r.center.y - 1f, 26f, 2f), UiTheme.Gold);
                }
                GUI.color = new Color(1f, 1f, 1f, ia);
                ShadowLabel(new Rect(r.x + slide, r.y, r.width, r.height), MainMenuItems[i], hover ? UiTheme.Gold : new Color(0.95f, 0.93f, 0.88f, 0.92f), i == 0 ? 30 : 26);
                GUI.color = prev;

                if (!modal && ia > 0.9f && GUI.Button(Scaled(r), GUIContent.none, GUIStyle.none))
                {
                    Sfx.Play(Sfx.Kind.Click);
                    OnMainMenu(i);
                    return;
                }
            }
            if (hovered != titleHover)
            {
                if (hovered >= 0) Sfx.Play(Sfx.Kind.Select, 0.35f);
                titleHover = hovered;
            }

            // ── 아래: 저작권 · 버전 ──
            GUI.color = new Color(1f, 1f, 1f, Smooth01((t - 2.2f) / 0.6f));
            Ui.Label(new Rect(40f, l.H - 40f, 400f, 20f), "<color=#" + Hex(UiTheme.Muted) + ">© 2026 jeonsky</color>", smallStyle);
            GUIStyle rs = new GUIStyle(smallStyle);
            rs.alignment = TextAnchor.MiddleRight;
            Ui.Label(new Rect(l.W - 440f, l.H - (IsWeb ? 70f : 40f), 400f, 20f), "<color=#" + Hex(UiTheme.Muted) + ">v1.3</color>", rs);
            if (!PostFx.UrpActive)
                Ui.Label(new Rect(40f, l.H - 62f, 800f, 20f), "<color=#ff8a7a>[!] URP 꺼짐: 후처리 미적용 (Project Settings > Graphics 확인)</color>", smallStyle);
            GUI.color = prev;

            if (showHowTo) DrawHowTo(l);
            if (showSettings) DrawSettings(l);
            if (showCredits) DrawCredits(l);
            GUI.color = prev;

            // 시작 페이드인 (검은 화면에서)
            float black = 1f - Smooth01(t / 1.4f);
            if (black > 0f) Fill(new Rect(0f, 0f, l.W, l.H), new Color(0f, 0f, 0f, black));
        }

        int titleHover = -1;

        /// <summary>웹 전용: 브라우저가 첫 클릭 전엔 소리를 막아서, 눌러서 시작하는 화면.</summary>
        void DrawClickToStart(UiLayout l)
        {
            if (crestTex == null) crestTex = Crest();
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0.02f, 0.03f, 0.06f, 0.62f));
            float cy = l.H * 0.5f;
            Ui.DrawTexture(new Rect(l.W * 0.5f - 40f, cy - 170f, 80f, 80f), crestTex);
            ShadowLabel(new Rect(0f, cy - 88f, l.W, 100f), "HexFourX", UiTheme.Gold, 84);
            Fill(new Rect(l.W * 0.5f - 130f, cy + 22f, 110f, 2f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.8f));
            Fill(new Rect(l.W * 0.5f + 20f, cy + 22f, 110f, 2f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.8f));
            Ui.DrawTexture(new Rect(l.W * 0.5f - 6f, cy + 17f, 12f, 12f), UiTheme.Circle);

            float p = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, p);
            ShadowLabel(new Rect(0f, cy + 56f, l.W, 40f), "화면을 클릭해서 시작", new Color(0.95f, 0.93f, 0.88f), 26);
            GUI.color = prev;
            Ui.Label(new Rect(40f, l.H - 40f, 600f, 20f), "<color=#" + Hex(UiTheme.Muted) + ">© 2026 jeonsky  ·  소리가 함께 나와요</color>", smallStyle);

            Event e = Event.current;
            if (e != null && (e.type == EventType.MouseDown || e.type == EventType.KeyDown))
            {
                StartFromClick();
                e.Use();
            }
        }

        void OnMainMenu(int i)
        {
            switch (i)
            {
                case 0: GoToRaceSelect(); break;
                case 1: showHowTo = true; break;
                case 2: showSettings = true; break;
                case 3: showCredits = true; break;
                case 4:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        // ───────────────────────── UI 애니메이션 ─────────────────────────

        readonly Dictionary<string, float> appearStart = new Dictionary<string, float>();
        readonly Dictionary<string, int> appearFrame = new Dictionary<string, int>();

        /// <summary>
        /// 팝업이 열린 순간부터 0→1로 차오르는 값 (부드러운 페이드인).
        /// 직전 프레임에 그려지지 않았으면 "새로 열림"으로 보고 다시 시작한다.
        /// </summary>
        float Appear(string key, float duration = 0.22f)
        {
            int f = Time.frameCount;
            int last;
            if (!appearFrame.TryGetValue(key, out last) || last < f - 2) appearStart[key] = Time.unscaledTime;
            appearFrame[key] = f;
            return Smooth01((Time.unscaledTime - appearStart[key]) / duration);
        }

        /// <summary>팝업 그리기 시작: 전체 투명도를 페이드 값으로 맞춘다 (끝나면 EndFade).</summary>
        Color BeginFade(string key)
        {
            Color prev = GUI.color;
            GUI.color = new Color(prev.r, prev.g, prev.b, prev.a * Appear(key));
            return prev;
        }

        // ───────────────────────── 설정 · 제작진 ─────────────────────────

        /// <summary>10칸 막대 (클릭한 칸까지 채워짐).</summary>
        float DrawLevelBar(Rect r, float value)
        {
            const int steps = 10;
            float w = (r.width - (steps - 1) * 4f) / steps;
            int filled = Mathf.RoundToInt(value * steps);
            float result = value;
            for (int i = 0; i < steps; i++)
            {
                Rect b = new Rect(r.x + i * (w + 4f), r.y, w, r.height);
                PillRect(b, i < filled ? UiTheme.Gold : new Color(1f, 1f, 1f, 0.14f));
                if (GUI.Button(Scaled(b), GUIContent.none, GUIStyle.none))
                {
                    result = (i + 1 == filled && i == 0) ? 0f : (i + 1) / (float)steps;
                    Sfx.Play(Sfx.Kind.Select, 0.6f);
                }
            }
            return result;
        }

        void DrawSettings(UiLayout l)
        {
            BeginFade("settings");
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0.02f, 0.03f, 0.05f, 0.55f));
            Rect panel = new Rect((l.W - 620f) * 0.5f, (l.H - 360f) * 0.5f, 620f, 360f);
            Ui.Box(panel, GUIContent.none, modalStyle);
            ShadowLabel(new Rect(panel.x, panel.y + 16f, panel.width, 50f), "설정", UiTheme.Gold, 34);

            float x0 = panel.x + 50f, x1 = panel.x + 210f, y = panel.y + 96f;
            Ui.Label(new Rect(x0, y, 150f, 30f), "배경음악", labelStyle);
            GameSettings.BgmVolume = DrawLevelBar(new Rect(x1, y + 4f, 300f, 22f), GameSettings.BgmVolume);
            Ui.Label(new Rect(x1 + 312f, y, 60f, 30f), "<color=#" + Hex(UiTheme.Muted) + ">" + Mathf.RoundToInt(GameSettings.BgmVolume * 100f) + "%</color>", labelStyle);
            y += 58f;
            Ui.Label(new Rect(x0, y, 150f, 30f), "효과음", labelStyle);
            float before = GameSettings.SfxVolume;
            GameSettings.SfxVolume = DrawLevelBar(new Rect(x1, y + 4f, 300f, 22f), GameSettings.SfxVolume);
            if (!Mathf.Approximately(before, GameSettings.SfxVolume)) GameSettings.Save();
            Ui.Label(new Rect(x1 + 312f, y, 60f, 30f), "<color=#" + Hex(UiTheme.Muted) + ">" + Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%</color>", labelStyle);
            y += 58f;
            Ui.Label(new Rect(x0, y, 150f, 30f), "계절 효과", labelStyle);
            Rect track = new Rect(x1, y + 3f, 52f, 24f);
            PillRect(track, GameSettings.Particles ? UiTheme.Gold : new Color(1f, 1f, 1f, 0.18f));
            Color pk = GUI.color;
            GUI.color = Color.white;
            Ui.DrawTexture(new Rect(GameSettings.Particles ? track.xMax - 22f : track.x + 2f, track.y + 2f, 20f, 20f), UiTheme.Circle);
            GUI.color = pk;
            Ui.Label(new Rect(track.xMax + 12f, y, 260f, 30f), "<color=#" + Hex(UiTheme.Muted) + ">꽃잎 · 낙엽 · 눈 입자</color>", labelStyle);
            if (GUI.Button(Scaled(new Rect(x1, y, 60f, 30f)), GUIContent.none, GUIStyle.none))
            {
                GameSettings.Particles = !GameSettings.Particles;
                GameSettings.Save();
                if (seasonFx != null) seasonFx.Reapply();
                Sfx.Play(Sfx.Kind.Click);
            }

            if (Ui.Button(new Rect(panel.center.x - 110f, panel.yMax - 62f, 220f, 44f), "닫기 (Esc)", buttonStyle))
            {
                GameSettings.Save();
                showSettings = false;
            }
        }

        void DrawCredits(UiLayout l)
        {
            BeginFade("credits");
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0.02f, 0.03f, 0.05f, 0.55f));
            Rect panel = new Rect((l.W - 620f) * 0.5f, (l.H - 420f) * 0.5f, 620f, 420f);
            Ui.Box(panel, GUIContent.none, modalStyle);
            ShadowLabel(new Rect(panel.x, panel.y + 16f, panel.width, 50f), "제작진", UiTheme.Gold, 34);

            string[,] rows =
            {
                { "기획 · PM", "하늘" },
                { "개발 지원", "Claude (Anthropic)" },
                { "3D 아트", "KayKit · Kay Lousberg (CC0)" },
                { "음악", "HexFourX Theme · 편곡·제작 하늘" },
                { "폰트", "Jua, 나눔고딕 (SIL OFL)" },
                { "엔진", "Unity 6 · URP" },
            };
            GUIStyle right = new GUIStyle(labelStyle);
            right.alignment = TextAnchor.MiddleRight;
            float y = panel.y + 90f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Ui.Label(new Rect(panel.x + 40f, y, 220f, 30f), "<color=#" + Hex(UiTheme.Muted) + ">" + rows[i, 0] + "</color>", right);
                Ui.Label(new Rect(panel.x + 290f, y, 320f, 30f), rows[i, 1], labelStyle);
                y += 42f;
            }
            Fill(new Rect(panel.x + 275f, panel.y + 92f, 1f, 6 * 42f - 12f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.4f));

            if (Ui.Button(new Rect(panel.center.x - 110f, panel.yMax - 62f, 220f, 44f), "닫기 (Esc)", buttonStyle))
                showCredits = false;
        }

        void DrawHowTo(UiLayout l)
        {
            BeginFade("howto");
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0.02f, 0.03f, 0.05f, 0.55f));
            Rect panel = new Rect((l.W - 780f) * 0.5f, (l.H - 520f) * 0.5f, 780f, 520f);
            Ui.Box(panel, GUIContent.none, modalStyle);
            ShadowLabel(new Rect(panel.x, panel.y + 16f, panel.width, 50f), "게임 방법", UiTheme.Gold, 34);

            string g = "<color=#" + Hex(UiTheme.Gold) + "><b>";
            string[,] rows =
            {
                { "목표", "개척자로 도시를 세우고 탐험·확장·개발·정복으로 상대 AI보다 앞서세요." },
                { "한 판", "4계절 × 5턴 = 20턴.  나와 AI가 번갈아 한 턴씩 진행해요." },
                { "종족", "인간(평지) · 엘프(숲) · 드워프(산) — 선호 지형에서 자원 보너스와 공격·방어 +25%" },
                { "계절", "<color=#94eb8c>봄</color> 식량 +50%  ·  <color=#ffdb61>여름</color> 이동력 +1  ·  <color=#ff994d>가을</color> 식량·생산 +25%  ·  <color=#add6ff>겨울</color> 생산 -50%, 이동력 -1" },
                { "상성", "기사 → 궁수 → 방패병 → 기사   (유리한 상대에게 피해 ×1.5)" },
                { "유적", "맵의 유적에 유닛을 보내면 보급품 · 신병 · 고대 지도 중 하나를 얻어요." },
                { "조작", "클릭 선택·이동·공격  ·  Space 턴 종료  ·  N 다음 유닛  ·  F 도시 건설  ·  스크롤·WASD 이동  ·  Q/E 줌" },
                { "승리", "적 수도 점령,  또는 20턴 종료 시 4X 점수(탐험·확장·개발·정복) 우세" },
            };
            float y = panel.y + 82f;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                if (i % 2 == 0) Fill(new Rect(panel.x + 24f, y - 4f, panel.width - 48f, 44f), new Color(1f, 1f, 1f, 0.035f));
                Ui.Label(new Rect(panel.x + 40f, y, 70f, 36f), g + rows[i, 0] + "</b></color>", labelStyle);
                labelStyle.wordWrap = true;
                Ui.Label(new Rect(panel.x + 110f, y, panel.width - 150f, 36f), rows[i, 1], labelStyle);
                labelStyle.wordWrap = false;
                y += 46f;
            }

            if (Ui.Button(new Rect(panel.center.x - 110f, panel.yMax - 62f, 220f, 44f), "닫기 (Esc)", buttonStyle))
            {
                Sfx.Play(Sfx.Kind.Click);
                showHowTo = false;
            }
        }

        void DrawGameOver(UiLayout l)
        {
            BeginFade("gameover");
            Fill(new Rect(0f, 0f, l.W, l.H), new Color(0f, 0f, 0f, 0.6f));

            Rect panel = new Rect((l.W - 580f) * 0.5f, (l.H - 490f) * 0.5f, 580f, 490f);
            Ui.Box(panel, GUIContent.none, modalStyle);

            string title;
            Color color;
            if (state.Winner == GameState.ViewerPlayer) { title = "승리!"; color = UiTheme.Gold; }
            else if (state.Winner < 0) { title = "무승부"; color = new Color(0.8f, 0.85f, 0.95f); }
            else { title = "패배"; color = UiTheme.Bad; }

            ShadowLabel(new Rect(panel.x, panel.y + 16f, panel.width, 56f), title, color, 44);
            Ui.Label(new Rect(panel.x, panel.y + 72f, panel.width, 22f), "<color=#" + Hex(UiTheme.Muted) + ">" + state.EndReason + "</color>", centerStyle);

            ScoreBreakdown a = state.ScoreOf(GameState.ViewerPlayer);
            ScoreBreakdown b = state.ScoreOf(1);
            float x0 = panel.x + 40f;
            float tableW = panel.width - 80f;
            float colA = panel.x + 330f;
            float colB = panel.x + 440f;
            float y = panel.y + 110f;

            Texture pa = portraits != null ? portraits.Get(state.Players[0].Race) : null;
            Texture pb = portraits != null ? portraits.Get(state.Players[1].Race) : null;
            if (pa != null && pb != null)
            {
                Ui.DrawTexture(new Rect(colA - 6f, y - 4f, 96f, 54f), pa, ScaleMode.ScaleAndCrop);
                Ui.DrawTexture(new Rect(colB - 6f, y - 4f, 96f, 54f), pb, ScaleMode.ScaleAndCrop);
                y += 56f;
            }
            Ui.Label(new Rect(x0 + 10f, y, 200f, 24f), "<b>4X 점수</b>", labelStyle);
            Ui.Label(new Rect(colA, y, 110f, 24f), "<color=#" + Hex(PieceViews.MineColor) + "><b>나</b></color>  " + GameData.RaceOf(state.Players[0].Race).Name, labelStyle);
            Ui.Label(new Rect(colB, y, 110f, 24f), "<color=#" + Hex(PieceViews.EnemyColor) + "><b>AI</b></color>  " + GameData.RaceOf(state.Players[1].Race).Name, labelStyle);
            y += 30f;

            ScoreRow(x0, tableW, colA, colB, ref y, "탐험", "탐색 타일 ÷ 4", a.Explore, b.Explore, 0);
            ScoreRow(x0, tableW, colA, colB, ref y, "확장", "도시 × 10", a.Expand, b.Expand, 1);
            ScoreRow(x0, tableW, colA, colB, ref y, "개발", "건물 × 4", a.Exploit, b.Exploit, 2);
            ScoreRow(x0, tableW, colA, colB, ref y, "정복", "처치 × 3", a.Exterminate, b.Exterminate, 3);
            Fill(new Rect(x0, y + 2f, tableW, 1f), new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.5f));
            y += 8f;
            ScoreRow(x0, tableW, colA, colB, ref y, "<color=#" + Hex(UiTheme.Gold) + ">합계</color>", "", a.Total, b.Total, -1);

            if (Ui.Button(new Rect(panel.x + 40f, panel.yMax - 70f, 230f, 46f), "다시 시작  (R)", primaryStyle))
            {
                seed++;
                StartGame(humanRace);
                return;
            }
            if (Ui.Button(new Rect(panel.xMax - 270f, panel.yMax - 70f, 230f, 46f), "종족 선택  (M)", buttonStyle))
            {
                BackToMenu();
            }
        }

        void ScoreRow(float x0, float tableW, float colA, float colB, ref float y, string name, string rule, int a, int b, int index)
        {
            if (index >= 0 && index % 2 == 0) Fill(new Rect(x0, y - 2f, tableW, 28f), new Color(1f, 1f, 1f, 0.04f));
            Ui.Label(new Rect(x0 + 10f, y, 60f, 24f), "<b>" + name + "</b>", labelStyle);
            if (rule.Length > 0) Ui.Label(new Rect(x0 + 70f, y + 4f, 160f, 20f), rule, smallStyle);

            string sa = a > b ? "<color=#" + Hex(UiTheme.Gold) + "><b>" + a + "</b></color>" : a.ToString();
            string sb = b > a ? "<color=#" + Hex(UiTheme.Gold) + "><b>" + b + "</b></color>" : b.ToString();
            Ui.Label(new Rect(colA, y, 100f, 24f), sa, labelStyle);
            Ui.Label(new Rect(colB, y, 100f, 24f), sb, labelStyle);
            y += 30f;
        }
    }
}
