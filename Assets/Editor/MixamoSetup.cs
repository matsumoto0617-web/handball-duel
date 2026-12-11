using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HandballBuild
{
    /// <summary>
    /// Mixamo の FBX の取り込み設定。人型（Humanoid）として読み込み、動きは体に焼き込む（ルートモーションは使わない）。
    /// キャラ：Assets/Resources/Characters/*.fbx　動き：Assets/Mixamo/Anims/*.fbx
    /// </summary>
    public class MixamoImport : AssetPostprocessor
    {
        bool IsChar => assetPath.Contains("/Resources/Characters/") && assetPath.EndsWith(".fbx");
        bool IsAnim => assetPath.Contains("/Mixamo/Anims/") && assetPath.EndsWith(".fbx");

        void OnPreprocessModel()
        {
            if (!IsChar && !IsAnim) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = IsAnim;
            mi.materialImportMode = IsChar ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
            if (IsChar) mi.meshCompression = ModelImporterMeshCompression.Medium;
        }

        void OnPreprocessAnimation()
        {
            if (!IsAnim) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool loop = n.Contains("idle") || n.Contains("jog");
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = loop;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            // FBX から取り出したテクスチャはスマホ向けに小さくする
            if (!assetPath.Contains(".fbm/") && !assetPath.Contains("/Characters/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 1024;
        }
    }

    public static class MixamoSetup
    {
        const string AnimDir = "Assets/Mixamo/Anims";
        const string CtrlPath = "Assets/Resources/Anim/Player.controller";
        const string CharPath = "Assets/Resources/Characters/Shannon.fbx";
        const string TexDir = "Assets/Resources/Characters/Textures";

        /// <summary>キャラの FBX に埋め込まれたテクスチャを取り出して、マテリアルに付け直す。</summary>
        [MenuItem("Handball/キャラのテクスチャを取り出す")]
        public static void ExtractCharacterTextures()
        {
            var mi = AssetImporter.GetAtPath(CharPath) as ModelImporter;
            if (mi == null) return;
            if (!Directory.Exists(TexDir) || Directory.GetFiles(TexDir, "*.png").Length + Directory.GetFiles(TexDir, "*.jpg").Length == 0)
            {
                Directory.CreateDirectory(TexDir);
                bool ok = mi.ExtractTextures(TexDir);
                Debug.Log("テクスチャ取り出し: " + ok);
                AssetDatabase.Refresh();
            }
            mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Local);
            mi.SaveAndReimport();
        }

        [MenuItem("Handball/Mixamo アニメーターを作り直す")]
        public static void Run()
        {
            ExtractCharacterTextures();
            if (!Directory.Exists(AnimDir)) { Debug.LogWarning("Mixamo の動きがありません: " + AnimDir); return; }
            AssetDatabase.Refresh();
            var files = Directory.GetFiles(AnimDir, "*.fbx").Select(p => p.Replace('\\', '/')).ToList();
            AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            List<(string path, AnimationClip clip)> Find(string key) => files
                .Where(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant().StartsWith(key))
                .Select(f => (f, Clip(f))).Where(x => x.Item2 != null).ToList();

            var map = new Dictionary<string, (AnimationClip clip, bool mirror)>();
            void Put(string state, AnimationClip c, bool mirror = false) { if (c != null) map[state] = (c, mirror); }

            Put("Idle", Find("offensive idle").Select(x => x.clip).FirstOrDefault());
            Put("Jog", Find("jog forward").Select(x => x.clip).FirstOrDefault());
            Put("Throw", Find("throw").Where(x => !x.path.ToLower().Contains("throwing")).Select(x => x.clip).FirstOrDefault()
                         ?? Find("throwing").Select(x => x.clip).FirstOrDefault());
            Put("Celebrate", Find("jumpingup").Select(x => x.clip).FirstOrDefault());

            // GK待機：ボールを持っていない方（両手の間隔が広い方）
            var idles = Find("goalkeeper idle");
            if (idles.Count > 0) Put("GKIdle", idles.OrderByDescending(x => HandSpread(x.clip)).First().clip);
            if (!map.ContainsKey("GKIdle") && map.ContainsKey("Idle")) Put("GKIdle", map["Idle"].clip);

            // 横っ飛び・足でのブロック：体が +x（右）へ動く方を R とする
            PairLR(Find("goalkeeper diving save"), "DiveR", "DiveL", map);
            PairLR(Find("goalkeeper body block"), "BlockR", "BlockL", map);

            // キャッチ：手が一番高いもの＝高め、一番低いもの＝低め
            var catches = Find("goalkeeper catch").OrderBy(x => HandPeak(x.clip)).ToList();
            if (catches.Count > 0)
            {
                Put("CatchLow", catches.First().clip);
                Put("CatchHigh", catches.Last().clip);
                Put("JumpBlock", catches.Last().clip);
                Put("CatchMid", catches[catches.Count / 2].clip);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(CtrlPath));
            AssetDatabase.DeleteAsset(CtrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var kv in map)
            {
                var s = sm.AddState(kv.Key);
                s.motion = kv.Value.clip;
                s.mirror = kv.Value.mirror;
                s.writeDefaultValues = true;
                if (kv.Key == "Idle") sm.defaultState = s;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Animator を作成: " + string.Join(", ", map.Select(kv => $"{kv.Key}={kv.Value.clip.name}{(kv.Value.mirror ? "(mirror)" : "")}")));
        }

        static void PairLR(List<(string path, AnimationClip clip)> list, string r, string l, Dictionary<string, (AnimationClip, bool)> map)
        {
            if (list.Count == 0) return;
            var sorted = list.OrderByDescending(x => SideShift(x.clip)).ToList();
            var right = sorted.First();
            var left = sorted.Last();
            bool rightIsRight = SideShift(right.clip) >= 0;
            if (sorted.Count >= 2 && SideShift(left.clip) < 0 && rightIsRight)
            {
                map[r] = (right.clip, false);
                map[l] = (left.clip, false);
            }
            else
            {
                // 片側しか無いときは左右反転で作る
                var c = sorted.First();
                bool goesRight = SideShift(c.clip) >= 0;
                map[r] = (c.clip, !goesRight);
                map[l] = (c.clip, goesRight);
            }
        }

        static float Curve(AnimationClip c, string prop, float time)
        {
            var b = EditorCurveBinding.FloatCurve("", typeof(Animator), prop);
            var curve = AnimationUtility.GetEditorCurve(c, b);
            return curve == null ? 0f : curve.Evaluate(time);
        }

        /// <summary>体全体と手の横移動（＋が右）。</summary>
        static float SideShift(AnimationClip c)
        {
            float mid = c.length * 0.5f, end = c.length * 0.9f;
            float root = Curve(c, "RootT.x", end) - Curve(c, "RootT.x", 0f);
            float hands = (Curve(c, "RightHandT.x", mid) + Curve(c, "LeftHandT.x", mid)) * 0.5f
                        - (Curve(c, "RightHandT.x", 0f) + Curve(c, "LeftHandT.x", 0f)) * 0.5f;
            return root + hands;
        }

        static float HandPeak(AnimationClip c)
        {
            float best = float.MinValue;
            for (int i = 0; i <= 20; i++)
            {
                float tt = c.length * i / 20f;
                best = Mathf.Max(best, Mathf.Max(Curve(c, "RightHandT.y", tt), Curve(c, "LeftHandT.y", tt)) + Curve(c, "RootT.y", tt) * 0f);
            }
            return best;
        }

        static float HandSpread(AnimationClip c)
        {
            float s = 0;
            for (int i = 0; i <= 10; i++)
            {
                float tt = c.length * i / 10f;
                var r = new Vector3(Curve(c, "RightHandT.x", tt), Curve(c, "RightHandT.y", tt), Curve(c, "RightHandT.z", tt));
                var l = new Vector3(Curve(c, "LeftHandT.x", tt), Curve(c, "LeftHandT.y", tt), Curve(c, "LeftHandT.z", tt));
                s += Vector3.Distance(r, l);
            }
            return s;
        }
    }
}
