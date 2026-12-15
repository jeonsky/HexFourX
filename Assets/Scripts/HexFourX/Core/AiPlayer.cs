using System;
using System.Collections.Generic;

namespace HexFourX.Core
{
    /// <summary>
    /// 규칙 기반 AI. 우선순위 순서대로 판단한다.
    ///   1) 개척자: 입지가 좋은 곳으로 가서 도시를 세운다.
    ///   2) 전사: 이득이 되는 공격/점령이 있으면 실행 → 도시 근처에 적이 있으면 요격 → 병력이 모이면 적 수도로 진군.
    ///   3) 경제: 수비대 → 개척자 → 건물 → 추가 병력 순서로 구매.
    /// AI는 지도 전체 정보를 안다 (MVP 단순화).
    /// </summary>
    public sealed class AiPlayer
    {
        public const int MaxCities = 3;

        /// <summary>난이도: 쉬움이면 확장 한도와 병력 목표를 낮춘다.</summary>
        public bool Easy;

        readonly Random rng;

        public AiPlayer(int seed)
        {
            rng = new Random(seed);
        }

        public void PlayTurn(GameState s, int me)
        {
            if (s.GameOver || s.CurrentPlayer != me) return;

            RunSettlers(s, me);
            if (s.GameOver) return;
            RunWarriors(s, me);
            if (s.GameOver) return;
            RunEconomy(s, me);
        }

        // ───────────────────────── 개척자 ─────────────────────────

        void RunSettlers(GameState s, int me)
        {
            foreach (HexUnit u in s.UnitsOf(me, UnitType.Settler))
            {
                if (s.GameOver || !s.Units.Contains(u) || u.MovesLeft <= 0) continue;

                string msg;
                bool hasCity = s.CitiesOf(me).Count > 0;
                if (!hasCity && s.CanFoundCity(u, out msg))
                {
                    s.TryFoundCity(u, out msg);
                    continue;
                }

                HexCoord target;
                if (!ChooseSite(s, u, out target)) continue;

                if (!target.Equals(u.Pos)) StepToward(s, u, target);

                if (s.Units.Contains(u) && u.Pos.Equals(target) && s.CanFoundCity(u, out msg))
                {
                    s.TryFoundCity(u, out msg);
                }
            }
        }

        bool ChooseSite(GameState s, HexUnit settler, out HexCoord best)
        {
            best = settler.Pos;
            double bestScore = double.MinValue;
            bool found = false;
            Race race = s.Players[settler.Owner].Race;
            int enemy = s.OtherPlayer(settler.Owner);

            IList<HexTile> tiles = s.Map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                HexCoord pos = tiles[i].Coord;
                if (!s.IsValidCitySite(pos, settler)) continue;

                double score = s.SiteValue(pos, race);
                score -= 2.0 * HexCoord.Distance(settler.Pos, pos);

                foreach (HexUnit e in s.UnitsOf(enemy))
                {
                    if (GameData.IsMilitary(e.Type) && HexCoord.Distance(e.Pos, pos) <= 2) score -= 8.0;
                }
                foreach (HexCity c in s.CitiesOf(enemy))
                {
                    if (HexCoord.Distance(c.Pos, pos) <= 3) score -= 6.0;
                }
                score += rng.NextDouble() * 0.5;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = pos;
                    found = true;
                }
            }
            return found;
        }

        bool AnySiteAvailable(GameState s, int me)
        {
            IList<HexTile> tiles = s.Map.Tiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (s.IsValidCitySite(tiles[i].Coord, null)) return true;
            }
            return false;
        }

        // ───────────────────────── 전사 ─────────────────────────

        void RunWarriors(GameState s, int me)
        {
            int enemy = s.OtherPlayer(me);
            List<HexUnit> warriors = s.MilitaryOf(me);
            warriors.Sort((a, b) => b.Hp.CompareTo(a.Hp));

            foreach (HexUnit w in warriors)
            {
                if (s.GameOver) return;
                if (!s.Units.Contains(w) || w.MovesLeft <= 0) continue;

                if (TryAttackOrCapture(s, w, me)) continue;
                if (TryClaimRuin(s, w)) continue;
                Reposition(s, w, me, enemy);
            }
        }

        /// <summary>이번 턴에 닿는 유적이 있으면 가서 보상을 받는다.</summary>
        bool TryClaimRuin(GameState s, HexUnit w)
        {
            if (s.Ruins.Count == 0 || w.MovesLeft <= 0) return false;
            Dictionary<HexCoord, int> reach = s.Reachable(w);
            HexCoord best = w.Pos;
            int bestCost = int.MaxValue;
            foreach (KeyValuePair<HexCoord, int> kv in reach)
            {
                if (s.Ruins.ContainsKey(kv.Key) && kv.Value < bestCost)
                {
                    best = kv.Key;
                    bestCost = kv.Value;
                }
            }
            if (bestCost == int.MaxValue) return false;
            string msg;
            return s.TryMove(w, best, out msg);
        }

        static double Worth(HexUnit u)
        {
            return u.Type == UnitType.Settler ? 8.0 : 6.0;
        }

        bool TryAttackOrCapture(GameState s, HexUnit w, int me)
        {
            Dictionary<HexCoord, int> reach = s.Reachable(w);

            HexCoord bestStand = w.Pos;
            HexUnit bestTarget = null;
            bool bestIsCapture = false;
            double bestScore = 0.5; // 이보다 이득이 커야 실행

            List<HexCoord> stands = new List<HexCoord>();
            stands.Add(w.Pos);
            stands.AddRange(reach.Keys);

            foreach (HexCoord stand in stands)
            {
                int cost = stand.Equals(w.Pos) ? 0 : reach[stand];

                HexCity enemyCity = s.CityAt(stand);
                if (enemyCity != null && enemyCity.Owner != me && !stand.Equals(w.Pos))
                {
                    double captureScore = enemyCity.IsCapital ? 1000.0 : 40.0;
                    if (captureScore > bestScore)
                    {
                        bestScore = captureScore;
                        bestStand = stand;
                        bestTarget = null;
                        bestIsCapture = true;
                    }
                    continue;
                }

                if (w.MovesLeft - cost <= 0) continue; // 이동 후 공격할 이동력이 없음

                int range = w.Stats.Range;
                for (int ui = 0; ui < s.Units.Count; ui++)
                {
                    HexUnit e = s.Units[ui];
                    if (e.Owner == me) continue;
                    int dist = HexCoord.Distance(stand, e.Pos);
                    if (dist < 1 || dist > range) continue;
                    HexCoord n = e.Pos;

                    CombatPreview pv = Combat.Preview(s, w, stand, e);
                    double score = pv.DamageToDefender / (double)e.Stats.MaxHp * Worth(e)
                                 - pv.DamageToAttacker / (double)w.Stats.MaxHp * Worth(w);
                    if (pv.DefenderDies) score += Worth(e) * 0.7;
                    if (pv.AttackerDies) score -= Worth(w);
                    score += 0.2 * Combat.DefenseMultiplier(s, me, stand);

                    HexCity enemyHome = s.CityAt(n);
                    if (enemyHome != null && enemyHome.Owner != me && pv.DefenderDies)
                    {
                        score += enemyHome.IsCapital ? 4.0 : 1.5; // 수비대를 치우면 점령 기회
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestStand = stand;
                        bestTarget = e;
                        bestIsCapture = false;
                    }
                }
            }

            string msg;
            if (bestIsCapture)
            {
                s.TryMove(w, bestStand, out msg);
                return true;
            }

            if (bestTarget != null)
            {
                if (!bestStand.Equals(w.Pos) && !s.TryMove(w, bestStand, out msg)) return false;
                if (s.Units.Contains(w) && s.Units.Contains(bestTarget)) s.TryAttack(w, bestTarget, out msg);
                return true;
            }
            return false;
        }

        void Reposition(GameState s, HexUnit w, int me, int enemy)
        {
            List<HexCity> myCities = s.CitiesOf(me);
            HexCity here = s.CityAt(w.Pos);
            bool onMyCity = here != null && here.Owner == me;

            // 수도 수비대는 자리를 지킨다.
            if (onMyCity && here.IsCapital) return;

            // 1) 도시 가까이 온 적을 요격한다.
            HexUnit threat = null;
            int threatDistance = int.MaxValue;
            foreach (HexUnit e in s.UnitsOf(enemy))
            {
                foreach (HexCity c in myCities)
                {
                    int d = HexCoord.Distance(e.Pos, c.Pos);
                    if (d <= 3 && d < threatDistance)
                    {
                        threatDistance = d;
                        threat = e;
                    }
                }
            }

            HexCoord goal;
            bool hasGoal = false;
            if (threat != null)
            {
                goal = threat.Pos;
                hasGoal = true;
            }
            else
            {
                goal = w.Pos;
                if (ShouldAdvance(s, me, enemy))
                {
                    HexCity target = s.CapitalOf(enemy);
                    if (target == null)
                    {
                        List<HexCity> others = s.CitiesOf(enemy);
                        if (others.Count > 0) target = others[0];
                    }
                    if (target != null)
                    {
                        goal = target.Pos;
                        hasGoal = true;
                    }
                }
            }

            if (!hasGoal)
            {
                // 진군하지 않을 때는 수도 근처에서 대기한다.
                HexCity capital = s.CapitalOf(me);
                if (capital == null || HexCoord.Distance(w.Pos, capital.Pos) <= 2) return;
                goal = capital.Pos;
            }

            StepToward(s, w, goal);
        }

        /// <summary>진군 조건: 야전 병력이 충분하거나, 후반이거나, 상대에게 전사가 없을 때.</summary>
        bool ShouldAdvance(GameState s, int me, int enemy)
        {
            int field = 0;
            foreach (HexUnit u in s.MilitaryOf(me))
            {
                HexCity c = s.CityAt(u.Pos);
                bool garrison = c != null && c.Owner == me && c.IsCapital;
                if (!garrison) field++;
            }

            if (s.CountMilitary(enemy) == 0 && field >= 1 && s.Turn >= 4) return true;
            if (field >= 3 && s.Turn >= 5) return true;
            if (field >= 2 && s.Turn >= 8) return true;
            if (field >= 1 && s.Turn >= 12) return true;
            return false;
        }

        /// <summary>이번 턴 갈 수 있는 칸 중 목표에 가장 가까워지는 칸으로 이동한다.</summary>
        void StepToward(GameState s, HexUnit u, HexCoord goal)
        {
            Dictionary<HexCoord, int> dist = s.DistancesTo(goal, u.Owner);
            int current;
            if (!dist.TryGetValue(u.Pos, out current)) current = int.MaxValue;

            Dictionary<HexCoord, int> reach = s.Reachable(u);
            HexCoord best = u.Pos;
            int bestDist = current;
            double bestDefense = 0.0;

            foreach (KeyValuePair<HexCoord, int> kv in reach)
            {
                int d;
                if (!dist.TryGetValue(kv.Key, out d)) continue;
                double defense = Combat.DefenseMultiplier(s, u.Owner, kv.Key);
                if (d < bestDist || (d == bestDist && !best.Equals(u.Pos) && defense > bestDefense))
                {
                    bestDist = d;
                    best = kv.Key;
                    bestDefense = defense;
                }
            }

            if (!best.Equals(u.Pos))
            {
                string msg;
                s.TryMove(u, best, out msg);
            }
        }

        // ───────────────────────── 경제 ─────────────────────────

        void RunEconomy(GameState s, int me)
        {
            int enemy = s.OtherPlayer(me);
            List<HexCity> cities = s.CitiesOf(me);
            cities.Sort((a, b) => b.IsCapital.CompareTo(a.IsCapital));

            int settlers = s.CountUnits(me, UnitType.Settler);
            string msg;

            foreach (HexCity c in cities)
            {
                if (s.GameOver) return;

                // 1) 수비대
                HexUnit onCity = s.UnitAt(c.Pos);
                bool hasGarrison = onCity != null && onCity.Owner == me && GameData.IsMilitary(onCity.Type);
                if (!hasGarrison && s.CanTrain(c, UnitType.Warrior, out msg))
                {
                    s.TryTrain(c, UnitType.Warrior, out msg);
                }

                // 2) 확장
                if (c.IsCapital && cities.Count + settlers < (Easy ? 2 : MaxCities) && s.Turn <= 12 && AnySiteAvailable(s, me)
                    && s.CanTrain(c, UnitType.Settler, out msg))
                {
                    s.TryTrain(c, UnitType.Settler, out msg);
                    settlers++;
                }

                // 3) 건물
                BuildingType? wanted = PickBuilding(s, c, me, enemy);
                if (wanted.HasValue && s.CanBuild(c, wanted.Value, out msg))
                {
                    s.TryBuild(c, wanted.Value, out msg);
                }

                // 4) 추가 병력
                int guard = 0;
                while (guard++ < 3 && WantMoreWarriors(s, me, enemy))
                {
                    UnitType pick = PickMilitary(s, c, me);
                    if (!s.CanTrain(c, pick, out msg)) break;
                    s.TryTrain(c, pick, out msg);
                }
            }
        }

        BuildingType? PickBuilding(GameState s, HexCity c, int me, int enemy)
        {
            bool enemyNear = false;
            foreach (HexUnit e in s.MilitaryOf(enemy))
            {
                if (HexCoord.Distance(e.Pos, c.Pos) <= 5) enemyNear = true;
            }

            if (enemyNear && !c.Has(BuildingType.Wall)) return BuildingType.Wall;
            if (!c.Has(BuildingType.Farm) && s.Turn <= 12) return BuildingType.Farm;
            if (!c.Has(BuildingType.Workshop) && s.Turn <= 12) return BuildingType.Workshop;
            if (!c.Has(BuildingType.Wall) && c.IsCapital && s.Turn >= 6) return BuildingType.Wall;
            return null;
        }

        /// <summary>고유 유닛과 전사를 번갈아 (고유 유닛 수가 전사 수 이하이면 고유 유닛).</summary>
        UnitType PickMilitary(GameState s, HexCity c, int me)
        {
            UnitType unique = GameData.UniqueUnit(s.Players[me].Race);
            string msg;
            if (s.CountUnits(me, unique) <= s.CountUnits(me, UnitType.Warrior) && s.CanTrain(c, unique, out msg)) return unique;
            return UnitType.Warrior;
        }

        bool WantMoreWarriors(GameState s, int me, int enemy)
        {
            int mine = s.CountMilitary(me);
            int theirs = s.CountMilitary(enemy);
            int desired = Easy ? Math.Max(2, theirs) : Math.Max(3, theirs + 1);
            return mine < desired;
        }
    }
}
