"""
バランス確認用シミュレーター。
Assets/Resources/tuning.json を読み込み、Unity 側（ShotModel.cs / DuelManager.cs）と同じ式で
7mスロー・9mジャンプシュートを数千回打って、成功率がハンドボールの実際の数字に近いかを確かめる。

使い方:  python tools/balance_sim.py            （既定 5000 本ずつ）
         python tools/balance_sim.py -n 20000
参考にする実際の数字（男子トップレベルの目安）:
  7mスロー成功率   およそ 75%
  9m前後のロングシュート成功率  およそ 40〜50%（ブロック・枠外・GKを含む）
"""
import argparse
import json
import math
import os
import random

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
T = json.load(open(os.path.join(ROOT, "Assets", "Resources", "tuning.json"), encoding="utf-8"))
G = T["gravity"]


def launch(frm, to, vh):
    dx, dy, dz = to[0] - frm[0], to[1] - frm[1], to[2] - frm[2]
    horiz = math.hypot(dx, dz)
    time = max(horiz / max(vh, 0.1), 0.05)
    vy = (dy + 0.5 * G * time * time) / time
    return (dx / time, vy, dz / time), time


class Traj:
    def __init__(self, release, aim, shot, speed):
        self.p0 = release
        self.bounce = False
        if shot == "bounce" and release[2] > T["bounceZ"] + 0.5:
            k = (release[2] - T["bounceZ"]) / max(release[2] - aim[2], 0.01)
            b = (release[0] + (aim[0] - release[0]) * k, T["ballRadius"], T["bounceZ"])
            self.v0, self.tB = launch(release, b, speed)
            vin = (self.v0[0], self.v0[1] - G * self.tB, self.v0[2])
            self.pB = b
            self.vB = (vin[0] * 0.88, -vin[1] * T["bounceRestitution"], vin[2] * 0.88)
            self.bounce = True
        else:
            self.v0, _ = launch(release, aim, speed)

    def pos(self, t):
        if self.bounce and t > self.tB:
            u = t - self.tB
            return tuple(self.pB[i] + self.vB[i] * u - (0.5 * G * u * u if i == 1 else 0) for i in range(3))
        return tuple(self.p0[i] + self.v0[i] * t - (0.5 * G * t * t if i == 1 else 0) for i in range(3))

    def speed(self, t):
        if self.bounce and t > self.tB:
            v = (self.vB[0], self.vB[1] - G * (t - self.tB), self.vB[2])
        else:
            v = (self.v0[0], self.v0[1] - G * t, self.v0[2])
        return math.sqrt(sum(c * c for c in v))

    def time_at_z(self, z):
        if self.bounce:
            if z >= self.pB[2]:
                return (z - self.p0[2]) / self.v0[2]
            return self.tB + (z - self.pB[2]) / self.vB[2]
        return (z - self.p0[2]) / self.v0[2]


def at_goal_line(p):
    ax, r, hw, h, pw = abs(p[0]), T["ballRadius"], T["goalHalfWidth"], T["goalHeight"], T["postWidth"]
    if ax <= hw - r and 0 <= p[1] <= h - r:
        return "goal"
    if hw - r < ax < hw + pw + r and p[1] < h + pw:
        return "post"
    if h - r < p[1] < h + pw + r and ax < hw + pw:
        return "bar"
    return "over" if p[1] > h else "wide"


def move_towards(a, b, d):
    dx, dy = b[0] - a[0], b[1] - a[1]
    dist = math.hypot(dx, dy)
    if dist <= d or dist == 0:
        return b
    return (a[0] + dx / dist * d, a[1] + dy / dist * d)


def keeper_check(gx, S, p):
    if p[1] > T["gkMaxReach"] + 0.25:
        return False
    hand = math.hypot(S[0] - p[0], S[1] - p[1]) < T["gkSaveRadius"]
    body_x = gx + (S[0] - gx) * 0.5
    body = abs(p[0] - body_x) < T["gkBodyHalfWidth"] and 0 < p[1] < T["gkBodyHeight"]
    return hand or body


def simulate(scene, skill, shot="straight", rng=random):
    """1本打つ。skill はタイミングのずれの大きさ（0=完璧 〜 1=最悪 の平均）。"""
    if scene == "7m":
        release = (-0.3, T["sevenReleaseHeight"], 6.6)
        speed = T["sevenSpeed"]
        gz = rng.uniform(0.8, 2.5)
    else:
        xs = rng.uniform(-3.5, 3.5)
        release = (xs - 0.3, T["jumpReleaseHeight"], 8.2)
        speed = T["jumpSpeed"]
        gz = 0.6
    if shot == "loop":
        speed = T["loopSpeed"]
    if shot == "bounce":
        speed = T["bounceSpeed"]
    gx = release[0] * gz / release[2]

    # 狙い：四隅か低めの左右（実際によく狙われるコース）
    ax = rng.choice([-1.1, 1.1, -0.9, 0.9])
    ay = 1.75 if shot == "loop" else rng.choice([0.35, 0.35, 1.55, 0.9])
    aim = (ax, ay, 0.0)
    timing = min(1.0, abs(rng.gauss(0, skill)))
    sigma = T["baseError"] + T["timingErrorScale"] * timing ** 2 + T["distErrorScale"] * math.dist(release, aim)
    real = (aim[0] + rng.gauss(0, sigma), aim[1] + rng.gauss(0, sigma * 0.8), 0.0)
    spd = speed * (1 - T["speedLossAtWorstTiming"] * timing)
    tr = Traj(release, real, shot, spd)

    # ブロック（9mのみ）：シューターの利き腕側のコースをふさぐ
    if scene == "9m":
        bz = T["blockZ"]
        side = -1 if rng.random() < 0.5 else 1
        # ブロックを見て7割は反対側（空いている側）を狙う
        if rng.random() < 0.7:
            real = (-side * abs(real[0]), real[1], 0.0)
            tr = Traj(release, real, shot, spd)
        line_x = release[0] + (side * 0.75 - release[0]) * (release[2] - bz) / release[2]
        tb = tr.time_at_z(bz)
        pb = tr.pos(tb)
        if abs(pb[0] - line_x) < T["blockHalfWidth"] + T["ballRadius"] and T["blockBottom"] < pb[1] < T["blockTop"]:
            return "blocked"
        gx += -side * T["gkShadeAgainstBlock"]  # GKはブロックの反対側を守る

    # GK
    tg = tr.time_at_z(gz)
    S = (gx, 1.05)
    dt = 1 / 120
    guess = rng.random() < T["gkGuessChance"]
    gtarget = (aim[0] + rng.gauss(0, T["gkGuessNoise"]), aim[1] + rng.gauss(0, T["gkGuessNoise"]))
    t = -T["gkGuessLead"] if guess else 0.0
    pg = tr.pos(tg)
    while t < tg:
        if t >= T["gkReaction"]:
            target = (pg[0], min(max(pg[1], 0.1), T["gkMaxReach"]))
            spd_k = T["gkSpeed"] * (T["gkRedirectFactor"] if guess else 1.0)
            S = move_towards(S, target, spd_k * dt)
        elif guess:
            S = move_towards(S, (gtarget[0], min(max(gtarget[1], 0.1), T["gkMaxReach"])), T["gkSpeed"] * dt)
        t += dt
    if keeper_check(gx, S, pg):
        return "save"
    return at_goal_line(tr.pos(tr.time_at_z(0.0)))


def report(scene, skill, n, shot="straight"):
    counts = {}
    for _ in range(n):
        r = simulate(scene, skill, shot)
        counts[r] = counts.get(r, 0) + 1
    goal = counts.get("goal", 0) / n * 100
    detail = "  ".join(f"{k}:{v / n * 100:.0f}%" for k, v in sorted(counts.items()))
    print(f"{scene:3s} {shot:8s} skill={skill:.2f}  ゴール率 {goal:5.1f}%   ({detail})")
    return goal


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("-n", type=int, default=5000)
    a = ap.parse_args()
    random.seed(1)
    for scene in ("7m", "9m"):
        for skill in (0.15, 0.35, 0.6):
            report(scene, skill, a.n)
    report("7m", 0.35, a.n, "loop")
    report("7m", 0.35, a.n, "bounce")
    report("9m", 0.35, a.n, "bounce")
