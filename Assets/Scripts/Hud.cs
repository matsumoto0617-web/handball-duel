using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Handball
{
    /// <summary>
    /// 画面の文字・ボタン類（uGUI をコードで組み立てる）。スマホの横持ちを基準にしている。
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static readonly Color Gold = Mats.Hex("#ffd84a");
        public static readonly Color Ink = Mats.Hex("#0b1626");
        public static readonly Color Panel = new Color(0.04f, 0.08f, 0.14f, 0.86f);
        public static readonly Color Good = Mats.Hex("#7be38a");
        public static readonly Color Bad = Mats.Hex("#ff6b6b");

        Font font;
        Sprite circle, ring;
        RectTransform root;
        Text topLeft, topScore, message, hint, countdown;
        RectTransform reticle, timingRing, timingTarget, tapMarker;
        Image timingRingImg;
        GameObject menu, endPanel, typeBar, menuButton, rulesPanel;
        Text endTitle, endBody, bestText;
        Button[] typeButtons;
        float messageLife;
        readonly System.Collections.Generic.List<RectTransform> fitCards = new System.Collections.Generic.List<RectTransform>();

        public Action<int, int> OnStart;      // (場面 0=7m 1=9m, 役 0=シューター 1=キーパー)
        public Action<ShotType> OnShotType;
        public Action OnRetry, OnMenu, OnBack;

        int selScene, selRole;
        Button[] sceneButtons, roleButtons;

        public void Build()
        {
            font = Resources.Load<Font>("Fonts/HandballJP");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = MakeCircle(false);
            ring = MakeCircle(true);

            var cv = new GameObject("Canvas").AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 10;
            var sc = cv.gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1600, 900);
            sc.matchWidthOrHeight = 0.6f;
            cv.gameObject.AddComponent<GraphicRaycaster>();
            root = cv.GetComponent<RectTransform>();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // 上部：場面名とスコア
            var bar = Box(root, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -36), new Vector2(0, 72), new Color(0, 0, 0, 0.45f));
            topLeft = Label(bar, "TopLeft", "", 30, TextAnchor.MiddleLeft, Color.white);
            Stretch(topLeft.rectTransform, 28, 0, 520, 0);
            topScore = Label(bar, "Score", "", 34, TextAnchor.MiddleCenter, Gold);
            topScore.rectTransform.anchorMin = new Vector2(0.5f, 0); topScore.rectTransform.anchorMax = new Vector2(0.5f, 1);
            topScore.rectTransform.sizeDelta = new Vector2(640, 0);
            menuButton = Btn(bar, "メニュー", new Vector2(1, 0.5f), new Vector2(-100, 0), new Vector2(160, 56), 26, () => OnMenu?.Invoke()).gameObject;

            message = Label(root, "Message", "", 96, TextAnchor.MiddleCenter, Gold);
            message.rectTransform.anchorMin = new Vector2(0, 0.55f); message.rectTransform.anchorMax = new Vector2(1, 0.75f);
            message.rectTransform.offsetMin = message.rectTransform.offsetMax = Vector2.zero;
            Shadow(message);

            countdown = Label(root, "Countdown", "", 48, TextAnchor.MiddleCenter, Color.white);
            countdown.rectTransform.anchorMin = countdown.rectTransform.anchorMax = new Vector2(0.5f, 1);
            countdown.rectTransform.anchoredPosition = new Vector2(0, -130);
            countdown.rectTransform.sizeDelta = new Vector2(600, 70);
            Shadow(countdown);

            hint = Label(root, "Hint", "", 28, TextAnchor.MiddleCenter, Color.white);
            hint.rectTransform.anchorMin = new Vector2(0, 0); hint.rectTransform.anchorMax = new Vector2(1, 0);
            hint.rectTransform.anchoredPosition = new Vector2(0, 42); hint.rectTransform.sizeDelta = new Vector2(-40, 60);
            Shadow(hint);

            reticle = Img(root, "Reticle", ring, new Color(1f, 0.85f, 0.3f, 0.95f), 74).rectTransform;
            var dot = Img(reticle, "Dot", circle, new Color(1f, 0.85f, 0.3f, 0.95f), 14);
            dot.rectTransform.anchoredPosition = Vector2.zero;
            timingTarget = Img(root, "TimingTarget", ring, new Color(1, 1, 1, 0.75f), 110).rectTransform;
            timingRingImg = Img(root, "TimingRing", ring, Gold, 110);
            timingRing = timingRingImg.rectTransform;
            tapMarker = Img(root, "TapMarker", ring, new Color(0.5f, 1f, 0.6f, 0.95f), 90).rectTransform;
            ShowReticle(false, Vector2.zero);
            ShowRing(false, Vector2.zero, 1f, false);
            ShowTap(false, Vector2.zero);

            // シュートの種類
            typeBar = new GameObject("TypeBar", typeof(RectTransform));
            var tb = typeBar.GetComponent<RectTransform>();
            tb.SetParent(root, false);
            tb.anchorMin = tb.anchorMax = new Vector2(1, 0);
            tb.anchoredPosition = new Vector2(-190, 170);
            tb.sizeDelta = new Vector2(340, 260);
            string[] names = { "ストレート", "ループ", "バウンド" };
            typeButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                typeButtons[i] = Btn(tb, names[i], new Vector2(0.5f, 1), new Vector2(0, -40 - i * 86), new Vector2(300, 74), 30, () =>
                {
                    SelectType((ShotType)k);
                    OnShotType?.Invoke((ShotType)k);
                });
            }
            SelectType(ShotType.Straight);
            typeBar.SetActive(false);

            BuildMenu();
            BuildEnd();
            BuildRules();
        }

        void BuildMenu()
        {
            var m = Box(root, "Menu", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.1f, 0.55f));
            menu = m.gameObject;
            var card = Box(m, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 700), Panel);
            fitCards.Add(card);
            var title = Label(card, "Title", "ハンドボール対決", 76, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1);
            title.rectTransform.anchoredPosition = new Vector2(0, -80); title.rectTransform.sizeDelta = new Vector2(940, 100);
            var sub = Label(card, "Sub", "大学リーグの1本をめぐる、シューターとキーパーの勝負", 28, TextAnchor.MiddleCenter, new Color(0.75f, 0.82f, 0.92f));
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 1);
            sub.rectTransform.anchoredPosition = new Vector2(0, -145); sub.rectTransform.sizeDelta = new Vector2(940, 50);

            SectionLabel(card, "場面", -215);
            sceneButtons = new[]
            {
                Btn(card, "7mスロー", new Vector2(0.5f, 1), new Vector2(-205, -280), new Vector2(380, 84), 34, () => { selScene = 0; RefreshMenu(); }),
                Btn(card, "9mジャンプシュート", new Vector2(0.5f, 1), new Vector2(205, -280), new Vector2(380, 84), 34, () => { selScene = 1; RefreshMenu(); }),
            };
            SectionLabel(card, "役割", -355);
            roleButtons = new[]
            {
                Btn(card, "シューターで打つ", new Vector2(0.5f, 1), new Vector2(-205, -420), new Vector2(380, 84), 34, () => { selRole = 0; RefreshMenu(); }),
                Btn(card, "キーパーで止める", new Vector2(0.5f, 1), new Vector2(205, -420), new Vector2(380, 84), 34, () => { selRole = 1; RefreshMenu(); }),
            };
            Btn(card, "遊び方", new Vector2(1, 1), new Vector2(-95, -50), new Vector2(150, 60), 28, () => ShowRules(true));
            Btn(card, "戻る", new Vector2(0, 1), new Vector2(95, -50), new Vector2(150, 60), 28, () => OnBack?.Invoke());
            var go = Btn(card, "試合開始", new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(420, 100), 44, () => OnStart?.Invoke(selScene, selRole));
            go.GetComponent<Image>().color = Mats.Hex("#e23b3b");
            go.GetComponentInChildren<Text>().color = Color.white;
            bestText = Label(card, "Best", "", 26, TextAnchor.MiddleCenter, new Color(0.75f, 0.82f, 0.92f));
            bestText.rectTransform.anchorMin = bestText.rectTransform.anchorMax = new Vector2(0.5f, 0);
            bestText.rectTransform.anchoredPosition = new Vector2(0, 36); bestText.rectTransform.sizeDelta = new Vector2(900, 44);
            RefreshMenu();
        }

        void SectionLabel(RectTransform card, string s, float y)
        {
            var l = Label(card, s, s, 28, TextAnchor.MiddleLeft, Gold);
            l.rectTransform.anchorMin = l.rectTransform.anchorMax = new Vector2(0.5f, 1);
            l.rectTransform.anchoredPosition = new Vector2(0, y); l.rectTransform.sizeDelta = new Vector2(790, 40);
        }

        void RefreshMenu()
        {
            for (int i = 0; i < 2; i++)
            {
                Mark(sceneButtons[i], i == selScene);
                Mark(roleButtons[i], i == selRole);
            }
            int best = PlayerPrefs.GetInt($"best_{selScene}_{selRole}", -1);
            if (bestText != null) bestText.text = best >= 0 ? $"この組み合わせの最高記録：{best} / {Tuning.Current.attemptsPerRound}" : "";
        }

        void Mark(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? Gold : new Color(1, 1, 1, 0.12f);
            b.GetComponentInChildren<Text>().color = on ? Ink : Color.white;
        }

        const string RulesLeft =
            "<color=#ffd84a>目的</color>\n" +
            "1ラウンド5本勝負。シューターならゴール数、キーパーなら止めた数を競う。\n\n" +
            "<color=#ffd84a>シューターの操作</color>\n" +
            "1. 画面をドラッグして黄色の照準を動かし、狙う場所を決める\n" +
            "2. 指を離すと投げる動作に入る\n" +
            "3. 小さくなる黄色の輪が白い輪に重なった瞬間（緑になる）にタップ\n" +
            "   ぴったりなら狙いどおり速い球、ずれるほど狙いがぶれて球も遅くなる\n\n" +
            "<color=#ffd84a>シュートの種類（右下で選ぶ）</color>\n" +
            "ストレート：一番速い。基本はこれ\n" +
            "ループ：山なりでGKの頭の上を越す。GKが前に出ているときに有効\n" +
            "バウンド：床で弾ませる。高めを警戒するGKに有効";
        const string RulesRight =
            "<color=#ffd84a>7mスロー</color>\n" +
            "笛が鳴ってから6秒以内に投げ始める（実際のルールは3秒）。GKの立ち位置は毎回変わる。\n\n" +
            "<color=#ffd84a>9mジャンプシュート</color>\n" +
            "助走して跳び、空中で打つ。相手DFがブロックに跳ぶので、ブロックのない側を狙う。GKはブロックと反対側を守りがち。\n\n" +
            "<color=#ffd84a>キーパーの操作</color>\n" +
            "投げる直前からスローになる。ボールが来る場所をタップすると、そこへ飛ぶ（1本につき1回）。シューターの体の向きがヒントだが、3割はフェイク。早く動きすぎると逆を突かれることがある。枠外・ポスト・バーも失点なしで成功。\n\n" +
            "<color=#ffd84a>ハンドボールの基本</color>\n" +
            "ゴール前の6mエリア（オレンジ）にはGK以外入れない（外で踏み切れば空中で入るのはOK）。7mスローは、反則で決定的な得点機会をつぶされたときに与えられる。";

        void BuildRules()
        {
            var r = Box(root, "Rules", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.1f, 0.92f));
            rulesPanel = r.gameObject;
            var card = Box(r, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1540, 880), Mats.Hex("#0d1a2c"));
            fitCards.Add(card);
            var title = Label(card, "Title", "遊び方", 50, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1);
            title.rectTransform.anchoredPosition = new Vector2(0, -50); title.rectTransform.sizeDelta = new Vector2(800, 70);
            for (int i = 0; i < 2; i++)
            {
                var t = Label(card, "Col" + i, i == 0 ? RulesLeft : RulesRight, 23, TextAnchor.UpperLeft, Color.white);
                t.supportRichText = true;
                t.lineSpacing = 1.0f;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(i == 0 ? 0.25f : 0.75f, 1);
                t.rectTransform.anchoredPosition = new Vector2(0, -105);
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                t.rectTransform.sizeDelta = new Vector2(710, 640);
            }
            var ok = Btn(card, "わかった", new Vector2(0.5f, 0), new Vector2(0, 55), new Vector2(320, 76), 32, () => ShowRules(false));
            ok.GetComponent<Image>().color = Mats.Hex("#e23b3b");
            ok.GetComponentInChildren<Text>().color = Color.white;
            rulesPanel.SetActive(PlayerPrefs.GetInt("seenRules", 0) == 0);
        }

        public void ShowRules(bool on)
        {
            rulesPanel.SetActive(on);
            if (!on) { PlayerPrefs.SetInt("seenRules", 1); PlayerPrefs.Save(); }
        }

        void BuildEnd()
        {
            var e = Box(root, "End", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.1f, 0.6f));
            endPanel = e.gameObject;
            var card = Box(e, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 560), Panel);
            fitCards.Add(card);
            endTitle = Label(card, "Title", "", 72, TextAnchor.MiddleCenter, Gold);
            endTitle.rectTransform.anchorMin = endTitle.rectTransform.anchorMax = new Vector2(0.5f, 1);
            endTitle.rectTransform.anchoredPosition = new Vector2(0, -100); endTitle.rectTransform.sizeDelta = new Vector2(800, 100);
            endBody = Label(card, "Body", "", 32, TextAnchor.UpperCenter, Color.white);
            endBody.rectTransform.anchorMin = endBody.rectTransform.anchorMax = new Vector2(0.5f, 1);
            endBody.rectTransform.anchoredPosition = new Vector2(0, -250); endBody.rectTransform.sizeDelta = new Vector2(780, 180);
            var again = Btn(card, "もう一度", new Vector2(0.5f, 0), new Vector2(-180, 90), new Vector2(320, 90), 36, () => OnRetry?.Invoke());
            again.GetComponent<Image>().color = Mats.Hex("#e23b3b");
            again.GetComponentInChildren<Text>().color = Color.white;
            Btn(card, "メニューへ", new Vector2(0.5f, 0), new Vector2(180, 90), new Vector2(320, 90), 36, () => OnMenu?.Invoke());
            endPanel.SetActive(false);
        }

        // ---------- 外から呼ぶ ----------

        public void ShowMenu(bool on)
        {
            menu.SetActive(on);
            menuButton.SetActive(!on);
            if (on) { RefreshMenu(); endPanel.SetActive(false); SetTop("", ""); SetHint(""); SetCountdown(""); }
        }

        /// <summary>試合中の表示も含めて、すべて隠す（ホームやバトル準備のとき）。</summary>
        public void HideAll()
        {
            menu.SetActive(false);
            endPanel.SetActive(false);
            menuButton.SetActive(false);
            typeBar.SetActive(false);
            SetTop("", "");
            SetHint("");
            SetCountdown("");
            message.text = "";
            messageLife = 0;
        }

        public void ShowEnd(string title, string body)
        {
            endTitle.text = title;
            endBody.text = body;
            endPanel.SetActive(true);
        }

        public void HideEnd() => endPanel.SetActive(false);

        public void SetTop(string left, string score) { topLeft.text = left; topScore.text = score; }
        public void SetHint(string s) => hint.text = s;
        public void SetCountdown(string s) => countdown.text = s;
        public void ShowTypeBar(bool on) => typeBar.SetActive(on);

        public void Message(string s, Color c, float seconds = 1.6f)
        {
            message.text = s;
            message.color = c;
            messageLife = seconds;
        }

        public void SelectType(ShotType t)
        {
            for (int i = 0; i < typeButtons.Length; i++) Mark(typeButtons[i], i == (int)t);
        }

        public void ShowReticle(bool on, Vector2 screen)
        {
            reticle.gameObject.SetActive(on);
            if (on) reticle.position = screen;
        }

        public void ShowRing(bool on, Vector2 screen, float scale, bool hit)
        {
            timingRing.gameObject.SetActive(on);
            timingTarget.gameObject.SetActive(on);
            if (!on) return;
            timingRing.position = timingTarget.position = screen;
            timingRing.localScale = Vector3.one * scale;
            timingRingImg.color = hit ? Good : Gold;
        }

        public void ShowTap(bool on, Vector2 screen)
        {
            tapMarker.gameObject.SetActive(on);
            if (on) tapMarker.position = screen;
        }

        /// <summary>画面上の点にボタンなどの UI があるか（タッチ操作と区別するため）。</summary>
        public bool OverUI(Vector2 screen)
        {
            if (EventSystem.current == null) return false;
            var data = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            foreach (var h in hits)
                if (h.gameObject.GetComponentInParent<Button>() != null || h.gameObject.name == "Card" || h.gameObject.name == "Menu" || h.gameObject.name == "End" || h.gameObject.name == "Rules")
                    return true;
            return false;
        }

        /// <summary>小さい画面（ブラウザのバーがあるスマホなど）でも、カードが画面に収まるよう縮める。</summary>
        void FitCards()
        {
            Vector2 area = root.rect.size;
            foreach (var c in fitCards)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                Vector2 sz = c.sizeDelta;
                float k = Mathf.Min(1f, (area.x - 40f) / sz.x, (area.y - 40f) / sz.y);
                c.localScale = Vector3.one * Mathf.Max(0.3f, k);
            }
        }

        void Update()
        {
            FitCards();
            if (messageLife > 0)
            {
                messageLife -= Time.deltaTime;
                var c = message.color;
                c.a = Mathf.Clamp01(messageLife / 0.35f);
                message.color = c;
                if (messageLife <= 0) message.text = "";
            }
        }

        // ---------- 部品 ----------

        RectTransform Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = c;
            return rt;
        }

        Text Label(Transform parent, string name, string s, int size, TextAnchor a, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.GetComponent<RectTransform>().SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.alignment = a; t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform rt, float l, float b, float r, float top)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(0, 1);
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, -top);
        }

        static void Shadow(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.75f);
            o.effectDistance = new Vector2(3, -3);
        }

        Image Img(Transform parent, string name, Sprite s, Color c, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(size, size);
            var im = go.GetComponent<Image>();
            im.sprite = s; im.color = c; im.raycastTarget = false;
            return im;
        }

        Button Btn(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, int fs, Action onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.12f);
            var b = go.GetComponent<Button>();
            b.onClick.AddListener(() => onClick());
            var t = Label(rt, "Text", label, fs, TextAnchor.MiddleCenter, Color.white);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return b;
        }

        static Sprite MakeCircle(bool hollow)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = hollow ? Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.07f) * 1.6f : Mathf.Clamp01((1f - d) * 30f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
