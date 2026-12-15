using System;
using System.Collections.Generic;

namespace HexFourX.Core
{
    /// <summary>
    /// 한 판의 전체 상태와 턴 진행. UnityEngine에 의존하지 않는다.
    /// 플레이어 0이 사람(화면을 보는 쪽), 플레이어 1이 AI.
    /// 한 라운드 = 플레이어 0의 턴 → 플레이어 1의 턴. 총 20라운드(4계절 x 5턴).
    /// </summary>
    public sealed partial class GameState
    {
        /// <summary>플레이어별 수입 배율 (난이도용: 쉬움이면 AI 수입을 줄인다).</summary>
        public readonly double[] IncomeScale = { 1.0, 1.0 };

        /// <summary>
        /// "을(를)", "이(가)", "은(는)", "와(과)" 를 앞 글자 받침에 맞춰 하나로 고른다.
        /// 괄호·공백은 건너뛰고 마지막 한글/숫자를 기준으로 한다 (예: "플레이어(인간)이(가)" → "플레이어(인간)이").
        /// </summary>
        // ───────────────────────── 유적 ─────────────────────────

        public enum RuinReward { Supplies = 0, Recruit = 1, AncientMap = 2 }

        /// <summary>남아 있는 유적과 보상 종류. 맵이 점대칭이라 양쪽에 같은 보상이 짝으로 놓인다.</summary>
        public readonly Dictionary<HexCoord, RuinReward> Ruins = new Dictionary<HexCoord, RuinReward>();

        public const int RuinPairs = 2;

        HexCoord Mirror(HexCoord c)
        {
            return new HexCoord(Map.StartA.Q + Map.StartB.Q - c.Q, Map.StartA.R + Map.StartB.R - c.R);
        }

        void PlaceRuins()
        {
            List<HexCoord> candidates = new List<HexCoord>();
            IList<HexTile> tiles = Map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                HexCoord c = tiles[i].Coord;
                HexCoord m = Mirror(c);
                if (!Map.Contains(m) || m.Equals(c)) continue;
                if (HexCoord.Distance(c, Map.StartA) < 3 || HexCoord.Distance(c, Map.StartB) < 3) continue;
                if (UnitAt(c) != null) continue;
                candidates.Add(c);
            }

            Random rng = new Random(Seed * 7919 + 17);
            // 섞기
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                HexCoord t = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = t;
            }

            int pair = 0;
            int firstReward = rng.Next(3);
            foreach (HexCoord c in candidates)
            {
                if (pair >= RuinPairs) break;
                HexCoord m = Mirror(c);
                bool tooClose = false;
                foreach (HexCoord r in Ruins.Keys)
                {
                    if (HexCoord.Distance(r, c) < 3 || HexCoord.Distance(r, m) < 3) tooClose = true;
                }
                if (tooClose || HexCoord.Distance(c, m) < 3) continue;

                RuinReward reward = (RuinReward)((firstReward + pair) % 3);
                Ruins[c] = reward;
                Ruins[m] = reward;
                pair++;
            }
        }

        public static string RuinRewardName(RuinReward r)
        {
            switch (r)
            {
                case RuinReward.Recruit: return "잠든 용사";
                case RuinReward.AncientMap: return "고대 지도";
                default: return "고대 창고";
            }
        }

        /// <summary>유닛이 유적 칸에 들어오면 호출: 보상을 주고 유적을 없앤다.</summary>
        void ClaimRuin(HexUnit u, HexCoord pos)
        {
            RuinReward reward;
            if (!Ruins.TryGetValue(pos, out reward)) return;
            Ruins.Remove(pos);

            PlayerState p = Players[u.Owner];
            string detail;
            switch (reward)
            {
                case RuinReward.Recruit:
                {
                    HexCoord spot = pos;
                    bool found = false;
                    if (CountUnits(u.Owner) < MaxUnits(u.Owner))
                    {
                        foreach (HexCoord n in pos.Neighbors())
                        {
                            if (!Map.Contains(n) || UnitAt(n) != null) continue;
                            HexCity c = CityAt(n);
                            if (c != null && c.Owner != u.Owner) continue;
                            spot = n;
                            found = true;
                            break;
                        }
                    }
                    if (found)
                    {
                        HexUnit w = AddUnit(u.Owner, UnitType.Warrior, spot);
                        w.MovesLeft = 0;
                        detail = "전사 1명이 합류했습니다";
                    }
                    else
                    {
                        p.Food += 8;
                        p.Production += 8;
                        detail = "자리가 없어 식량 +8 · 생산 +8을 얻었습니다";
                    }
                    break;
                }
                case RuinReward.AncientMap:
                    foreach (HexCoord c in pos.Range(3))
                    {
                        if (Map.Contains(c)) p.Explored.Add(c);
                    }
                    p.Production += 5;
                    detail = "주변 지도가 밝혀지고 생산 +5를 얻었습니다";
                    break;
                default:
                    p.Food += 10;
                    p.Production += 10;
                    detail = "식량 +10 · 생산 +10을 얻었습니다";
                    break;
            }

            GameEvent e = AddEvent(GameEventKind.RuinExplored, u.Owner, pos, (int)reward, 0,
                PlayerLabel(u.Owner) + "이(가) 유적에서 「" + RuinRewardName(reward) + "」 발견 · " + detail);
            e.UnitId = u.Id;
            RefreshVision();
        }

        /// <summary>전투 유닛 목록 / 수 (개척자 제외).</summary>
        public List<HexUnit> MilitaryOf(int player)
        {
            List<HexUnit> list = new List<HexUnit>();
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == player && GameData.IsMilitary(Units[i].Type)) list.Add(Units[i]);
            }
            return list;
        }

        public int CountMilitary(int player)
        {
            int n = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == player && GameData.IsMilitary(Units[i].Type)) n++;
            }
            return n;
        }

        public static string FixJosa(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('(') < 0) return text;
            string[,] pairs = { { "을(를)", "을", "를" }, { "이(가)", "이", "가" }, { "은(는)", "은", "는" }, { "과(와)", "과", "와" } };
            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                bool replaced = false;
                for (int k = 0; k < pairs.GetLength(0); k++)
                {
                    string pat = pairs[k, 0];
                    if (string.CompareOrdinal(text, i, pat, 0, pat.Length) != 0) continue;
                    int batchim = LastBatchim(sb);
                    if (batchim < 0) break; // 판단 불가 → 원문 유지
                    bool has = batchim > 0;
                    sb.Append(has ? pairs[k, 1] : pairs[k, 2]);
                    i += pat.Length;
                    replaced = true;
                    break;
                }
                if (!replaced)
                {
                    sb.Append(text[i]);
                    i++;
                }
            }
            return sb.ToString();
        }

        /// <summary>앞쪽의 마지막 한글/숫자 받침: 1 있음, 0 없음, -1 판단 불가.</summary>
        static int LastBatchim(System.Text.StringBuilder sb)
        {
            for (int j = sb.Length - 1; j >= 0; j--)
            {
                char c = sb[j];
                if (c == ')' || c == ' ' || c == '(' ) continue;
                if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28 != 0 ? 1 : 0;
                if (c >= '0' && c <= '9') return "013678".IndexOf(c) >= 0 ? 1 : 0;
                return -1;
            }
            return -1;
        }
        /// <summary>안개(HexTile.Fog)를 보여주는 기준 플레이어.</summary>
        public const int ViewerPlayer = 0;

        public readonly GameMap Map;
        public readonly int Seed;
        public readonly List<PlayerState> Players = new List<PlayerState>();
        public readonly List<HexUnit> Units = new List<HexUnit>();
        public readonly List<HexCity> Cities = new List<HexCity>();
        public readonly List<GameEvent> Events = new List<GameEvent>();

        public int Turn { get; private set; }
        public int CurrentPlayer { get; private set; }
        public bool GameOver { get; private set; }
        public int Winner { get; private set; }
        public string EndReason { get; private set; }

        int nextId = 1;
        int phase; // 한 라운드 안에서 몇 번째 플레이어 차례인지 (0부터)

        GameState(int seed)
        {
            Seed = seed;
            Map = new GameMap(GameData.MapWidth, GameData.MapHeight, seed);
            Winner = -1;
            EndReason = "";
        }

        public static GameState NewGame(int seed, Race race0, Race race1, bool ai0, bool ai1)
        {
            GameState s = new GameState(seed);
            s.Players.Add(new PlayerState { Id = 0, Race = race0, IsAi = ai0, Food = GameData.StartFood, Production = GameData.StartProduction });
            s.Players.Add(new PlayerState { Id = 1, Race = race1, IsAi = ai1, Food = GameData.StartFood, Production = GameData.StartProduction });

            s.SpawnStartingUnits(0, s.Map.StartA, s.Map.StartB);
            s.SpawnStartingUnits(1, s.Map.StartB, s.Map.StartA);
            s.PlaceRuins();

            s.Turn = 1;
            s.phase = 0;
            s.CurrentPlayer = s.FirstPlayerOfRound;
            s.BeginPlayerPhase(s.CurrentPlayer);
            return s;
        }

        void SpawnStartingUnits(int owner, HexCoord start, HexCoord enemyStart)
        {
            AddUnit(owner, UnitType.Settler, start);

            HexCoord best = start;
            int bestDistance = int.MaxValue;
            foreach (HexCoord n in start.Neighbors())
            {
                if (!Map.Contains(n) || UnitAt(n) != null) continue;
                int d = HexCoord.Distance(n, enemyStart);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = n;
                }
            }
            AddUnit(owner, UnitType.Warrior, best);
        }

        HexUnit AddUnit(int owner, UnitType type, HexCoord pos)
        {
            HexUnit u = new HexUnit();
            u.Id = nextId++;
            u.Owner = owner;
            u.Type = type;
            u.Pos = pos;
            u.Hp = GameData.Unit(type).MaxHp;
            u.MovesLeft = 0;
            Units.Add(u);
            return u;
        }

        // ───────────────────────── 조회 ─────────────────────────

        public Season CurrentSeason
        {
            get
            {
                int index = (Turn - 1) / GameData.TurnsPerSeason;
                if (index < 0) index = 0;
                if (index > 3) index = 3;
                return (Season)index;
            }
        }

        /// <summary>선공은 라운드마다 번갈아 한다 (홀수 턴: 플레이어 0, 짝수 턴: 플레이어 1). 선공 이점을 상쇄하기 위함.</summary>
        public int FirstPlayerOfRound { get { return (Turn % 2 == 1) ? 0 : 1; } }

        public bool IsViewerTurn { get { return CurrentPlayer == ViewerPlayer && !GameOver; } }

        public HexUnit UnitAt(HexCoord pos)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Pos.Equals(pos)) return Units[i];
            }
            return null;
        }

        public HexCity CityAt(HexCoord pos)
        {
            for (int i = 0; i < Cities.Count; i++)
            {
                if (Cities[i].Pos.Equals(pos)) return Cities[i];
            }
            return null;
        }

        public List<HexUnit> UnitsOf(int owner)
        {
            List<HexUnit> list = new List<HexUnit>();
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == owner) list.Add(Units[i]);
            }
            return list;
        }

        public List<HexUnit> UnitsOf(int owner, UnitType type)
        {
            List<HexUnit> list = new List<HexUnit>();
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == owner && Units[i].Type == type) list.Add(Units[i]);
            }
            return list;
        }

        public List<HexCity> CitiesOf(int owner)
        {
            List<HexCity> list = new List<HexCity>();
            for (int i = 0; i < Cities.Count; i++)
            {
                if (Cities[i].Owner == owner) list.Add(Cities[i]);
            }
            return list;
        }

        public HexCity CapitalOf(int owner)
        {
            for (int i = 0; i < Cities.Count; i++)
            {
                if (Cities[i].Owner == owner && Cities[i].IsCapital) return Cities[i];
            }
            return null;
        }

        public int CountUnits(int owner)
        {
            int n = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == owner) n++;
            }
            return n;
        }

        public int CountUnits(int owner, UnitType type)
        {
            int n = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i].Owner == owner && Units[i].Type == type) n++;
            }
            return n;
        }

        public int MaxUnits(int owner)
        {
            return GameData.BaseUnitCap + GameData.UnitCapPerCity * CitiesOf(owner).Count;
        }

        public int OtherPlayer(int player)
        {
            return player == 0 ? 1 : 0;
        }

        public string PlayerLabel(int player)
        {
            if (player < 0 || player >= Players.Count) return "시스템";
            PlayerState p = Players[player];
            return (p.IsAi ? "AI" : "플레이어") + "(" + GameData.RaceOf(p.Race).Name + ")";
        }

        // ───────────────────────── 경제 ─────────────────────────

        /// <summary>한 도시의 이번 턴 산출 (계절 보정 포함).</summary>
        public Yield CityIncome(HexCity city)
        {
            Race race = Players[city.Owner].Race;
            Yield y = GameData.CityCenter;

            foreach (HexCoord c in city.Pos.Range(1))
            {
                if (c.Equals(city.Pos)) continue;
                HexTile tile;
                if (!Map.TryGetTile(c, out tile)) continue;
                y += GameData.TileYield(race, tile.Terrain);
            }

            if (city.Has(BuildingType.Farm)) y.Food += GameData.FarmFoodBonus;
            if (city.Has(BuildingType.Workshop)) y.Production += GameData.WorkshopProductionBonus;

            SeasonStats season = GameData.SeasonOf(CurrentSeason);
            return new Yield(
                GameData.RoundInt(y.Food * season.FoodMult),
                GameData.RoundInt(y.Production * season.ProductionMult));
        }

        public Yield PlayerIncome(int owner)
        {
            Yield total = new Yield(0, 0);
            for (int i = 0; i < Cities.Count; i++)
            {
                if (Cities[i].Owner == owner) total += CityIncome(Cities[i]);
            }
            return total;
        }

        /// <summary>도시를 세웠을 때 기대 산출 (AI의 입지 평가용, 계절·건물 제외).</summary>
        public int SiteValue(HexCoord pos, Race race)
        {
            int value = 0;
            foreach (HexCoord c in pos.Range(1))
            {
                HexTile tile;
                if (!Map.TryGetTile(c, out tile)) continue;
                Yield y = GameData.TileYield(race, tile.Terrain);
                value += y.Food + y.Production;
            }
            return value;
        }

        // ───────────────────────── 시야 ─────────────────────────

        /// <summary>모든 플레이어의 시야와 탐험 기록을 다시 계산하고, 기준 플레이어의 안개를 타일에 반영한다.</summary>
        public void RefreshVision()
        {
            for (int p = 0; p < Players.Count; p++)
            {
                PlayerState ps = Players[p];
                ps.Visible.Clear();
                for (int i = 0; i < Units.Count; i++)
                {
                    if (Units[i].Owner == p) AddVision(ps, Units[i].Pos);
                }
                for (int i = 0; i < Cities.Count; i++)
                {
                    if (Cities[i].Owner == p) AddVision(ps, Cities[i].Pos);
                }
            }

            PlayerState viewer = Players[ViewerPlayer];
            IList<HexTile> tiles = Map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                HexTile t = tiles[i];
                if (viewer.Visible.Contains(t.Coord)) t.Fog = FogState.Visible;
                else if (viewer.Explored.Contains(t.Coord)) t.Fog = FogState.Explored;
                else t.Fog = FogState.Hidden;
            }
        }

        void AddVision(PlayerState ps, HexCoord center)
        {
            foreach (HexCoord c in center.Range(GameData.VisionRadius))
            {
                if (!Map.Contains(c)) continue;
                ps.Visible.Add(c);
                ps.Explored.Add(c);
            }
        }

        /// <summary>AI 행동 중에는 탐험 기록만 가볍게 갱신한다.</summary>
        void ExploreAround(int player, HexCoord center)
        {
            PlayerState ps = Players[player];
            foreach (HexCoord c in center.Range(GameData.VisionRadius))
            {
                if (Map.Contains(c)) ps.Explored.Add(c);
            }
        }

        void AfterAction(int player, HexCoord where)
        {
            if (player == ViewerPlayer) RefreshVision();
            else ExploreAround(player, where);
        }

        // ───────────────────────── 턴 진행 ─────────────────────────

        void BeginPlayerPhase(int p)
        {
            PlayerState ps = Players[p];

            if (Turn > 1)
            {
                Yield income = PlayerIncome(p);
                double scale = IncomeScale[p];
                ps.Food += scale >= 0.999 ? income.Food : GameData.RoundInt(income.Food * scale);
                ps.Production += scale >= 0.999 ? income.Production : GameData.RoundInt(income.Production * scale);
            }

            int moveDelta = GameData.SeasonOf(CurrentSeason).MoveDelta;
            for (int i = 0; i < Units.Count; i++)
            {
                HexUnit u = Units[i];
                if (u.Owner != p) continue;

                int max = u.Stats.MaxHp;
                if (u.Hp < max)
                {
                    HexCity c = CityAt(u.Pos);
                    int heal = (c != null && c.Owner == p) ? GameData.HealInCity : (!u.ActedThisTurn ? GameData.HealResting : 0);
                    u.Hp = Math.Min(max, u.Hp + heal);
                }

                u.ActedThisTurn = false;
                u.MovesLeft = Math.Max(1, u.Stats.Moves + moveDelta);
            }

            RefreshVision();
        }

        /// <summary>현재 플레이어의 턴을 끝낸다. 마지막 차례였다면 라운드가 넘어간다.</summary>
        public void EndTurn()
        {
            if (GameOver) return;

            phase++;
            if (phase >= Players.Count)
            {
                if (Turn >= GameData.TotalTurns)
                {
                    FinishByScore();
                    return;
                }

                Season before = CurrentSeason;
                Turn++;
                phase = 0;

                if (CurrentSeason != before)
                {
                    SeasonStats ss = GameData.SeasonOf(CurrentSeason);
                    AddEvent(GameEventKind.SeasonChanged, -1, default(HexCoord), (int)CurrentSeason, 0,
                        ss.Name + "이(가) 왔습니다 · " + ss.Description);
                }
            }

            CurrentPlayer = (FirstPlayerOfRound + phase) % Players.Count;
            BeginPlayerPhase(CurrentPlayer);
        }

        // ───────────────────────── 점수 · 종료 ─────────────────────────

        public ScoreBreakdown ScoreOf(int player)
        {
            int cities = 0;
            int buildings = 0;
            for (int i = 0; i < Cities.Count; i++)
            {
                if (Cities[i].Owner != player) continue;
                cities++;
                buildings += Cities[i].Buildings.Count;
            }

            ScoreBreakdown s = new ScoreBreakdown();
            s.Explore = Players[player].Explored.Count / GameData.ExploreTilesPerPoint;
            s.Expand = cities * GameData.PointsPerCity;
            s.Exploit = buildings * GameData.PointsPerBuilding;
            s.Exterminate = Players[player].Kills * GameData.PointsPerKill;
            return s;
        }

        void FinishByScore()
        {
            ScoreBreakdown a = ScoreOf(0);
            ScoreBreakdown b = ScoreOf(1);

            int winner = -1;
            if (a.Total != b.Total) winner = a.Total > b.Total ? 0 : 1;
            else
            {
                int ca = CitiesOf(0).Count;
                int cb = CitiesOf(1).Count;
                if (ca != cb) winner = ca > cb ? 0 : 1;
            }

            EndGame(winner, "20턴 종료 · 점수 비교 (" + a.Total + " : " + b.Total + ")");
        }

        void EndGame(int winner, string reason)
        {
            if (GameOver) return;
            GameOver = true;
            Winner = winner;
            EndReason = reason;
            AddEvent(GameEventKind.GameEnded, winner, default(HexCoord), winner, 0, reason);
        }

        /// <summary>도시도 개척자도 없는 플레이어는 패배한다.</summary>
        void CheckElimination()
        {
            if (GameOver) return;
            for (int p = 0; p < Players.Count; p++)
            {
                bool hasCity = CitiesOf(p).Count > 0;
                bool hasSettler = CountUnits(p, UnitType.Settler) > 0;
                if (!hasCity && !hasSettler)
                {
                    EndGame(OtherPlayer(p), PlayerLabel(p) + " 전멸");
                    return;
                }
            }
        }

        GameEvent AddEvent(GameEventKind kind, int player, HexCoord pos, int value, int value2, string text)
        {
            GameEvent e = new GameEvent();
            e.Kind = kind;
            e.Turn = Turn;
            e.Player = player;
            e.Pos = pos;
            e.Value = value;
            e.Value2 = value2;
            e.Text = FixJosa(text);
            Events.Add(e);
            return e;
        }
    }
}
