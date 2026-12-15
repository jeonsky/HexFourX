using System.Collections.Generic;

namespace HexFourX.Core
{
    public sealed class PlayerState
    {
        public int Id;
        public Race Race;
        public bool IsAi;
        public int Food;
        public int Production;
        public int Kills;
        public readonly HashSet<HexCoord> Explored = new HashSet<HexCoord>();
        public readonly HashSet<HexCoord> Visible = new HashSet<HexCoord>();
    }

    public sealed class HexUnit
    {
        public int Id;
        public int Owner;
        public UnitType Type;
        public HexCoord Pos;
        public int Hp;
        public int MovesLeft;
        public bool ActedThisTurn;

        public UnitStats Stats { get { return GameData.Unit(Type); } }
    }

    public sealed class HexCity
    {
        public int Id;
        public int Owner;
        public HexCoord Pos;
        public bool IsCapital;
        public string Name;
        public readonly HashSet<BuildingType> Buildings = new HashSet<BuildingType>();

        public bool Has(BuildingType type) { return Buildings.Contains(type); }
    }

    public enum GameEventKind
    {
        CityFounded,
        CityCaptured,
        UnitAttacked,
        UnitKilled,
        UnitTrained,
        BuildingBuilt,
        SeasonChanged,
        GameEnded,
        RuinExplored,
    }

    public sealed class GameEvent
    {
        public GameEventKind Kind;
        public int Turn;
        public int Player;          // 행동한 플레이어 (-1: 시스템)
        public HexCoord Pos;        // 사건 위치 (안개 표시 판단에 사용)
        public int Value;           // 피해량 등
        public int Value2;          // 반격 피해량 등
        public string Text;
        public int UnitId = -1;     // 행동한 유닛 (공격자 등)
        public int TargetId = -1;   // 대상 유닛 (피격자 등)
    }

    public struct ScoreBreakdown
    {
        public int Explore;
        public int Expand;
        public int Exploit;
        public int Exterminate;

        public int Total { get { return Explore + Expand + Exploit + Exterminate; } }
    }

    public struct CombatPreview
    {
        public int DamageToDefender;
        public int DamageToAttacker;
        public bool DefenderDies;
        public bool AttackerDies;
    }
}
