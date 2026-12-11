using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handball
{
    public enum DefenseSystem { D60, D51, D321 }
    public enum AttackStyle { Fast, Balance, Set }

    public class TeamState
    {
        public string name;
        public Card[] lineup;          // Pos の順（GK, LW, LB, CB, RB, RW, PV）
        public List<Card> bench = new List<Card>();
        public bool isUser;
        public int score;
        public int timeouts = 1;       // 1ハーフにつき1回（ハーフで戻す）
        public DefenseSystem def;
        public AttackStyle atk;
        public float suspendedUntil = -1;   // 2分間退場の終わり（試合時間）
        public float boostUntil = -1;       // タイムアウト後の勢い
        public Card GK => lineup[0];
        public IEnumerable<Card> Field => lineup.Skip(1);
    }

    /// <summary>勝負どころで、操作するバトルに切り替える要求。</summary>
    public class BattleRequest
    {
        public int scene;          // 0=7m 1=9m
        public bool userAttacks;   // true: シューターとして打つ / false: キーパーとして止める
        public Card shooter, keeper, blocker;
        public string reason;
    }

    public class MatchEvent
    {
        public string text;
        public bool goal;
        public bool important;
        public int side;            // 1=マイチーム 2=相手 0=どちらでもない
        public BattleRequest battle;
    }

    /// <summary>
    /// 監督モードの試合を、攻撃1回ずつ進める。能力・作戦・退場・時間帯から確率を決める。
    /// 時間はハンドボールと同じく0から数え上げる（短縮版：前後半 各 halfMinutes 分）。
    /// </summary>
    public class MatchSim
    {
        public TeamState user, cpu;
        public float clock;              // ハーフ内の経過秒
        public int half = 1;
        public readonly float halfLength;
        public bool userBall;
        public bool finished;
        public int battlesUsed;
        public const int MaxBattles = 7;
        bool midBattleDone1, midBattleDone2;

        public MatchSim(TeamState u, TeamState c, float halfMinutes = 15f)
        {
            user = u; cpu = c;
            halfLength = halfMinutes * 60f;
            userBall = Random.value < 0.5f;
        }

        public string ClockText => $"{(half == 1 ? "前半" : "後半")} {Mathf.FloorToInt(clock / 60f):00}:{Mathf.FloorToInt(clock % 60f):00}";
        float Remaining => halfLength - clock;
        float Abs => (half - 1) * halfLength + clock;

        TeamState Att => userBall ? user : cpu;
        TeamState Def => userBall ? cpu : user;

        public int Players(TeamState t) => Abs < t.suspendedUntil ? 6 : 7;

        /// <summary>攻撃を1回進める。ハーフ終了なら null。</summary>
        public MatchEvent Next()
        {
            if (finished) return null;
            var a = Att; var d = Def;
            float dur = a.atk switch { AttackStyle.Fast => Random.Range(18f, 32f), AttackStyle.Set => Random.Range(38f, 58f), _ => Random.Range(26f, 44f) };
            clock += dur;
            if (clock >= halfLength)
            {
                clock = halfLength;
                var ev = new MatchEvent { text = half == 1 ? $"前半終了　{user.score} - {cpu.score}" : $"試合終了　{user.score} - {cpu.score}", important = true };
                if (half == 1) { half = 2; clock = 0; userBall = !userBall; user.timeouts = cpu.timeouts = 1; }
                else finished = true;
                return ev;
            }

            float atkR = (float)a.Field.Average(c => (c.shoot + c.control + c.power + c.speed + c.feint) / 5f);
            float defR = (float)d.Field.Average(c => c.defense);
            float gkR = (d.GK.reaction + d.GK.reading + d.GK.saving) / 3f;
            int aMen = Players(a), dMen = Players(d);
            float adv = (aMen - dMen) * 0.09f;
            float boost = Abs < a.boostUntil ? 0.04f : 0f;

            // 退場（守備側の反則）
            float suspP = 0.035f + (d.def == DefenseSystem.D321 ? 0.02f : d.def == DefenseSystem.D60 ? -0.01f : 0f);
            if (Random.value < suspP && Abs > d.suspendedUntil)
            {
                d.suspendedUntil = Abs + 120f;
                var off = d.Field.ElementAt(Random.Range(0, 6));
                SwitchBall();
                return new MatchEvent { text = $"{ClockText}　{d.name} {off.name} に2分間退場", important = true, side = d.isUser ? 1 : 2 };
            }

            // 7mスロー
            float sevenP = 0.055f + (d.def == DefenseSystem.D321 ? 0.02f : 0f);
            if (Random.value < sevenP)
            {
                var taker = a.Field.OrderByDescending(c => c.shoot + c.control).First();
                var req = BattleFor(0, a, taker, d, "7mスロー");
                if (req != null) return new MatchEvent { text = $"{ClockText}　{a.name} に7mスロー", important = true, battle = req };
                return ResolveShot(a, d, taker, 0.76f, "7mスロー");
            }

            // ミス・カット
            float toP = 0.12f + (defR - atkR) * 0.003f + (a.atk == AttackStyle.Fast ? 0.04f : a.atk == AttackStyle.Set ? -0.02f : 0f) - adv * 0.3f;
            if (Random.value < Mathf.Clamp(toP, 0.05f, 0.25f))
            {
                var loser = a.Field.ElementAt(Random.Range(0, 6));
                SwitchBall();
                // 奪ったあとの速攻を少しだけ早く
                clock += 3f;
                return new MatchEvent { text = $"{ClockText}　{d.name} がパスカット（{loser.name}）", side = d.isUser ? 1 : 2 };
            }

            // シュートを打つ選手と場所
            var (shooter, kind, baseP) = PickShot(a, d);

            // 勝負どころ（終盤の接戦、各ハーフ中盤に1回）
            bool clutch = half == 2 && Remaining < 240f && Mathf.Abs(user.score - cpu.score) <= 2;
            bool mid = (half == 1 && !midBattleDone1 && clock > halfLength * 0.45f) || (half == 2 && !midBattleDone2 && clock > halfLength * 0.4f);
            if ((clutch || mid) && kind != "速攻")
            {
                var req = BattleFor(1, a, shooter, d, clutch ? "終盤の勝負どころ" : "流れを変える1本");
                if (req != null)
                {
                    if (half == 1) midBattleDone1 = true; else midBattleDone2 = true;
                    return new MatchEvent { text = $"{ClockText}　{req.reason}！", important = true, battle = req };
                }
            }

            float p = baseP + (shooter.shoot + shooter.control - 130f) / 220f - (gkR - 62f) / 160f + adv + boost;
            if (kind == "ロングシュート") p -= (defR - 62f) / 250f;
            return ResolveShot(a, d, shooter, Mathf.Clamp(p, 0.15f, 0.9f), kind);
        }

        (Card, string, float) PickShot(TeamState a, TeamState d)
        {
            // 守り方で空きやすい場所が変わる：6-0はロングに強くサイドが空く、3-2-1はポストとサイドが空く
            float wBack = 3f, wWing = 2f, wPivot = 1.6f, wCenter = 1.4f, wFast = a.atk == AttackStyle.Fast ? 1.6f : a.atk == AttackStyle.Balance ? 0.7f : 0.3f;
            if (d.def == DefenseSystem.D60) { wBack *= 0.8f; wWing *= 1.25f; }
            if (d.def == DefenseSystem.D51) { wCenter *= 0.7f; wPivot *= 1.2f; }
            if (d.def == DefenseSystem.D321) { wPivot *= 1.4f; wWing *= 1.2f; wBack *= 1.1f; }
            float total = wBack + wWing + wPivot + wCenter + wFast, r = Random.value * total;
            Card Pick(params Pos[] ps) => a.lineup[(int)ps[Random.Range(0, ps.Length)]];
            if ((r -= wFast) < 0) return (Pick(Pos.LW, Pos.RW, Pos.CB), "速攻", 0.78f);
            if ((r -= wBack) < 0) return (Pick(Pos.LB, Pos.RB), "ロングシュート", d.def == DefenseSystem.D60 ? 0.42f : 0.48f);
            if ((r -= wWing) < 0) return (Pick(Pos.LW, Pos.RW), "サイドシュート", 0.55f);
            if ((r -= wPivot) < 0) return (a.lineup[(int)Pos.PV], "ポストシュート", 0.66f);
            return (a.lineup[(int)Pos.CB], "ステップシュート", 0.5f);
        }

        MatchEvent ResolveShot(TeamState a, TeamState d, Card shooter, float p, string kind)
        {
            string t;
            bool goal = Random.value < p;
            if (goal)
            {
                a.score++;
                t = $"{ClockText}　{shooter.name}（{Roster.PosShort[(int)shooter.pos]}）の{kind} → ゴール！　{user.score} - {cpu.score}";
            }
            else if (Random.value < 0.7f) t = $"{ClockText}　{shooter.name} の{kind} → {d.GK.name} がセーブ";
            else t = $"{ClockText}　{shooter.name} の{kind} → 枠外";
            SwitchBall();
            return new MatchEvent { text = t, goal = goal, side = a.isUser ? 1 : 2 };
        }

        BattleRequest BattleFor(int scene, TeamState a, Card shooter, TeamState d, string reason)
        {
            if (battlesUsed >= MaxBattles) return null;
            battlesUsed++;
            return new BattleRequest
            {
                scene = scene,
                userAttacks = a.isUser,
                shooter = shooter,
                keeper = d.GK,
                blocker = d.Field.OrderByDescending(c => c.defense).First(),
                reason = reason,
            };
        }

        /// <summary>バトルの結果を反映して、ボールを相手に渡す。</summary>
        public string ApplyBattle(BattleRequest b, bool goal)
        {
            var a = b.userAttacks ? user : cpu;
            if (goal) a.score++;
            SwitchBall();
            return goal ? $"{ClockText}　{b.shooter.name} がゴール！　{user.score} - {cpu.score}"
                        : $"{ClockText}　{b.keeper.name} が止めた！　{user.score} - {cpu.score}";
        }

        public void Timeout(TeamState t)
        {
            if (t.timeouts <= 0) return;
            t.timeouts--;
            t.boostUntil = Abs + 150f;
        }

        void SwitchBall() => userBall = !userBall;
    }
}
