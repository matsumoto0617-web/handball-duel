using System.Collections.Generic;
using UnityEngine;

namespace Handball
{
    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Object.FindAnyObjectByType<DuelManager>() != null) return;
            new GameObject("Game").AddComponent<DuelManager>();
        }
    }

    /// <summary>
    /// 1対1の対決（7mスロー／9mジャンプシュート）の進行役。
    /// 流れ：準備 → 狙う（シューター）または待つ（キーパー）→ 助走・振りかぶり → ボールの飛行 → 結果 → 次の1本。
    /// </summary>
    public class DuelManager : MonoBehaviour
    {
        enum State { Menu, Setup, Aim, AIWait, Windup, Flight, After, End }

        static readonly Color Blue = Mats.Hex("#1f4fb4"), Red = Mats.Hex("#c8282d"),
            Orange = Mats.Hex("#f28c28"), Lime = Mats.Hex("#9be23a");

        Tuning t;
        Camera cam;
        Hud hud;
        Sfx sfx;
        Transform world, ball;
        Player shooter, keeper, blocker;
        readonly List<Player> extras = new List<Player>();
        KeeperModel km;
        BlockWall block;

        State state;
        float stateT;
        int scene, role;           // scene 0=7m 1=9m / role 0=シューター 1=キーパー
        int attempt, success;
        int blockSide;

        // シュート
        Vector3 aim = new Vector3(0.8f, 1.0f, 0f);
        ShotType shotType = ShotType.Straight;
        float windupDur, perfectT, jumpStartT, shooterZ0;
        bool released;
        float timingMiss;
        Trajectory traj;
        float flightT;
        Vector3 relStart;
        Outcome outcome;
        bool gkChecked, blockChecked, gkReacted, gkGuessed;
        Vector2 guessTarget;
        float sevenTimer;

        // キーパーモード（CPUが打つ）
        Vector3 aiTarget;
        ShotType aiType;
        float aiWait;
        bool userDove, wasRead;

        // 結果のあとのボール
        Vector3 bVel;
        bool ballFree, netSounded;
        Player ballHolder;

        // 入力
        bool dragging;
        Vector2 dragLast;

        // カメラ
        Vector3 camPos, camLook;

        // 監督モードのバトル
        bool battleMode;
        BattleRequest battle;
        System.Action<bool> battleDone;
        float powerMul = 1, errMul = 1, reactMul = 1, gkSpeedMul = 1, guessMul = 1, blockMul = 1, userRadius;

        public Hud Hud => hud;
        public Sfx Sfx => sfx;
        MetaUI meta;

        void Awake()
        {
            t = Tuning.Current;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            // シーンに元からあるカメラ・音の受け手は使わない（二重になるため）
            foreach (var c in FindObjectsByType<Camera>()) c.gameObject.SetActive(false);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Mats.Hex("#1b2230");
            camGo.AddComponent<AudioListener>();
            sfx = camGo.AddComponent<Sfx>();

            world = new GameObject("World").transform;
            Arena.Build(world);

            var mb = new MeshBuilder();
            mb.AddSphere(Vector3.zero, Vector3.one * t.ballRadius, Quaternion.identity, 16, 10);
            ball = Spawn.MeshObject("Ball", mb.ToMesh(), Mats.Get(Mats.Hex("#f4d34a"), 0.35f), world).transform;
            var seam = new MeshBuilder();
            seam.AddCylinder(new Vector3(0, 0, -0.004f), new Vector3(0, 0, 0.004f), t.ballRadius * 1.01f, t.ballRadius * 1.01f, 16);
            seam.AddCylinder(new Vector3(-0.004f, 0, 0), new Vector3(0.004f, 0, 0), t.ballRadius * 1.01f, t.ballRadius * 1.01f, 16);
            Spawn.MeshObject("Seam", seam.ToMesh(), Mats.Get(Mats.Hex("#c8282d"), 0.3f), ball, false);

            km = new KeeperModel(t);
            hud = gameObject.AddComponent<Hud>();
            hud.Build();
            hud.OnStart = StartRound;
            hud.OnShotType = st => shotType = st;
            hud.OnRetry = () => StartRound(scene, role);
            hud.OnMenu = () => { if (!battleMode) EnterMenu(); };
            hud.OnBack = () => EnterMenu();
            meta = gameObject.AddComponent<MetaUI>();
            meta.Build(this);
            EnterMenu();
        }

        // ================= 進行 =================

        /// <summary>ホーム画面（カメラは会場をゆっくり回る）。</summary>
        public void EnterMenu()
        {
            EnterIdle();
            meta.ShowHome();
        }

        /// <summary>1対1練習の選択画面。</summary>
        public void ShowPracticeMenu()
        {
            EnterIdle();
            hud.ShowMenu(true);
        }

        /// <summary>何も操作していない状態（背景として会場を映す）。</summary>
        public void EnterIdle()
        {
            SetSlow(false);
            battleMode = false;
            ResetMods();
            state = State.Menu;
            stateT = 0;
            hud.HideAll();
            hud.ShowTypeBar(false);
            hud.ShowReticle(false, Vector2.zero);
            hud.ShowRing(false, Vector2.zero, 1, false);
            hud.ShowTap(false, Vector2.zero);
            if (shooter == null) { scene = 0; role = 0; BuildPlayers(); }
            PlaceSeven();
            keeper.Place(new Vector3(0, 0, 1.2f), 0);
            keeper.Play(Player.GKIdle);
            ballHolder = shooter;
            ballFree = false;
        }

        void StartRound(int sc, int ro)
        {
            battleMode = false;
            ResetMods();
            scene = sc;
            role = ro;
            attempt = 0;
            success = 0;
            hud.ShowMenu(false);
            hud.HideEnd();
            BuildPlayers();
            SetupAttempt();
        }

        void ResetMods()
        {
            powerMul = errMul = reactMul = gkSpeedMul = guessMul = blockMul = 1f;
            userRadius = 0f;
        }

        /// <summary>監督モードから呼ぶ。1本だけ勝負して、ゴールなら true を返す。</summary>
        public void StartBattle(BattleRequest req, System.Action<bool> done)
        {
            battle = req;
            battleDone = done;
            battleMode = true;
            scene = req.scene;
            role = req.userAttacks ? 0 : 1;
            attempt = 0;
            success = 0;
            var s = req.shooter; var k = req.keeper; var b = req.blocker;
            powerMul = 0.85f + s.power / 100f * 0.3f;
            errMul = 1.45f - s.control / 100f * 0.85f;
            reactMul = 1.3f - k.reaction / 100f * 0.6f;
            gkSpeedMul = 0.8f + k.saving / 100f * 0.4f;
            guessMul = 0.6f + k.reading / 100f * 0.8f;
            blockMul = b != null ? 0.8f + b.defense / 100f * 0.4f : 1f;
            userRadius = (k.saving - 60) / 100f * 0.1f;
            hud.HideAll();
            BuildPlayers();
            SetupAttempt();
        }

        void BuildPlayers()
        {
            foreach (var p in new[] { shooter, keeper, blocker }) if (p != null) Destroy(p.gameObject);
            foreach (var p in extras) if (p != null) Destroy(p.gameObject);
            extras.Clear();
            Color sc = role == 0 ? Blue : Red;
            Color dc = role == 0 ? Red : Blue;
            shooter = Player.Create("Shooter", sc, world);
            keeper = Player.Create("Keeper", role == 0 ? Orange : Lime, world);
            blocker = Player.Create("Blocker", dc, world);
            for (int i = 0; i < 2; i++) extras.Add(Player.Create("Defender" + i, dc, world));
            for (int i = 0; i < 2; i++) extras.Add(Player.Create("Mate" + i, sc, world));
        }

        void PlaceSeven()
        {
            shooter.Place(new Vector3(0.25f, 0, 7.3f), 180);
            shooter.Play(Player.Idle);
            blocker.gameObject.SetActive(false);
            Vector3[] spots = { new Vector3(-5.6f, 0, 9.8f), new Vector3(5.9f, 0, 9.6f), new Vector3(-3.6f, 0, 10.6f), new Vector3(3.9f, 0, 10.4f) };
            for (int i = 0; i < extras.Count; i++)
            {
                extras[i].Place(spots[i], 180);
                extras[i].Play(Player.Idle);
            }
        }

        void SetupAttempt()
        {
            state = State.Setup;
            stateT = 0;
            released = false;
            traj = null;
            outcome = Outcome.None;
            gkChecked = blockChecked = gkReacted = gkGuessed = false;
            userDove = wasRead = false;
            ballFree = false;
            netSounded = false;
            dragging = false;
            hud.ShowTap(false, Vector2.zero);
            hud.ShowRing(false, Vector2.zero, 1, false);
            hud.ShowReticle(false, Vector2.zero);
            hud.SetCountdown("");
            block.active = false;

            Vector3 rel;
            float gz;
            if (scene == 0)
            {
                PlaceSeven();
                gz = role == 0 ? Random.Range(0.9f, 2.3f) : 1.1f;
                rel = ReleasePointAt(shooter.transform.position);
                aim = new Vector3(0.8f, 1.0f, 0f);
            }
            else
            {
                float sx = Random.Range(-3f, 3f);
                shooter.Place(new Vector3(sx, 0, 12.2f), 180);
                shooter.Play(Player.Idle);
                gz = 0.6f;
                blockSide = Random.value < 0.5f ? -1 : 1;
                rel = new Vector3(sx - 0.3f, t.jumpReleaseHeight, 8.4f);
                block = new BlockWall
                {
                    active = true,
                    z = t.blockZ,
                    x = rel.x + (blockSide * 0.75f - rel.x) * (rel.z - t.blockZ) / rel.z,
                    halfWidth = t.blockHalfWidth * blockMul,
                    top = t.blockTop,
                    bottom = t.blockBottom,
                };
                blocker.gameObject.SetActive(true);
                blocker.Place(new Vector3(block.x, 0, t.blockZ), 0);
                blocker.Play(Player.Idle);
                Vector3[] spots =
                {
                    new Vector3(block.x - 2.3f, 0, 6.5f), new Vector3(block.x + 2.3f, 0, 6.5f),
                    new Vector3(-7.6f, 0, 1.6f), new Vector3(7.6f, 0, 1.6f)
                };
                for (int i = 0; i < extras.Count; i++)
                {
                    bool def = i < 2;
                    extras[i].Place(spots[i], def ? 0 : 180);
                    extras[i].Play(Player.Idle);
                }
                aim = new Vector3(-blockSide * 0.8f, 1.0f, 0f);
            }

            float gx = rel.x * gz / rel.z;
            if (scene == 1) gx += -blockSide * t.gkShadeAgainstBlock;
            keeper.Place(new Vector3(gx, 0, gz), 0);
            keeper.Play(Player.GKIdle);
            km.Reset(gx, gz);
            if (role == 1) km.radiusBonus = t.keeperUserRadiusBonus + userRadius;
            ballHolder = shooter;

            if (role == 0)
            {
                camPos = scene == 0 ? new Vector3(shooter.transform.position.x * 0.9f - 0.75f, 1.9f, 9.9f)
                                    : new Vector3(shooter.transform.position.x * 0.8f - 0.6f, 2.3f, 15.4f);
                camLook = scene == 0 ? new Vector3(0, 1.0f, 0) : new Vector3(0, 1.1f, 2f);
            }
            else
            {
                camPos = new Vector3(gx * 0.5f, 1.55f, -2.0f);
                camLook = new Vector3(shooter.transform.position.x * 0.6f, 1.35f, shooter.transform.position.z);
                PrepareAI();
            }
            UpdateTop();
        }

        void PrepareAI()
        {
            float r = Random.value;
            aiType = ShotType.Straight;
            if ((scene == 0 && km.z > 1.7f && r < 0.3f) || r < t.aiShooterLoopChance) aiType = ShotType.Loop;
            else if (Random.value < t.aiShooterBounceChance) aiType = ShotType.Bounce;
            float side = scene == 1 ? (Random.value < 0.75f ? -blockSide : blockSide) : (Random.value < 0.5f ? -1 : 1);
            float y = aiType == ShotType.Loop ? 1.75f : PickHeight();
            aiTarget = new Vector3(side * Random.Range(0.6f, 1.2f), y, 0);
            aiWait = Random.Range(0.8f, 1.8f);
        }

        static float PickHeight()
        {
            float r = Random.value;
            return r < 0.4f ? 0.35f : r < 0.65f ? 1.0f : 1.6f;
        }

        Vector3 ReleasePointAt(Vector3 shooterPos)
        {
            // シューターは -z 向きなので、右手は世界座標で -x 側
            return scene == 0
                ? new Vector3(shooterPos.x - 0.3f, t.sevenReleaseHeight, 6.65f)
                : new Vector3(shooterPos.x - 0.3f, t.jumpReleaseHeight, shooterPos.z - 0.4f);
        }

        void UpdateTop()
        {
            if (battleMode)
            {
                string sn = scene == 0 ? "7mスロー" : "9mジャンプシュート";
                hud.SetTop($"勝負どころ：{sn}", $"{battle.shooter.name}（{Roster.PosShort[(int)battle.shooter.pos]}）vs {battle.keeper.name}（GK）");
                return;
            }
            string sceneName = scene == 0 ? "7mスロー" : "9mジャンプシュート";
            string roleName = role == 0 ? "シューター" : "キーパー";
            string unit = role == 0 ? "ゴール" : "ストップ";
            int n = Mathf.Min(attempt + 1, t.attemptsPerRound);
            hud.SetTop($"{sceneName}・{roleName}", $"{n}本目 / {t.attemptsPerRound}　{unit} {success}");
        }

        // ================= 毎フレーム =================

        void Update()
        {
            float dt = Time.deltaTime;
            stateT += dt;
            switch (state)
            {
                case State.Menu: UpdateMenu(); break;
                case State.Setup: UpdateSetup(); break;
                case State.Aim: UpdateAim(dt); break;
                case State.AIWait: UpdateAIWait(); break;
                case State.Windup: UpdateWindup(dt); break;
                case State.Flight: UpdateFlight(dt); break;
                case State.After: UpdateAfter(dt); break;
            }
            if (role == 1 && (state == State.AIWait || state == State.Windup || state == State.Flight)) KeeperInput();
            UpdateBallVisual();
            UpdateCamera(dt);
        }

        void UpdateMenu()
        {
            float a = stateT * 0.12f;
            camPos = new Vector3(Mathf.Sin(a) * 12f, 4.5f, 9f + Mathf.Cos(a) * 9f);
            camLook = new Vector3(0, 1.0f, 3f);
        }

        void UpdateSetup()
        {
            if (stateT > 0.45f && stateT - Time.deltaTime <= 0.45f) sfx.Whistle();
            if (stateT < 0.75f) return;
            if (role == 0)
            {
                state = State.Aim;
                stateT = 0;
                sevenTimer = t.sevenTimeLimit;
                hud.ShowTypeBar(true);
                hud.SelectType(shotType);
                hud.SetHint(scene == 0
                    ? $"ドラッグで狙いを決めて、指を離すと投げる（笛から{t.sevenTimeLimit:0}秒以内）"
                    : "ブロックの位置を見て狙いを決め、指を離すと助走に入る");
            }
            else
            {
                state = State.AIWait;
                stateT = 0;
                hud.SetHint("シューターの向きを読み、スローになったらボールが来る場所をタップ");
            }
        }

        void UpdateAim(float dt)
        {
            if (scene == 0)
            {
                sevenTimer -= dt;
                hud.SetCountdown($"あと {Mathf.Max(0, sevenTimer):0.0} 秒");
                if (sevenTimer <= 0)
                {
                    hud.SetCountdown("");
                    hud.ShowTypeBar(false);
                    hud.ShowReticle(false, Vector2.zero);
                    outcome = Outcome.None;
                    hud.Message("時間切れ（相手ボール）", Hud.Bad);
                    sfx.Whistle();
                    sfx.Groan();
                    state = State.After;
                    stateT = 0;
                    return;
                }
            }

            // キーボード（PCでの確認用）
            Vector3 kb = new Vector3((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0),
                                     (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0), 0);
            if (kb != Vector3.zero) MoveAim(cam.transform.right * kb.x * 1.6f * dt + Vector3.up * kb.y * 1.6f * dt);

            if (Input.GetMouseButtonDown(0) && !hud.OverUI(Input.mousePosition))
            {
                dragging = true;
                dragLast = Input.mousePosition;
            }
            if (dragging && Input.GetMouseButton(0))
            {
                Vector2 p = Input.mousePosition;
                Vector2 d = p - dragLast;
                dragLast = p;
                float k = 3.2f / Mathf.Max(Screen.height, 1);
                MoveAim(cam.transform.right * d.x * k + Vector3.up * d.y * k);
            }
            hud.ShowReticle(true, cam.WorldToScreenPoint(aim));
            bool go = (dragging && Input.GetMouseButtonUp(0)) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            if (go)
            {
                dragging = false;
                StartWindup();
            }
        }

        void MoveAim(Vector3 d)
        {
            aim += new Vector3(d.x, d.y, 0);
            aim.x = Mathf.Clamp(aim.x, -2.1f, 2.1f);
            aim.y = Mathf.Clamp(aim.y, 0.05f, 2.7f);
            aim.z = 0;
        }

        void UpdateAIWait()
        {
            if (stateT >= aiWait) StartWindup();
        }

        void StartWindup()
        {
            state = State.Windup;
            stateT = 0;
            hud.ShowTypeBar(false);
            hud.SetCountdown("");
            float relAnim = t.throwClipRelease * t.throwClipLength;
            if (scene == 0)
            {
                windupDur = 1.0f;
                perfectT = 0.62f;
                shooter.Play(Player.Throw, 0.1f, relAnim / perfectT);
            }
            else
            {
                windupDur = 1.35f;
                perfectT = 1.0f;
                jumpStartT = 0.55f;
                shooterZ0 = shooter.transform.position.z;
                shooter.Play(Player.Jog, 0.15f, 1.3f);
            }
            if (role == 0)
            {
                hud.SetHint("輪が重なった瞬間にタップ！");
                gkGuessed = Random.value < t.gkGuessChance * guessMul;
                guessTarget = new Vector2(aim.x + ShotModel.Gauss() * t.gkGuessNoise, aim.y + ShotModel.Gauss() * t.gkGuessNoise);
            }
            else
            {
                // 体の向きでコースを匂わせる（たまにフェイク）
                float side = Mathf.Sign(aiTarget.x) * (Random.value < t.aiHonestCue ? 1 : -1);
                shooter.transform.rotation = Quaternion.Euler(0, 180 - side * 7f, 0);
            }
        }

        void UpdateWindup(float dt)
        {
            if (scene == 1)
            {
                var p = shooter.transform.position;
                if (stateT < jumpStartT)
                {
                    p.z = Mathf.Lerp(shooterZ0, 9.6f, stateT / jumpStartT);
                }
                else
                {
                    if (stateT - dt < jumpStartT)
                    {
                        shooter.Jump(0.5f, 0.85f);
                        shooter.Play(Player.Throw, 0.08f, t.throwClipRelease * t.throwClipLength / (perfectT - jumpStartT));
                        blocker.Play(Player.JumpBlock, 0.08f, 1.4f);
                        blocker.Jump(0.35f, 0.7f);
                    }
                    p.z = Mathf.Lerp(9.6f, 8.8f, (stateT - jumpStartT) / (windupDur - jumpStartT));
                }
                shooter.transform.position = new Vector3(p.x, shooter.transform.position.y, p.z);
            }

            if (role == 0)
            {
                // 読みで先に動くGK
                if (gkGuessed && !km.moving && stateT >= perfectT - t.gkGuessLead)
                {
                    km.MoveTo(guessTarget, t.gkSpeed * gkSpeedMul);
                    km.committed = true;
                    KeeperAnim(new Vector3(guessTarget.x, guessTarget.y, km.z));
                }
                km.Step(dt);

                float scale = Mathf.Max(0.3f, 1f + (perfectT - stateT) * 2.4f);
                bool hit = Mathf.Abs(stateT - perfectT) <= t.perfectWindow;
                hud.ShowRing(true, cam.WorldToScreenPoint(shooter.BallHoldPoint()), scale, hit);
                hud.ShowReticle(true, cam.WorldToScreenPoint(aim));
                bool tap = (Input.GetMouseButtonDown(0) && !hud.OverUI(Input.mousePosition)) || Input.GetKeyDown(KeyCode.Space);
                if (tap) { Release(stateT); return; }
                if (stateT >= windupDur) { Release(windupDur); return; }
            }
            else
            {
                km.Step(dt);
                if (stateT >= perfectT - 0.3f) SetSlow(true);
                if (stateT >= perfectT) Release(perfectT);
            }
        }

        void Release(float time)
        {
            released = true;
            Vector3 rel = ReleasePointAt(shooter.transform.position);
            Vector3 real;
            ShotType type;
            if (role == 0)
            {
                timingMiss = Mathf.Clamp01((Mathf.Abs(time - perfectT) - t.perfectWindow) / t.timingWindow);
                real = aim + (ShotModel.ApplyError(aim, rel, timingMiss, t) - aim) * errMul;
                type = shotType;
                hud.SetHint(timingMiss <= 0.01f ? "ナイスタイミング！" : timingMiss < 0.4f ? "少しずれた" : "タイミングが大きくずれた");
            }
            else
            {
                timingMiss = 0f;
                real = aiTarget + new Vector3(ShotModel.Gauss() * t.aiShooterError * errMul, ShotModel.Gauss() * t.aiShooterError * 0.8f * errMul, 0);
                type = aiType;
            }
            float speed = type == ShotType.Loop ? t.loopSpeed : type == ShotType.Bounce ? t.bounceSpeed : scene == 0 ? t.sevenSpeed : t.jumpSpeed;
            speed *= (1f - t.speedLossAtWorstTiming * timingMiss) * powerMul;
            traj = ShotModel.Build(rel, real, type, speed, t);
            flightT = 0;
            relStart = ball.position;
            ballHolder = null;
            hud.ShowRing(false, Vector2.zero, 1, false);
            hud.ShowReticle(false, Vector2.zero);
            state = State.Flight;
            stateT = 0;
        }

        void UpdateFlight(float dt)
        {
            flightT += dt;
            km.Step(dt);
            if (role == 0 && !gkReacted && flightT >= t.gkReaction * reactMul)
            {
                gkReacted = true;
                float tg = traj.TimeAtZ(km.z);
                Vector3 pg = traj.Pos(tg);
                km.MoveTo(new Vector2(pg.x, pg.y), t.gkSpeed * gkSpeedMul * (km.committed ? t.gkRedirectFactor : 1f));
                KeeperAnim(pg);
            }

            if (block.active && !blockChecked && flightT >= traj.TimeAtZ(block.z))
            {
                blockChecked = true;
                Vector3 pb = traj.Pos(traj.TimeAtZ(block.z));
                if (block.Hits(pb, t.ballRadius)) { Resolve(Outcome.Blocked, pb); return; }
            }
            float tGK = traj.TimeAtZ(km.z);
            if (!gkChecked && flightT >= tGK)
            {
                gkChecked = true;
                Vector3 pg = traj.Pos(tGK);
                var o = km.Check(pg, traj.Vel(tGK).magnitude);
                if (o != Outcome.None) { Resolve(o, pg); return; }
            }
            float tGoal = traj.TimeAtZ(0f);
            if (flightT >= tGoal)
            {
                Vector3 pz = traj.Pos(tGoal);
                Resolve(ShotModel.AtGoalLine(pz, t), pz);
            }
        }

        void SetSlow(bool on)
        {
            float target = on && role == 1 ? t.keeperSlowMo : 1f;
            if (!Mathf.Approximately(Time.timeScale, target))
            {
                Time.timeScale = target;
                Time.fixedDeltaTime = 0.02f * target;
            }
        }

        void Resolve(Outcome o, Vector3 p)
        {
            SetSlow(false);
            outcome = o;
            state = State.After;
            stateT = 0;
            ball.position = p;
            Vector3 v = traj.Vel(flightT);
            ballFree = true;
            switch (o)
            {
                case Outcome.Goal: bVel = v; break;
                case Outcome.Save:
                    bVel = new Vector3(v.x * 0.25f + Random.Range(-3f, 3f), Mathf.Abs(v.y) * 0.3f + Random.Range(1f, 4f), -v.z * 0.3f);
                    sfx.Save();
                    break;
                case Outcome.Catch:
                    ballFree = false;
                    ballHolder = keeper;
                    sfx.Save();
                    break;
                case Outcome.Post:
                    bVel = new Vector3(-v.x * 0.5f, v.y * 0.4f, -v.z * 0.35f);
                    sfx.Post();
                    break;
                case Outcome.Bar:
                    bVel = new Vector3(v.x * 0.6f, Mathf.Abs(v.y) * 0.6f + 1.5f, -v.z * 0.35f);
                    sfx.Post();
                    break;
                case Outcome.Blocked:
                    bVel = new Vector3(Random.Range(-2f, 2f), 2.5f, -v.z * 0.25f);
                    sfx.Thud();
                    break;
                default: bVel = v; break;
            }

            bool goal = o == Outcome.Goal;
            bool ok = role == 0 ? goal : !goal;
            if (ok) success++;
            if (role == 0)
            {
                string s = o switch
                {
                    Outcome.Goal => "ゴール！",
                    Outcome.Save => "セーブされた",
                    Outcome.Catch => "キャッチされた",
                    Outcome.Post => "ポスト！",
                    Outcome.Bar => "バー！",
                    Outcome.Blocked => "ブロックされた",
                    Outcome.Over => "ふかした…",
                    _ => "枠外",
                };
                hud.Message(s, goal ? Hud.Gold : Hud.Bad);
                if (goal) { shooter.Play(Player.Celebrate, 0.2f); sfx.Cheer(); } else sfx.Groan();
            }
            else
            {
                string s = o switch
                {
                    Outcome.Goal => wasRead ? "読まれた…" : "決められた",
                    Outcome.Save => "ナイスセーブ！",
                    Outcome.Catch => "がっちりキャッチ！",
                    Outcome.Post => "ポストに救われた",
                    Outcome.Bar => "バーに救われた",
                    Outcome.Blocked => "ナイスブロック！",
                    _ => "枠外（失点なし）",
                };
                hud.Message(s, ok ? Hud.Good : Hud.Bad);
                if (ok) sfx.Cheer(); else sfx.Groan();
            }
            UpdateTop();
        }

        void UpdateAfter(float dt)
        {
            if (ballFree && traj != null)
            {
                bVel += Vector3.down * t.gravity * dt;
                Vector3 p = ball.position + bVel * dt;
                if (p.y < t.ballRadius)
                {
                    p.y = t.ballRadius;
                    bVel.y = -bVel.y * 0.55f;
                    bVel.x *= 0.85f;
                    bVel.z *= 0.85f;
                }
                if (outcome == Outcome.Goal)
                {
                    if (!netSounded && p.z < -0.3f) { netSounded = true; sfx.Net(); }
                    if (p.z < -0.75f) { p.z = -0.75f; bVel.z = 0; bVel.x *= 0.3f; }
                    p.x = Mathf.Clamp(p.x, -t.goalHalfWidth + t.ballRadius, t.goalHalfWidth - t.ballRadius);
                    if (p.z < 0) p.y = Mathf.Min(p.y, t.goalHeight - t.ballRadius);
                }
                ball.position = p;
            }
            if (stateT > 2.1f && battleMode)
            {
                bool goal = outcome == Outcome.Goal;
                var cb = battleDone;
                EnterIdle();
                cb?.Invoke(goal);
                return;
            }
            if (stateT > 2.1f)
            {
                attempt++;
                if (attempt >= t.attemptsPerRound) EndRound();
                else SetupAttempt();
            }
        }

        void EndRound()
        {
            state = State.End;
            hud.SetHint("");
            int n = t.attemptsPerRound;
            string title;
            if (role == 0) title = success >= n ? "エース級！" : success >= n - 1 ? "レギュラー" : success >= n - 2 ? "ベンチ入り" : "練習あるのみ";
            else title = success >= n - 1 ? "守護神！" : success >= n - 2 ? "頼れるGK" : success >= 2 ? "まずまず" : "次こそ";
            string sceneName = scene == 0 ? "7mスロー" : "9mジャンプシュート";
            string body = role == 0
                ? $"{sceneName}　{n}本中 {success}本 ゴール\n大学トップレベルの7m成功率は7割台、9mは4割前後"
                : $"{sceneName}　{n}本中 {success}本 ストップ\nGKのセーブ率は3割を超えれば一流";
            string key = $"best_{scene}_{role}";
            if (success > PlayerPrefs.GetInt(key, -1)) { PlayerPrefs.SetInt(key, success); PlayerPrefs.Save(); body += "\n最高記録を更新！"; }
            hud.ShowEnd(title, body);
        }

        // ================= キーパー操作 =================

        void KeeperInput()
        {
            if (userDove) return;
            if (!Input.GetMouseButtonDown(0) || hud.OverUI(Input.mousePosition)) return;
            Vector2 sp = Input.mousePosition;
            Vector3 pt = ScreenToPlaneZ(sp, km.z);
            userDove = true;
            float rel = state == State.Flight ? flightT : state == State.Windup ? stateT - perfectT : -9f;
            if (!released && rel < -t.earlyDiveLimit && Random.value < t.aiAdaptChance)
            {
                // 早く動きすぎると、シューターに逆を突かれる
                float away = -Mathf.Sign(pt.x - km.x);
                aiTarget.x = away * Mathf.Abs(aiTarget.x);
                wasRead = true;
            }
            km.MoveTo(new Vector2(pt.x, pt.y), t.gkSpeed * t.keeperUserSpeedFactor * gkSpeedMul);
            KeeperAnim(pt);
            hud.ShowTap(true, sp);
        }

        void KeeperAnim(Vector3 p)
        {
            float dx = p.x - keeper.transform.position.x;
            float y = p.y;
            string st;
            if (y > 1.45f) st = Mathf.Abs(dx) > 0.55f ? (dx > 0 ? Player.DiveR : Player.DiveL) : Player.CatchHigh;
            else if (y > 0.6f) st = Mathf.Abs(dx) > 0.5f ? (dx > 0 ? Player.DiveR : Player.DiveL) : Player.CatchMid;
            else st = Mathf.Abs(dx) > 0.4f ? (dx > 0 ? Player.BlockR : Player.BlockL) : Player.CatchLow;
            keeper.Play(st, 0.1f, 1.6f);
            keeper.SlideTo(keeper.transform.position.x + Mathf.Clamp(dx * 0.45f, -0.6f, 0.6f), 3f);
        }

        Vector3 ScreenToPlaneZ(Vector2 sp, float z)
        {
            Ray r = cam.ScreenPointToRay(sp);
            if (Mathf.Abs(r.direction.z) < 1e-4f) return new Vector3(0, 1, z);
            float k = (z - r.origin.z) / r.direction.z;
            Vector3 p = r.origin + r.direction * k;
            return new Vector3(Mathf.Clamp(p.x, -2.2f, 2.2f), Mathf.Clamp(p.y, 0.05f, 2.6f), z);
        }

        // ================= 表示 =================

        void UpdateBallVisual()
        {
            if (ballHolder != null)
            {
                ball.position = ballHolder.BallHoldPoint();
                return;
            }
            if (state == State.Flight && traj != null)
            {
                Vector3 p = traj.Pos(flightT);
                ball.position = Vector3.Lerp(relStart, p, Mathf.Clamp01(flightT / 0.06f));
                ball.Rotate(Vector3.right, 1400f * Time.deltaTime, Space.Self);
            }
        }

        void UpdateCamera(float dt)
        {
            float k = state == State.Menu ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.8f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, camPos, k);
            Quaternion want = Quaternion.LookRotation(camLook - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, want, k);
        }
    }
}
