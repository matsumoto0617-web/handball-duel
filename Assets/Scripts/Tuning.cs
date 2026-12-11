using System;
using UnityEngine;

namespace Handball
{
    /// <summary>
    /// ゲームバランスの数値。Assets/Resources/tuning.json から読み込む。
    /// tools/balance_sim.py も同じ JSON を読むので、数値を変えるときは JSON を編集する。
    /// 単位は m, s, m/s。
    /// </summary>
    [Serializable]
    public class Tuning
    {
        public float gravity = 9.81f;
        public float ballRadius = 0.095f;
        public float goalHalfWidth = 1.5f;
        public float goalHeight = 2.0f;
        public float postWidth = 0.08f;

        public float sevenSpeed = 23f;
        public float jumpSpeed = 25f;
        public float loopSpeed = 7.5f;
        public float bounceSpeed = 21f;
        public float bounceZ = 1.4f;
        public float bounceRestitution = 0.62f;

        public float baseError = 0.09f;
        public float timingErrorScale = 0.9f;
        public float distErrorScale = 0.012f;
        public float perfectWindow = 0.05f;
        public float timingWindow = 0.32f;
        public float speedLossAtWorstTiming = 0.25f;

        public float gkReaction = 0.2f;
        public float gkSpeed = 4.3f;
        public float gkRedirectFactor = 0.5f;
        public float gkSaveRadius = 0.3f;
        public float gkBodyHalfWidth = 0.26f;
        public float gkBodyHeight = 1.7f;
        public float gkMaxReach = 2.3f;
        public float gkGuessChance = 0.32f;
        public float gkGuessNoise = 0.6f;
        public float gkGuessLead = 0.14f;
        public float gkCatchSpeed = 17f;

        public float jumpReleaseHeight = 2.65f;
        public float sevenReleaseHeight = 2.0f;

        public float gkShadeAgainstBlock = 0.25f;
        public float blockZ = 6.1f;
        public float blockHalfWidth = 0.22f;
        public float blockTop = 2.5f;
        public float blockBottom = 1.5f;

        public float aiShooterError = 0.16f;
        public float aiShooterLoopChance = 0.08f;
        public float aiShooterBounceChance = 0.12f;
        public float earlyDiveLimit = 0.35f;
        public float aiAdaptChance = 0.45f;
        public float aiHonestCue = 0.7f;
        public float keeperSlowMo = 0.42f;          // キーパー操作時、リリース前後をこの速さに落とす
        public float keeperUserSpeedFactor = 1.35f; // 人が操作するGKの動きの速さ（倍率）
        public float keeperUserRadiusBonus = 0.08f; // 人が操作するGKの届く範囲の上乗せ（m）

        public float throwClipRelease = 0.42f;  // 投げアニメで手からボールが離れる位置（0〜1）
        public float throwClipLength = 1.6f;    // 投げアニメの長さ（秒・1倍速）

        public float sevenTimeLimit = 6f;
        public int attemptsPerRound = 5;

        static Tuning _current;
        public static Tuning Current
        {
            get
            {
                if (_current != null) return _current;
                var ta = Resources.Load<TextAsset>("tuning");
                _current = ta != null ? JsonUtility.FromJson<Tuning>(ta.text) : new Tuning();
                return _current;
            }
        }
    }
}
