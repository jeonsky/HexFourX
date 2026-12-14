using System;

namespace HexFourX.Core
{
    /// <summary>
    /// 헥스 좌표와 월드 평면(x, z) 사이의 변환. 포인티탑, size는 중심에서 꼭짓점까지의 거리.
    /// </summary>
    public static class HexLayout
    {
        static readonly float Sqrt3 = (float)Math.Sqrt(3.0);

        public static void ToWorld(HexCoord h, float size, out float x, out float z)
        {
            x = size * Sqrt3 * (h.Q + h.R * 0.5f);
            z = size * 1.5f * h.R;
        }

        public static HexCoord FromWorld(float x, float z, float size)
        {
            float q = (Sqrt3 / 3f * x - z / 3f) / size;
            float r = (2f / 3f * z) / size;
            return HexCoord.Round(q, r);
        }

        /// <summary>헥스 꼭짓점 index(0~5)의 중심 기준 오프셋. 0번은 -30도에서 시작해 반시계 방향.</summary>
        public static void Corner(int index, float size, out float x, out float z)
        {
            double angle = (Math.PI / 180.0) * (60.0 * index - 30.0);
            x = size * (float)Math.Cos(angle);
            z = size * (float)Math.Sin(angle);
        }
    }
}
