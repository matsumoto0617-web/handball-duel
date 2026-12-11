using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Handball
{
    /// <summary>監督モード：試合前の作戦、試合中の実況と采配、勝負どころのバトル、結果。</summary>
    public class MatchUI : MonoBehaviour
    {
        DuelManager dm;
        MetaUI meta;
        RectTransform root;
        GameObject pre, live, intro, tactics, result;

        // 試合前
        Text preVs;
        Button[] defBtns, atkBtns;
        string oppName;
        Card[] oppTeam;

        // 試合中
        MatchSim sim;
        Text board, clockText, feed, menText;
        Button toBtn, speedBtn;
        readonly List<string> lines = new List<string>();
        float tick;
        int speed = 1;
        bool paused, waitingBattle;

        // バトル前
        Text introTitle, introReason, introLeft, introRight;
        RectTransform introBars;
        BattleRequest pending;

        // タイムアウト
        Button[] tDef, tAtk;
        RectTransform subList;

        // 結果
        Text resTitle, resBody;

        static readonly string[] DefNames = { "6-0", "5-1", "3-2-1" };
        static readonly string[] AtkNames = { "速攻", "バランス", "セット" };
        static readonly string[] DefHelp = { "6人がライン際で壁を作る。ロングに強いがサイドが空きやすい", "1人が前に出てセンターを止める。ポストが空きやすい", "高い位置で奪いに行く。奪えれば速攻、ただし反則とポストが増える" };
        static readonly string[] AtkHelp = { "早く攻める。得点のチャンスは増えるがミスも増える", "状況に合わせて攻める", "じっくり崩す。ミスは減るが攻撃回数が減る" };

        public void Build(DuelManager owner, RectTransform canvasRoot, MetaUI m)
        {
            dm = owner; root = canvasRoot; meta = m;
            BuildPre();
            BuildLive();
            BuildIntro();
            BuildTactics();
            BuildResult();
        }

        public void HideAll()
        {
            pre.SetActive(false); live.SetActive(false); intro.SetActive(false); tactics.SetActive(false); result.SetActive(false);
        }

        RectTransform Panel(string name, Vector2 size, out GameObject go, float dim = 0.55f)
        {
            var bg = Ui.Fill(root, name, new Color(0.02f, 0.05f, 0.1f, dim));
            go = bg.gameObject;
            var card = Ui.Box(bg, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, Ui.Card);
            card.gameObject.AddComponent<FitInParent>();
            return card;
        }

        // ================= 試合前 =================

        void BuildPre()
        {
            var c = Panel("Pre", new Vector2(1300, 820), out pre);
            Ui.Label(c, "試合前の作戦", 52, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(900, 70));
            Ui.Btn(c, "戻る", new Vector2(0, 1), new Vector2(95, -60), new Vector2(150, 60), 28, () => meta.ShowHome());
            preVs = Ui.Label(c, "", 34, TextAnchor.MiddleCenter, Ui.Gold, new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(1200, 50));
            Ui.Label(c, "守備システム", 28, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0.5f, 1), new Vector2(-330, -200), new Vector2(560, 40));
            defBtns = new Button[3];
            for (int i = 0; i < 3; i++) { int k = i; defBtns[i] = Ui.Btn(c, DefNames[i], new Vector2(0.5f, 1), new Vector2(-380 + i * 380, -260), new Vector2(340, 76), 34, () => { Roster.Save.defense = k; Roster.Persist(); RefreshPre(); }); }
            Ui.Label(c, "攻め方", 28, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0.5f, 1), new Vector2(-330, -420), new Vector2(560, 40));
            atkBtns = new Button[3];
            for (int i = 0; i < 3; i++) { int k = i; atkBtns[i] = Ui.Btn(c, AtkNames[i], new Vector2(0.5f, 1), new Vector2(-380 + i * 380, -480), new Vector2(340, 76), 34, () => { Roster.Save.attack = k; Roster.Persist(); RefreshPre(); }); }
            preHelp = Ui.Label(c, "", 24, TextAnchor.UpperCenter, Ui.Sub, new Vector2(0.5f, 1), new Vector2(0, -585), new Vector2(1180, 90));
            Ui.Btn(c, "試合開始", new Vector2(0.5f, 0), new Vector2(0, 75), new Vector2(460, 100), 42, StartMatch, Ui.Red);
        }

        Text preHelp;

        public void ShowPre()
        {
            HideAll();
            var my = Roster.Lineup();
            int ov = Roster.TeamOverall(my);
            (oppName, oppTeam) = Roster.MakeOpponent(ov + Random.Range(-3, 5));
            preVs.text = $"マイチーム（総合 {ov}）　vs　{oppName}（総合 {Roster.TeamOverall(oppTeam)}）";
            RefreshPre();
            pre.SetActive(true);
        }

        void RefreshPre()
        {
            var s = Roster.Save;
            for (int i = 0; i < 3; i++) { Ui.Mark(defBtns[i], i == s.defense); Ui.Mark(atkBtns[i], i == s.attack); }
            preHelp.text = $"守備 {DefNames[s.defense]}：{DefHelp[s.defense]}\n攻め {AtkNames[s.attack]}：{AtkHelp[s.attack]}";
        }

        void StartMatch()
        {
            var s = Roster.Save;
            var user = new TeamState { name = "マイチーム", lineup = Roster.Lineup(), isUser = true, def = (DefenseSystem)s.defense, atk = (AttackStyle)s.attack };
            user.bench = Roster.OwnedCards().Where(c => !s.lineup.Contains(c.id)).ToList();
            var cpu = new TeamState { name = oppName, lineup = oppTeam, def = (DefenseSystem)Random.Range(0, 3), atk = (AttackStyle)Random.Range(0, 3) };
            sim = new MatchSim(user, cpu);
            lines.Clear();
            AddLine($"<color=#{Ui.Hex(Ui.Gold)}>試合開始　{oppName} は {DefNames[(int)cpu.def]} 守備・{AtkNames[(int)cpu.atk]}</color>");
            tick = 0; paused = false; waitingBattle = false; speed = 1;
            HideAll();
            live.SetActive(true);
            dm.EnterIdle();
            Refresh();
        }

        // ================= 試合中 =================

        void BuildLive()
        {
            live = Ui.Rect(root, "Live", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var lr = (RectTransform)live.transform;
            var top = Ui.Box(lr, "Board", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(0, 100), new Color(0.02f, 0.04f, 0.08f, 0.85f));
            board = Ui.Stretch(Ui.Label(top, "", 44, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.zero, Vector2.zero), 20, 10, 20, 10);
            clockText = Ui.Label(top, "", 30, TextAnchor.MiddleLeft, Ui.Gold, new Vector2(0, 0.5f), new Vector2(170, 0), new Vector2(300, 50));
            menText = Ui.Label(top, "", 24, TextAnchor.MiddleRight, Ui.Sub, new Vector2(1, 0.5f), new Vector2(-170, 0), new Vector2(300, 50));
            var fb = Ui.Box(lr, "Feed", new Vector2(0, 0), new Vector2(0.72f, 0), new Vector2(0, 0), new Vector2(0, 0), new Color(0.02f, 0.04f, 0.08f, 0.78f));
            fb.offsetMin = new Vector2(20, 20); fb.offsetMax = new Vector2(-10, 330);
            feed = Ui.Stretch(Ui.Label(fb, "", 26, TextAnchor.LowerLeft, Color.white, Vector2.zero, Vector2.zero, Vector2.zero), 22, 14, 22, 14);
            toBtn = Ui.Btn(lr, "タイムアウト", new Vector2(1, 0), new Vector2(-200, 260), new Vector2(340, 84), 30, OpenTimeout, Ui.Red);
            speedBtn = Ui.Btn(lr, "速さ ×1", new Vector2(1, 0), new Vector2(-200, 160), new Vector2(340, 76), 28, () => { speed = speed == 1 ? 3 : 1; Refresh(); });
            Ui.Btn(lr, "途中でやめる", new Vector2(1, 0), new Vector2(-200, 70), new Vector2(340, 70), 24, () => { HideAll(); meta.ShowHome(); });
        }

        void Refresh()
        {
            if (sim == null) return;
            board.text = $"<color=#5aa9ff>■</color> マイチーム　<color=#{Ui.Hex(Ui.Gold)}>{sim.user.score} - {sim.cpu.score}</color>　{sim.cpu.name} <color=#ff6b6b>■</color>";
            clockText.text = sim.ClockText;
            menText.text = $"人数 {sim.Players(sim.user)} vs {sim.Players(sim.cpu)}";
            Ui.SetLabel(toBtn, $"タイムアウト（残り{sim.user.timeouts}）");
            toBtn.interactable = sim.user.timeouts > 0;
            Ui.SetLabel(speedBtn, $"速さ ×{speed}");
        }

        void AddLine(string s)
        {
            lines.Add(s);
            while (lines.Count > 7) lines.RemoveAt(0);
            feed.text = string.Join("\n", lines);
        }

        void Update()
        {
            if (sim == null || !live.activeSelf || paused || waitingBattle) return;
            tick += Time.unscaledDeltaTime * speed;
            if (tick < 1.15f) return;
            tick = 0;
            var ev = sim.Next();
            if (ev == null) { Finish(); return; }
            string mark = ev.side == 1 ? "<color=#5aa9ff>■</color> " : ev.side == 2 ? "<color=#ff6b6b>■</color> " : "";
            AddLine(mark + (ev.important ? $"<color=#{Ui.Hex(Ui.Gold)}>{ev.text}</color>" : ev.text));
            if (ev.goal) dm.Sfx.Net();
            Refresh();
            if (ev.battle != null) { ShowIntro(ev.battle); return; }
            if (sim.finished) Finish();
            else if (ev.important) tick = -0.6f;   // 大事な場面は少し長く見せる
        }

        // ================= バトル前（能力差） =================

        void BuildIntro()
        {
            var c = Panel("Intro", new Vector2(1400, 800), out intro, 0.65f);
            introTitle = Ui.Label(c, "", 60, TextAnchor.MiddleCenter, Ui.Gold, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1300, 80));
            introReason = Ui.Label(c, "", 28, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 1), new Vector2(0, -125), new Vector2(1300, 44));
            introLeft = Ui.Label(c, "", 34, TextAnchor.MiddleCenter, Color.white, new Vector2(0.25f, 1), new Vector2(0, -195), new Vector2(640, 90));
            introRight = Ui.Label(c, "", 34, TextAnchor.MiddleCenter, Color.white, new Vector2(0.75f, 1), new Vector2(0, -195), new Vector2(640, 90));
            Ui.Label(c, "VS", 54, TextAnchor.MiddleCenter, Ui.Red, new Vector2(0.5f, 1), new Vector2(0, -195), new Vector2(120, 80));
            introBars = Ui.Rect(c, "Bars", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1300, 300));
            Ui.Btn(c, "勝負！", new Vector2(0.5f, 0), new Vector2(0, 75), new Vector2(460, 104), 48, GoBattle, Ui.Red);
        }

        void ShowIntro(BattleRequest b)
        {
            pending = b;
            string scene = b.scene == 0 ? "7mスロー" : "9mジャンプシュート";
            introTitle.text = $"勝負どころ！　{scene}";
            introReason.text = $"{sim.ClockText}　{sim.user.score} - {sim.cpu.score}　{b.reason}　→　{(b.userAttacks ? "あなたが打つ" : "あなたが止める")}";
            var s = b.shooter; var k = b.keeper;
            introLeft.text = $"<size=26><color=#{Ui.Hex(Roster.RarityColor[(int)s.rarity])}>{Ui.Stars(s.rarity)}</color> {Roster.PosShort[(int)s.pos]}</size>\n#{s.number} {s.name}";
            introRight.text = $"<size=26><color=#{Ui.Hex(Roster.RarityColor[(int)k.rarity])}>{Ui.Stars(k.rarity)}</color> GK</size>\n#{k.number} {k.name}";
            Ui.Clear(introBars);
            Color lc = b.userAttacks ? Ui.Blue : Ui.Red, rc = b.userAttacks ? Ui.Red : Ui.Blue;
            (string, int)[] left = { ("シュート力", s.shoot), ("球速", s.power), ("コントロール", s.control) };
            (string, int)[] right = { ("反応", k.reaction), ("読み", k.reading), ("セービング", k.saving) };
            for (int i = 0; i < 3; i++)
            {
                Ui.StatBar(introBars, new Vector2(0.25f, 1), new Vector2(0, -40 - i * 62), 600, left[i].Item1, left[i].Item2, lc, false);
                Ui.StatBar(introBars, new Vector2(0.75f, 1), new Vector2(0, -40 - i * 62), 600, right[i].Item1, right[i].Item2, rc, true);
            }
            if (b.scene == 1 && b.blocker != null)
                Ui.Label(introBars, $"ブロック：{b.blocker.name}（守備 {b.blocker.defense}）", 26, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1200, 40));
            intro.SetActive(true);
            waitingBattle = true;
        }

        void GoBattle()
        {
            intro.SetActive(false);
            live.SetActive(false);
            var b = pending;
            dm.StartBattle(b, goal =>
            {
                AddLine($"<color=#{Ui.Hex(Ui.Gold)}>{sim.ApplyBattle(b, goal)}</color>");
                live.SetActive(true);
                waitingBattle = false;
                tick = -0.5f;
                Refresh();
            });
        }

        // ================= タイムアウト（作戦変更・交代） =================

        void BuildTactics()
        {
            var c = Panel("Timeout", new Vector2(1400, 840), out tactics, 0.65f);
            Ui.Label(c, "タイムアウト", 50, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(900, 70));
            Ui.Label(c, "守備", 26, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0, 1), new Vector2(120, -120), new Vector2(200, 40));
            tDef = new Button[3];
            for (int i = 0; i < 3; i++) { int k = i; tDef[i] = Ui.Btn(c, DefNames[i], new Vector2(0, 1), new Vector2(330 + i * 230, -120), new Vector2(210, 64), 28, () => { sim.user.def = (DefenseSystem)k; RefreshTactics(); }); }
            Ui.Label(c, "攻め", 26, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0, 1), new Vector2(120, -200), new Vector2(200, 40));
            tAtk = new Button[3];
            for (int i = 0; i < 3; i++) { int k = i; tAtk[i] = Ui.Btn(c, AtkNames[i], new Vector2(0, 1), new Vector2(330 + i * 230, -200), new Vector2(210, 64), 28, () => { sim.user.atk = (AttackStyle)k; RefreshTactics(); }); }
            Ui.Label(c, "選手交代（行をタップすると、そのポジションの控えと入れ替わる）", 24, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0, 1), new Vector2(460, -265), new Vector2(880, 40));
            subList = Ui.Scroll(c, Vector2.zero, Vector2.one, new Vector2(20, 130), new Vector2(-20, -290));
            Ui.Btn(c, "試合に戻る", new Vector2(0.5f, 0), new Vector2(0, 65), new Vector2(420, 90), 38, () => { tactics.SetActive(false); paused = false; Refresh(); }, Ui.Red);
        }

        void OpenTimeout()
        {
            if (sim == null || sim.user.timeouts <= 0) return;
            sim.Timeout(sim.user);
            AddLine($"<color=#{Ui.Hex(Ui.Gold)}>{sim.ClockText}　マイチームがタイムアウト</color>");
            paused = true;
            tactics.SetActive(true);
            RefreshTactics();
        }

        void RefreshTactics()
        {
            for (int i = 0; i < 3; i++) { Ui.Mark(tDef[i], i == (int)sim.user.def); Ui.Mark(tAtk[i], i == (int)sim.user.atk); }
            Ui.Clear(subList);
            for (int p = 0; p < 7; p++)
            {
                int pp = p;
                var cur = sim.user.lineup[p];
                var benchSame = sim.user.bench.Where(c => (int)c.pos == p).OrderByDescending(c => c.Overall).ToList();
                string next = benchSame.Count > 0 ? $"→ 控え：{benchSame[0].name}（総合 {benchSame[0].Overall}）" : "（控えなし）";
                Ui.Row(subList, $"{Roster.PosName[p]}　#{cur.number} {cur.name}（総合 {cur.Overall}）　<color=#{Ui.Hex(Ui.Sub)}>{next}</color>", 64, () =>
                {
                    if (benchSame.Count == 0) return;
                    sim.user.bench.Remove(benchSame[0]);
                    sim.user.bench.Add(cur);
                    sim.user.lineup[pp] = benchSame[0];
                    AddLine($"{sim.ClockText}　交代：{cur.name} → {benchSame[0].name}");
                    RefreshTactics();
                });
            }
        }

        // ================= 結果 =================

        void BuildResult()
        {
            var c = Panel("Result", new Vector2(1000, 620), out result, 0.65f);
            resTitle = Ui.Label(c, "", 76, TextAnchor.MiddleCenter, Ui.Gold, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(900, 110));
            resBody = Ui.Label(c, "", 32, TextAnchor.UpperCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -250), new Vector2(900, 220));
            Ui.Btn(c, "ホームへ", new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(420, 96), 38, () => meta.ShowHome(), Ui.Red);
        }

        void Finish()
        {
            if (result.activeSelf) return;
            int u = sim.user.score, c = sim.cpu.score;
            var s = Roster.Save;
            int pts;
            if (u > c) { s.wins++; pts = 300; resTitle.text = "勝利！"; }
            else if (u < c) { s.losses++; pts = 100; resTitle.text = "敗戦"; }
            else { s.draws++; pts = 150; resTitle.text = "引き分け"; }
            s.points += pts;
            Roster.Persist();
            resBody.text = $"マイチーム {u} - {c} {sim.cpu.name}\n\n獲得ポイント +{pts}（所持 {s.points}pt）\nポイントはガチャで使える";
            live.SetActive(false);
            result.SetActive(true);
            sim = null;
        }
    }
}
