using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>계절별 풍경 값: 지형·나무·바위 색(곱하기 + 더하기), 햇빛, 하늘, 색감, 날리는 입자.</summary>
    public struct SeasonLook
    {
        public Color GroundMul, GroundAdd, TreeMul, TreeAdd, RockMul, RockAdd;
        public Color Sun, Sky, Filter;
        public float SunIntensity, Saturation;
        public float Petals, Leaves, Snow; // 초당 입자 수

        public static SeasonLook Of(Season s)
        {
            SeasonLook l = new SeasonLook();
            Color one = Color.white;
            Color zero = new Color(0f, 0f, 0f, 0f);
            l.GroundMul = one; l.TreeMul = one; l.RockMul = one;
            l.GroundAdd = zero; l.TreeAdd = zero; l.RockAdd = zero;
            l.Filter = one;
            switch (s)
            {
                case Season.Spring: // 연두빛 + 꽃잎
                    l.GroundMul = new Color(1.00f, 1.05f, 1.00f);
                    l.TreeMul = new Color(1.00f, 1.06f, 1.00f);
                    l.Sun = new Color(1.00f, 0.97f, 0.92f); l.SunIntensity = 0.95f;
                    l.Sky = new Color(0.58f, 0.75f, 0.90f); l.Saturation = 10f;
                    l.Petals = 22f;
                    break;
                case Season.Summer: // 쨍한 햇빛, 짙은 녹음
                    l.GroundMul = new Color(1.06f, 1.08f, 0.90f);
                    l.TreeMul = new Color(0.90f, 1.05f, 0.86f);
                    l.Sun = new Color(1.00f, 0.95f, 0.82f); l.SunIntensity = 1.10f;
                    l.Sky = new Color(0.46f, 0.72f, 0.96f); l.Saturation = 18f;
                    l.Filter = new Color(1.03f, 1.00f, 0.95f);
                    break;
                case Season.Autumn: // 황금빛 들판 + 단풍 + 낙엽
                    l.GroundMul = new Color(1.12f, 0.96f, 0.64f); l.GroundAdd = new Color(0.06f, 0.03f, 0f);
                    // 초록 잎을 곱하기만으로는 주황으로 못 바꿔서, 초록을 줄이고 주황을 더한다
                    l.TreeMul = new Color(1.10f, 0.55f, 0.15f); l.TreeAdd = new Color(0.28f, 0.10f, 0f);
                    l.RockMul = new Color(1.05f, 0.98f, 0.90f);
                    l.Sun = new Color(1.00f, 0.84f, 0.62f); l.SunIntensity = 0.98f;
                    l.Sky = new Color(0.72f, 0.70f, 0.74f); l.Saturation = 12f;
                    l.Filter = new Color(1.06f, 0.98f, 0.88f);
                    l.Leaves = 26f;
                    break;
                default: // 겨울: 서리 덮인 땅 + 눈
                    l.GroundMul = new Color(0.78f, 0.84f, 0.95f); l.GroundAdd = new Color(0.32f, 0.34f, 0.40f);
                    l.TreeMul = new Color(0.80f, 0.88f, 0.95f); l.TreeAdd = new Color(0.16f, 0.18f, 0.22f);
                    l.RockMul = new Color(0.85f, 0.90f, 1.00f); l.RockAdd = new Color(0.25f, 0.27f, 0.32f);
                    l.Sun = new Color(0.85f, 0.92f, 1.05f); l.SunIntensity = 0.85f;
                    l.Sky = new Color(0.74f, 0.80f, 0.88f); l.Saturation = -10f;
                    l.Filter = new Color(0.93f, 0.98f, 1.06f);
                    l.Snow = 110f;
                    break;
            }
            if (PostFx.LookDev) Grade(ref l, s);
            return l;
        }

        static Color Mul(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a); }

        /// <summary>
        /// 룩뎁 v2: KayKit 잔디의 누런 올리브 톤을 싱그러운 초록으로, 바위는 따뜻한 회색으로,
        /// 햇빛은 골든아워 쪽으로. 계절 차이는 그대로 두고 그 위에 한 겹 얹는다.
        /// </summary>
        static void Grade(ref SeasonLook l, Season s)
        {
            if (s == Season.Spring || s == Season.Summer)
            {
                // 라임빛(빨강 성분 과다)을 빼서 차분한 풀색으로
                l.GroundMul = Mul(l.GroundMul, new Color(0.80f, 0.97f, 0.80f));
                l.TreeMul = Mul(l.TreeMul, new Color(0.92f, 1.00f, 0.90f));
            }
            else if (s == Season.Autumn)
            {
                l.GroundMul = Mul(l.GroundMul, new Color(1.00f, 0.98f, 0.92f));
            }
            // 바위는 살짝 차가운 회색으로. 산 위 잔디 캡이 머스터드처럼 뜨지 않게 빨강을 줄인다
            l.RockMul = Mul(l.RockMul, s == Season.Winter ? new Color(1f, 1f, 1f) : new Color(0.86f, 0.95f, 0.92f));
            l.Sun = Mul(l.Sun, new Color(1.02f, 0.98f, 0.90f));
            l.SunIntensity *= 1.08f;
            l.Saturation += s == Season.Winter ? 2f : 2f;
        }

        public static SeasonLook Lerp(SeasonLook a, SeasonLook b, float t)
        {
            SeasonLook r = new SeasonLook();
            r.GroundMul = Color.Lerp(a.GroundMul, b.GroundMul, t); r.GroundAdd = Color.Lerp(a.GroundAdd, b.GroundAdd, t);
            r.TreeMul = Color.Lerp(a.TreeMul, b.TreeMul, t); r.TreeAdd = Color.Lerp(a.TreeAdd, b.TreeAdd, t);
            r.RockMul = Color.Lerp(a.RockMul, b.RockMul, t); r.RockAdd = Color.Lerp(a.RockAdd, b.RockAdd, t);
            r.Sun = Color.Lerp(a.Sun, b.Sun, t); r.Sky = Color.Lerp(a.Sky, b.Sky, t); r.Filter = Color.Lerp(a.Filter, b.Filter, t);
            r.SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t);
            r.Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t);
            r.Petals = Mathf.Lerp(a.Petals, b.Petals, t);
            r.Leaves = Mathf.Lerp(a.Leaves, b.Leaves, t);
            r.Snow = Mathf.Lerp(a.Snow, b.Snow, t);
            return r;
        }
    }

    /// <summary>
    /// 계절이 바뀌면 2초에 걸쳐 풍경을 바꾼다: 봄 꽃잎 · 여름 쨍한 햇빛 · 가을 단풍과 낙엽 · 겨울 서리와 눈.
    /// 아트 에셋이 없으면 아무것도 하지 않는다.
    /// </summary>
    public sealed class SeasonVisuals : MonoBehaviour
    {
        const float BlendTime = 2f;

        HexMapView view;
        Light sun;
        Camera cam;
        SeasonLook from, to, current;
        float t = 1f;
        Season season = Season.Spring;
        bool initialized;

        ParticleSystem petals, leaves, snow;

        /// <summary>지금 화면에 적용 중인(블렌드 중이면 중간값) 계절 풍경.</summary>
        public SeasonLook Current { get { return current; } }

        /// <summary>꽃잎·낙엽·눈이 떨어지는 범위를 옮긴다 (메인 화면 무대 ↔ 게임 맵).</summary>
        public void SetParticleArea(Vector3 center, Vector3 size)
        {
            MoveArea(petals, center, size);
            MoveArea(leaves, center, size);
            MoveArea(snow, center, size);
        }

        static void MoveArea(ParticleSystem ps, Vector3 center, Vector3 size)
        {
            if (ps == null) return;
            ps.transform.position = center + new Vector3(0f, 7f, 0f);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.scale = new Vector3(size.x + 6f, size.z + 6f, 0.1f);
            ps.Clear();
        }

        public void Init(HexMapView mapView, Light light, Camera camera, Vector3 center, Vector3 size)
        {
            view = mapView;
            sun = light;
            cam = camera;
            current = SeasonLook.Of(Season.Spring);
            from = current;
            to = current;
            initialized = true;

            if (!ArtLibrary.Available) return;
            petals = MakeParticles("Petals", new Color(1.00f, 0.80f, 0.88f), 0.05f, 0.10f, 0.15f, center, size);
            leaves = MakeParticles("Leaves", new Color(0.95f, 0.52f, 0.18f), 0.06f, 0.12f, 0.20f, center, size);
            snow = MakeParticles("Snow", new Color(1f, 1f, 1f), 0.04f, 0.09f, 0.10f, center, size);
            Apply(current);
        }

        /// <summary>룩뎁 켬/끔이 바뀌었을 때 지금 계절의 풍경을 다시 계산해 부드럽게 전환한다.</summary>
        public void Reapply()
        {
            if (!initialized) return;
            from = current;
            to = SeasonLook.Of(season);
            t = 0f;
        }

        /// <summary>계절을 지정 (바뀌었으면 부드럽게 전환, instant면 즉시).</summary>
        public void SetSeason(Season s, bool instant)
        {
            if (!initialized) return;
            if (s == season && !instant) return;
            season = s;
            from = current;
            to = SeasonLook.Of(s);
            t = instant ? 1f : 0f;
            if (instant) Apply(current = to);
        }

        void Update()
        {
            if (!initialized || t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / BlendTime);
            float e = t * t * (3f - 2f * t);
            current = SeasonLook.Lerp(from, to, e);
            Apply(current);
        }

        void Apply(SeasonLook l)
        {
            if (!ArtLibrary.Available) return;
            if (view != null) view.SetSeasonLook(l);
            if (sun != null)
            {
                sun.color = l.Sun;
                sun.intensity = l.SunIntensity;
            }
            if (cam != null) cam.backgroundColor = l.Sky;
            // 먼 곳이 하늘색으로 살짝 흐려져서 디오라마 같은 깊이감이 생긴다
            RenderSettings.fog = PostFx.LookDev;
            RenderSettings.fogColor = Color.Lerp(l.Sky, Color.white, 0.25f);
            if (PostFx.Color != null)
            {
                PostFx.Color.saturation.Override(l.Saturation);
                PostFx.Color.colorFilter.Override(l.Filter);
            }
            float on = GameSettings.Particles ? 1f : 0f;
            SetRate(petals, l.Petals * on);
            SetRate(leaves, l.Leaves * on);
            SetRate(snow, l.Snow * on);
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;
        }

        ParticleSystem MakeParticles(string name, Color color, float minSize, float maxSize, float gravity, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject("Season " + name);
            go.transform.SetParent(transform, false);
            go.transform.position = center + new Vector3(0f, 7f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 상자 모양 발생기의 +Z가 아래를 향하게

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.startLifetime = 10f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x + 6f, size.z + 6f, 0.1f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.material = ParticleMaterial();

            ps.Play();
            return ps;
        }

        static Material particleMat;

        /// <summary>투명 원 입자용 머티리얼 (Sprites/Default는 모든 파이프라인에서 알파 블렌딩으로 그려진다).</summary>
        static Material ParticleMaterial()
        {
            if (particleMat != null) return particleMat;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            particleMat = sh != null ? new Material(sh) : Mats.Create(Color.white);
            UiTheme.Init();
            particleMat.mainTexture = UiTheme.Circle;
            return particleMat;
        }
    }
}
