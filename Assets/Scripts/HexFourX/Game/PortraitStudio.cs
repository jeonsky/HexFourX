using System.Collections.Generic;
using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// 종족 초상화: 맵에서 멀리 떨어진 곳에 종족 전사 모델을 세우고 전용 카메라로 RenderTexture에 찍는다.
    /// 유닛과 같은 3D 모델이라 메뉴·결과창 초상화가 게임 속 모습과 일치하고, 대기 애니메이션도 그대로 움직인다.
    /// </summary>
    public sealed class PortraitStudio : MonoBehaviour
    {
        public const int PortraitLayer = 31;

        readonly Dictionary<Race, RenderTexture> textures = new Dictionary<Race, RenderTexture>();
        readonly List<Camera> cameras = new List<Camera>();
        bool active = true;

        public static Color Backdrop(Race r)
        {
            switch (r)
            {
                case Race.Elf: return new Color(0.16f, 0.30f, 0.21f);
                case Race.Dwarf: return new Color(0.33f, 0.24f, 0.16f);
                default: return new Color(0.34f, 0.30f, 0.17f);
            }
        }

        void Start()
        {
            if (!ArtLibrary.Available) return;

            Race[] races = { Race.Human, Race.Elf, Race.Dwarf };
            for (int i = 0; i < races.Length; i++)
            {
                Race race = races[i];
                GameObject stage = new GameObject("Portrait " + race);
                stage.transform.SetParent(transform, false);
                stage.transform.position = new Vector3(500f + i * 20f, -200f, 500f);

                GameObject model = ArtLibrary.SpawnRaceWarrior(race, stage.transform, 1f);
                if (model == null)
                {
                    Destroy(stage);
                    continue;
                }
                Transform[] all = stage.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++) all[t].gameObject.layer = PortraitLayer;

                RenderTexture rt = new RenderTexture(360, 200, 16);
                rt.antiAliasing = 2;
                rt.Create();

                GameObject camObject = new GameObject("PortraitCam " + race);
                camObject.transform.SetParent(stage.transform, false);
                camObject.transform.localPosition = new Vector3(0f, 0.60f, -1.70f);
                camObject.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
                Camera c = camObject.AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Backdrop(race);
                c.cullingMask = 1 << PortraitLayer;
                c.fieldOfView = 30f;
                c.nearClipPlane = 0.05f;
                c.farClipPlane = 10f;
                c.targetTexture = rt;

                textures[race] = rt;
                cameras.Add(c);
            }
        }

        /// <summary>초상화 텍스처 (없으면 null → HUD가 글자 엠블럼으로 대체).</summary>
        public Texture Get(Race race)
        {
            RenderTexture rt;
            return textures.TryGetValue(race, out rt) ? rt : null;
        }

        /// <summary>메뉴·결과창에서만 카메라를 켠다 (플레이 중엔 렌더 비용 0).</summary>
        public void SetActive(bool on)
        {
            if (on == active) return;
            active = on;
            for (int i = 0; i < cameras.Count; i++) cameras[i].enabled = on;
        }

        void OnDestroy()
        {
            foreach (RenderTexture rt in textures.Values)
            {
                if (rt != null) rt.Release();
            }
        }
    }
}
