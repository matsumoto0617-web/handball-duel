using UnityEngine;

namespace Handball
{
    /// <summary>
    /// 選手1人。Mixamo のキャラクター（Resources/Characters/Shannon）と
    /// アニメーター（Resources/Anim/Player）を使う。どちらかが無いときは簡易な人型で代用する。
    /// チームの色はビブス（胴に重ねる袖なしの上着）で表す。
    /// </summary>
    public class Player : MonoBehaviour
    {
        public Animator anim;
        public Transform rightHand, rightLowerArm, chest, hips;
        public bool isFallback;

        // アニメーターのステート名（Editor/MixamoSetup.cs が作る）
        public const string Idle = "Idle", GKIdle = "GKIdle", Jog = "Jog", Throw = "Throw",
            DiveR = "DiveR", DiveL = "DiveL", BlockR = "BlockR", BlockL = "BlockL",
            CatchHigh = "CatchHigh", CatchMid = "CatchMid", CatchLow = "CatchLow",
            JumpBlock = "JumpBlock", Celebrate = "Celebrate";

        float targetX;
        bool slide;
        float slideSpeed;
        float jumpTime = -1f, jumpDur, jumpHeight;
        float baseY;

        public static Player Create(string name, Color bib, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Player>();
            var prefab = Resources.Load<GameObject>("Characters/Shannon");
            var ctrl = Resources.Load<RuntimeAnimatorController>("Anim/Player");
            if (prefab != null)
            {
                var model = Instantiate(prefab, go.transform, false);
                model.name = "Model";
                p.anim = model.GetComponent<Animator>();
                if (p.anim == null) p.anim = model.AddComponent<Animator>();
                if (ctrl != null) p.anim.runtimeAnimatorController = ctrl;
                p.anim.applyRootMotion = false;
                p.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    foreach (var m in r.materials)
                    {
                        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    }
                }
                if (p.anim.isHuman)
                {
                    p.rightHand = p.anim.GetBoneTransform(HumanBodyBones.RightHand);
                    p.rightLowerArm = p.anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    p.chest = p.anim.GetBoneTransform(HumanBodyBones.UpperChest);
                    if (p.chest == null) p.chest = p.anim.GetBoneTransform(HumanBodyBones.Chest);
                    p.hips = p.anim.GetBoneTransform(HumanBodyBones.Hips);
                }
            }
            if (p.rightHand == null) p.BuildFallback();
            p.AddBib(bib);
            return p;
        }

        void BuildFallback()
        {
            isFallback = true;
            var skin = Mats.Get(Mats.Hex("#d9a27c"));
            var mb = new MeshBuilder();
            mb.AddCapsule(new Vector3(0.1f, 0.1f, 0), new Vector3(0.1f, 0.85f, 0), 0.08f);
            mb.AddCapsule(new Vector3(-0.1f, 0.1f, 0), new Vector3(-0.1f, 0.85f, 0), 0.08f);
            mb.AddCapsule(new Vector3(0, 1.0f, 0), new Vector3(0, 1.45f, 0), 0.19f);
            mb.AddSphere(new Vector3(0, 1.75f, 0), Vector3.one * 0.12f, Quaternion.identity);
            mb.AddCapsule(new Vector3(-0.26f, 1.5f, 0), new Vector3(-0.3f, 0.95f, 0.05f), 0.05f);
            Spawn.MeshObject("Body", mb.ToMesh(), skin, transform);
            var arm = new GameObject("RightArm").transform;
            arm.SetParent(transform, false);
            arm.localPosition = new Vector3(0.26f, 1.5f, 0);
            var amb = new MeshBuilder();
            amb.AddCapsule(Vector3.zero, new Vector3(0, -0.55f, 0), 0.05f);
            Spawn.MeshObject("ArmMesh", amb.ToMesh(), skin, arm);
            rightLowerArm = arm;
            rightHand = new GameObject("Hand").transform;
            rightHand.SetParent(arm, false);
            rightHand.localPosition = new Vector3(0, -0.6f, 0);
            chest = new GameObject("Chest").transform;
            chest.SetParent(transform, false);
            chest.localPosition = new Vector3(0, 1.3f, 0);
        }

        void AddBib(Color c)
        {
            if (chest == null) return;
            var mb = new MeshBuilder();
            if (isFallback) mb.AddCapsule(new Vector3(0, -0.25f, 0), new Vector3(0, 0.12f, 0), 0.21f);
            else mb.AddBox(Vector3.zero, new Vector3(0.40f, 0.52f, 0.27f), Quaternion.identity);
            var bib = Spawn.MeshObject("Bib", mb.ToMesh(), Mats.Get(c, 0.15f), chest);
            if (!isFallback)
            {
                // 骨のスケールの影響を打ち消して、胴の中心へ少し下げる
                Vector3 ls = chest.lossyScale;
                bib.transform.localScale = new Vector3(1f / Mathf.Max(ls.x, 1e-4f), 1f / Mathf.Max(ls.y, 1e-4f), 1f / Mathf.Max(ls.z, 1e-4f));
                bib.transform.position = chest.position - transform.up * 0.08f;
                bib.transform.rotation = transform.rotation;
            }
        }

        /// <summary>ボールを持つ位置（手のひらの少し先）。</summary>
        public Vector3 BallHoldPoint()
        {
            if (rightHand == null) return transform.position + Vector3.up * 1.2f;
            Vector3 dir = rightLowerArm != null ? (rightHand.position - rightLowerArm.position).normalized : Vector3.up;
            return rightHand.position + dir * 0.09f;
        }

        public void Play(string state, float fade = 0.12f, float speed = 1f)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            int h = Animator.StringToHash(state);
            if (!anim.HasState(0, h)) return;
            anim.speed = speed;
            anim.CrossFadeInFixedTime(h, fade, 0, 0f);
        }

        public void SetSpeed(float speed) { if (anim != null) anim.speed = speed; }

        public void Place(Vector3 pos, float yawDeg)
        {
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            targetX = pos.x;
            slide = false;
            jumpTime = -1f;
            baseY = pos.y;
            if (anim != null) anim.speed = 1f;
        }

        /// <summary>横方向へ滑るように移動（GKの飛び込み・DFの寄せ）。</summary>
        public void SlideTo(float x, float speed)
        {
            targetX = x;
            slideSpeed = speed;
            slide = true;
        }

        /// <summary>アニメとは別に体全体を持ち上げる（ジャンプシュート・ブロック）。</summary>
        public void Jump(float height, float duration)
        {
            jumpHeight = height;
            jumpDur = duration;
            jumpTime = 0f;
        }

        void Update()
        {
            var p = transform.position;
            if (slide) p.x = Mathf.MoveTowards(p.x, targetX, slideSpeed * Time.deltaTime);
            if (jumpTime >= 0f)
            {
                jumpTime += Time.deltaTime;
                float u = Mathf.Clamp01(jumpTime / jumpDur);
                p.y = baseY + 4f * jumpHeight * u * (1f - u);
                if (u >= 1f) jumpTime = -1f;
            }
            transform.position = p;
        }
    }
}
