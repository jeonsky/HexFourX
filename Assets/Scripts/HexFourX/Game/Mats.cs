using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 렌더 파이프라인(Built-in, URP)에 상관없이 쓸 수 있는 머티리얼 생성기.
    /// 기본 프리미티브가 쓰는 머티리얼을 복사해서 색만 바꾼다.
    /// </summary>
    public static class Mats
    {
        static Material template;

        public static Material Create(Color color)
        {
            if (template == null)
            {
                template = FindTemplate();
            }

            Material material = new Material(template);
            material.color = color;
            return material;
        }

        /// <summary>
        /// 기본 머티리얼 원본. 빌드에서는 Primitive 기본 머티리얼이 URP용이 아니라(분홍색으로 보임)
        /// Resources에 넣어 둔 URP Lit 머티리얼(HexLit)을 쓴다. 이 파일은 빌드 메뉴가 자동으로 만든다.
        /// </summary>
        static Material FindTemplate()
        {
            Material asset = Resources.Load<Material>("HexArt/Materials/HexLit");
            if (asset != null) return asset;
            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material found = probe.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(probe);
            return found;
        }
    }
}
