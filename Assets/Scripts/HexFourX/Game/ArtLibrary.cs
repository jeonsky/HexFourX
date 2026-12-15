using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// KayKit 아트 에셋(CC0) 로더. Assets/HexFourXArt/Resources/HexArt/ 아래 모델을 불러온다.
    /// 에셋이 없으면 Available == false 이고, 뷰들은 기존 도형 그래픽으로 자동 대체한다.
    /// 머티리얼은 임포트 결과에 기대지 않고 직접 만든다 (URP/Built-in 어디서든 같은 모습).
    /// </summary>
    public static class ArtLibrary
    {
        const string Root = "HexArt/";

        static bool loaded;
        static bool available;
        static Material hexMaterial;
        static Quaternion tileFix = Quaternion.identity;
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> characterMaterials = new Dictionary<string, Material>();
        static MaterialPropertyBlock block;

        // FBX 임포트 시 축 뒤집힘 여부 (원본 glTF 좌표 기준 +1/-1). 해안선 타일 방향 계산에 쓴다.
        static float mirrorX = 1f;
        static float mirrorZ = 1f;

        /// <summary>KayKit 단위 → 이 게임 월드 단위 배율 (헥스 폭 2.0 → √3).</summary>
        public static float Scale = 0.866f;

        public static bool Available
        {
            get
            {
                Load();
                return available;
            }
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;

            GameObject grass = Prefab("tiles/hex_grass");
            available = grass != null;
            if (!available)
            {
                Debug.Log("[HexFourX] 아트 에셋(HexArt)이 없어서 도형 그래픽을 사용합니다.");
                return;
            }

            hexMaterial = Mats.Create(Color.white);
            Texture2D atlas = Resources.Load<Texture2D>(Root + "Textures/hexagons_medieval");
            if (atlas != null) SetTexture(hexMaterial, atlas);
            // 계절(겨울 서리 등)에 쓰는 발광 색을 칸마다 더할 수 있게 켜 둔다 (기본은 검정 = 효과 없음)
            hexMaterial.EnableKeyword("_EMISSION");
            if (hexMaterial.HasProperty("_EmissionColor")) hexMaterial.SetColor("_EmissionColor", Color.black);

            // 실제 임포트된 크기를 재서 배율과 방향을 맞춘다 (FBX 단위/축 설정이 달라도 안전하게).
            GameObject probe = Object.Instantiate(grass);
            Bounds b = BoundsOf(probe);
            Object.DestroyImmediate(probe);

            float flat = Mathf.Min(b.size.x, b.size.z);
            if (flat > 0.001f) Scale = Mathf.Sqrt(3f) / flat;
            if (b.size.x > b.size.z * 1.05f) tileFix = Quaternion.Euler(0f, 30f, 0f); // 플랫탑으로 들어왔으면 30도 돌림

            // 좌우/앞뒤가 비대칭인 모델로 축 뒤집힘을 잰다.
            // hill_single_A: 원본 x 중심 +0.035 / cloud_small: 원본 z 중심 -0.065
            mirrorX = ProbeCenterSign("nature/hill_single_A", true, 1f);
            mirrorZ = ProbeCenterSign("nature/cloud_small", false, -1f);
        }

        static float ProbeCenterSign(string path, bool xAxis, float originalSign)
        {
            GameObject prefab = Prefab(path);
            if (prefab == null) return 1f;
            GameObject probe = Object.Instantiate(prefab);
            probe.transform.position = Vector3.zero;
            Bounds b = BoundsOf(probe);
            Object.DestroyImmediate(probe);
            float c = xAxis ? b.center.x : b.center.z;
            if (Mathf.Abs(c) < 0.0005f) return 1f;
            return Mathf.Sign(c) == originalSign ? 1f : -1f;
        }

        /// <summary>원본(glTF) 기준 각도(도, +x에서 +z 방향)를 yaw만큼 돌려 놓았을 때 월드 각도.</summary>
        public static float WorldAngle(float originalDeg, float yaw)
        {
            float rad = originalDeg * Mathf.Deg2Rad;
            float x = Mathf.Cos(rad) * mirrorX;
            float z = Mathf.Sin(rad) * mirrorZ;
            float a = Mathf.Atan2(z, x) * Mathf.Rad2Deg - yaw; // Unity에서 +yaw는 위에서 볼 때 시계 방향
            a %= 360f;
            if (a < 0f) a += 360f;
            return a;
        }

        static void SetTexture(Material m, Texture2D tex)
        {
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
        }

        static GameObject Prefab(string path)
        {
            GameObject go;
            if (prefabs.TryGetValue(path, out go)) return go;
            go = Resources.Load<GameObject>(Root + path);
            prefabs[path] = go;
            return go;
        }

        public static bool Has(string path)
        {
            return Available && Prefab(path) != null;
        }

        /// <summary>헥스 팩 모델 하나를 만든다 (공용 아틀라스 머티리얼 적용). 없으면 null.</summary>
        public static GameObject Spawn(string path, Transform parent, Vector3 localPosition, float scale, float yaw, bool isTile)
        {
            if (!Available) return null;
            GameObject prefab = Prefab(path);
            if (prefab == null) return null;

            GameObject go = Object.Instantiate(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            // 프리팹 자체 회전/스케일(FBX 축·단위 보정)은 유지하고 그 위에 곱한다
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * (isTile ? tileFix : Quaternion.identity) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * (Scale * scale);
            ApplyMaterial(go, hexMaterial);
            return go;
        }

        static void ApplyMaterial(GameObject go, Material material)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] mats = renderers[i].sharedMaterials;
                Material[] replaced = new Material[mats.Length];
                for (int m = 0; m < replaced.Length; m++) replaced[m] = material;
                renderers[i].sharedMaterials = replaced;
            }
        }

        /// <summary>렌더러 색을 곱해서 칠한다 (안개 어둡게 등). 머티리얼을 복사하지 않는다.</summary>
        public static void Tint(Renderer[] renderers, Color color)
        {
            Tint(renderers, color, Color.black);
        }

        /// <summary>곱하는 색 + 더하는 색(발광). 겨울 서리처럼 원래보다 하얗게 만들 때 더하는 색을 쓴다.</summary>
        public static void Tint(Renderer[] renderers, Color color, Color add)
        {
            if (renderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            block.SetColor("_EmissionColor", add);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].SetPropertyBlock(block);
            }
        }

        public static Bounds BoundsOf(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].enabled) continue;
                if (first)
                {
                    b = renderers[i].bounds;
                    first = false;
                }
                else
                {
                    b.Encapsulate(renderers[i].bounds);
                }
            }
            return b;
        }

        // ───────────────────────── 캐릭터 ─────────────────────────

        /// <summary>
        /// 캐릭터 모델 (KayKit Adventurers). keepPrefixes로 시작하거나 keepExtra에 있는 메시만 보이고
        /// 나머지 무기·소품은 숨긴다. 발이 parent 원점에 오도록, 키가 height가 되도록 맞춘다.
        /// </summary>
        public static GameObject SpawnCharacter(string name, string texture, Transform parent, float height, string keepPrefix, string[] keepExtra, string attackClip, string[] hide)
        {
            if (!Available) return null;
            string path = "characters/" + name;
            GameObject prefab = Prefab(path);
            if (prefab == null) return null;

            GameObject go = Object.Instantiate(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * prefab.transform.localRotation; // 카메라 쪽을 보게

            Material mat;
            if (!characterMaterials.TryGetValue(texture, out mat))
            {
                mat = Mats.Create(Color.white);
                Texture2D tex = Resources.Load<Texture2D>(Root + "characters/" + texture);
                if (tex != null) SetTexture(mat, tex);
                characterMaterials[texture] = mat;
            }
            ApplyMaterial(go, mat);

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                string n = renderers[i].gameObject.name;
                bool keep = n.StartsWith(keepPrefix);
                for (int k = 0; !keep && k < keepExtra.Length; k++) keep = n == keepExtra[k];
                for (int k = 0; keep && hide != null && k < hide.Length; k++) if (n == hide[k]) keep = false;
                renderers[i].enabled = keep;
                SkinnedMeshRenderer skinned = renderers[i] as SkinnedMeshRenderer;
                if (skinned != null) skinned.updateWhenOffscreen = true;
            }

            // 애니메이션 (클립이 없으면 기본 포즈 그대로)
            AttachAnimator(go, path, attackClip);

            // 키/발 위치 맞추기
            Bounds b = BoundsOf(go);
            if (b.size.y > 0.001f)
            {
                float s = height / b.size.y;
                go.transform.localScale = prefab.transform.localScale * s;
                b = BoundsOf(go);
                Vector3 p = go.transform.localPosition;
                p.y -= (b.min.y - parent.position.y) / Mathf.Max(0.001f, parent.lossyScale.y);
                go.transform.localPosition = p;
            }
            return go;
        }

        /// <summary>종족 초상화용: 종족 고유 유닛 모델.</summary>
        public static GameObject SpawnRaceWarrior(Race race, Transform parent, float height)
        {
            return SpawnUnitModel(race, GameData.UniqueUnit(race), parent, height);
        }

        /// <summary>
        /// 종족 × 유닛 모델.
        /// 전사: 인간=기사(한손검+방패), 엘프=로그(쌍단검), 드워프=바바리안(양손도끼)
        /// 고유: 기사=망토+양손검, 궁수=후드 로그+대형 석궁, 방패병=바바리안+방패+모자
        /// 개척자: 마법사
        /// </summary>
        public static GameObject SpawnUnitModel(Race race, UnitType type, Transform parent, float height)
        {
            string[] none = new string[0];
            switch (type)
            {
                case UnitType.Settler:
                    return SpawnCharacter("Mage", "mage_texture", parent, height * 0.9f, "Mage_", none, "Spellcast_Shoot", none);
                case UnitType.Knight:
                    return SpawnCharacter("Knight", "knight_texture", parent, height * 1.08f, "Knight_", new[] { "2H_Sword" }, "2H_Melee_Attack_Chop", none);
                case UnitType.Archer:
                    return SpawnCharacter("RogueHooded", "rogue_texture", parent, height, "Rogue_", new[] { "2H_Crossbow" }, "2H_Ranged_Shoot", none);
                case UnitType.Guardian:
                    return SpawnCharacter("Barbarian", "barbarian_texture", parent, height * 1.05f, "Barbarian_", new[] { "1H_Axe", "Barbarian_Round_Shield" }, "1H_Melee_Attack_Chop", none);
            }

            // 전사
            switch (race)
            {
                case Race.Elf:
                    return SpawnCharacter("RogueHooded", "rogue_texture", parent, height * 0.97f, "Rogue_", new[] { "Knife", "Knife_Offhand" }, "Dualwield_Melee_Attack_Stab", new[] { "Rogue_Cape" });
                case Race.Dwarf:
                    return SpawnCharacter("Barbarian", "barbarian_texture", parent, height * 0.97f, "Barbarian_", new[] { "2H_Axe" }, "2H_Melee_Attack_Chop", new[] { "Barbarian_Hat", "Barbarian_Round_Shield" });
                default:
                    return SpawnCharacter("Knight", "knight_texture", parent, height, "Knight_", new[] { "1H_Sword", "Round_Shield" }, "1H_Melee_Attack_Slice_Diagonal", new[] { "Knight_Cape" });
            }
        }

        static readonly Dictionary<string, Dictionary<string, AnimationClip>> clipCache = new Dictionary<string, Dictionary<string, AnimationClip>>();

        static Dictionary<string, AnimationClip> ClipsOf(string path)
        {
            Dictionary<string, AnimationClip> dict;
            if (clipCache.TryGetValue(path, out dict)) return dict;
            dict = new Dictionary<string, AnimationClip>();
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>(Root + path);
            if (clips != null)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    string n = clips[i].name;
                    if (n.StartsWith("__preview")) continue;
                    int bar = n.LastIndexOf('|');
                    if (bar >= 0) n = n.Substring(bar + 1);
                    if (!dict.ContainsKey(n)) dict[n] = clips[i];
                }
            }
            clipCache[path] = dict;
            return dict;
        }

        static void AttachAnimator(GameObject go, string path, string attackClip)
        {
            Dictionary<string, AnimationClip> clips = ClipsOf(path);
            if (clips.Count == 0) return;

            Animator animator = go.GetComponentInChildren<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            CharacterAnimator anim = go.AddComponent<CharacterAnimator>();
            anim.AttackClip = attackClip;
            anim.Init(animator, clips);
        }
    }

    /// <summary>
    /// 애니메이터 컨트롤러 없이 Playables로 클립을 바꿔 재생한다.
    /// 대기(반복) / 걷기(반복) / 공격·피격(1회 후 대기로) / 사망(마지막 프레임 유지).
    /// </summary>
    public sealed class CharacterAnimator : MonoBehaviour
    {
        public string AttackClip = "1H_Melee_Attack_Chop";

        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationClipPlayable current;
        Dictionary<string, AnimationClip> clips;
        string currentName = "";
        bool looping;
        double length;
        bool dead;

        public void Init(Animator animator, Dictionary<string, AnimationClip> clipSet)
        {
            clips = clipSet;
            graph = PlayableGraph.Create("Character");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "Anim", animator);
            Play("Idle", true, Random.value);
            graph.Play();
            graph.Evaluate(0f);
        }

        bool Play(string name, bool loop, float startNormalized)
        {
            if (!graph.IsValid()) return false;
            AnimationClip clip;
            if (!clips.TryGetValue(name, out clip)) return false;
            if (loop && looping && name == currentName) return true;

            AnimationClipPlayable next = AnimationClipPlayable.Create(graph, clip);
            output.SetSourcePlayable(next);
            if (current.IsValid()) current.Destroy();
            current = next;
            currentName = name;
            looping = loop;
            length = clip.length;
            if (startNormalized > 0f) current.SetTime(startNormalized * length);
            return true;
        }

        public void SetMoving(bool moving)
        {
            if (dead || !looping) return; // 1회성 동작 중엔 끊지 않는다
            if (!Play(moving ? "Walking_A" : "Idle", true, 0f) && moving) Play("Idle", true, 0f);
        }

        public void Attack()
        {
            if (dead) return;
            if (!Play(AttackClip, false, 0f)) Play("1H_Melee_Attack_Chop", false, 0f);
        }

        public void Hit()
        {
            if (dead) return;
            Play("Hit_A", false, 0f);
        }

        public void Cheer()
        {
            if (dead) return;
            Play("Cheer", false, 0f);
        }

        public void Die()
        {
            if (dead) return;
            dead = true;
            Play("Death_A", false, 0f);
        }

        void Update()
        {
            if (!graph.IsValid() || !current.IsValid() || length <= 0.01) return;
            double t = current.GetTime();
            if (t < length) return;

            if (looping) current.SetTime(t % length);
            else if (dead) current.Pause();
            else Play("Idle", true, 0f);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
