using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Handball
{
    /// <summary>ホーム・ガチャ・チーム編成・名前エディットの画面。</summary>
    public class MetaUI : MonoBehaviour
    {
        DuelManager dm;
        RectTransform root;
        GameObject home, gacha, team, edit;
        MatchUI match;

        // ホーム
        Text homePoints, homeTeam;
        // ガチャ
        Text gachaPoints;
        RectTransform gachaGrid;
        Button single, ten;
        bool pulling;
        // 編成
        int selPos;
        RectTransform slotList, candList;
        Text detail, teamTitle;
        Button editBtn;
        int detailId;
        // エディット
        InputField nameField, numField;
        int editId;

        public void Build(DuelManager owner)
        {
            dm = owner;
            var cv = new GameObject("MetaCanvas").AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 5;
            var sc = cv.gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1600, 900);
            sc.matchWidthOrHeight = 0.6f;
            cv.gameObject.AddComponent<GraphicRaycaster>();
            root = cv.GetComponent<RectTransform>();
            BuildHome();
            BuildGacha();
            BuildTeam();
            BuildEdit();
            match = gameObject.AddComponent<MatchUI>();
            match.Build(dm, root, this);
            HideAll();
        }

        void HideAll()
        {
            home.SetActive(false); gacha.SetActive(false); team.SetActive(false); edit.SetActive(false);
            match.HideAll();
        }

        RectTransform Screen(string name, Vector2 size, out GameObject go)
        {
            var bg = Ui.Fill(root, name, new Color(0.02f, 0.05f, 0.1f, 0.55f));
            go = bg.gameObject;
            var card = Ui.Box(bg, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, Ui.Card);
            card.gameObject.AddComponent<FitInParent>();
            return card;
        }

        // ================= ホーム =================

        void BuildHome()
        {
            var c = Screen("Home", new Vector2(1100, 760), out home);
            Ui.Label(c, "ハンドボール対決", 72, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(1000, 100));
            Ui.Label(c, "監督として采配し、勝負どころは自分で決めろ", 28, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 1), new Vector2(0, -145), new Vector2(1000, 44));
            homePoints = Ui.Label(c, "", 30, TextAnchor.MiddleCenter, Ui.Gold, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(1000, 44));
            homeTeam = Ui.Label(c, "", 26, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 1), new Vector2(0, -244), new Vector2(1000, 40));
            Ui.Btn(c, "試合（監督モード）", new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(760, 110), 44, () => { HideAll(); match.ShowPre(); }, Ui.Red);
            Ui.Btn(c, "ガチャ", new Vector2(0.5f, 1), new Vector2(-260, -480), new Vector2(360, 96), 36, ShowGacha);
            Ui.Btn(c, "チーム編成", new Vector2(0.5f, 1), new Vector2(120, -480), new Vector2(360, 96), 36, ShowTeam);
            Ui.Btn(c, "1対1練習", new Vector2(0.5f, 1), new Vector2(-260, -592), new Vector2(360, 96), 36, () => { HideAll(); dm.ShowPracticeMenu(); });
            Ui.Btn(c, "遊び方", new Vector2(0.5f, 1), new Vector2(120, -592), new Vector2(360, 96), 36, () => dm.Hud.ShowRules(true));
            Ui.Label(c, "※選手・チームはすべて架空。名前はチーム編成の「名前を編集」で端末内だけ変更できる", 22, TextAnchor.MiddleCenter, Ui.Sub,
                     new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1040, 40));
        }

        public void ShowHome()
        {
            HideAll();
            var s = Roster.Save;
            homePoints.text = $"所持ポイント　{s.points}";
            homeTeam.text = $"チーム総合 {Roster.TeamOverall(Roster.Lineup())}　　通算 {s.wins}勝 {s.losses}敗 {s.draws}分";
            home.SetActive(true);
        }

        // ================= ガチャ =================

        void BuildGacha()
        {
            var c = Screen("Gacha", new Vector2(1400, 820), out gacha);
            Ui.Label(c, "選手ガチャ", 56, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(800, 80));
            gachaPoints = Ui.Label(c, "", 30, TextAnchor.MiddleRight, Ui.Gold, new Vector2(1, 1), new Vector2(-230, -60), new Vector2(400, 50));
            Ui.Btn(c, "戻る", new Vector2(0, 1), new Vector2(95, -60), new Vector2(150, 60), 28, ShowHome);
            Ui.Label(c, "排出率　SSR 3%　SR 12%　R 35%　N 50%　（10連は最後の1枠がSR以上確定）　同じ選手が出ると能力+1（最大+4）",
                     22, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 1), new Vector2(0, -115), new Vector2(1340, 40));
            gachaGrid = Ui.Rect(c, "Grid", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1320, 500));
            single = Ui.Btn(c, $"1回引く（{Roster.SingleCost}pt）", new Vector2(0.5f, 0), new Vector2(-260, 70), new Vector2(440, 96), 34, () => StartCoroutine(Pull(1)));
            ten = Ui.Btn(c, $"10回引く（{Roster.TenCost}pt）", new Vector2(0.5f, 0), new Vector2(260, 70), new Vector2(440, 96), 34, () => StartCoroutine(Pull(10)), Ui.Red);
        }

        void ShowGacha()
        {
            HideAll();
            Ui.Clear(gachaGrid);
            RefreshGacha();
            gacha.SetActive(true);
        }

        void RefreshGacha()
        {
            int p = Roster.Save.points;
            gachaPoints.text = $"所持 {p}pt";
            single.interactable = p >= Roster.SingleCost && !pulling;
            ten.interactable = p >= Roster.TenCost && !pulling;
        }

        IEnumerator Pull(int n)
        {
            int cost = n == 1 ? Roster.SingleCost : Roster.TenCost;
            if (pulling || Roster.Save.points < cost) yield break;
            pulling = true;
            Roster.Save.points -= cost;
            var before = Roster.Save.owned.Select(o => o.id).ToHashSet();
            var got = Roster.Pull(n);
            RefreshGacha();
            Ui.Clear(gachaGrid);
            yield return null;
            for (int i = 0; i < got.Count; i++)
            {
                var card = got[i];
                bool isNew = !before.Contains(card.id) && got.Take(i).All(g => g.id != card.id);
                int col = i % 5, row = i / 5;
                float x = n == 1 ? 0 : -520 + col * 260, y = n == 1 ? 0 : 120 - row * 250;
                var tile = CardTile(gachaGrid, card, new Vector2(x, y), isNew);
                tile.localScale = Vector3.zero;
                float tt = 0;
                while (tt < 0.18f)
                {
                    tt += Time.unscaledDeltaTime;
                    float u = tt / 0.18f;
                    tile.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(u * Mathf.PI)) * Mathf.Min(1f, u * 1.4f);
                    yield return null;
                }
                tile.localScale = Vector3.one;
                if (card.rarity >= Rarity.SR) dm.Sfx.Cheer(); else dm.Sfx.Thud();
                yield return new WaitForSecondsRealtime(card.rarity == Rarity.SSR ? 0.5f : 0.08f);
            }
            pulling = false;
            RefreshGacha();
        }

        RectTransform CardTile(Transform parent, Card c, Vector2 pos, bool isNew)
        {
            var col = Roster.RarityColor[(int)c.rarity];
            var t = Ui.Box(parent, "Tile", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(240, 230), col);
            var inner = Ui.Box(t, "Inner", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Ui.Ink);
            inner.offsetMin = new Vector2(5, 5); inner.offsetMax = new Vector2(-5, -5);
            Ui.Label(inner, $"<b>{Ui.Stars(c.rarity)}</b>", 34, TextAnchor.MiddleLeft, col, new Vector2(0, 1), new Vector2(70, -26), new Vector2(120, 44));
            Ui.Label(inner, Roster.PosShort[(int)c.pos], 26, TextAnchor.MiddleRight, Ui.Sub, new Vector2(1, 1), new Vector2(-50, -26), new Vector2(90, 40));
            Ui.Label(inner, c.name, 28, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(225, 44));
            Ui.Label(inner, c.team, 20, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(225, 30));
            Ui.Label(inner, $"総合 <b>{c.Overall}</b>", 28, TextAnchor.MiddleCenter, Ui.Gold, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(225, 40));
            if (isNew) Ui.Label(inner, "NEW", 22, TextAnchor.MiddleCenter, Ui.Red, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(100, 30));
            else Ui.Label(inner, $"能力+{Mathf.Min(4, Roster.Count(c.id) - 1)}", 20, TextAnchor.MiddleCenter, Ui.Sub, new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(140, 30));
            return t;
        }

        // ================= チーム編成 =================

        void BuildTeam()
        {
            var c = Screen("Team", new Vector2(1500, 840), out team);
            teamTitle = Ui.Label(c, "チーム編成", 50, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(900, 70));
            Ui.Btn(c, "戻る", new Vector2(0, 1), new Vector2(95, -55), new Vector2(150, 60), 28, ShowHome);
            Ui.Label(c, "スタメン（タップでポジションを選ぶ）", 24, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0, 1), new Vector2(330, -115), new Vector2(620, 36));
            slotList = Ui.Scroll(c, new Vector2(0, 0), new Vector2(0.45f, 1), new Vector2(20, 20), new Vector2(-10, -135));
            Ui.Label(c, "このポジションの選手（タップでスタメンにする）", 24, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0.45f, 1), new Vector2(330, -115), new Vector2(620, 36));
            candList = Ui.Scroll(c, new Vector2(0.45f, 0.42f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-20, -135));
            var det = Ui.Box(c, "Detail", new Vector2(0.45f, 0), new Vector2(1, 0.42f), Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0.05f));
            det.offsetMin = new Vector2(10, 20); det.offsetMax = new Vector2(-20, -10);
            detail = Ui.Stretch(Ui.Label(det, "", 24, TextAnchor.UpperLeft, Color.white, Vector2.zero, Vector2.zero, Vector2.zero), 20, 70, 20, 14);
            editBtn = Ui.Btn(det, "名前を編集", new Vector2(1, 0), new Vector2(-130, 42), new Vector2(230, 60), 26, () => ShowEdit(detailId));
        }

        void ShowTeam()
        {
            HideAll();
            team.SetActive(true);
            RefreshTeam();
        }

        void RefreshTeam()
        {
            var lineup = Roster.Lineup();
            teamTitle.text = $"チーム編成　総合 {Roster.TeamOverall(lineup)}";
            Ui.Clear(slotList);
            for (int p = 0; p < 7; p++)
            {
                int pp = p;
                var c = lineup[p];
                string txt = $"<color=#{Ui.Hex(Ui.Sub)}>{Roster.PosName[p],-5}</color>　#{c.number} {c.name}　<color=#{Ui.Hex(Roster.RarityColor[(int)c.rarity])}>{Ui.Stars(c.rarity)}</color>　総合 {c.Overall}";
                Ui.Row(slotList, txt, 78, () => { selPos = pp; RefreshTeam(); }, p == selPos ? new Color(1f, 0.85f, 0.3f, 0.25f) : (Color?)null);
            }
            Ui.Clear(candList);
            var cands = Roster.OwnedCards().Where(c => (int)c.pos == selPos).OrderByDescending(c => c.Overall).ToList();
            foreach (var c in cands)
            {
                var cc = c;
                bool on = Roster.Save.lineup[selPos] == c.id;
                string txt = $"{(on ? "★ " : "")}#{c.number} {c.name}　<color=#{Ui.Hex(Roster.RarityColor[(int)c.rarity])}>{Ui.Stars(c.rarity)}</color>　総合 {c.Overall}　<color=#{Ui.Hex(Ui.Sub)}>{c.team}</color>";
                Ui.Row(candList, txt, 66, () =>
                {
                    Roster.Save.lineup[selPos] = cc.id;
                    Roster.Persist();
                    detailId = cc.id;
                    RefreshTeam();
                });
            }
            if (detailId == 0 || Roster.Get(detailId) == null || (int)Roster.Get(detailId).pos != selPos) detailId = Roster.Save.lineup[selPos];
            ShowDetail(Roster.Get(detailId));
        }

        void ShowDetail(Card c)
        {
            if (c == null) { detail.text = ""; return; }
            string head = $"<size=30><b>#{c.number} {c.name}</b></size>　{Roster.PosName[(int)c.pos]}　<color=#{Ui.Hex(Roster.RarityColor[(int)c.rarity])}>{Ui.Stars(c.rarity)}</color>　{c.team}\n";
            string body = c.IsGK
                ? $"反応 {c.reaction}　　読み {c.reading}　　セービング {c.saving}\n総合 {c.Overall}"
                : $"シュート力 {c.shoot}　　球速 {c.power}　　コントロール {c.control}\nスピード {c.speed}　　フェイント {c.feint}　　守備 {c.defense}\n総合 {c.Overall}";
            int dup = Roster.Count(c.id) - 1;
            detail.text = head + body + (dup > 0 ? $"　（重複ボーナス +{Mathf.Min(4, dup)}）" : "");
        }

        // ================= 名前エディット =================

        void BuildEdit()
        {
            var c = Screen("Edit", new Vector2(900, 560), out edit);
            Ui.Label(c, "名前を編集", 46, TextAnchor.MiddleCenter, Color.white, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(800, 70));
            Ui.Label(c, "名前", 28, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0.5f, 1), new Vector2(-260, -150), new Vector2(200, 40));
            nameField = Ui.Input(c, new Vector2(0.5f, 1), new Vector2(70, -150), new Vector2(560, 70), "", "名前（12文字まで）", false);
            Ui.Label(c, "背番号", 28, TextAnchor.MiddleLeft, Ui.Sub, new Vector2(0.5f, 1), new Vector2(-260, -250), new Vector2(200, 40));
            numField = Ui.Input(c, new Vector2(0.5f, 1), new Vector2(-100, -250), new Vector2(220, 70), "", "1〜99", true);
            Ui.Label(c, "変更した名前はこの端末の中だけに保存され、公開ページやGitHubには載らない。", 22, TextAnchor.MiddleCenter, Ui.Sub,
                     new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(820, 60));
            Ui.Btn(c, "保存", new Vector2(0.5f, 0), new Vector2(-170, 70), new Vector2(280, 84), 34, SaveEdit, Ui.Red);
            Ui.Btn(c, "元に戻す", new Vector2(0.5f, 0), new Vector2(170, 70), new Vector2(280, 84), 30, () =>
            {
                Roster.Save.edits.RemoveAll(e => e.id == editId);
                Roster.Persist();
                edit.SetActive(false);
                RefreshTeam();
            });
        }

        void ShowEdit(int id)
        {
            var c = Roster.Get(id);
            if (c == null) return;
            editId = id;
            nameField.text = c.name;
            numField.text = c.number.ToString();
            edit.SetActive(true);
        }

        void SaveEdit()
        {
            int.TryParse(numField.text, out int num);
            string nm = nameField.text.Trim();
            Roster.SetEdit(editId, nm, Mathf.Clamp(num, 0, 99));
            edit.SetActive(false);
            RefreshTeam();
        }
    }
}
