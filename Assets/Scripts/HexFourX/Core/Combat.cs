using System;

namespace HexFourX.Core
{
    /// <summary>
    /// 전투 계산 (폴리토피아 계열의 결정적 공식 — 운 요소 없음).
    /// 공격력 = ATK x 체력비율 x 공격 보정, 방어력 = DEF x 체력비율 x 방어 보정.
    /// 방어자 피해 = 공격력/(공격력+방어력) x ATK x 4.5, 반격 = 방어력/(공격력+방어력) x DEF x 4.5.
    /// </summary>
    public static class Combat
    {
        /// <summary>attackerTile에서 defender를 때릴 때의 예상 결과.</summary>
        public static CombatPreview Preview(GameState s, HexUnit attacker, HexCoord attackerTile, HexUnit defender)
        {
            UnitStats a = attacker.Stats;
            UnitStats d = defender.Stats;

            double attackForce = a.Attack * (attacker.Hp / (double)a.MaxHp) * AttackMultiplier(s, attacker.Owner, attackerTile);
            double defenseForce = d.Defense * (defender.Hp / (double)d.MaxHp) * DefenseMultiplier(s, defender.Owner, defender.Pos);

            // 상성: 유리한 쪽 힘 ×1.5
            if (GameData.Counters(attacker.Type, defender.Type)) attackForce *= GameData.CounterMult;
            if (GameData.Counters(defender.Type, attacker.Type)) defenseForce *= GameData.CounterMult;
            bool ranged = HexCoord.Distance(attackerTile, defender.Pos) > 1;
            double total = attackForce + defenseForce;

            CombatPreview r = new CombatPreview();
            if (total <= 0.0 || a.Attack <= 0) return r;

            int damage = GameData.RoundInt(attackForce / total * a.Attack * GameData.DamageFactor);
            if (damage < 1) damage = 1;
            r.DamageToDefender = damage;
            r.DefenderDies = damage >= defender.Hp;

            if (!r.DefenderDies && d.Attack > 0 && !ranged) // 원거리 공격엔 반격 없음
            {
                int retaliation = GameData.RoundInt(defenseForce / total * d.Defense * GameData.DamageFactor);
                r.DamageToAttacker = retaliation;
                r.AttackerDies = retaliation >= attacker.Hp;
            }
            return r;
        }

        /// <summary>공격하는 쪽: 자기 종족의 선호 지형 위에 서 있으면 보너스.</summary>
        public static double AttackMultiplier(GameState s, int owner, HexCoord tile)
        {
            HexTile t;
            if (!s.Map.TryGetTile(tile, out t)) return 1.0;
            RaceStats race = GameData.RaceOf(s.Players[owner].Race);
            return race.Favored == t.Terrain ? race.CombatMult : 1.0;
        }

        /// <summary>방어하는 쪽: 지형 + 종족 선호 지형 + 도시/성벽.</summary>
        public static double DefenseMultiplier(GameState s, int owner, HexCoord tile)
        {
            HexTile t;
            if (!s.Map.TryGetTile(tile, out t)) return 1.0;

            double mult = GameData.TerrainDefenseMult(t.Terrain);
            RaceStats race = GameData.RaceOf(s.Players[owner].Race);
            if (race.Favored == t.Terrain) mult *= race.CombatMult;

            HexCity city = s.CityAt(tile);
            if (city != null && city.Owner == owner)
            {
                mult *= city.Has(BuildingType.Wall) ? GameData.WallDefenseMult : GameData.CityDefenseMult;
            }
            return mult;
        }
    }
}
