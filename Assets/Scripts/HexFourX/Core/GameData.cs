using System;

namespace HexFourX.Core
{
    public enum Race { Human = 0, Elf = 1, Dwarf = 2 }
    public enum UnitType { Settler = 0, Warrior = 1, Knight = 2, Archer = 3, Guardian = 4 }
    public enum BuildingType { Farm = 0, Workshop = 1, Wall = 2 }
    public enum Season { Spring = 0, Summer = 1, Autumn = 2, Winter = 3 }

    public struct Yield
    {
        public int Food;
        public int Production;

        public Yield(int food, int production)
        {
            Food = food;
            Production = production;
        }

        public static Yield operator +(Yield a, Yield b)
        {
            return new Yield(a.Food + b.Food, a.Production + b.Production);
        }
    }

    public sealed class UnitStats
    {
        public string Name;
        public string Short;
        public int MaxHp;
        public int Attack;
        public int Defense;
        public int Moves;
        public int Range = 1;          // 공격 사거리 (궁수 2)
        public int FoodCost;
        public int ProductionCost;
        public string Description;
    }

    public sealed class BuildingStats
    {
        public string Name;
        public int FoodCost;
        public int ProductionCost;
        public string Description;
    }

    public sealed class RaceStats
    {
        public string Name;
        public TerrainType Favored;
        public int BonusFood;
        public int BonusProduction;
        public double CombatMult;   // 선호 지형에서의 공격/방어 배율
        public string Description;
    }

    public sealed class SeasonStats
    {
        public string Name;
        public double FoodMult;
        public double ProductionMult;
        public int MoveDelta;
        public string Description;
    }

    /// <summary>
    /// 밸런스 데이터 표. 숫자를 바꾸고 싶으면 이 파일만 고치면 된다.
    /// </summary>
    public static class GameData
    {
        // ── 게임 규칙 ──────────────────────────────
        public const int MapWidth = 8;
        public const int MapHeight = 8;
        public const int TotalTurns = 20;
        public const int TurnsPerSeason = 5;
        public const int StartFood = 8;
        public const int StartProduction = 6;
        public const int MinCityDistance = 3;
        public const int VisionRadius = 2;
        public const int BaseUnitCap = 3;
        public const int UnitCapPerCity = 2;

        // ── 전투 ──────────────────────────────────
        public const double DamageFactor = 4.5;
        public const double CityDefenseMult = 1.5;
        public const double WallDefenseMult = 2.5;

        // ── 회복 ──────────────────────────────────
        public const int HealInCity = 4;
        public const int HealResting = 2;

        // ── 도시 ──────────────────────────────────
        public static readonly Yield CityCenter = new Yield(2, 2);
        public const int FarmFoodBonus = 2;
        public const int WorkshopProductionBonus = 2;

        // ── 점수 (4X 점수) ────────────────────────
        public const int ExploreTilesPerPoint = 4;
        public const int PointsPerCity = 10;
        public const int PointsPerBuilding = 4;
        public const int PointsPerKill = 3;

        static readonly UnitStats[] units =
        {
            new UnitStats
            {
                Name = "개척자", Short = "개", MaxHp = 5, Attack = 0, Defense = 1, Moves = 2,
                FoodCost = 10, ProductionCost = 6,
                Description = "도시를 세운다 (사용 시 소멸)"
            },
            new UnitStats
            {
                Name = "전사", Short = "전", MaxHp = 10, Attack = 2, Defense = 2, Moves = 2,
                FoodCost = 6, ProductionCost = 4,
                Description = "근접 전투 유닛. 빈 적 도시에 들어가면 점령"
            },
            new UnitStats
            {
                Name = "기사", Short = "기", MaxHp = 10, Attack = 3, Defense = 1, Moves = 3,
                FoodCost = 8, ProductionCost = 7,
                Description = "인간 고유 · 이동력 3의 돌격대. 궁수에게 강하고 방패병에게 약함"
            },
            new UnitStats
            {
                Name = "궁수", Short = "궁", MaxHp = 8, Attack = 2, Defense = 1, Moves = 2, Range = 2,
                FoodCost = 7, ProductionCost = 6,
                Description = "엘프 고유 · 2칸 거리에서 공격(반격 없음). 방패병에게 강하고 기사에게 약함"
            },
            new UnitStats
            {
                Name = "방패병", Short = "방", MaxHp = 13, Attack = 2, Defense = 3, Moves = 2,
                FoodCost = 8, ProductionCost = 7,
                Description = "드워프 고유 · 높은 체력과 방어. 기사에게 강하고 궁수에게 약함"
            },
        };

        /// <summary>전투 유닛인지 (개척자 제외 전부).</summary>
        public static bool IsMilitary(UnitType t) { return t != UnitType.Settler; }

        /// <summary>종족 고유 유닛: 인간=기사, 엘프=궁수, 드워프=방패병.</summary>
        public static UnitType UniqueUnit(Race r)
        {
            switch (r)
            {
                case Race.Elf: return UnitType.Archer;
                case Race.Dwarf: return UnitType.Guardian;
                default: return UnitType.Knight;
            }
        }

        /// <summary>이 종족이 훈련할 수 있는 유닛인지 (고유 유닛은 자기 종족만).</summary>
        public static bool CanRaceTrain(Race r, UnitType t)
        {
            if (t == UnitType.Settler || t == UnitType.Warrior) return true;
            return UniqueUnit(r) == t;
        }

        /// <summary>상성 배율 (가위바위보): 기사 → 궁수 → 방패병 → 기사.</summary>
        public const double CounterMult = 1.5;

        public static bool Counters(UnitType a, UnitType b)
        {
            return (a == UnitType.Knight && b == UnitType.Archer)
                || (a == UnitType.Archer && b == UnitType.Guardian)
                || (a == UnitType.Guardian && b == UnitType.Knight);
        }

        static readonly BuildingStats[] buildings =
        {
            new BuildingStats { Name = "농장", FoodCost = 6, ProductionCost = 8, Description = "식량 +2 / 턴" },
            new BuildingStats { Name = "작업장", FoodCost = 6, ProductionCost = 8, Description = "생산 +2 / 턴" },
            new BuildingStats { Name = "성벽", FoodCost = 8, ProductionCost = 8, Description = "도시 수비 방어력 대폭 증가" },
        };

        static readonly RaceStats[] races =
        {
            new RaceStats
            {
                Name = "인간", Favored = TerrainType.Plains, BonusFood = 1, BonusProduction = 0, CombatMult = 1.25,
                Description = "평지의 인간: 평지 타일 식량 +1 · 평지에서 공격·방어 +25%"
            },
            new RaceStats
            {
                Name = "엘프", Favored = TerrainType.Forest, BonusFood = 0, BonusProduction = 1, CombatMult = 1.25,
                Description = "숲의 엘프: 숲 타일 생산 +1 · 숲에서 공격·방어 +25%"
            },
            new RaceStats
            {
                Name = "드워프", Favored = TerrainType.Mountain, BonusFood = 0, BonusProduction = 1, CombatMult = 1.25,
                Description = "산의 드워프: 산 타일 생산 +1 · 산에서 공격·방어 +25%"
            },
        };

        static readonly SeasonStats[] seasons =
        {
            new SeasonStats { Name = "봄", FoodMult = 1.5, ProductionMult = 1.0, MoveDelta = 0, Description = "식량 +50%" },
            new SeasonStats { Name = "여름", FoodMult = 1.0, ProductionMult = 1.0, MoveDelta = 1, Description = "이동력 +1" },
            new SeasonStats { Name = "가을", FoodMult = 1.25, ProductionMult = 1.25, MoveDelta = 0, Description = "식량·생산 +25% (수확기)" },
            new SeasonStats { Name = "겨울", FoodMult = 1.0, ProductionMult = 0.5, MoveDelta = -1, Description = "생산 -50% · 이동력 -1" },
        };

        public static UnitStats Unit(UnitType type) { return units[(int)type]; }
        public static BuildingStats Building(BuildingType type) { return buildings[(int)type]; }
        public static RaceStats RaceOf(Race race) { return races[(int)race]; }
        public static SeasonStats SeasonOf(Season season) { return seasons[(int)season]; }

        // ── 지형 ──────────────────────────────────
        /// <summary>종족 보너스를 뺀 기본 타일 산출.</summary>
        public static Yield BaseTileYield(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return new Yield(1, 1);
                case TerrainType.Mountain: return new Yield(0, 2);
                default: return new Yield(2, 1);
            }
        }

        public static Yield TileYield(Race race, TerrainType terrain)
        {
            Yield y = BaseTileYield(terrain);
            RaceStats r = RaceOf(race);
            if (r.Favored == terrain)
            {
                y.Food += r.BonusFood;
                y.Production += r.BonusProduction;
            }
            return y;
        }

        public static int BaseMoveCost(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return 2;
                case TerrainType.Mountain: return 3;
                default: return 1;
            }
        }

        /// <summary>true면 종족 선호 지형에서 이동 비용이 1로 줄어든다. 켜면 엘프·드워프가 인간보다 압도적으로 유리해져서(시뮬레이션 검증) 기본값은 끔.</summary>
        public static bool FavoredMoveBonus = false;

        public static int MoveCost(Race race, TerrainType terrain)
        {
            if (FavoredMoveBonus && RaceOf(race).Favored == terrain) return 1;
            return BaseMoveCost(terrain);
        }

        public static double TerrainDefenseMult(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return 1.25;
                case TerrainType.Mountain: return 1.5;
                default: return 1.0;
            }
        }

        public static int RoundInt(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
