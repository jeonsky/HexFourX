using System;
using System.Collections.Generic;

namespace HexFourX.Core
{
    /// <summary>플레이어가 할 수 있는 행동: 이동, 공격, 도시 건설, 유닛 훈련, 건물 건설.</summary>
    public sealed partial class GameState
    {
        // ───────────────────────── 이동 ─────────────────────────

        public int MoveCost(int owner, TerrainType terrain)
        {
            return GameData.MoveCost(Players[owner].Race, terrain);
        }

        /// <summary>
        /// 유닛이 이번 턴 이동할 수 있는 칸과 소모 이동력.
        /// 이동력이 1이라도 남아 있으면 지형 비용이 더 커도 한 칸은 들어갈 수 있다 (문명식).
        /// 아군은 통과할 수 있지만 그 칸에 멈출 수는 없고, 적 유닛은 막는다.
        /// 전사는 비어 있는 적 도시에 들어가 점령할 수 있다 (거기서 이동 종료).
        /// </summary>
        public Dictionary<HexCoord, int> Reachable(HexUnit u)
        {
            return Reachable(u, null);
        }

        /// <summary>parents를 넘기면 각 칸의 직전 칸을 채워 준다 (이동 경로 미리보기용).</summary>
        public Dictionary<HexCoord, int> Reachable(HexUnit u, Dictionary<HexCoord, HexCoord> parents)
        {
            if (parents != null) parents.Clear();
            Dictionary<HexCoord, int> result = new Dictionary<HexCoord, int>();
            if (u.MovesLeft <= 0) return result;

            Dictionary<HexCoord, int> dist = new Dictionary<HexCoord, int>();
            HashSet<HexCoord> done = new HashSet<HexCoord>();
            dist[u.Pos] = 0;

            while (true)
            {
                bool found = false;
                HexCoord cur = default(HexCoord);
                int best = int.MaxValue;
                foreach (KeyValuePair<HexCoord, int> kv in dist)
                {
                    if (done.Contains(kv.Key) || kv.Value >= best) continue;
                    best = kv.Value;
                    cur = kv.Key;
                    found = true;
                }
                if (!found) break;

                done.Add(cur);
                if (best >= u.MovesLeft) continue;

                if (!cur.Equals(u.Pos))
                {
                    HexCity here = CityAt(cur);
                    if (here != null && here.Owner != u.Owner) continue; // 적 도시 진입 = 점령, 더 못 감
                }

                foreach (HexCoord n in cur.Neighbors())
                {
                    HexTile tile;
                    if (!Map.TryGetTile(n, out tile)) continue;

                    HexUnit occupant = UnitAt(n);
                    if (occupant != null && occupant.Owner != u.Owner) continue;

                    HexCity city = CityAt(n);
                    if (city != null && city.Owner != u.Owner && !GameData.IsMilitary(u.Type)) continue;

                    int nd = best + MoveCost(u.Owner, tile.Terrain);
                    int old;
                    if (!dist.TryGetValue(n, out old) || nd < old)
                    {
                        dist[n] = nd;
                        if (parents != null) parents[n] = cur;
                    }
                }
            }

            foreach (KeyValuePair<HexCoord, int> kv in dist)
            {
                if (kv.Key.Equals(u.Pos)) continue;
                if (UnitAt(kv.Key) != null) continue;
                result[kv.Key] = Math.Min(kv.Value, u.MovesLeft);
            }
            return result;
        }

        /// <summary>
        /// goal까지의 이동 비용 지도 (AI 길찾기용). 적 유닛이 선 칸은 지나갈 수 없다.
        /// distances[tile] = tile에서 goal까지 가는 데 드는 이동 비용 합.
        /// </summary>
        public Dictionary<HexCoord, int> DistancesTo(HexCoord goal, int owner)
        {
            Dictionary<HexCoord, int> dist = new Dictionary<HexCoord, int>();
            HashSet<HexCoord> done = new HashSet<HexCoord>();
            dist[goal] = 0;

            while (true)
            {
                bool found = false;
                HexCoord cur = default(HexCoord);
                int best = int.MaxValue;
                foreach (KeyValuePair<HexCoord, int> kv in dist)
                {
                    if (done.Contains(kv.Key) || kv.Value >= best) continue;
                    best = kv.Value;
                    cur = kv.Key;
                    found = true;
                }
                if (!found) break;
                done.Add(cur);

                HexTile curTile;
                if (!Map.TryGetTile(cur, out curTile)) continue;
                int stepCost = MoveCost(owner, curTile.Terrain); // a → cur 로 들어오는 비용

                foreach (HexCoord a in cur.Neighbors())
                {
                    if (!Map.Contains(a)) continue;
                    HexUnit occupant = UnitAt(a);
                    if (occupant != null && occupant.Owner != owner) continue;

                    int nd = best + stepCost;
                    int old;
                    if (!dist.TryGetValue(a, out old) || nd < old) dist[a] = nd;
                }
            }
            return dist;
        }

        public bool TryMove(HexUnit u, HexCoord dest, out string message)
        {
            message = "";
            if (GameOver) { message = "게임이 끝났습니다"; return false; }
            if (u.Owner != CurrentPlayer) { message = "내 턴이 아닙니다"; return false; }
            if (u.MovesLeft <= 0) { message = "이동력이 없습니다"; return false; }

            Dictionary<HexCoord, int> reach = Reachable(u);
            int cost;
            if (!reach.TryGetValue(dest, out cost)) { message = "갈 수 없는 칸입니다"; return false; }

            HexCity target = CityAt(dest);
            bool capturing = target != null && target.Owner != u.Owner;

            u.Pos = dest;
            u.MovesLeft = capturing ? 0 : u.MovesLeft - cost;
            u.ActedThisTurn = true;
            AfterAction(u.Owner, dest);

            if (capturing) Capture(target, u);
            else if (Ruins.ContainsKey(dest)) ClaimRuin(u, dest);
            return true;
        }

        void Capture(HexCity city, HexUnit by)
        {
            int loser = city.Owner;
            bool wasCapital = city.IsCapital;
            city.Owner = by.Owner;
            city.IsCapital = false;

            AddEvent(GameEventKind.CityCaptured, by.Owner, city.Pos, 0, 0,
                PlayerLabel(by.Owner) + "이(가) " + PlayerLabel(loser) + "의 " + city.Name + "을(를) 점령했습니다");

            if (by.Owner == ViewerPlayer || loser == ViewerPlayer) RefreshVision();

            if (wasCapital) EndGame(by.Owner, "수도 점령 · " + PlayerLabel(by.Owner) + " 승리");
            else CheckElimination();
        }

        // ───────────────────────── 공격 ─────────────────────────

        public List<HexUnit> AttackTargets(HexUnit u)
        {
            List<HexUnit> list = new List<HexUnit>();
            if (!GameData.IsMilitary(u.Type) || u.MovesLeft <= 0) return list;
            int range = u.Stats.Range;
            for (int i = 0; i < Units.Count; i++)
            {
                HexUnit e = Units[i];
                if (e.Owner == u.Owner) continue;
                int d = HexCoord.Distance(u.Pos, e.Pos);
                if (d >= 1 && d <= range) list.Add(e);
            }
            return list;
        }

        public bool TryAttack(HexUnit attacker, HexUnit defender, out string message)
        {
            message = "";
            if (GameOver) { message = "게임이 끝났습니다"; return false; }
            if (attacker.Owner != CurrentPlayer) { message = "내 턴이 아닙니다"; return false; }
            if (!GameData.IsMilitary(attacker.Type)) { message = "전투 유닛만 공격할 수 있습니다"; return false; }
            if (attacker.MovesLeft <= 0) { message = "이동력이 없어 공격할 수 없습니다"; return false; }
            if (defender.Owner == attacker.Owner) { message = "아군은 공격할 수 없습니다"; return false; }
            int atkDist = HexCoord.Distance(attacker.Pos, defender.Pos);
            if (atkDist < 1 || atkDist > attacker.Stats.Range) { message = attacker.Stats.Range > 1 ? "사거리(" + attacker.Stats.Range + "칸) 밖입니다" : "인접한 적만 공격할 수 있습니다"; return false; }

            CombatPreview pv = Combat.Preview(this, attacker, attacker.Pos, defender);
            attacker.MovesLeft = 0;
            attacker.ActedThisTurn = true;
            defender.Hp -= pv.DamageToDefender;

            string who = PlayerLabel(attacker.Owner);
            string defName = defender.Stats.Name;
            string atkName = attacker.Stats.Name;

            if (defender.Hp <= 0)
            {
                Units.Remove(defender);
                Players[attacker.Owner].Kills++;
                GameEvent ek = AddEvent(GameEventKind.UnitKilled, attacker.Owner, defender.Pos, pv.DamageToDefender, 0,
                    who + "의 " + atkName + "이(가) " + PlayerLabel(defender.Owner) + "의 " + defName + "을(를) 처치했습니다");
                ek.UnitId = attacker.Id;
                ek.TargetId = defender.Id;
            }
            else
            {
                attacker.Hp -= pv.DamageToAttacker;
                GameEvent ea = AddEvent(GameEventKind.UnitAttacked, attacker.Owner, defender.Pos, pv.DamageToDefender, pv.DamageToAttacker,
                    who + "의 " + atkName + "이(가) " + defName + "을(를) 공격 (적 -" + pv.DamageToDefender + " / 아군 -" + pv.DamageToAttacker + ")");
                ea.UnitId = attacker.Id;
                ea.TargetId = defender.Id;

                if (attacker.Hp <= 0)
                {
                    Units.Remove(attacker);
                    Players[defender.Owner].Kills++;
                    GameEvent er = AddEvent(GameEventKind.UnitKilled, defender.Owner, attacker.Pos, pv.DamageToAttacker, 0,
                        PlayerLabel(defender.Owner) + "의 " + defName + "이(가) 반격으로 " + atkName + "을(를) 처치했습니다");
                    er.UnitId = defender.Id;
                    er.TargetId = attacker.Id;
                }
            }

            RefreshVision();
            CheckElimination();
            return true;
        }

        // ───────────────────────── 도시 건설 ─────────────────────────

        public bool IsValidCitySite(HexCoord pos, HexUnit self)
        {
            if (!Map.Contains(pos)) return false;
            if (CityAt(pos) != null) return false;
            for (int i = 0; i < Cities.Count; i++)
            {
                if (HexCoord.Distance(Cities[i].Pos, pos) < GameData.MinCityDistance) return false;
            }
            HexUnit occupant = UnitAt(pos);
            if (occupant != null && occupant != self) return false;
            return true;
        }

        public bool CanFoundCity(HexUnit u, out string reason)
        {
            reason = "";
            if (u.Type != UnitType.Settler) { reason = "개척자만 도시를 세울 수 있습니다"; return false; }
            if (u.Owner != CurrentPlayer || GameOver) { reason = "지금은 할 수 없습니다"; return false; }
            if (u.MovesLeft <= 0) { reason = "이동력이 없습니다"; return false; }
            if (!IsValidCitySite(u.Pos, u)) { reason = "다른 도시와 너무 가깝습니다 (거리 " + GameData.MinCityDistance + " 이상 필요)"; return false; }
            return true;
        }

        public bool TryFoundCity(HexUnit u, out string message)
        {
            if (!CanFoundCity(u, out message)) return false;

            bool capital = CitiesOf(u.Owner).Count == 0;
            HexCity city = new HexCity();
            city.Id = nextId++;
            city.Owner = u.Owner;
            city.Pos = u.Pos;
            city.IsCapital = capital;
            city.Name = capital ? "수도" : "도시 " + (CitiesOf(u.Owner).Count + 1);
            Cities.Add(city);
            Units.Remove(u);

            AddEvent(GameEventKind.CityFounded, u.Owner, city.Pos, 0, 0,
                PlayerLabel(u.Owner) + "이(가) " + city.Name + "을(를) 건설했습니다");

            if (u.Owner == ViewerPlayer) RefreshVision();
            else ExploreAround(u.Owner, city.Pos);
            return true;
        }

        // ───────────────────────── 훈련 · 건설 ─────────────────────────

        public bool TryFindSpawn(HexCity city, out HexCoord spawn)
        {
            spawn = city.Pos;
            if (UnitAt(city.Pos) == null) return true;

            foreach (HexCoord n in city.Pos.Neighbors())
            {
                if (!Map.Contains(n) || UnitAt(n) != null) continue;
                HexCity other = CityAt(n);
                if (other != null && other.Owner != city.Owner) continue;
                spawn = n;
                return true;
            }
            return false;
        }

        public bool CanTrain(HexCity city, UnitType type, out string reason)
        {
            reason = "";
            if (GameOver || city.Owner != CurrentPlayer) { reason = "지금은 할 수 없습니다"; return false; }

            UnitStats st = GameData.Unit(type);
            PlayerState p = Players[city.Owner];
            if (!GameData.CanRaceTrain(p.Race, type)) { reason = "다른 종족의 고유 유닛"; return false; }
            if (p.Food < st.FoodCost) { reason = "식량 부족 (" + st.FoodCost + " 필요)"; return false; }
            if (p.Production < st.ProductionCost) { reason = "생산 부족 (" + st.ProductionCost + " 필요)"; return false; }
            if (CountUnits(city.Owner) >= MaxUnits(city.Owner)) { reason = "병력 한도 (" + MaxUnits(city.Owner) + ")"; return false; }

            HexCoord spawn;
            if (!TryFindSpawn(city, out spawn)) { reason = "배치할 빈 칸이 없습니다"; return false; }
            return true;
        }

        public bool TryTrain(HexCity city, UnitType type, out string message)
        {
            if (!CanTrain(city, type, out message)) return false;

            UnitStats st = GameData.Unit(type);
            PlayerState p = Players[city.Owner];
            HexCoord spawn;
            TryFindSpawn(city, out spawn);

            p.Food -= st.FoodCost;
            p.Production -= st.ProductionCost;
            AddUnit(city.Owner, type, spawn); // 훈련한 턴에는 움직일 수 없다 (MovesLeft = 0)

            AddEvent(GameEventKind.UnitTrained, city.Owner, spawn, 0, 0,
                PlayerLabel(city.Owner) + "이(가) " + city.Name + "에서 " + st.Name + "을(를) 훈련했습니다");

            AfterAction(city.Owner, spawn);
            return true;
        }

        public bool CanBuild(HexCity city, BuildingType type, out string reason)
        {
            reason = "";
            if (GameOver || city.Owner != CurrentPlayer) { reason = "지금은 할 수 없습니다"; return false; }
            if (city.Has(type)) { reason = "이미 지었습니다"; return false; }

            BuildingStats b = GameData.Building(type);
            PlayerState p = Players[city.Owner];
            if (p.Food < b.FoodCost) { reason = "식량 부족 (" + b.FoodCost + " 필요)"; return false; }
            if (p.Production < b.ProductionCost) { reason = "생산 부족 (" + b.ProductionCost + " 필요)"; return false; }
            return true;
        }

        public bool TryBuild(HexCity city, BuildingType type, out string message)
        {
            if (!CanBuild(city, type, out message)) return false;

            BuildingStats b = GameData.Building(type);
            Players[city.Owner].Food -= b.FoodCost;
            Players[city.Owner].Production -= b.ProductionCost;
            city.Buildings.Add(type);

            AddEvent(GameEventKind.BuildingBuilt, city.Owner, city.Pos, (int)type, 0,
                PlayerLabel(city.Owner) + "이(가) " + city.Name + "에 " + b.Name + "을(를) 지었습니다");
            return true;
        }
    }
}
