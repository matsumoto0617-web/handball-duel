using UnityEngine;

namespace Handball
{
    public enum ShotType { Straight, Loop, Bounce }
    public enum Outcome { None, Goal, Save, Catch, Post, Bar, Wide, Over, Blocked }

    /// <summary>
    /// ボールの軌道。重力のみ（空気抵抗なし）。バウンドシュートは床で1回跳ねる。
    /// tools/balance_sim.py に同じ式がある。
    /// </summary>
    public class Trajectory
    {
        public Vector3 p0, v0;
        public bool bounce;
        public float tB;
        public Vector3 pB, vB;
        public float g;

        public Vector3 Pos(float t)
        {
            if (bounce && t > tB)
            {
                float u = t - tB;
                return pB + vB * u + 0.5f * g * u * u * Vector3.down;
            }
            return p0 + v0 * t + 0.5f * g * t * t * Vector3.down;
        }

        public Vector3 Vel(float t)
        {
            if (bounce && t > tB) return vB + g * (t - tB) * Vector3.down;
            return v0 + g * t * Vector3.down;
        }

        /// <summary>ボールが z 平面を通過する時刻（ゴールへ向かう -z 方向）。</summary>
        public float TimeAtZ(float z)
        {
            if (bounce)
            {
                if (z >= pB.z) return (z - p0.z) / v0.z;
                return tB + (z - pB.z) / vB.z;
            }
            return (z - p0.z) / v0.z;
        }
    }

    public static class ShotModel
    {
        /// <summary>
        /// release から aim（ゴールライン上の狙い）へ、水平速度 speed で飛ぶ軌道を作る。
        /// </summary>
        public static Trajectory Build(Vector3 release, Vector3 aim, ShotType type, float speed, Tuning t)
        {
            var tr = new Trajectory { g = t.gravity, p0 = release };
            if (type == ShotType.Bounce && release.z > t.bounceZ + 0.5f)
            {
                // 狙いの線上で、ゴール手前 bounceZ の床に一度当てる
                float k = (release.z - t.bounceZ) / Mathf.Max(release.z - aim.z, 0.01f);
                var b = new Vector3(Mathf.Lerp(release.x, aim.x, k), t.ballRadius, t.bounceZ);
                tr.v0 = Launch(release, b, speed, t.gravity, out tr.tB);
                tr.bounce = true;
                tr.pB = b;
                Vector3 vin = tr.v0 + t.gravity * tr.tB * Vector3.down;
                tr.vB = new Vector3(vin.x * 0.88f, -vin.y * t.bounceRestitution, vin.z * 0.88f);
                return tr;
            }
            tr.v0 = Launch(release, aim, speed, t.gravity, out _);
            return tr;
        }

        static Vector3 Launch(Vector3 from, Vector3 to, float vh, float g, out float time)
        {
            Vector3 d = to - from;
            float horiz = new Vector2(d.x, d.z).magnitude;
            time = Mathf.Max(horiz / Mathf.Max(vh, 0.1f), 0.05f);
            float vy = (d.y + 0.5f * g * time * time) / time;
            return new Vector3(d.x / time, vy, d.z / time);
        }

        /// <summary>正規分布の乱数（平均0・標準偏差1）。</summary>
        public static float Gauss()
        {
            float u1 = Mathf.Max(Random.value, 1e-6f), u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        /// <summary>シューターの狙いのずれ。timingMiss は 0（完璧）〜1（最悪）。</summary>
        public static Vector3 ApplyError(Vector3 aim, Vector3 release, float timingMiss, Tuning t)
        {
            float dist = Vector3.Distance(release, aim);
            float sigma = t.baseError + t.timingErrorScale * timingMiss * timingMiss + t.distErrorScale * dist;
            return aim + new Vector3(Gauss() * sigma, Gauss() * sigma * 0.8f, 0f);
        }

        /// <summary>ゴールライン（z=0）を通過する点から結果を判定する。</summary>
        public static Outcome AtGoalLine(Vector3 p, Tuning t)
        {
            float ax = Mathf.Abs(p.x), r = t.ballRadius, hw = t.goalHalfWidth, h = t.goalHeight, pw = t.postWidth;
            if (ax <= hw - r && p.y <= h - r && p.y >= 0f) return Outcome.Goal;
            if (ax > hw - r && ax < hw + pw + r && p.y < h + pw) return Outcome.Post;
            if (p.y > h - r && p.y < h + pw + r && ax < hw + pw) return Outcome.Bar;
            return p.y > h ? Outcome.Over : Outcome.Wide;
        }
    }

    /// <summary>
    /// GKの「止める点」の動き。手や足が届く点 S をゴール面上で動かして、ボールとの距離で判定する。
    /// </summary>
    public class KeeperModel
    {
        public float x, z;            // 立ち位置
        public Vector2 S;             // 止める点（x, 高さ）
        public Vector2 target;
        public float speed;
        public bool moving;
        public bool committed;        // 先に動いた（読み）
        public float radiusBonus;     // 人が操作するときの上乗せ
        readonly Tuning t;

        public KeeperModel(Tuning t) { this.t = t; }

        public void Reset(float gx, float gz)
        {
            x = gx; z = gz;
            S = new Vector2(gx, 1.05f);
            target = S;
            moving = false;
            committed = false;
            radiusBonus = 0f;
        }

        public void MoveTo(Vector2 tgt, float spd)
        {
            target = new Vector2(Mathf.Clamp(tgt.x, x - 2.0f, x + 2.0f), Mathf.Clamp(tgt.y, 0.1f, t.gkMaxReach));
            speed = spd;
            moving = true;
        }

        public void Step(float dt)
        {
            if (!moving) return;
            S = Vector2.MoveTowards(S, target, speed * dt);
        }

        public float BodyX => Mathf.Lerp(x, S.x, 0.5f);

        /// <summary>GKの面を通過するボール位置 p で止められるか。</summary>
        public Outcome Check(Vector3 p, float ballSpeed)
        {
            var bp = new Vector2(p.x, p.y);
            if (p.y > t.gkMaxReach + 0.25f) return Outcome.None;
            bool hand = Vector2.Distance(S, bp) < t.gkSaveRadius + radiusBonus;
            bool body = Mathf.Abs(p.x - BodyX) < t.gkBodyHalfWidth && p.y < t.gkBodyHeight && p.y > 0f;
            if (!hand && !body) return Outcome.None;
            return ballSpeed < t.gkCatchSpeed && (body || Vector2.Distance(S, bp) < t.gkSaveRadius * 0.6f)
                ? Outcome.Catch : Outcome.Save;
        }
    }

    /// <summary>DFのブロック（腕を上げてジャンプした壁）。</summary>
    public struct BlockWall
    {
        public bool active;
        public float x, z, halfWidth, top, bottom;

        public bool Hits(Vector3 p, float r)
        {
            return active && Mathf.Abs(p.x - x) < halfWidth + r && p.y < top && p.y > bottom;
        }
    }
}
