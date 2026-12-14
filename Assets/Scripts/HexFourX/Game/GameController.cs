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

        enum Mode { Menu, Playing }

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

        // 게임
        Mode mode = Mode.Menu;
        GameState state;
        AiPlayer ai;
        Race humanRace = Race.Human;
        Race aiRace = Race.Elf;
        int seed = FirstSeed;
        bool easyMode = true; // 시연 기본값: 쉬움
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
            BuildMenuBackdrop();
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
                light.shadowStrength = 0.65f;
                lightObject.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.52f, 0.57f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.45f, 0.48f);
                RenderSettings.ambientGroundColor = new Color(0.28f, 0.27f, 0.26f);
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

            GameObject studioObject = new GameObject("Portraits");
            studioObject.transform.SetParent(transform, false);
            portraits = studioObject.AddComponent<PortraitStudio>();
            cam.cullingMask &= ~(1 << PortraitStudio.PortraitLayer);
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
            pieces.Clear();

            Vector3 min, max;
            view.GetBounds(out min, out max);
            camController.Setup((min + max) * 0.5f, min, max);

            mode = Mode.Playing;
            clickBlock = 0.3f;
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
            Vector3 min, max;
            view.GetBounds(out min, out max);
            camController.Setup((min + max) * 0.5f, min, max);
        }

        // ───────────────────────── 매 프레임 ─────────────────────────

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (portraits != null) portraits.SetActive(mode == Mode.Menu || (state != null && state.GameOver));
            if (toastTimer > 0f) toastTimer -= dt;
            if (clickBlock > 0f) clickBlock -= dt;
            if (bannerTimer > 0f) bannerTimer -= dt;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                popups[i].Age += dt;
                if (popups[i].Age > 1.8f) popups.RemoveAt(i);
            }

            if (mode != Mode.Playing || state == null) return;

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
        }

        // ───────────────────────── 화면 갱신 ─────────────────────────

        /// <summary>상태가 바뀐 뒤 호출: 안개·말·하이라이트·로그를 한 번에 맞춘다.</summary>
        void Refresh()
        {
            if (state == null) return;

            if (selectedUnit != null && !state.Units.Contains(selectedUnit)) selectedUnit = null;
            if (selectedCity != null && selectedCity.Owner != GameState.ViewerPlayer) selectedCity = null;

            UpdateOccupied();
            pieces.Sync(state);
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
                reach = state.Reachable(selectedUnit);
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
