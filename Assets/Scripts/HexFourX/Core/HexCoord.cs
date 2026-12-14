using System;
using System.Collections.Generic;

namespace HexFourX.Core
{
    /// <summary>
    /// 헥스 축 좌표(axial). 꼭짓점이 위로 향한 포인티탑 배치 기준.
    /// UnityEngine에 의존하지 않아서 순수 C#으로 테스트할 수 있다.
    /// </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public int S
        {
            get { return -Q - R; }
        }

        // 이웃 방향 6개 (포인티탑 axial)
        static readonly HexCoord[] Directions =
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1),
        };

        public HexCoord Neighbor(int direction)
        {
            HexCoord d = Directions[((direction % 6) + 6) % 6];
            return new HexCoord(Q + d.Q, R + d.R);
        }

        public IEnumerable<HexCoord> Neighbors()
        {
            for (int i = 0; i < 6; i++)
            {
                yield return Neighbor(i);
            }
        }

        public static int Distance(HexCoord a, HexCoord b)
        {
            int dq = a.Q - b.Q;
            int dr = a.R - b.R;
            return (Math.Abs(dq) + Math.Abs(dq + dr) + Math.Abs(dr)) / 2;
        }

        /// <summary>자기 자신을 포함해 반경 radius 이내의 모든 좌표.</summary>
        public IEnumerable<HexCoord> Range(int radius)
        {
            for (int dq = -radius; dq <= radius; dq++)
            {
                int rMin = Math.Max(-radius, -dq - radius);
                int rMax = Math.Min(radius, -dq + radius);
                for (int dr = rMin; dr <= rMax; dr++)
                {
                    yield return new HexCoord(Q + dq, R + dr);
                }
            }
        }

        /// <summary>직사각형 맵의 (열, 행)을 axial로 변환한다 (odd-r 배치, 행 0 이상).</summary>
        public static HexCoord FromOffset(int col, int row)
        {
            return new HexCoord(col - (row - (row & 1)) / 2, row);
        }

        /// <summary>실수 axial 좌표를 가장 가까운 헥스로 반올림한다 (큐브 반올림).</summary>
        public static HexCoord Round(float q, float r)
        {
            float s = -q - r;
            int rq = (int)Math.Round(q, MidpointRounding.AwayFromZero);
            int rr = (int)Math.Round(r, MidpointRounding.AwayFromZero);
            int rs = (int)Math.Round(s, MidpointRounding.AwayFromZero);

            float dq = Math.Abs(rq - q);
            float dr = Math.Abs(rr - r);
            float ds = Math.Abs(rs - s);

            if (dq > dr && dq > ds)
            {
                rq = -rr - rs;
            }
            else if (dr > ds)
            {
                rr = -rq - rs;
            }
            return new HexCoord(rq, rr);
        }

        public bool Equals(HexCoord other)
        {
            return Q == other.Q && R == other.R;
        }

        public override bool Equals(object obj)
        {
            return obj is HexCoord && Equals((HexCoord)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Q * 397) ^ R;
            }
        }

        public static bool operator ==(HexCoord a, HexCoord b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(HexCoord a, HexCoord b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return "(" + Q + "," + R + ")";
        }
    }
}
