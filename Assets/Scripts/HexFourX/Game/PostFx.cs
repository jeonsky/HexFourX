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

        public static void Setup(Camera cam, Transform parent)
        {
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
        }
    }
}
