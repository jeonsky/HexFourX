using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 설정값 (PlayerPrefs에 저장돼서 다음 실행에도 유지된다).
    /// </summary>
    public static class GameSettings
    {
        const string KeyBgm = "hex4x.bgm";
        const string KeySfx = "hex4x.sfx";
        const string KeyParticles = "hex4x.particles";

        public static float BgmVolume = 0.7f;
        public static float SfxVolume = 0.8f;
        public static bool Particles = true;

        public static void Load()
        {
            BgmVolume = PlayerPrefs.GetFloat(KeyBgm, 0.7f);
            SfxVolume = PlayerPrefs.GetFloat(KeySfx, 0.8f);
            Particles = PlayerPrefs.GetInt(KeyParticles, 1) == 1;
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(KeyBgm, BgmVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetInt(KeyParticles, Particles ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        static void Apply()
        {
            Sfx.Volume = 0.55f * (SfxVolume / 0.8f);
        }
    }

    /// <summary>
    /// 배경음악. 메인 화면 테마(The Ancient Legend, Vitalezzz, CC0)를 루프로 틀고, 게임이 시작되면 천천히 줄인다.
    /// 곡을 바꾸려면 Resources/HexArt/audio/menu_theme 파일만 교체하면 된다.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        AudioSource source;
        float level;      // 0~1 (페이드)
        float target;
        float fadeSpeed = 0.5f;

        public void Init()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = Resources.Load<AudioClip>("HexArt/audio/menu_theme");
        }

        /// <summary>메인 화면 진입: 처음부터 천천히 키운다 (이미 재생 중이면 이어서).</summary>
        public void PlayMenu()
        {
            if (source == null || source.clip == null) return;
            if (!source.isPlaying) { source.time = 0f; level = 0f; source.Play(); }
            target = 1f;
            fadeSpeed = 0.35f;
        }

        /// <summary>게임 시작: 플레이를 방해하지 않게 작게 깔고 간다.</summary>
        public void PlayInGame()
        {
            if (source == null || source.clip == null) return;
            if (!source.isPlaying) source.Play();
            target = 0.35f;
            fadeSpeed = 0.5f;
        }

        void Update()
        {
            if (source == null) return;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * fadeSpeed);
            source.volume = level * GameSettings.BgmVolume * 0.6f;
        }
    }
}
