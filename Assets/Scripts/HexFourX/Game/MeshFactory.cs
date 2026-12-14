using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// 코드로 헥스, 링, 원뿔 메시를 만든다. 모든 면은 위쪽(+Y)을 향한다.
    /// </summary>
    public static class MeshFactory
    {
        public static Mesh Hex(float size)
        {
            Vector3[] vertices = new Vector3[7];
            Vector3[] normals = new Vector3[7];
            int[] triangles = new int[18];

            vertices[0] = Vector3.zero;
            normals[0] = Vector3.up;
            for (int i = 0; i < 6; i++)
            {
                float x, z;
                HexLayout.Corner(i, size, out x, out z);
                vertices[i + 1] = new Vector3(x, 0f, z);
                normals[i + 1] = Vector3.up;
            }

            for (int i = 0; i < 6; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = ((i + 1) % 6) + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            Mesh mesh = new Mesh();
            mesh.name = "Hex";
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>헥스 모양의 얇은 테두리. 선택/범위 표시에 쓴다.</summary>
        public static Mesh Ring(float outer, float inner)
        {
            Vector3[] vertices = new Vector3[12];
            Vector3[] normals = new Vector3[12];
            int[] triangles = new int[36];

            for (int i = 0; i < 6; i++)
            {
                float x, z;
                HexLayout.Corner(i, outer, out x, out z);
                vertices[i] = new Vector3(x, 0f, z);
                HexLayout.Corner(i, inner, out x, out z);
                vertices[6 + i] = new Vector3(x, 0f, z);
                normals[i] = Vector3.up;
                normals[6 + i] = Vector3.up;
            }

            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                int o0 = i;
                int o1 = j;
                int i0 = 6 + i;
                int i1 = 6 + j;
                int t = i * 6;

                triangles[t] = o1;
                triangles[t + 1] = o0;
                triangles[t + 2] = i0;

                triangles[t + 3] = o1;
                triangles[t + 4] = i0;
                triangles[t + 5] = i1;
            }

            Mesh mesh = new Mesh();
            mesh.name = "HexRing";
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>나무와 산에 쓰는 단순한 원뿔 (바닥면 없음).</summary>
        public static Mesh Cone(float radius, float height, int segments)
        {
            Vector3[] vertices = new Vector3[segments + 1];
            int[] triangles = new int[segments * 3];

            vertices[0] = new Vector3(0f, height, 0f);
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                vertices[1 + i] = new Vector3(radius * Mathf.Cos(angle), 0f, radius * Mathf.Sin(angle));
            }

            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + ((i + 1) % segments);
                triangles[i * 3 + 2] = 1 + i;
            }

            Mesh mesh = new Mesh();
            mesh.name = "Cone";
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
