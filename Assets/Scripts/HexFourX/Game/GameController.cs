using System.Collections.Generic;
using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// 한 판의 진행을 맡는 컨트롤러: 메뉴 → 플레이(내 턴 / AI 턴) → 결과.
    /// 규칙은 전부 HexFourX.Core(GameState)에 있고, 여기서는 입력을 규칙 호출로 바꾸고 화면을 갱신한다.
    /// HUD(OnGUI)는 GameController.Hud.cs에 있다.
    /// </summary>
    public sealed partial class GameController : MonoBehaviour
    {
        const int FirstSeed = 20261208;
        const float AiThinkTime = 0.6f;

        enum Mode { Title, Menu, Playing }

        sealed class Popup
        {
            public Vector3 World;
            public string Text;
            public Color Color;
            public float Age;
        }

        // 씬
        Camera cam;
        CameraController camController;
        HexMapView view;
        PieceViews pieces;
        PortraitStudio portraits;
        SeasonVisuals seasonFx;
        Light sunLight;

        // 게임
        Mode mode = Mode.Title;
        // 타이틀 화면
        Vector3 titleCenter;
        float titleTime;
        int titleSeason;
        bool showHowTo;

        /// <summary>웹(itch.io) 빌드인지. 브라우저는 첫 클릭 전엔 소리를 막고, 오른쪽 아래를 전체 화면 버튼이 가린다.</summary>
#if UNITY_WEBGL && !UNITY_EDITOR
        public const bool IsWeb = true;
#else
        public const bool IsWeb = false;
#endif
        /// <summary>웹: "클릭해서 시작" 화면을 띄우고 기다리는 중 (클릭해야 음악이 나올 수 있다).</summary>
        bool waitClick = IsWeb;
        bool showSettings;
        bool showCredits;
        MenuStage stage;
        TerritoryView territory;
        Music music;
        GameState state;
        AiPlayer ai;
        Race humanRace = Race.Human;
        Race aiRace = Race.Elf;
        int seed = FirstSeed;
        bool easyMode = true; // 시연 기본값: 쉬움
        bool tutorialEnabled = true;
        int tutorialStep = -1;       // -1 = 꺼짐
        int tutorialExploredBase;
        int aiEventStart;
        readonly List<string> aiSummary = new List<string>();
        float aiSummaryTimer;
        readonly Dictionary<HexCoord, HexCoord> reachParents = new Dictionary<HexCoord, HexCoord>();
        int eventCursor;
        bool aiPending;
        float aiTimer;

        // 선택
        HexUnit selectedUnit;
        HexCity selectedCity;
        HexTile hoverTile;
        bool pointerOverUi;
        Dictionary<HexCoord, int> reach;
        readonly List<HexCoord> rangeBuffer = new List<HexCoord>();
        readonly List<HexCoord> attackBuffer = new List<HexCoord>();
        readonly List<HexCoord> siteBuffer = new List<HexCoord>();

        // 표시
        readonly List<string> logLines = new List<string>();
        readonly List<Popup> popups = new List<Popup>();
        string toast = "";
        float toastTimer;
        float clickBlock;
        readonly List<HexCoord> occupiedBuffer = new List<HexCoord>();

        void Start()
        {
            SetupScene();
            Sfx.Init(gameObject);
            GameSettings.Load();
            music = gameObject.AddComponent<Music>();
            music.Init();
            GameObject stageObject = new GameObject("MenuStageRoot");
            stageObject.transform.SetParent(transform, false);
            stage = stageObject.AddComponent<MenuStage>();
            BuildMenuBackdrop();

            // 계절 풍경 (맵 크기를 알아야 눈·낙엽 범위를 정할 수 있어서 맵을 만든 뒤에)
            Vector3 bmin, bmax;
            view.GetBounds(out bmin, out bmax);
            GameObject fxObject = new GameObject("SeasonVisuals");
            fxObject.transform.SetParent(transform, false);
            seasonFx = fxObject.AddComponent<SeasonVisuals>();
            seasonFx.Init(view, sunLight, cam, (bmin + bmax) * 0.5f, bmax - bmin);
            EnterStage();
        }

        /// <summary>메인 화면 무대로 전환: 카메라 연출을 무대가 맡고, 계절 입자도 무대 위로, 테마곡 재생.</summary>
        void EnterStage()
        {
            if (stage == null) return;
            stage.Show(true);
            stage.Restart();
            camController.enabled = !stage.Active;
            if (seasonFx != null && stage.Active) seasonFx.SetParticleArea(stage.Origin + new Vector3(0f, 0f, 1.5f), new Vector3(12f, 0f, 10f));
            if (music != null && !waitClick) music.PlayMenu();
        }

        /// <summary>웹: 첫 클릭으로 시작 (음악·등장 연출을 이때부터 튼다).</summary>
        void StartFromClick()
        {
            waitClick = false;
            titleTime = 0f;
            if (stage != null) stage.Restart();
            if (music != null) music.PlayMenu();
        }

        void SetupScene()
        {
            cam = Camera.main;
            if (cam == null)
            {
                GameObject camObject = new GameObject("Main Camera");
                camObject.tag = "MainCamera";
                cam = camObject.AddComponent<Camera>();
                camObject.AddComponent<AudioListener>();
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;

            camController = cam.GetComponent<CameraController>();
            if (camController == null)
            {
                camController = cam.gameObject.AddComponent<CameraController>();
            }

            GameObject lightObject = GameObject.Find("Directional Light");
            if (lightObject == null)
            {
                lightObject = new GameObject("Directional Light");
                lightObject.AddComponent<Light>();
            }
            Light light = lightObject.GetComponent<Light>();
            if (light == null) light = lightObject.AddComponent<Light>();
            sunLight = light;
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.50f, 0.52f, 0.58f);

            if (ArtLibrary.Available)
            {
                // KayKit 아트용 밝은 하늘 + 따뜻한 햇빛 + 부드러운 그림자
                cam.backgroundColor = new Color(0.58f, 0.75f, 0.90f);
                light.color = new Color(1.00f, 0.97f, 0.92f);
                light.intensity = 0.95f;
                light.shadows = LightShadows.Soft;
                ApplySceneLook();
                camController.Pitch = 50f;
                camController.Distance = 13f;
                camController.MaxDistance = 24f;
                cam.fieldOfView = 34f;
                PostFx.Setup(cam, transform);
            }

            GameObject viewObject = new GameObject("HexMap");
            viewObject.transform.SetParent(transform, false);
            view = viewObject.AddComponent<HexMapView>();

            GameObject piecesObject = new GameObject("Pieces");
            piecesObject.transform.SetParent(transform, false);
            pieces = piecesObject.AddComponent<PieceViews>();

            GameObject territoryObject = new GameObject("Territory");
            territoryObject.transform.SetParent(transform, false);
            territory = territoryObject.AddComponent<TerritoryView>();

            GameObject studioObject = new GameObject("Portraits");
            studioObject.transform.SetParent(transform, false);
            portraits = studioObject.AddComponent<PortraitStudio>();
            cam.cullingMask &= ~(1 << PortraitStudio.PortraitLayer);
        }

        /// <summary>
        /// 룩뎁: 햇빛 각도·그림자·환경광·안개. 켜면 해가 낮아져 그림자가 길어지고(입체감),
        /// 하늘빛 환경광 + 따뜻한 땅 반사광으로 동화풍 디오라마 톤이 된다.
        /// </summary>
        void ApplySceneLook()
        {
            if (sunLight == null || !ArtLibrary.Available) return;
            bool on = PostFx.LookDev;
            sunLight.transform.rotation = on ? Quaternion.Euler(40f, -42f, 0f) : Quaternion.Euler(48f, -38f, 0f);
            sunLight.shadowStrength = on ? 0.85f : 0.65f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = on ? new Color(0.60f, 0.67f, 0.82f) : new Color(0.52f, 0.57f, 0.66f);
            RenderSettings.ambientEquatorColor = on ? new Color(0.52f, 0.52f, 0.50f) : new Color(0.42f, 0.45f, 0.48f);
            RenderSettings.ambientGroundColor = on ? new Color(0.36f, 0.30f, 0.24f) : new Color(0.28f, 0.27f, 0.26f);
            RenderSettings.fog = on;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 62f;
        }

        void ToggleLookDev()
        {
            PostFx.LookDev = !PostFx.LookDev;
            PostFx.ApplyGrade();
            ApplySceneLook();
            if (seasonFx != null) seasonFx.Reapply();
            if (view != null) view.WaterFx = PostFx.LookDev;
            ShowToast(PostFx.LookDev ? "룩뎁 v2 켬 (L로 비교)" : "이전 룩 (L로 비교)");
        }

        // ───────────────────────── 게임 시작 ─────────────────────────

        void StartGame(Race race)
        {
            humanRace = race;

            // AI 종족은 시드로 정해서, 같은 시드면 같은 상대가 나온다.
            aiRace = (Race)((seed + 1) % 3 == (int)race ? (seed + 2) % 3 : (seed + 1) % 3);

            state = GameState.NewGame(seed, humanRace, aiRace, false, true);
            ai = new AiPlayer(seed);
            ai.Easy = easyMode;
            if (easyMode) state.IncomeScale[1] = 0.65;
            eventCursor = 0;
            aiPending = false;
            logLines.Clear();
            popups.Clear();
            toast = "";
            selectedUnit = null;
            selectedCity = null;
            hoverTile = null;
            reach = null;

            view.Build(state.Map);
            if (territory != null)
            {
                territory.Init(view.SurfaceY);
                territory.Clear();
            }
            pieces.Clear();
            if (seasonFx != null) seasonFx.SetSeason(Season.Spring, true);

            Vector3 min, max;
            view.GetBounds(out min, out max);
            if (stage != null) stage.Show(false);
            camController.enabled = true;
            camController.Setup((min + max) * 0.5f, min, max);
            if (seasonFx != null) seasonFx.SetParticleArea((min + max) * 0.5f, max - min);
            if (music != null) music.PlayInGame();

            mode = Mode.Playing;
            clickBlock = 0.3f;
            tutorialStep = tutorialEnabled ? 0 : -1;
            aiSummary.Clear();
            aiSummaryTimer = 0f;
            bannerTurn = -1;
            bannerTimer = 0f;
            AddLog("게임 시작 · 나: " + GameData.RaceOf(humanRace).Name + " / 상대 AI: " + GameData.RaceOf(aiRace).Name);
            Refresh();

            // 첫 행동 안내: 개척자를 미리 선택해 둔다.
            List<HexUnit> settlers = state.UnitsOf(GameState.ViewerPlayer, UnitType.Settler);
            if (settlers.Count > 0)
            {
                SelectUnit(settlers[0]);
                Vector3 start = HexMapView.ToWorld(settlers[0].Pos);
                camController.FocusOn(Vector3.Lerp((min + max) * 0.5f, start, 0.6f));
                camController.IntroZoom(22f);
            }
        }

        void BackToMenu()
        {
            mode = Mode.Menu;
            aiPending = false;
            state = null;
            selectedUnit = null;
            selectedCity = null;
            hoverTile = null;
            pieces.Clear();
            BuildMenuBackdrop();
            RefreshHighlights();
        }

        /// <summary>메뉴 뒤에 깔리는, 안개 없는 맵.</summary>
        void BuildMenuBackdrop()
        {
            GameMap map = new GameMap(GameData.MapWidth, GameData.MapHeight, seed);
            IList<HexTile> tiles = map.Tiles;
            for (int i = 0; i < tiles.Count; i++) tiles[i].Fog = FogState.Visible;

            view.Build(map);
            if (territory != null) territory.Clear();
            Vector3 min, max;
            view.GetBounds(out min, out max);
            titleCenter = (min + max) * 0.5f;
            camController.Setup(titleCenter, min, max);
            if (stage != null) stage.Build(map, view, min, max);
            if (seasonFx != null)
            {
                seasonFx.SetSeason(Season.Spring, true);
                EnterStage();
            }
        }

        void GoToTitle()
        {
            mode = Mode.Title;
            titleTime = Mathf.Max(titleTime, 3f); // 게임 설정에서 돌아올 땐 등장 연출을 건너뛴다
            showHowTo = false;
            showSettings = false;
            showCredits = false;
        }

        void GoToRaceSelect()
        {
            mode = Mode.Menu;
            showHowTo = false;
            showSettings = false;
            showCredits = false;
        }

        /// <summary>타이틀: 카메라가 천천히 맵 위를 돌고, 계절이 5초마다 바뀐다 (USP 쇼케이스).</summary>
        void UpdateTitle(float dt)
        {
            if (waitClick) { titleTime = 0f; return; }
            titleTime += dt;

            int s = (int)(titleTime / 6f) % 4;
            if (s != titleSeason && seasonFx != null)
            {
                titleSeason = s;
                seasonFx.SetSeason((Season)s, false);
            }

            if (showHowTo || showSettings || showCredits)
            {
                if (GameInput.CancelPressed)
                {
                    if (showSettings) GameSettings.Save();
                    showHowTo = showSettings = showCredits = false;
                }
            }
            else if (GameInput.EndTurnPressed)
            {
                Sfx.Play(Sfx.Kind.Click);
                GoToRaceSelect();
            }
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (portraits != null) portraits.SetActive(mode == Mode.Menu || (state != null && state.GameOver));
            if (toastTimer > 0f) toastTimer -= dt;
            if (clickBlock > 0f) clickBlock -= dt;
            if (bannerTimer > 0f) bannerTimer -= dt;
            if (aiSummaryTimer > 0f) aiSummaryTimer -= dt;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                popups[i].Age += dt;
                if (popups[i].Age > 1.8f) popups.RemoveAt(i);
            }

            if (GameInput.LookToggleKey) ToggleLookDev();

            // 계절 풍경 미리보기 (1~4) — 시연용. 실제 규칙은 바뀌지 않고, 다음 행동 때 원래 계절로 돌아온다.
            int preview = GameInput.SeasonPreviewKey;
            if (preview >= 0 && seasonFx != null)
            {
                seasonFx.SetSeason((Season)preview, false);
                ShowToast("풍경 미리보기: " + GameData.SeasonOf((Season)preview).Name + " (규칙은 그대로)");
            }

            if (mode != Mode.Playing && stage != null) stage.Tick(dt, cam, seasonFx);
            if (mode == Mode.Title) { UpdateTitle(dt); return; }
            if (mode == Mode.Menu)
            {
                if (GameInput.CancelPressed) { Sfx.Play(Sfx.Kind.Click); GoToTitle(); }
                return;
            }
            if (state == null) return;

            if (aiPending)
            {
                aiTimer -= dt;
                if (aiTimer <= 0f) RunAiPhase();
            }

            UpdateHover();
            CheckTurnBanner();

            if (state.GameOver)
            {
                if (GameInput.RestartPressed)
                {
                    seed++;
                    StartGame(humanRace);
                }
                else if (GameInput.MenuPressed) BackToMenu();
                return;
            }

            if (aiPending) return;

            if (GameInput.EndTurnPressed) { EndPlayerTurn(); return; }
            if (GameInput.CancelPressed) Deselect();
            if (GameInput.NextUnitPressed) SelectNextUnit();
            if (GameInput.FoundCityPressed && selectedUnit != null) DoFoundCity(selectedUnit);
            if (GameInput.LeftClicked && hoverTile != null && !pointerOverUi && clickBlock <= 0f) OnTileClicked(hoverTile);
        }

        void UpdateHover()
        {
            hoverTile = null;

            Vector2 mouse = GameInput.MousePosition;
            pointerOverUi = IsOverUi(mouse);

            // 1) 화면에서 유닛·도시 모델 가까이를 가리키면 그 칸 (몸통·머리를 눌러도 선택되게)
            if (cam != null && !pointerOverUi)
            {
                HexCoord picked;
                if (PickPiece(mouse, out picked)) state.Map.TryGetTile(picked, out hoverTile);
            }

            // 2) 아니면 바닥 평면과 만나는 칸
            if (hoverTile == null && cam != null && !pointerOverUi)
            {
                Ray ray = cam.ScreenPointToRay(new Vector3(mouse.x, mouse.y, 0f));
                Plane ground = new Plane(Vector3.up, Vector3.zero);
                float distance;
                if (ground.Raycast(ray, out distance))
                {
                    HexCoord coord = HexMapView.FromWorld(ray.GetPoint(distance));
                    state.Map.TryGetTile(coord, out hoverTile);
                }
            }

            view.SetHover(hoverTile != null, hoverTile != null ? hoverTile.Coord : new HexCoord(0, 0));
        }

        /// <summary>마우스와 화면상 가장 가까운 (보이는) 유닛·도시를 찾는다.</summary>
        bool PickPiece(Vector2 mouse, out HexCoord coord)
        {
            coord = new HexCoord(0, 0);
            float best = 42f * Mathf.Clamp(Screen.height / 820f, 0.6f, 2.5f);
            best *= best;
            bool found = false;

            for (int i = 0; i < state.Units.Count; i++)
            {
                HexUnit u = state.Units[i];
                Vector3 world;
                if (!pieces.TryGetUnitPosition(u.Id, out world)) continue;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 sp = cam.WorldToScreenPoint(world + new Vector3(0f, 0.15f + k * 0.28f, 0f));
                    if (sp.z <= 0f) continue;
                    float dx = sp.x - mouse.x;
                    float dy = sp.y - mouse.y;
                    float d = dx * dx + dy * dy;
                    if (d < best)
                    {
                        best = d;
                        coord = u.Pos;
                        found = true;
                    }
                }
            }
            if (found) return true;

            PlayerState viewer = state.Players[GameState.ViewerPlayer];
            float cityBest = 55f * Mathf.Clamp(Screen.height / 820f, 0.6f, 2.5f);
            cityBest *= cityBest;
            for (int i = 0; i < state.Cities.Count; i++)
            {
                HexCity c = state.Cities[i];
                if (c.Owner != GameState.ViewerPlayer && !viewer.Explored.Contains(c.Pos)) continue;
                Vector3 sp = cam.WorldToScreenPoint(HexMapView.ToWorld(c.Pos) + new Vector3(0f, 0.5f, 0f));
                if (sp.z <= 0f) continue;
                float dx = sp.x - mouse.x;
                float dy = sp.y - mouse.y;
                float d = dx * dx + dy * dy;
                if (d < cityBest)
                {
                    cityBest = d;
                    coord = c.Pos;
                    found = true;
                }
            }
            return found;
        }

        // ───────────────────────── 입력 → 규칙 ─────────────────────────

        void OnTileClicked(HexTile tile)
        {
            HexCoord c = tile.Coord;

            if (selectedUnit != null && state.Units.Contains(selectedUnit) && selectedUnit.Owner == GameState.ViewerPlayer)
            {
                HexUnit target = state.UnitAt(c);
                if (target != null && target.Owner != GameState.ViewerPlayer && attackBuffer.Contains(c))
                {
                    DoAttack(selectedUnit, target);
                    return;
                }
                if (reach != null && reach.ContainsKey(c))
                {
                    DoMove(selectedUnit, c);
                    return;
                }
            }

            HexUnit unit = state.UnitAt(c);
            HexCity city = state.CityAt(c);

            // 선택한 유닛을 못 가는 칸으로 보내려 할 때 이유 안내
            bool selectsSomething = (unit != null && unit.Owner == GameState.ViewerPlayer) || (city != null && city.Owner == GameState.ViewerPlayer);
            if (!selectsSomething && selectedUnit != null && state.Units.Contains(selectedUnit) && selectedUnit.Owner == GameState.ViewerPlayer && c != selectedUnit.Pos)
            {
                if (selectedUnit.MovesLeft <= 0)
                    ShowToast("이 유닛은 이번 턴에 더 움직일 수 없어요 (방금 훈련했거나 이미 행동함)");
                else
                    ShowToast("거기까지는 갈 수 없어요 · 파랗게 빛나는 칸으로 이동할 수 있어요");
                return;
            }

            // 유닛이 선 도시 칸을 다시 누르면 도시 메뉴로 전환
            if (unit != null && unit == selectedUnit && city != null && city.Owner == GameState.ViewerPlayer)
            {
                SelectCity(city);
                return;
            }
            if (unit != null && unit.Owner == GameState.ViewerPlayer)
            {
                SelectUnit(unit);
                return;
            }
            if (city != null && city.Owner == GameState.ViewerPlayer)
            {
                SelectCity(city);
                return;
            }
            Deselect();
        }

        void SelectUnit(HexUnit u)
        {
            if (u != selectedUnit && mode == Mode.Playing) Sfx.Play(Sfx.Kind.Select, 0.7f);
            selectedUnit = u;
            selectedCity = null;
            RefreshHighlights();
        }

        void SelectCity(HexCity c)
        {
            if (c != selectedCity) Sfx.Play(Sfx.Kind.Select, 0.7f);
            selectedCity = c;
            selectedUnit = null;
            RefreshHighlights();
        }

        void Deselect()
        {
            selectedUnit = null;
            selectedCity = null;
            RefreshHighlights();
        }

        void SelectNextUnit()
        {
            List<HexUnit> mine = state.UnitsOf(GameState.ViewerPlayer);
            if (mine.Count == 0) return;

            int start = selectedUnit != null ? mine.IndexOf(selectedUnit) : -1;
            for (int step = 1; step <= mine.Count; step++)
            {
                HexUnit u = mine[(start + step + mine.Count) % mine.Count];
                if (u.MovesLeft > 0)
                {
                    SelectUnit(u);
                    camController.FocusOn(HexMapView.ToWorld(u.Pos));
                    return;
                }
            }
            ShowToast("움직일 수 있는 유닛이 없습니다");
        }

        void DoMove(HexUnit u, HexCoord dest)
        {
            string msg;
            if (!state.TryMove(u, dest, out msg)) ShowToast(msg);
            else Sfx.Play(Sfx.Kind.Move);
            Refresh();
        }

        void DoAttack(HexUnit attacker, HexUnit target)
        {
            string msg;
            if (!state.TryAttack(attacker, target, out msg)) ShowToast(msg);
            Refresh();
        }

        void DoFoundCity(HexUnit settler)
        {
            string msg;
            if (state.TryFoundCity(settler, out msg))
            {
                HexCity city = state.CityAt(settler.Pos);
                selectedUnit = null;
                Refresh();
                if (city != null) SelectCity(city);
            }
            else
            {
                ShowToast(msg);
                Refresh();
            }
        }

        void DoTrain(HexCity city, UnitType type)
        {
            string msg;
            if (!state.TryTrain(city, type, out msg)) ShowToast(msg);
            Refresh();
        }

        void DoBuild(HexCity city, BuildingType type)
        {
            string msg;
            if (!state.TryBuild(city, type, out msg)) ShowToast(msg);
            Refresh();
        }

        void EndPlayerTurn()
        {
            if (state.GameOver || !state.IsViewerTurn || aiPending) return;

            Deselect();
            aiEventStart = state.Events.Count;
            state.EndTurn();
            Refresh();
            StartAiIfNeeded();
        }

        void StartAiIfNeeded()
        {
            if (!state.GameOver && state.Players[state.CurrentPlayer].IsAi)
            {
                aiPending = true;
                aiTimer = AiThinkTime;
            }
        }

        void RunAiPhase()
        {
            int guard = 0;
            while (!state.GameOver && state.Players[state.CurrentPlayer].IsAi && guard++ < 4)
            {
                ai.PlayTurn(state, state.CurrentPlayer);
                state.EndTurn();
            }

            aiPending = false;
            Refresh();

            // 내 턴이 시작되면 움직일 수 있는 유닛을 하나 골라 준다.
            if (!state.GameOver && state.IsViewerTurn && selectedUnit == null && selectedCity == null) SelectNextUnit();
            BuildAiSummary(); // 위협이 있으면 카메라를 그쪽으로
        }

        /// <summary>상대 턴에 일어난 일 중 내가 알 수 있는 것을 요약한다.</summary>
        void BuildAiSummary()
        {
            aiSummary.Clear();
            if (state.GameOver) return;

            int me = GameState.ViewerPlayer;
            PlayerState viewer = state.Players[me];
            int attacked = 0, damage = 0, lost = 0, kills = 0, founded = 0, captured = 0;
            HexCoord focus = new HexCoord(0, 0);
            bool hasFocus = false;

            for (int i = aiEventStart; i < state.Events.Count; i++)
            {
                GameEvent e = state.Events[i];
                if (e.Player == me && e.Kind != GameEventKind.UnitKilled) continue;
                switch (e.Kind)
                {
                    case GameEventKind.UnitAttacked:
                        if (e.Player != me) { attacked++; damage += e.Value; focus = e.Pos; hasFocus = true; }
                        break;
                    case GameEventKind.UnitKilled:
                        if (e.Player != me) { lost++; focus = e.Pos; hasFocus = true; }
                        else kills++; // 반격으로 처치
                        break;
                    case GameEventKind.CityFounded:
                        if (viewer.Visible.Contains(e.Pos)) founded++;
                        break;
                    case GameEventKind.CityCaptured:
                        captured++; focus = e.Pos; hasFocus = true;
                        break;
                }
            }

            if (captured > 0) aiSummary.Add("<color=#ff7a6a>내 도시 " + captured + "곳을 빼앗겼어요!</color>");
            if (attacked + lost > 0) aiSummary.Add("적이 내 유닛을 " + (attacked + lost) + "번 공격했어요" + (lost > 0 ? " · <color=#ff7a6a>" + lost + "명 전사</color>" : "") + (damage > 0 ? " (피해 " + damage + ")" : ""));
            if (kills > 0) aiSummary.Add("<color=#9be58f>반격으로 적 " + kills + "명을 물리쳤어요</color>");
            if (founded > 0) aiSummary.Add("적이 새 도시를 세웠어요");

            // 위협: 내 도시 근처(2칸)에 보이는 적 병력
            foreach (HexCity c in state.CitiesOf(me))
            {
                int near = 0;
                foreach (HexUnit u in state.MilitaryOf(state.OtherPlayer(me)))
                {
                    if (viewer.Visible.Contains(u.Pos) && HexCoord.Distance(u.Pos, c.Pos) <= 2) near++;
                }
                if (near > 0)
                {
                    aiSummary.Add("<color=#ffb36a>" + c.Name + " 근처에 적 병력 " + near + "명!</color>");
                    if (!hasFocus) { focus = c.Pos; hasFocus = true; }
                }
            }

            if (aiSummary.Count > 0)
            {
                aiSummaryTimer = 6f;
                if (hasFocus) camController.FocusOn(HexMapView.ToWorld(focus));
            }
        }

        // ───────────────────────── 화면 갱신 ─────────────────────────

        /// <summary>상태가 바뀐 뒤 호출: 안개·말·하이라이트·로그를 한 번에 맞춘다.</summary>
        void Refresh()
        {
            if (state == null) return;

            if (selectedUnit != null && !state.Units.Contains(selectedUnit)) selectedUnit = null;
            if (selectedCity != null && selectedCity.Owner != GameState.ViewerPlayer) selectedCity = null;

            view.SetRuins(state.Ruins.Keys);
            if (seasonFx != null) seasonFx.SetSeason(state.CurrentSeason, false);
            UpdateOccupied();
            pieces.Sync(state);
            if (territory != null) territory.Sync(state);
            ProcessEvents();
            RefreshHighlights();
        }

        /// <summary>내가 볼 수 있는 유닛·도시 칸 목록을 맵 뷰에 넘긴다 (안개 속 적 위치는 새지 않게).</summary>
        void UpdateOccupied()
        {
            occupiedBuffer.Clear();
            PlayerState viewer = state.Players[GameState.ViewerPlayer];
            for (int i = 0; i < state.Units.Count; i++)
            {
                HexUnit u = state.Units[i];
                if (u.Owner == GameState.ViewerPlayer || viewer.Visible.Contains(u.Pos)) occupiedBuffer.Add(u.Pos);
            }
            for (int i = 0; i < state.Cities.Count; i++)
            {
                HexCity c = state.Cities[i];
                if (c.Owner == GameState.ViewerPlayer || viewer.Explored.Contains(c.Pos)) occupiedBuffer.Add(c.Pos);
            }
            view.SetOccupied(occupiedBuffer);
        }

        void RefreshHighlights()
        {
            rangeBuffer.Clear();
            attackBuffer.Clear();
            siteBuffer.Clear();
            reach = null;

            bool canAct = state != null && !state.GameOver && state.IsViewerTurn && !aiPending;

            if (canAct && selectedUnit != null && state.Units.Contains(selectedUnit))
            {
                reach = state.Reachable(selectedUnit, reachParents);
                foreach (KeyValuePair<HexCoord, int> kv in reach)
                {
                    HexCity city = state.CityAt(kv.Key);
                    if (city != null && city.Owner != GameState.ViewerPlayer) attackBuffer.Add(kv.Key);
                    else rangeBuffer.Add(kv.Key);
                }

                foreach (HexUnit target in state.AttackTargets(selectedUnit))
                {
                    attackBuffer.Add(target.Pos);
                }

                if (selectedUnit.Type == UnitType.Settler)
                {
                    if (state.IsValidCitySite(selectedUnit.Pos, selectedUnit) && selectedUnit.MovesLeft > 0) siteBuffer.Add(selectedUnit.Pos);
                    foreach (HexCoord pos in reach.Keys)
                    {
                        if (state.IsValidCitySite(pos, selectedUnit)) siteBuffer.Add(pos);
                    }
                }
            }

            view.ShowRange(rangeBuffer);
            view.ShowAttack(attackBuffer);
            view.ShowSites(siteBuffer);
            view.SetHighlights(rangeBuffer, attackBuffer, siteBuffer);

            if (selectedUnit != null) view.SetSelection(true, selectedUnit.Pos);
            else if (selectedCity != null) view.SetSelection(true, selectedCity.Pos);
            else view.SetSelection(false, new HexCoord(0, 0));
        }

        void ProcessEvents()
        {
            PlayerState viewer = state.Players[GameState.ViewerPlayer];
            while (eventCursor < state.Events.Count)
            {
                GameEvent e = state.Events[eventCursor++];

                bool show = e.Kind == GameEventKind.SeasonChanged
                         || e.Kind == GameEventKind.GameEnded
                         || e.Player == GameState.ViewerPlayer
                         || viewer.Visible.Contains(e.Pos);
                if (!show) continue;

                AddLog("T" + e.Turn + "  " + e.Text);

                Vector3 world = HexMapView.ToWorld(e.Pos) + new Vector3(0f, 1.0f, 0f);
                if ((e.Kind == GameEventKind.UnitAttacked || e.Kind == GameEventKind.UnitKilled) && e.UnitId >= 0)
                {
                    pieces.PlayAttack(e.UnitId, e.TargetId, e.Pos);
                    Sfx.Play(Sfx.Kind.Attack);
                    Sfx.Play(e.Kind == GameEventKind.UnitKilled ? Sfx.Kind.Death : Sfx.Kind.Hit);
                }
                switch (e.Kind)
                {
                    case GameEventKind.CityFounded: Sfx.Play(Sfx.Kind.Found); break;
                    case GameEventKind.CityCaptured: Sfx.Play(Sfx.Kind.Capture); break;
                    case GameEventKind.UnitTrained: if (e.Player == GameState.ViewerPlayer) Sfx.Play(Sfx.Kind.Train); break;
                    case GameEventKind.BuildingBuilt: if (e.Player == GameState.ViewerPlayer) Sfx.Play(Sfx.Kind.Build); break;
                    case GameEventKind.GameEnded: Sfx.Play(state.Winner == GameState.ViewerPlayer ? Sfx.Kind.Victory : Sfx.Kind.Defeat); break;
                    case GameEventKind.RuinExplored:
                        Sfx.Play(Sfx.Kind.Found);
                        if (e.UnitId >= 0) pieces.PlayCheer(e.UnitId);
                        AddPopup(world, GameState.RuinRewardName((GameState.RuinReward)e.Value) + "!", new Color(1f, 0.85f, 0.35f));
                        if (e.Player == GameState.ViewerPlayer) ShowBanner("유적 발견!", e.Text.Substring(e.Text.IndexOf('「')), UiTheme.Gold);
                        break;
                }
                if (e.Kind == GameEventKind.CityCaptured)
                {
                    HexUnit taker = state.UnitAt(e.Pos);
                    if (taker != null) pieces.PlayCheer(taker.Id);
                }

                switch (e.Kind)
                {
                    case GameEventKind.UnitAttacked:
                        AddPopup(world, "-" + e.Value, new Color(1f, 0.35f, 0.3f));
                        if (e.Value2 > 0) AddPopup(world + new Vector3(0.4f, -0.25f, 0f), "반격 -" + e.Value2, new Color(1f, 0.75f, 0.3f));
                        break;
                    case GameEventKind.UnitKilled:
                        AddPopup(world, "처치!", new Color(1f, 0.85f, 0.25f));
                        break;
                    case GameEventKind.CityFounded:
                        AddPopup(world, "도시 건설", new Color(0.6f, 0.95f, 0.6f));
                        break;
                    case GameEventKind.CityCaptured:
                        AddPopup(world, "점령!", new Color(1f, 0.85f, 0.25f));
                        break;
                }
            }
        }

        void AddLog(string line)
        {
            logLines.Add(line);
            if (logLines.Count > 60) logLines.RemoveAt(0);
        }

        void AddPopup(Vector3 world, string text, Color color)
        {
            Popup p = new Popup();
            p.World = world;
            p.Text = text;
            p.Color = color;
            popups.Add(p);
        }

        void ShowToast(string text)
        {
            toast = text;
            toastTimer = 2.2f;
            Sfx.Play(Sfx.Kind.Error, 0.8f);
        }
    }
}
