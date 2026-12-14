using System.Collections.Generic;
using UnityEngine;
using HexFourX.Core;

namespace HexFourX.Game
{
    /// <summary>
    /// GameState의 유닛과 도시를 3D 오브젝트로 보여준다 (프리미티브 + 절차적 메시로 만든 그레이박스).
    /// 내 편은 파랑, 상대는 빨강. 안개 속의 적 유닛은 숨긴다.
    /// </summary>
    public sealed class PieceViews : MonoBehaviour
    {
        public static readonly Color MineColor = new Color(0.25f, 0.55f, 1.00f);
        public static readonly Color EnemyColor = new Color(0.95f, 0.28f, 0.25f);

        const float GlideSpeed = 6f;
        static readonly Vector3 GarrisonOffset = new Vector3(0.30f, 0f, -0.32f);
        static readonly Vector3 ArtGarrisonOffset = new Vector3(0.05f, 0f, -0.55f);

        sealed class UnitView
        {
            public GameObject Root;
            public Vector3 Target;
            public bool Visible;
            public CharacterAnimator Anim;
            public UnitType Type;
            public HexCoord Pos;
            public Vector3 FaceDir;
            public float FaceTimer;
            public float HitDelay = -1f;
        }

        sealed class Dying
        {
            public UnitView View;
            public float Delay;
            public bool Started;
        }

        readonly List<Dying> dying = new List<Dying>();

        sealed class CityView
        {
            public GameObject Root;
            public Material BodyMat;
            public Material RoofMat;
            public GameObject Wall;
            public GameObject Farm;
            public GameObject Workshop;
            public bool Visible;
            public int Owner;
            public bool Art;
        }

        readonly Dictionary<int, UnitView> units = new Dictionary<int, UnitView>();
        readonly Dictionary<int, CityView> cities = new Dictionary<int, CityView>();
        readonly List<int> removeBuffer = new List<int>();
        readonly List<Material> ownedMaterials = new List<Material>();

        Material mineWarrior;
        Material mineSettler;
        Material enemyWarrior;
        Material enemySettler;
        Material wallMat;
        Material farmMat;
        Material workshopMat;
        Material goldMat;
        Mesh coneMesh;
        Mesh wallMesh;

        void EnsureAssets()
        {
            if (mineWarrior != null) return;

            mineWarrior = Own(Mats.Create(MineColor));
            mineSettler = Own(Mats.Create(Color.Lerp(MineColor, Color.white, 0.55f)));
            enemyWarrior = Own(Mats.Create(EnemyColor));
            enemySettler = Own(Mats.Create(Color.Lerp(EnemyColor, Color.white, 0.55f)));
            wallMat = Own(Mats.Create(new Color(0.62f, 0.62f, 0.68f)));
            farmMat = Own(Mats.Create(new Color(0.55f, 0.85f, 0.25f)));
            workshopMat = Own(Mats.Create(new Color(0.95f, 0.60f, 0.15f)));
            goldMat = Own(Mats.Create(new Color(1.00f, 0.84f, 0.20f)));

            coneMesh = MeshFactory.Cone(0.42f, 0.38f, 4);
            wallMesh = MeshFactory.Ring(0.84f, 0.72f);
        }

        Material Own(Material m)
        {
            ownedMaterials.Add(m);
            return m;
        }

        /// <summary>새 게임을 시작할 때 모든 표시를 지운다.</summary>
        public void Clear()
        {
            foreach (UnitView v in units.Values)
            {
                if (v.Root != null) Destroy(v.Root);
            }
            units.Clear();

            foreach (CityView c in cities.Values)
            {
                if (c.Root != null) Destroy(c.Root);
                if (c.BodyMat != null) Destroy(c.BodyMat);
                if (c.RoofMat != null) Destroy(c.RoofMat);
            }
            cities.Clear();
        }

        void OnDestroy()
        {
            Clear();
            for (int i = 0; i < ownedMaterials.Count; i++)
            {
                if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            }
        }

        /// <summary>상태가 바뀔 때마다 호출한다. 유닛/도시 오브젝트를 만들고 지우고 목표 위치를 갱신한다.</summary>
        public void Sync(GameState s)
        {
            EnsureAssets();
            PlayerState viewer = s.Players[GameState.ViewerPlayer];

            // 유닛
            HashSet<int> alive = new HashSet<int>();
            for (int i = 0; i < s.Units.Count; i++)
            {
                HexUnit u = s.Units[i];
                alive.Add(u.Id);

                UnitView v;
                bool created = !units.TryGetValue(u.Id, out v);
                if (created)
                {
                    v = CreateUnit(s, u);
                    units[u.Id] = v;
                }

                v.Target = UnitWorld(s, u);
                v.Type = u.Type;
                v.Pos = u.Pos;
                bool visible = u.Owner == GameState.ViewerPlayer || viewer.Visible.Contains(u.Pos);
                if (created || (visible && !v.Visible)) v.Root.transform.position = v.Target;
                v.Visible = visible;
                v.Root.SetActive(visible);
            }

            removeBuffer.Clear();
            foreach (int id in units.Keys)
            {
                if (!alive.Contains(id)) removeBuffer.Add(id);
            }
            for (int i = 0; i < removeBuffer.Count; i++)
            {
                UnitView dead = units[removeBuffer[i]];
                units.Remove(removeBuffer[i]);
                if (dead.Root == null) continue;

                // 개척자가 도시가 된 경우엔 그냥 사라진다. 전투로 죽은 경우엔 사망 모션 후 제거.
                bool founded = dead.Type == UnitType.Settler && s.CityAt(dead.Pos) != null;
                if (dead.Anim != null && dead.Visible && !founded)
                {
                    Dying d = new Dying();
                    d.View = dead;
                    d.Delay = 0.35f;
                    dying.Add(d);
                }
                else
                {
                    Destroy(dead.Root);
                }
            }

            // 도시
            for (int i = 0; i < s.Cities.Count; i++)
            {
                HexCity c = s.Cities[i];
                CityView v;
                if (cities.TryGetValue(c.Id, out v) && v.Art && v.Owner != c.Owner)
                {
                    // 점령되면 상대 색 건물로 다시 만든다
                    Destroy(v.Root);
                    cities.Remove(c.Id);
                    v = null;
                }
                if (v == null && !cities.TryGetValue(c.Id, out v))
                {
                    v = CreateCity(c);
                    cities[c.Id] = v;
                }
                v.Owner = c.Owner;

                if (!v.Art)
                {
                    Color owner = c.Owner == GameState.ViewerPlayer ? MineColor : EnemyColor;
                    v.BodyMat.color = Color.Lerp(owner, Color.white, 0.25f);
                    v.RoofMat.color = Color.Lerp(owner, Color.black, 0.25f);
                }
                v.Wall.SetActive(c.Has(BuildingType.Wall));
                v.Farm.SetActive(c.Has(BuildingType.Farm));
                v.Workshop.SetActive(c.Has(BuildingType.Workshop));

                bool visible = c.Owner == GameState.ViewerPlayer || viewer.Explored.Contains(c.Pos);
                v.Visible = visible;
                v.Root.SetActive(visible);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float step = GlideSpeed * dt;
            foreach (UnitView v in units.Values)
            {
                if (!v.Visible || v.Root == null) continue;
                Transform t = v.Root.transform;
                Vector3 delta = v.Target - t.position;
                delta.y = 0f;
                bool moving = delta.sqrMagnitude > 0.0004f;
                t.position = Vector3.MoveTowards(t.position, v.Target, step);

                if (v.Anim == null) continue;
                v.Anim.SetMoving(moving);

                if (v.HitDelay >= 0f)
                {
                    v.HitDelay -= dt;
                    if (v.HitDelay < 0f) v.Anim.Hit();
                }

                // 이동·공격 중엔 진행 방향을, 평소엔 카메라 쪽을 본다 (캐릭터는 루트의 -z 방향을 본다)
                if (v.FaceTimer > 0f) v.FaceTimer -= dt;
                Quaternion want = Quaternion.identity;
                if (moving) want = Quaternion.LookRotation(-delta.normalized);
                else if (v.FaceTimer > 0f && v.FaceDir.sqrMagnitude > 0.0001f) want = Quaternion.LookRotation(-v.FaceDir);
                t.rotation = Quaternion.Slerp(t.rotation, want, Mathf.Clamp01(dt * 10f));
            }

            for (int i = dying.Count - 1; i >= 0; i--)
            {
                Dying d = dying[i];
                if (d.View.Root == null) { dying.RemoveAt(i); continue; }
                d.Delay -= dt;
                if (!d.Started && d.Delay <= 0f)
                {
                    d.Started = true;
                    d.View.Anim.Die();
                    Destroy(d.View.Root, 1.8f);
                    dying.RemoveAt(i);
                }
            }
        }

        /// <summary>전투 연출: 공격자는 대상 쪽을 보고 공격 모션, 대상은 잠시 뒤 피격 모션.</summary>
        public void PlayAttack(int attackerId, int targetId, HexCoord targetPos)
        {
            UnitView a;
            if (!units.TryGetValue(attackerId, out a) || a.Anim == null || a.Root == null) return;

            Vector3 targetWorld = HexMapView.ToWorld(targetPos);
            UnitView d;
            bool targetAlive = units.TryGetValue(targetId, out d) && d.Root != null;
            if (targetAlive) targetWorld = d.Root.transform.position;

            Vector3 dir = targetWorld - a.Root.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                a.FaceDir = dir.normalized;
                a.FaceTimer = 1.6f;
            }
            a.Anim.Attack();

            if (targetAlive && d.Anim != null)
            {
                d.FaceDir = -dir.normalized;
                d.FaceTimer = 1.6f;
                d.HitDelay = 0.35f;
            }
        }

        /// <summary>도시 건설·점령 등에 환호 모션.</summary>
        public void PlayCheer(int unitId)
        {
            UnitView v;
            if (units.TryGetValue(unitId, out v) && v.Anim != null) v.Anim.Cheer();
        }

        /// <summary>화면에 보이는 유닛의 현재 월드 위치 (HP 표시 등에 사용).</summary>
        public bool TryGetUnitPosition(int unitId, out Vector3 world)
        {
            UnitView v;
            if (units.TryGetValue(unitId, out v) && v.Visible)
            {
                world = v.Root.transform.position;
                return true;
            }
            world = Vector3.zero;
            return false;
        }

        static Vector3 UnitWorld(GameState s, HexUnit u)
        {
            Vector3 p = HexMapView.ToWorld(u.Pos);
            p.y = 0.02f;
            if (s.CityAt(u.Pos) != null) p += ArtLibrary.Available ? ArtGarrisonOffset : GarrisonOffset;
            return p;
        }

        UnitView CreateUnit(GameState s, HexUnit u)
        {
            UnitView art = CreateArtUnit(s, u);
            if (art != null) return art;

            bool mine = u.Owner == GameState.ViewerPlayer;
            GameObject root = new GameObject("Unit " + u.Id + " " + u.Type);
            root.transform.SetParent(transform, false);
            root.transform.localScale = new Vector3(1.3f, 1.3f, 1.3f);

            if (u.Type == UnitType.Warrior)
            {
                Prim(PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.30f, 0f), new Vector3(0.26f, 0.30f, 0.26f),
                    mine ? mineWarrior : enemyWarrior);
                GameObject shield = Prim(PrimitiveType.Cube, root.transform, new Vector3(0.20f, 0.30f, 0f), new Vector3(0.05f, 0.24f, 0.18f), wallMat);
                shield.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            }
            else
            {
                GameObject box = Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.36f, 0.26f, 0.36f),
                    mine ? mineSettler : enemySettler);
                box.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                Prim(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.40f, 0f), new Vector3(0.22f, 0.22f, 0.22f), goldMat);
            }

            UnitView v = new UnitView();
            v.Root = root;
            return v;
        }

        // ───────────────────────── 아트 모드 (KayKit) ─────────────────────────

        /// <summary>종족별 전사 모델: 인간=기사, 엘프=후드 로그, 드워프=바바리안. 개척자는 마법사.</summary>
        UnitView CreateArtUnit(GameState s, HexUnit u)
        {
            if (!ArtLibrary.Available) return null;

            bool mine = u.Owner == GameState.ViewerPlayer;
            GameObject root = new GameObject("Unit " + u.Id + " " + u.Type);
            root.transform.SetParent(transform, false);

            GameObject model;
            if (u.Type == UnitType.Settler)
            {
                model = ArtLibrary.SpawnCharacter("Mage", "mage_texture", root.transform, 0.72f, "Mage_", new string[0], "Spellcast_Shoot");
            }
            else
            {
                model = ArtLibrary.SpawnRaceWarrior(s.Players[u.Owner].Race, root.transform, 0.80f);
            }

            if (model == null)
            {
                Destroy(root);
                return null;
            }

            // 진영 표시: 발밑 색 원판 + 깃발
            Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.012f, 0f), new Vector3(0.62f, 0.012f, 0.62f), mine ? mineWarrior : enemyWarrior);
            ArtLibrary.Spawn(mine ? "props/flag_blue" : "props/flag_red", root.transform, new Vector3(0.30f, 0f, 0.12f), 1.7f, 0f, false);

            UnitView v = new UnitView();
            v.Root = root;
            v.Anim = model.GetComponent<CharacterAnimator>();
            return v;
        }

        CityView CreateArtCity(HexCity c)
        {
            if (!ArtLibrary.Available) return null;
            string color = c.Owner == GameState.ViewerPlayer ? "blue" : "red";

            GameObject root = new GameObject("City " + c.Name);
            root.transform.SetParent(transform, false);
            Vector3 p = HexMapView.ToWorld(c.Pos);
            p.y = 0f;
            root.transform.position = p;

            GameObject main;
            if (c.IsCapital)
            {
                main = ArtLibrary.Spawn("buildings/building_castle_" + color, root.transform, new Vector3(0f, 0f, 0.12f), 0.42f, 0f, false);
            }
            else
            {
                main = ArtLibrary.Spawn("buildings/building_home_A_" + color, root.transform, new Vector3(-0.22f, 0f, 0.18f), 0.85f, 0f, false);
                ArtLibrary.Spawn("buildings/building_home_B_" + color, root.transform, new Vector3(0.28f, 0f, 0.26f), 0.75f, 60f, false);
            }
            if (main == null)
            {
                Destroy(root);
                return null;
            }

            // 생활감 소품 (도시마다 고정된 배치)
            string[] props = { "props/barrel", "props/crate_A_small", "props/sack", "props/wheelbarrow", "props/resource_lumber", "props/resource_stone" };
            System.Random rng = new System.Random(c.Id * 977 + 13);
            Vector3[] spots = { new Vector3(-0.55f, 0f, 0.45f), new Vector3(0.62f, 0f, 0.38f), new Vector3(-0.15f, 0f, -0.62f), new Vector3(0.45f, 0f, -0.55f) };
            for (int i = 0; i < spots.Length; i++)
            {
                if (rng.NextDouble() < 0.35) continue;
                ArtLibrary.Spawn(props[rng.Next(props.Length)], root.transform, spots[i], 0.75f, (float)rng.NextDouble() * 360f, false);
            }

            CityView v = new CityView();
            v.Root = root;
            v.Art = true;
            v.Owner = c.Owner;
            v.Wall = Optional(ArtLibrary.Spawn("buildings/building_tower_A_" + color, root.transform, new Vector3(0.58f, 0f, -0.05f), 0.42f, 0f, false), root);
            v.Farm = Optional(ArtLibrary.Spawn("buildings/building_windmill_" + color, root.transform, new Vector3(-0.58f, 0f, -0.12f), 0.62f, 30f, false), root);
            v.Workshop = Optional(ArtLibrary.Spawn("buildings/building_blacksmith_" + color, root.transform, new Vector3(0.52f, 0f, 0.55f), 0.48f, 0f, false), root);
            return v;
        }

        /// <summary>모델이 없으면 빈 오브젝트로 대신한다 (SetActive 호출이 안전하도록).</summary>
        static GameObject Optional(GameObject go, GameObject root)
        {
            if (go != null) return go;
            GameObject empty = new GameObject("Missing");
            empty.transform.SetParent(root.transform, false);
            return empty;
        }

        CityView CreateCity(HexCity c)
        {
            CityView art = CreateArtCity(c);
            if (art != null) return art;

            GameObject root = new GameObject("City " + c.Name);
            root.transform.SetParent(transform, false);
            Vector3 p = HexMapView.ToWorld(c.Pos);
            p.y = 0.02f;
            root.transform.position = p;

            CityView v = new CityView();
            v.Root = root;
            v.BodyMat = Mats.Create(Color.white);
            v.RoofMat = Mats.Create(Color.gray);

            Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.17f, 0f), new Vector3(0.52f, 0.34f, 0.52f), v.BodyMat);
            GameObject roof = new GameObject("Roof");
            roof.transform.SetParent(root.transform, false);
            roof.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            roof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            roof.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            roof.AddComponent<MeshRenderer>().sharedMaterial = v.RoofMat;

            if (c.IsCapital)
            {
                Prim(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.80f, 0f), new Vector3(0.16f, 0.16f, 0.16f), goldMat);
            }

            GameObject wall = new GameObject("Wall");
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            wall.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            wall.AddComponent<MeshRenderer>().sharedMaterial = wallMat;
            v.Wall = wall;

            v.Farm = Prim(PrimitiveType.Cube, root.transform, new Vector3(-0.50f, 0.07f, 0.28f), new Vector3(0.26f, 0.12f, 0.26f), farmMat);
            v.Workshop = Prim(PrimitiveType.Cube, root.transform, new Vector3(0.50f, 0.07f, 0.28f), new Vector3(0.26f, 0.12f, 0.26f), workshopMat);

            return v;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
    }
}
