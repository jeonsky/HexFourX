using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HexFourX.Game
{
    /// <summary>
    /// URP 후처리를 코드로 켠다: 톤매핑, 색 보정(채도·대비), 블룸, 비네트 + 카메라 SMAA.
    /// 씬이나 에셋 설정 없이 Play만 누르면 적용된다.
    /// </summary>
    public static class PostFx
    {
        /// <summary>계절 연출에서 채도·색 필터를 바꾸려고 보관한다.</summary>
        public static ColorAdjustments Color;

        /// <summary>룩뎁 v2 (동화풍 디오라마 톤). L 키로 이전 룩과 비교할 수 있다.</summary>
        public static bool LookDev = true;

        static WhiteBalance whiteBalance;
        static ShadowsMidtonesHighlights smh;
        static Vignette vignetteFx;

        /// <summary>URP가 실제로 켜져 있는지. 꺼져 있으면(파이프라인 에셋 누락) 후처리가 전부 무시된다.</summary>
        public static bool UrpActive { get { return GraphicsSettings.currentRenderPipeline != null; } }

        public static void Setup(Camera cam, Transform parent)
        {
            if (!UrpActive)
                Debug.LogWarning("[HexFourX] URP 파이프라인 에셋이 없습니다. Project Settings > Graphics의 Default Render Pipeline을 확인하세요. 후처리(블룸·색보정)가 꺼진 상태입니다.");
            else
                Debug.Log("[HexFourX] Render pipeline: " + GraphicsSettings.currentRenderPipeline.name);
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }

            GameObject go = new GameObject("PostFX Volume");
            go.transform.SetParent(parent, false);
            Volume volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.1f);
            color.contrast.Override(12f);
            color.saturation.Override(10f);
            color.colorFilter.Override(UnityEngine.Color.white);
            Color = color;

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
            vignetteFx = vignette;

            // 룩뎁: 살짝 따뜻한 화이트밸런스 + 그림자는 푸르게, 밝은 곳은 따뜻하게 (일러스트 느낌의 색 대비)
            whiteBalance = profile.Add<WhiteBalance>(true);
            smh = profile.Add<ShadowsMidtonesHighlights>(true);
            ApplyGrade();
        }

        /// <summary>룩뎁 켬/끔에 맞춰 색 보정 값을 바꾼다 (채도·색 필터는 계절 연출이 따로 바꾼다).</summary>
        public static void ApplyGrade()
        {
            if (Color == null) return;
            bool on = LookDev;
            Color.contrast.Override(on ? 18f : 12f);
            Color.postExposure.Override(on ? 0.15f : 0.1f);
            if (whiteBalance != null)
            {
                whiteBalance.active = on;
                whiteBalance.temperature.Override(8f);
                whiteBalance.tint.Override(-3f);
            }
            if (smh != null)
            {
                smh.active = on;
                smh.shadows.Override(new Vector4(0.94f, 0.98f, 1.10f, 0f));
                smh.midtones.Override(new Vector4(1.00f, 1.00f, 1.00f, 0f));
                smh.highlights.Override(new Vector4(1.05f, 1.01f, 0.93f, 0f));
            }
            if (vignetteFx != null)
            {
                vignetteFx.intensity.Override(on ? 0.26f : 0.22f);
                vignetteFx.color.Override(on ? new UnityEngine.Color(0.10f, 0.08f, 0.14f) : UnityEngine.Color.black);
            }
        }
    }
}
