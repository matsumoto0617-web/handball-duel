using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handball
{
    public enum Pos { GK, LW, LB, CB, RB, RW, PV }
    public enum Rarity { N, R, SR, SSR }

    /// <summary>選手カード。名前と所属はすべて架空（実名は端末内のエディットでのみ付けられる）。</summary>
    [Serializable]
    public class Card
    {
        public int id;
        public string name;
        public int number;
        public Pos pos;
        public Rarity rarity;
        public string team;
        // フィールド選手
        public int shoot, power, control, speed, feint, defense;
        // GK
        public int reaction, reading, saving;

        public bool IsGK => pos == Pos.GK;

        public int Overall =>
            IsGK ? Mathf.RoundToInt(reaction * 0.35f + reading * 0.3f + saving * 0.35f)
                 : Mathf.RoundToInt(shoot * 0.25f + power * 0.15f + control * 0.2f + speed * 0.15f + feint * 0.1f + defense * 0.15f);

        public Card WithBonus(int b)
        {
            var c = (Card)MemberwiseClone();
            if (b == 0) return c;
            c.shoot = Cap(shoot + b); c.power = Cap(power + b); c.control = Cap(control + b);
            c.speed = Cap(speed + b); c.feint = Cap(feint + b); c.defense = Cap(defense + b);
            c.reaction = Cap(reaction + b); c.reading = Cap(reading + b); c.saving = Cap(saving + b);
            return c;
        }

        static int Cap(int v) => Mathf.Clamp(v, 1, 99);
    }

    [Serializable] public class Owned { public int id; public int count; }
    [Serializable] public class NameEdit { public int id; public string name; public int number; }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int points;
        public List<Owned> owned = new List<Owned>();
        public int[] lineup = new int[7];
        public List<NameEdit> edits = new List<NameEdit>();
        public int wins, draws, losses, pulls;
        public int defense;   // 0=6-0 1=5-1 2=3-2-1
        public int attack;    // 0=速攻 1=バランス 2=セット
    }

    public static class Roster
    {
        public static readonly string[] PosName = { "GK", "左サイド", "左バック", "センター", "右バック", "右サイド", "ポスト" };
        public static readonly string[] PosShort = { "GK", "LW", "LB", "CB", "RB", "RW", "PV" };
        public static readonly Color[] RarityColor =
        {
            Mats.Hex("#9aa7b8"), Mats.Hex("#4fb6ff"), Mats.Hex("#ffd84a"), Mats.Hex("#ff5fa2")
        };

        static List<Card> _all;
        public static List<Card> All => _all ??= Generate();

        /// <summary>選手一覧を作る。乱数の種を固定しているので、どの端末でも同じ顔ぶれになる。</summary>
        static List<Card> Generate()
        {
            string[] sur = { "佐藤", "鈴木", "高橋", "田中", "伊藤", "渡辺", "山本", "中村", "小林", "加藤", "吉田", "山田", "佐々木", "山口",
                             "井上", "木村", "清水", "山崎", "池田", "橋本", "阿部", "石川", "前田", "藤田", "小川", "岡田", "後藤", "村上",
                             "近藤", "石井", "坂本", "遠藤", "青木", "藤井", "西村", "福田", "太田", "三浦", "岡本", "中川", "原田", "竹内" };
            string[] given = { "翔", "大輝", "蓮", "陽向", "悠真", "湊", "颯太", "樹", "海斗", "陸", "拓海", "健太", "大和", "隼人", "亮",
                               "直樹", "誠", "慎也", "航", "涼", "優斗", "圭", "雄大", "拓也", "和也", "智也", "達也", "秀人", "光", "駿" };
            string[] leagueH = { "名港シャークス", "湘南ブリーズ", "北陸アイアンズ", "大阪ブレイヴス", "博多ファルコンズ", "仙台ノースウインズ" };
            string[] abroad = { "ドイツ1部", "フランス1部", "デンマーク1部", "スペイン1部" };
            string[] univ = { "東海学院大", "北辰大", "湊川大", "青葉大", "星陵大", "白鷺大" };

            var rnd = new System.Random(20261211);
            var list = new List<Card>();
            var usedNames = new HashSet<string>();
            Pos[] plan = Enumerable.Repeat(Pos.GK, 8).Concat(Enumerable.Repeat(Pos.LW, 8)).Concat(Enumerable.Repeat(Pos.RW, 8))
                .Concat(Enumerable.Repeat(Pos.LB, 9)).Concat(Enumerable.Repeat(Pos.RB, 9)).Concat(Enumerable.Repeat(Pos.CB, 9))
                .Concat(Enumerable.Repeat(Pos.PV, 9)).ToArray();
            // レア度の割り当て：各ポジションに SSR・SR が散らばるよう順に配る
            Rarity[] rar = new Rarity[plan.Length];
            for (int i = 0; i < plan.Length; i++)
            {
                int k = i % 10;
                rar[i] = k == 0 ? Rarity.SSR : k <= 2 ? Rarity.SR : k <= 5 ? Rarity.R : Rarity.N;
            }
            for (int i = 0; i < plan.Length; i++)
            {
                string name;
                do name = sur[rnd.Next(sur.Length)] + " " + given[rnd.Next(given.Length)];
                while (!usedNames.Add(name));
                var r = rar[i];
                int lo = r switch { Rarity.SSR => 80, Rarity.SR => 70, Rarity.R => 61, _ => 50 };
                int hi = lo + (r == Rarity.SSR ? 12 : 10);
                int S() => rnd.Next(lo, hi + 1);
                var c = new Card
                {
                    id = i + 1, name = name, number = rnd.Next(2, 35), pos = plan[i], rarity = r,
                    team = r == Rarity.SSR ? (rnd.Next(2) == 0 ? abroad[rnd.Next(abroad.Length)] : leagueH[rnd.Next(leagueH.Length)])
                         : r == Rarity.SR ? leagueH[rnd.Next(leagueH.Length)]
                         : r == Rarity.R ? (rnd.Next(3) == 0 ? univ[rnd.Next(univ.Length)] : leagueH[rnd.Next(leagueH.Length)])
                         : univ[rnd.Next(univ.Length)],
                    shoot = S(), power = S(), control = S(), speed = S(), feint = S(), defense = S(),
                    reaction = S(), reading = S(), saving = S(),
                };
                if (c.pos == Pos.GK) c.number = new[] { 1, 12, 16, 20 }[rnd.Next(4)];
                switch (c.pos)
                {
                    case Pos.LW: case Pos.RW: c.speed += 7; c.control += 4; c.power -= 6; c.defense -= 3; break;
                    case Pos.LB: case Pos.RB: c.power += 8; c.shoot += 4; c.speed -= 3; break;
                    case Pos.CB: c.feint += 8; c.control += 4; c.power -= 2; break;
                    case Pos.PV: c.defense += 6; c.shoot += 3; c.speed -= 6; c.power -= 4; break;
                }
                c.shoot = Mathf.Clamp(c.shoot, 30, 99); c.power = Mathf.Clamp(c.power, 30, 99); c.control = Mathf.Clamp(c.control, 30, 99);
                c.speed = Mathf.Clamp(c.speed, 30, 99); c.feint = Mathf.Clamp(c.feint, 30, 99); c.defense = Mathf.Clamp(c.defense, 30, 99);
                list.Add(c);
            }
            return list;
        }

        // ================= セーブ =================

        const string Key = "save_v1";
        static SaveData _save;
        public static SaveData Save
        {
            get
            {
                if (_save != null) return _save;
                string json = PlayerPrefs.GetString(Key, "");
                if (!string.IsNullOrEmpty(json))
                {
                    try { _save = JsonUtility.FromJson<SaveData>(json); } catch { _save = null; }
                }
                if (_save == null || _save.owned == null || _save.owned.Count == 0) _save = NewSave();
                return _save;
            }
        }

        static SaveData NewSave()
        {
            var s = new SaveData { points = 1000 };
            // 最初は各ポジションで一番弱い N の選手＋控え3人
            for (int p = 0; p < 7; p++)
            {
                var c = All.Where(x => (int)x.pos == p && x.rarity == Rarity.N).OrderBy(x => x.Overall).First();
                s.owned.Add(new Owned { id = c.id, count = 1 });
                s.lineup[p] = c.id;
            }
            foreach (var c in All.Where(x => x.rarity == Rarity.N && s.owned.All(o => o.id != x.id)).Take(3))
                s.owned.Add(new Owned { id = c.id, count = 1 });
            return s;
        }

        public static void Persist()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Save));
            PlayerPrefs.Save();
        }

        public static void ResetSave()
        {
            _save = NewSave();
            Persist();
        }

        /// <summary>重複分の上乗せとエディットを反映した選手。</summary>
        public static Card Get(int id)
        {
            var baseCard = All.FirstOrDefault(c => c.id == id);
            if (baseCard == null) return null;
            var o = Save.owned.FirstOrDefault(x => x.id == id);
            int bonus = o == null ? 0 : Mathf.Min(4, o.count - 1);
            var c = baseCard.WithBonus(bonus);
            var e = Save.edits.FirstOrDefault(x => x.id == id);
            if (e != null)
            {
                if (!string.IsNullOrWhiteSpace(e.name)) c.name = e.name;
                if (e.number > 0) c.number = e.number;
            }
            return c;
        }

        public static int Count(int id) => Save.owned.FirstOrDefault(x => x.id == id)?.count ?? 0;

        public static List<Card> OwnedCards() => Save.owned.Select(o => Get(o.id)).Where(c => c != null).ToList();

        public static Card[] Lineup() => Save.lineup.Select(Get).ToArray();

        public static int TeamOverall(Card[] team) => Mathf.RoundToInt((float)team.Where(c => c != null).Average(c => c.Overall));

        public static void SetEdit(int id, string name, int number)
        {
            var e = Save.edits.FirstOrDefault(x => x.id == id);
            if (e == null) { e = new NameEdit { id = id }; Save.edits.Add(e); }
            e.name = name;
            e.number = number;
            Persist();
        }

        // ================= ガチャ =================

        public const int SingleCost = 100, TenCost = 900;
        public static readonly float[] Rates = { 0.50f, 0.35f, 0.12f, 0.03f }; // N R SR SSR

        public static List<Card> Pull(int n)
        {
            var got = new List<Card>();
            for (int i = 0; i < n; i++)
            {
                Rarity r = RollRarity();
                if (n >= 10 && i == n - 1 && got.All(c => c.rarity < Rarity.SR) && r < Rarity.SR)
                    r = UnityEngine.Random.value < 0.8f ? Rarity.SR : Rarity.SSR;   // 10連の最後はSR以上確定
                var pool = All.Where(c => c.rarity == r).ToList();
                var pick = pool[UnityEngine.Random.Range(0, pool.Count)];
                var o = Save.owned.FirstOrDefault(x => x.id == pick.id);
                if (o == null) Save.owned.Add(new Owned { id = pick.id, count = 1 });
                else o.count++;
                got.Add(Get(pick.id));
            }
            Save.pulls += n;
            Persist();
            return got;
        }

        static Rarity RollRarity()
        {
            float v = UnityEngine.Random.value, acc = 0;
            for (int i = 3; i >= 0; i--)
            {
                acc += Rates[i];
                if (v < acc) return (Rarity)i;
            }
            return Rarity.N;
        }

        // ================= 相手チーム =================

        static readonly string[] Rivals = { "東海学院大", "北辰大", "湊川大", "青葉大", "星陵大", "白鷺大", "名港シャークス", "湘南ブリーズ" };

        public static (string name, Card[] team) MakeOpponent(int targetOverall)
        {
            var team = new Card[7];
            var mine = new HashSet<int>(Save.lineup);
            for (int p = 0; p < 7; p++)
            {
                var cands = All.Where(c => (int)c.pos == p && !mine.Contains(c.id)).OrderBy(c => Mathf.Abs(c.Overall - targetOverall) + UnityEngine.Random.Range(0, 6)).ToList();
                team[p] = cands[0];
            }
            return (Rivals[UnityEngine.Random.Range(0, Rivals.Length)], team);
        }
    }
}
