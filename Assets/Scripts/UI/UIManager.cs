using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StubbornGull
{
    /// <summary>
    /// Builds and runs every screen: HUD, dialogue, harbor, the surrender choice, title, pause,
    /// shipwreck and endings, plus off-screen markers and damage numbers. The HUD only listens to
    /// events (Observer) and never drives gameplay.
    /// Layout: 1440x810 reference, 20px screen margin, 8px grid inside panels.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        const float M = 20f;   // screen margin
        const float P = 18f;   // panel padding

        RectTransform root;
        PlayerController player;
        Camera cam;

        // HUD
        GameObject hud;
        Image hullFill, portFill, starboardFill;
        Text hullValue, ammoValue, goldValue, sailValue, respectText, fearText, chartCount, objectiveText;
        Text windFeel, windShift, speedText, hintText;
        RectTransform windArrow, headingShip, objCard, gunsCard, mapCard;
        readonly Image[] chartSlots = new Image[4];
        static readonly string[] LordOrder = { "brinehold", "ironkeep", "gullwatch", "saltspire" };
        Minimap minimap;

        // Prompt
        RectTransform promptCard, promptKey;
        Text promptText;

        // Toast
        RectTransform toastCard;
        Text toastText;
        CanvasGroup toastGroup;
        readonly Queue<string> toasts = new Queue<string>();
        float toastTimer;
        const float ToastTime = 4f;

        // Markers
        RectTransform objMarker, objArrow, markerLayer;
        Text objLabel;
        Vector2? objTarget;
        string objName;
        readonly List<RectTransform> enemyMarkers = new List<RectTransform>();

        // Damage numbers
        class Popup { public Text text; public Vector2 world; public float age; public Color color; }
        readonly List<Popup> popups = new List<Popup>();
        RectTransform popupLayer;

        // Overlays
        Image hurtFlash, fadeOverlay;
        float hurt, fadeTarget, fadeValue;

        // Dialogue
        GameObject dialogue;
        Text dlgName, dlgText, dlgInitial, dlgStep;
        Image dlgAvatar;
        Line[] dlgLines;
        int dlgIndex;
        float dlgChars;
        Action dlgDone;

        // Modals
        GameObject choicePanel, harborPanel, titlePanel, pausePanel, gameOverPanel, endingPanel, howToPanel;
        Text choiceTitle, choiceBody;
        Action choicePlunder, choiceMercy;
        Text harborTitle, harborNote, harborHull, harborShot, harborGold, repairDesc;
        Button repairButton, ammoButton;
        bool harborFreeRepair;
        Action harborLeave;
        Text goTitle, goBody;
        Action goAction;
        Text endTitle, endBody, endStats;
        Action endRestart, endQuit;
        RectTransform logo;

        public bool PauseOpen => pausePanel != null && Fader.IsOpen(pausePanel);
        public bool DialogueOpen => dialogue != null && dialogue.activeSelf;
        public bool ChoiceOpen => choicePanel != null && Fader.IsOpen(choicePanel);
        public bool HarborOpen => harborPanel != null && Fader.IsOpen(harborPanel);
        public bool GameOverOpen => gameOverPanel != null && Fader.IsOpen(gameOverPanel);

        static Vector2 TL => UIFactory.TL; static Vector2 TC => UIFactory.TC; static Vector2 TR => UIFactory.TR;
        static Vector2 ML => UIFactory.ML; static Vector2 MC => UIFactory.MC; static Vector2 MR => UIFactory.MR;
        static Vector2 BL => UIFactory.BL; static Vector2 BC => UIFactory.BC; static Vector2 BR => UIFactory.BR;

        Text L(Transform p, string text, Font f, int size, Color c, TextAnchor a, Vector2 anchor, Vector2 pos, Vector2 box, float stroke = 0f, float spacing = 1f)
            => UIFactory.Label(p, "T", text, f, size, c, a, anchor, anchor, pos, box, stroke, spacing);

        // ================================================================== build

        public void Build(PlayerController p, List<Harbor> harbors)
        {
            Instance = this;
            player = p;
            cam = Camera.main;

            var canvasGo = new GameObject("[UI]");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Theme.Reference;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            markerLayer = UIFactory.Stretch(root, "Markers");
            popupLayer = UIFactory.Stretch(root, "Popups");
            hurtFlash = UIFactory.Img(UIFactory.Stretch(root, "HurtFlash"), new Color(0.9f, 0.15f, 0.1f, 0f), SpriteLibrary.White());

            BuildHud(harbors);
            BuildMarkers();
            BuildDialogue();
            BuildChoice();
            BuildHarbor();
            BuildGameOver();
            BuildEnding();
            BuildPause();
            BuildTitle();
            fadeOverlay = UIFactory.Img(UIFactory.Stretch(root, "Fade"), new Color(0.02f, 0.04f, 0.07f, 0f), SpriteLibrary.White());

            var gm = GameManager.Instance;
            gm.GoldChanged += OnGold;
            gm.ReputationChanged += OnRep;
            gm.ChartChanged += OnChart;
            player.Health.Changed += OnHull;
            player.Health.Damaged += OnPlayerHurt;
            player.Cannons.AmmoChanged += OnAmmo;
            player.Movement.SailChanged += OnSail;
            OnGold(gm.Gold);
            OnRep(gm.Fear, gm.Respect);
            OnChart(gm.ChartPieces);
            OnHull(player.Health.Current, player.Health.Max);
            OnAmmo(player.Cannons.Ammo);
            OnSail(player.Movement.SailLevel);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.GoldChanged -= OnGold;
            gm.ReputationChanged -= OnRep;
            gm.ChartChanged -= OnChart;
        }

        // ------------------------------------------------------------------ HUD

        void BuildHud(List<Harbor> harbors)
        {
            hud = UIFactory.Stretch(root, "HUD").gameObject;
            var t = hud.transform;

            // --- Status (top-left) 300 x 152 ---
            const float W = 300f, inner = W - 2 * P;
            var ship = UIFactory.Card(t, "Status", TL, TL, new Vector2(M, -M), new Vector2(W, 152));
            L(ship, "HULL", Theme.Head, 17, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(P, -14), new Vector2(100, 22));
            hullValue = L(ship, "", Theme.Head, 18, Theme.Text, TextAnchor.MiddleRight, TR, new Vector2(-P, -14), new Vector2(140, 22));
            hullFill = UIFactory.Bar(ship, "Hull", TL, TL, new Vector2(P, -42), new Vector2(inner, 16), Theme.Green);
            float col = inner / 3f;
            ammoValue = Stat(ship, "SHOT", new Vector2(P, -68), col);
            goldValue = Stat(ship, "GOLD", new Vector2(P + col, -68), col);
            sailValue = Stat(ship, "SAIL", new Vector2(P + col * 2, -68), col);
            goldValue.color = Theme.Yellow;
            UIFactory.Divider(ship, TL, TL, new Vector2(P, -120), inner);
            respectText = L(ship, "", Theme.Head, 16, Theme.Green, TextAnchor.MiddleLeft, TL, new Vector2(P, -126), new Vector2(inner / 2, 22));
            fearText = L(ship, "", Theme.Head, 16, Theme.Red, TextAnchor.MiddleRight, TR, new Vector2(-P, -126), new Vector2(inner / 2, 22));

            // --- Objective (under status) ---
            objCard = UIFactory.Card(t, "Objective", TL, TL, new Vector2(M, -M - 152 - 14), new Vector2(W, 84));
            L(objCard, "NEXT UP", Theme.Head, 16, Theme.Yellow, TextAnchor.MiddleLeft, TL, new Vector2(P, -12), new Vector2(200, 22));
            objectiveText = L(objCard, "", Theme.Body, 17, Theme.Text, TextAnchor.UpperLeft, TL, new Vector2(P, -38), new Vector2(inner, 60), 0f, 1.1f);
            objCard.gameObject.SetActive(false);

            // --- Chart (top-centre) 300 x 48 ---
            var chart = UIFactory.Card(t, "Chart", TC, TC, new Vector2(0, -M), new Vector2(300, 48));
            L(chart, "CHART", Theme.Head, 18, Theme.Text, TextAnchor.MiddleLeft, ML, new Vector2(16, 0), new Vector2(70, 24));
            for (int i = 0; i < 4; i++)
            {
                var def = Array.Find(GameConfig.Harbors, h => h.Id == LordOrder[i]);
                var slot = UIFactory.At(chart, "Slot" + i, ML, ML, new Vector2(88 + i * 38, 0), new Vector2(30, 22));
                UIFactory.Img(slot, Theme.Ink, SpriteLibrary.RoundedRect(5), true);
                chartSlots[i] = UIFactory.Img(UIFactory.Stretch(slot, "Fill", 2.5f), Color.white, SpriteLibrary.RoundedRect(4), true);
                UIFactory.Img(UIFactory.Stretch(slot, "Edge"), Theme.WithAlpha(Theme.ColorOf(def.Color), 0.8f), SpriteLibrary.RoundedOutline(5, 2f), true);
            }
            chartCount = L(chart, "0/4", Theme.Head, 19, Theme.Text, TextAnchor.MiddleRight, MR, new Vector2(-16, 0), new Vector2(50, 24));

            // --- Wind (top-right) 190 x 222 ---
            var wind = UIFactory.Card(t, "Wind", TR, TR, new Vector2(-M, -M), new Vector2(190, 222));
            L(wind, "WIND", Theme.Head, 17, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(16, -14), new Vector2(80, 22));
            speedText = L(wind, "", Theme.Head, 17, Theme.Text, TextAnchor.MiddleRight, TR, new Vector2(-16, -14), new Vector2(100, 22));
            var dial = UIFactory.At(wind, "Dial", TC, MC, new Vector2(0, -104), new Vector2(124, 124));
            UIFactory.Img(dial, Theme.WithAlpha(Theme.Ink, 0.6f), SpriteLibrary.Circle(128, false));
            UIFactory.Img(UIFactory.At(dial, "Ring", MC, Vector2.zero, new Vector2(124, 124)), Theme.Ink, SpriteLibrary.Ring(128, 6));
            UIFactory.Img(UIFactory.At(dial, "Inner", MC, Vector2.zero, new Vector2(80, 80)), Theme.Line, SpriteLibrary.Ring(128, 3));
            L(dial, "N", Theme.Head, 15, Theme.TextMuted, TextAnchor.MiddleCenter, MC, new Vector2(0, 50), new Vector2(20, 18));
            windArrow = UIFactory.At(dial, "Arrow", MC, Vector2.zero, new Vector2(38, 98));
            UIFactory.Img(windArrow, Theme.Sea, SpriteLibrary.Arrow(64));
            headingShip = UIFactory.At(dial, "Ship", MC, Vector2.zero, new Vector2(22, 38));
            UIFactory.Img(headingShip, Color.white, SpriteLibrary.Ship(ShipColor.White, 0));
            windFeel = L(wind, "", Theme.Head, 17, Theme.Text, TextAnchor.MiddleCenter, TC, new Vector2(0, -174), new Vector2(178, 22));
            windShift = L(wind, "", Theme.Body, 14, Theme.TextMuted, TextAnchor.MiddleCenter, TC, new Vector2(0, -196), new Vector2(178, 18));

            // --- Broadsides (bottom-centre) 500 x 56 ---
            gunsCard = UIFactory.Card(t, "Guns", BC, BC, new Vector2(0, M), new Vector2(540, 56));
            UIFactory.Keycap(gunsCard, "Q", ML, ML, new Vector2(12, 1));
            L(gunsCard, "PORT", Theme.Head, 17, Theme.Text, TextAnchor.MiddleLeft, ML, new Vector2(54, 0), new Vector2(56, 22));
            portFill = UIFactory.Bar(gunsCard, "Port", ML, ML, new Vector2(108, 0), new Vector2(118, 14), Theme.Yellow);
            UIFactory.Keycap(gunsCard, "E", MR, MR, new Vector2(-12, 1));
            L(gunsCard, "STARBOARD", Theme.Head, 17, Theme.Text, TextAnchor.MiddleRight, MR, new Vector2(-54, 0), new Vector2(100, 22));
            starboardFill = UIFactory.Bar(gunsCard, "Stbd", MR, MR, new Vector2(-160, 0), new Vector2(118, 14), Theme.Yellow);

            // --- Interaction prompt (above the guns) ---
            promptCard = UIFactory.Card(t, "Prompt", BC, BC, new Vector2(0, M + 56 + 16), new Vector2(360, 50));
            promptKey = UIFactory.Keycap(promptCard, "F", ML, ML, new Vector2(10, 1));
            promptText = L(promptCard, "", Theme.Head, 20, Theme.Text, TextAnchor.MiddleLeft, ML, new Vector2(52, 0), new Vector2(600, 26));
            promptCard.gameObject.SetActive(false);

            hintText = L(t, "", Theme.Head, 17, Theme.Text, TextAnchor.MiddleCenter, BC, new Vector2(0, M + 56 + 16 + 50 + 14), new Vector2(900, 24), 1.5f);

            // --- Toast (under the chart) ---
            toastCard = UIFactory.Card(t, "Toast", TC, TC, new Vector2(0, -84), new Vector2(560, 44), null, 12, 4f);
            toastGroup = toastCard.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastText = L(toastCard, "", Theme.Head, 18, Theme.Text, TextAnchor.MiddleCenter, MC, new Vector2(0, 1), new Vector2(1000, 26));

            // --- Minimap (bottom-left) 260 x 226 ---
            mapCard = UIFactory.Card(t, "Map", BL, BL, new Vector2(M, M), new Vector2(260, 226));
            L(mapCard, "THE SALT RING", Theme.Head, 16, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(14, -12), new Vector2(220, 22));
            minimap = mapCard.gameObject.AddComponent<Minimap>();
            minimap.Build(mapCard, harbors, new Vector2(240, 180));
        }

        Text Stat(Transform parent, string label, Vector2 pos, float width)
        {
            var v = UIFactory.Label(parent, label, "", Theme.Head, 28, Theme.Text, TextAnchor.UpperLeft, TL, TL, pos, new Vector2(width, 32));
            UIFactory.Label(parent, label + "L", label, Theme.Head, 14, Theme.TextMuted, TextAnchor.UpperLeft, TL, TL, pos + new Vector2(0, -32), new Vector2(width, 18));
            return v;
        }

        void BuildMarkers()
        {
            objMarker = UIFactory.At(markerLayer, "Objective", MC, Vector2.zero, new Vector2(40, 40));
            var back = UIFactory.At(objMarker, "Back", MC, Vector2.zero, new Vector2(40, 40));
            objArrow = UIFactory.At(objMarker, "Arrow", MC, Vector2.zero, new Vector2(36, 36));
            UIFactory.Img(objArrow, Theme.Yellow, SpriteLibrary.Chevron(64));
            UIFactory.Img(back, Theme.WithAlpha(Theme.Ink, 0f), SpriteLibrary.Circle(64, false));
            objLabel = L(objMarker, "", Theme.Head, 17, Theme.Text, TextAnchor.MiddleCenter, MC, new Vector2(0, -32), new Vector2(260, 24), 2f);
            objMarker.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ dialogue

        void BuildDialogue()
        {
            var card = UIFactory.Card(root, "Dialogue", BC, BC, new Vector2(0, M), new Vector2(840, 168));
            dialogue = card.gameObject;

            var avatar = UIFactory.At(card, "Avatar", TL, TL, new Vector2(22, -22), new Vector2(60, 60));
            UIFactory.Img(UIFactory.At(avatar, "Edge", MC, Vector2.zero, new Vector2(66, 66)), Theme.Ink, SpriteLibrary.Circle(128, false));
            dlgAvatar = UIFactory.Img(UIFactory.At(avatar, "Fill", MC, Vector2.zero, new Vector2(60, 60)), Theme.Yellow, SpriteLibrary.Circle(128, false));
            dlgInitial = L(avatar, "", Theme.Logo, 32, Theme.Ink, TextAnchor.MiddleCenter, MC, new Vector2(0, -2), new Vector2(60, 60));

            dlgName = L(card, "", Theme.Head, 22, Theme.Yellow, TextAnchor.MiddleLeft, TL, new Vector2(100, -20), new Vector2(600, 28));
            dlgText = L(card, "", Theme.Body, 20, Theme.Text, TextAnchor.UpperLeft, TL, new Vector2(100, -54), new Vector2(712, 80), 0f, 1.15f);

            dlgStep = L(card, "", Theme.Head, 15, Theme.TextMuted, TextAnchor.MiddleLeft, BL, new Vector2(100, 14), new Vector2(100, 22));
            var cont = L(card, "NEXT", Theme.Head, 16, Theme.TextMuted, TextAnchor.MiddleRight, BR, new Vector2(-90, 16), new Vector2(80, 22));
            UIFactory.Keycap(card, "Space", BR, BR, new Vector2(-16, 14), 14);

            var hit = UIFactory.Img(card, new Color(0, 0, 0, 0));
            hit.raycastTarget = true;
            var click = card.gameObject.AddComponent<Button>();
            click.transition = Selectable.Transition.None;
            click.onClick.AddListener(AdvanceDialogue);
            dialogue.SetActive(false);
        }

        Color SpeakerColor(string speaker)
        {
            if (speaker == "Kesh") return Theme.Yellow;
            if (speaker == "Old Maren") return Theme.Sea;
            foreach (var h in GameConfig.Harbors)
                if (h.LordName == speaker) return Theme.ColorOf(h.Color);
            return new Color(0.75f, 0.78f, 0.84f);
        }

        // ------------------------------------------------------------------ choice

        void BuildChoice()
        {
            choicePanel = UIFactory.Modal(root, "Choice", new Vector2(760, 470), out var c);
            L(c, "SHE STRIKES HER COLOURS", Theme.Head, 17, Theme.Yellow, TextAnchor.MiddleCenter, TC, new Vector2(0, -28), new Vector2(600, 24));
            choiceTitle = L(c, "", Theme.Logo, 44, Theme.Text, TextAnchor.MiddleCenter, TC, new Vector2(0, -56), new Vector2(700, 56), 3f);
            choiceBody = L(c, "", Theme.Body, 18, Theme.TextMuted, TextAnchor.UpperCenter, TC, new Vector2(0, -122), new Vector2(640, 56), 0f, 1.15f);

            OptionCard(c, new Vector2(-174, -196), "PLUNDER", "Strip her hold, then send her to the bottom.",
                "+" + GameConfig.PlunderGold + " gold   +" + GameConfig.PlunderAmmo + " shot", "Kesh becomes feared", Theme.Red,
                () => { Fader.Hide(choicePanel); choicePlunder?.Invoke(); });
            OptionCard(c, new Vector2(174, -196), "SHOW MERCY", "Let her limp home with every sailor alive.",
                "+" + GameConfig.MercyAmmoGift + " shot   free repairs", "Kesh becomes respected", Theme.Green,
                () => { Fader.Hide(choicePanel); choiceMercy?.Invoke(); });
        }

        void OptionCard(Transform parent, Vector2 pos, string title, string desc, string reward, string rep, Color accent, UnityEngine.Events.UnityAction onClick)
        {
            var rt = UIFactory.Card(parent, "Option", TC, TC, pos, new Vector2(328, 228), Theme.PanelRaised, 14, 5f);
            var hit = UIFactory.Img(rt, new Color(0, 0, 0, 0));
            hit.raycastTarget = true;
            var fill = rt.Find("Fill").GetComponent<Image>();
            fill.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Theme.PanelRaised;
            cb.highlightedColor = new Color(0.22f, 0.3f, 0.47f);
            cb.pressedColor = new Color(0.12f, 0.17f, 0.28f);
            cb.selectedColor = Theme.PanelRaised;
            btn.colors = cb;
            btn.targetGraphic = fill;

            UIFactory.Img(UIFactory.At(rt, "Accent", TL, TL, new Vector2(0, 0), new Vector2(328, 8)), accent, SpriteLibrary.White());
            var t = L(rt, title, Theme.Logo, 30, accent, TextAnchor.MiddleLeft, TL, new Vector2(20, -26), new Vector2(290, 38), 2f);
            L(rt, desc, Theme.Body, 17, Theme.Text, TextAnchor.UpperLeft, TL, new Vector2(20, -74), new Vector2(290, 48), 0f, 1.1f);
            UIFactory.Divider(rt, TL, TL, new Vector2(20, -134), 288);
            L(rt, reward, Theme.Head, 19, Theme.Yellow, TextAnchor.MiddleLeft, TL, new Vector2(20, -146), new Vector2(290, 26));
            L(rt, rep, Theme.Head, 17, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(20, -180), new Vector2(290, 24));
            rt.gameObject.AddComponent<ButtonFx>().Init(btn, t, accent);
            btn.onClick.AddListener(() => AudioManager.Play(Sfx.Click));
            btn.onClick.AddListener(onClick);
        }

        // ------------------------------------------------------------------ harbor

        void BuildHarbor()
        {
            harborPanel = UIFactory.Modal(root, "Harbor", new Vector2(680, 500), out var c);
            const float pad = 32f, inner = 680 - 2 * pad;
            L(c, "HARBOR", Theme.Head, 17, Theme.Yellow, TextAnchor.MiddleLeft, TL, new Vector2(pad, -26), new Vector2(300, 24));
            harborTitle = L(c, "", Theme.Logo, 46, Theme.Text, TextAnchor.MiddleLeft, TL, new Vector2(pad, -52), new Vector2(inner, 56), 3f);
            harborNote = L(c, "", Theme.Body, 17, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(pad, -114), new Vector2(inner, 24));

            float col = inner / 3f;
            harborHull = HarborStat(c, "HULL", new Vector2(pad, -152));
            harborShot = HarborStat(c, "SHOT", new Vector2(pad + col, -152));
            harborGold = HarborStat(c, "GOLD", new Vector2(pad + col * 2, -152));
            UIFactory.Divider(c, TL, TL, new Vector2(pad, -222), inner);

            L(c, "Repair the hull", Theme.Head, 22, Theme.Text, TextAnchor.MiddleLeft, TL, new Vector2(pad, -240), new Vector2(400, 28));
            repairDesc = L(c, "", Theme.Body, 16, Theme.TextMuted, TextAnchor.MiddleLeft, TL, new Vector2(pad, -270), new Vector2(400, 22));
            repairButton = UIFactory.Button(c, "Repair", TR, TR, new Vector2(-pad, -238), new Vector2(180, 52),
                () => { if (GameFlow.Instance.BuyRepair(harborFreeRepair)) RefreshHarbor(); }, UIFactory.ButtonStyle.Secondary, 19);

            L(c, "Buy cannonballs", Theme.Head, 22, Theme.Text, TextAnchor.MiddleLeft, TL, new Vector2(pad, -316), new Vector2(400, 28));
            L(c, GameConfig.AmmoPackSize + " shot per crate. The hold carries " + GameConfig.MaxAmmo + ".", Theme.Body, 16, Theme.TextMuted,
                TextAnchor.MiddleLeft, TL, new Vector2(pad, -346), new Vector2(400, 22));
            ammoButton = UIFactory.Button(c, GameConfig.AmmoPackCost + " gold", TR, TR, new Vector2(-pad, -314), new Vector2(180, 52),
                () => { if (GameFlow.Instance.BuyAmmo()) RefreshHarbor(); }, UIFactory.ButtonStyle.Secondary, 19);

            UIFactory.Button(c, "Set sail", BC, BC, new Vector2(0, pad), new Vector2(inner, 58),
                () => { Fader.Hide(harborPanel); harborLeave?.Invoke(); }, UIFactory.ButtonStyle.Primary, 24);
        }

        Text HarborStat(Transform parent, string label, Vector2 pos)
        {
            L(parent, label, Theme.Head, 15, Theme.TextMuted, TextAnchor.MiddleLeft, TL, pos, new Vector2(200, 20));
            return L(parent, "", Theme.Head, 32, Theme.Text, TextAnchor.MiddleLeft, TL, pos + new Vector2(0, -22), new Vector2(200, 40));
        }

        // ------------------------------------------------------------------ shipwreck, ending, pause, title

        void BuildGameOver()
        {
            gameOverPanel = UIFactory.Modal(root, "GameOver", new Vector2(620, 340), out var c);
            L(c, "SHIPWRECKED", Theme.Head, 18, Theme.Red, TextAnchor.MiddleCenter, TC, new Vector2(0, -28), new Vector2(400, 24));
            goTitle = L(c, "", Theme.Logo, 40, Theme.Text, TextAnchor.MiddleCenter, TC, new Vector2(0, -56), new Vector2(580, 52), 3f);
            goBody = L(c, "", Theme.Body, 18, Theme.TextMuted, TextAnchor.UpperCenter, TC, new Vector2(0, -124), new Vector2(520, 80), 0f, 1.15f);
            UIFactory.Button(c, "Patch her up & sail", BC, BC, new Vector2(0, 32), new Vector2(360, 58), () => PressGameOver(), UIFactory.ButtonStyle.Primary, 22);
        }

        void BuildEnding()
        {
            endingPanel = UIFactory.Modal(root, "Ending", new Vector2(860, 580), out var c);
            L(c, "THE END", Theme.Head, 18, Theme.Yellow, TextAnchor.MiddleCenter, TC, new Vector2(0, -30), new Vector2(400, 24));
            endTitle = L(c, "", Theme.Logo, 64, Theme.Yellow, TextAnchor.MiddleCenter, TC, new Vector2(0, -58), new Vector2(800, 80), 4f);
            endBody = L(c, "", Theme.Body, 19, Theme.Text, TextAnchor.UpperCenter, TC, new Vector2(0, -160), new Vector2(740, 220), 0f, 1.2f);
            UIFactory.Divider(c, BC, BC, new Vector2(0, 136), 780);
            endStats = L(c, "", Theme.Head, 18, Theme.TextMuted, TextAnchor.MiddleCenter, BC, new Vector2(0, 102), new Vector2(800, 24));
            UIFactory.Button(c, "Sail again", BC, BC, new Vector2(-110, 32), new Vector2(200, 56), () => endRestart?.Invoke(), UIFactory.ButtonStyle.Primary);
            UIFactory.Button(c, "Quit", BC, BC, new Vector2(110, 32), new Vector2(200, 56), () => endQuit?.Invoke(), UIFactory.ButtonStyle.Secondary);
        }

        static readonly (string key, string what)[] Controls =
        {
            ("W / S", "Raise or lower the sail"),
            ("A / D", "Steer (the ship never stops)"),
            ("Q", "Fire the port (left) broadside"),
            ("E", "Fire the starboard (right) broadside"),
            ("F", "Dock, or board a beaten ship"),
            ("Wheel", "Zoom in and out"),
            ("Esc", "Pause"),
        };

        const string Rules =
            "Sail with the wind (blue arrow) to fly. Into it, you crawl.\n\n" +
            "Cannons only fire sideways, so swing alongside. The gold lines light up when a broadside will hit.\n\n" +
            "Beat a Lord's guardian, choose plunder or mercy, then dock to claim that piece of the chart.";

        void ControlsTable(Transform parent, Vector2 origin)
        {
            for (int i = 0; i < Controls.Length; i++)
            {
                float y = origin.y - i * 40f;
                var (key, what) = Controls[i];
                UIFactory.Keycap(parent, key, TL, TL, new Vector2(origin.x, y), 15);
                L(parent, what, Theme.Body, 17, Theme.Text, TextAnchor.MiddleLeft, TL, new Vector2(origin.x + 96, y), new Vector2(300, 32));
            }
        }

        void HowToContent(RectTransform c, string eyebrow, string title)
        {
            L(c, eyebrow, Theme.Head, 17, Theme.Yellow, TextAnchor.MiddleLeft, TL, new Vector2(36, -28), new Vector2(300, 24));
            L(c, title, Theme.Logo, 40, Theme.Text, TextAnchor.MiddleLeft, TL, new Vector2(36, -54), new Vector2(740, 50), 3f);
            ControlsTable(c, new Vector2(36, -122));
            var rules = UIFactory.Card(c, "Rules", TR, TR, new Vector2(-36, -122), new Vector2(330, 272), Theme.PanelRaised, 12, 0f);
            L(rules, Rules, Theme.Body, 16, Theme.Text, TextAnchor.UpperLeft, TL, new Vector2(18, -16), new Vector2(294, 240), 0f, 1.15f);
        }

        void BuildPause()
        {
            pausePanel = UIFactory.Modal(root, "Pause", new Vector2(800, 500), out var c);
            HowToContent(c, "PAUSED", "Hold your course");
            UIFactory.Button(c, "Resume", BL, BL, new Vector2(36, 32), new Vector2(180, 54), () => GameFlow.Instance.Resume(), UIFactory.ButtonStyle.Primary);
            UIFactory.Button(c, "Restart", BL, BL, new Vector2(232, 32), new Vector2(160, 54), () => GameFlow.Instance.Restart(), UIFactory.ButtonStyle.Secondary);
            UIFactory.Button(c, "Quit", BR, BR, new Vector2(-36, 32), new Vector2(120, 54), () => GameFlow.Instance.Quit(), UIFactory.ButtonStyle.Ghost);
        }

        void BuildTitle()
        {
            var screen = UIFactory.Stretch(root, "Title");
            titlePanel = screen.gameObject;
            UIFactory.Img(screen, new Color(0.03f, 0.06f, 0.12f, 0.35f), SpriteLibrary.White()).raycastTarget = true;
            var bottom = UIFactory.Rect(screen, "Shade", Vector2.zero, new Vector2(1, 0.55f), BC, Vector2.zero, Vector2.zero);
            UIFactory.Img(bottom, new Color(0.03f, 0.06f, 0.12f, 0.85f), SpriteLibrary.GradientV());

            // Logo: tilted, ink-outlined, two sizes.
            logo = UIFactory.At(screen, "Logo", MC, new Vector2(0, 150), new Vector2(900, 240));
            logo.localRotation = Quaternion.Euler(0, 0, 4f);
            L(logo, "THE STUBBORN", Theme.Logo, 60, Theme.Text, TextAnchor.MiddleCenter, TC, new Vector2(0, -10), new Vector2(900, 70), 5f);
            L(logo, "GULL", Theme.Logo, 150, Theme.Yellow, TextAnchor.MiddleCenter, TC, new Vector2(0, -64), new Vector2(900, 170), 7f);

            L(screen, "Four Lords. One torn sea chart. What kind of captain will you be?", Theme.Head, 22, Theme.Text,
                TextAnchor.MiddleCenter, MC, new Vector2(0, -12), new Vector2(900, 30), 2f);

            UIFactory.Button(screen, "Set sail", MC, MC, new Vector2(0, -92), new Vector2(280, 64), () => GameFlow.Instance.StartNewGame(), UIFactory.ButtonStyle.Primary, 28);
            UIFactory.Button(screen, "How to play", MC, MC, new Vector2(0, -170), new Vector2(280, 54), () => Fader.Show(howToPanel), UIFactory.ButtonStyle.Secondary, 21);
            UIFactory.Button(screen, "Quit", MC, MC, new Vector2(0, -234), new Vector2(280, 44), () => GameFlow.Instance.Quit(), UIFactory.ButtonStyle.Ghost, 19);

            L(screen, "Art: Kenney Pirate Pack (CC0)   Type: Luckiest Guy, Lilita One, Varela Round", Theme.Body, 14, Theme.TextMuted,
                TextAnchor.MiddleLeft, BL, new Vector2(M, 16), new Vector2(800, 20));
            L(screen, "EC-334 Game Design & Development", Theme.Body, 14, Theme.TextMuted, TextAnchor.MiddleRight, BR, new Vector2(-M, 16), new Vector2(500, 20));

            howToPanel = UIFactory.Modal(screen, "HowTo", new Vector2(800, 500), out var c);
            HowToContent(c, "HOW TO PLAY", "Wind, broadsides, choices");
            UIFactory.Button(c, "Got it", BR, BR, new Vector2(-36, 32), new Vector2(160, 54), () => Fader.Hide(howToPanel), UIFactory.ButtonStyle.Primary);
        }

        // ================================================================== public API

#if AUTOPILOT
        // Read-only hooks for the demo autopilot (separate build only).
        public bool DialogueTyping => dialogue.activeSelf && dlgChars < dlgLines[dlgIndex].Text.Length;
        public int DialogueLineLength => dialogue.activeSelf ? dlgLines[dlgIndex].Text.Length : 0;
        public bool CanRepair => HarborOpen && repairButton.interactable;
        public bool CanBuyAmmo => HarborOpen && ammoButton.interactable;
        public void ClickRepair() { if (CanRepair) repairButton.onClick.Invoke(); }
        public void ClickBuyAmmo() { if (CanBuyAmmo) ammoButton.onClick.Invoke(); }
#endif

        public void ShowTitle() { titlePanel.SetActive(true); hud.SetActive(false); }
        public void HideTitle() { titlePanel.SetActive(false); hud.SetActive(true); }

        public void ShowDialogue(Line[] lines, Action done)
        {
            dlgLines = lines;
            dlgIndex = 0;
            dlgDone = done;
            dialogue.SetActive(true);
            ShowLine();
        }

        void ShowLine()
        {
            var l = dlgLines[dlgIndex];
            dlgName.text = l.Speaker;
            dlgInitial.text = string.IsNullOrEmpty(l.Speaker) ? "" : l.Speaker.Substring(0, 1);
            var c = SpeakerColor(l.Speaker);
            dlgAvatar.color = c;
            dlgName.color = c;
            dlgText.text = "";
            dlgChars = 0;
            dlgStep.text = (dlgIndex + 1) + " / " + dlgLines.Length;
        }

        public void AdvanceDialogue()
        {
            if (!dialogue.activeSelf) return;
            var full = dlgLines[dlgIndex].Text;
            if (dlgChars < full.Length) { dlgChars = full.Length; dlgText.text = full; return; }
            AudioManager.Play(Sfx.Click);
            dlgIndex++;
            if (dlgIndex >= dlgLines.Length)
            {
                dialogue.SetActive(false);
                var d = dlgDone;
                dlgDone = null;
                d?.Invoke();
                return;
            }
            ShowLine();
        }

        public void ShowChoice(string title, string body, Action plunder, Action mercy)
        {
            choiceTitle.text = title.ToUpperInvariant();
            choiceBody.text = body;
            choicePlunder = plunder;
            choiceMercy = mercy;
            Fader.Show(choicePanel);
        }

        public void PickChoice(bool mercy)
        {
            Fader.Hide(choicePanel);
            if (mercy) choiceMercy?.Invoke(); else choicePlunder?.Invoke();
        }

        public void ShowHarbor(Harbor h, bool freeRepair, Action onLeave)
        {
            harborFreeRepair = freeRepair;
            harborLeave = onLeave;
            harborTitle.text = h.Def.IslandName.ToUpperInvariant();
            harborNote.text = h.Def.Id == GameConfig.HomeHarborId
                ? "Home. Old Maren keeps the shop and asks no tithe."
                : freeRepair ? "You spared their guardian. The carpenters work for free here."
                             : "The dockhands work for coin, and they don't smile.";
            Fader.Show(harborPanel);
            RefreshHarbor();
        }

        public void LeaveHarbor()
        {
            Fader.Hide(harborPanel);
            harborLeave?.Invoke();
        }

        void RefreshHarbor()
        {
            var hp = player.Health;
            var gm = GameManager.Instance;
            harborHull.text = Mathf.CeilToInt(hp.Current) + " / " + Mathf.CeilToInt(hp.Max);
            harborHull.color = hp.Fraction < 0.35f ? Theme.Red : Theme.Text;
            harborShot.text = player.Cannons.Ammo + " / " + GameConfig.MaxAmmo;
            harborGold.text = gm.Gold.ToString();
            harborGold.color = Theme.Yellow;
            repairDesc.text = harborFreeRepair ? "The carpenters patch everything for free." : "+10 hull per repair.";
            UIFactory.SetButtonText(repairButton, harborFreeRepair ? "Repair free" : GameConfig.RepairCostPer10Hull + " gold");
            repairButton.interactable = hp.Current < hp.Max - 0.5f && (harborFreeRepair || gm.Gold >= GameConfig.RepairCostPer10Hull);
            ammoButton.interactable = player.Cannons.Ammo < GameConfig.MaxAmmo && gm.Gold >= GameConfig.AmmoPackCost;
        }

        public void ShowGameOver(string title, string body, Action onContinue)
        {
            goTitle.text = title.ToUpperInvariant();
            goBody.text = body;
            goAction = onContinue;
            Fader.Show(gameOverPanel);
        }

        public void PressGameOver()
        {
            Fader.Hide(gameOverPanel);
            var a = goAction;
            goAction = null;
            a?.Invoke();
        }

        public void ShowEnding(string title, string body, string stats, Action restart, Action quit)
        {
            hud.SetActive(false);
            endTitle.text = title;
            endBody.text = body;
            endStats.text = stats;
            endRestart = restart;
            endQuit = quit;
            Fader.Show(endingPanel);
        }

        public void ShowPause(bool on) { if (on) Fader.Show(pausePanel); else Fader.Hide(pausePanel); }

        /// <summary>Prompt text; a leading "[F]" becomes a key cap.</summary>
        public void SetPrompt(string text)
        {
            if (string.IsNullOrEmpty(text)) { promptCard.gameObject.SetActive(false); return; }
            string key = null;
            if (text.StartsWith("[") && text.IndexOf(']') > 0)
            {
                key = text.Substring(1, text.IndexOf(']') - 1);
                text = text.Substring(text.IndexOf(']') + 1).Trim();
            }
            promptCard.gameObject.SetActive(true);
            promptKey.gameObject.SetActive(key != null);
            promptText.text = text;
            promptText.color = key != null ? Theme.Text : Theme.Red;
            float x = key != null ? 54f : 20f;
            promptText.rectTransform.anchoredPosition = new Vector2(x, 0);
            float w = promptText.preferredWidth;
            promptText.rectTransform.sizeDelta = new Vector2(w + 4f, 26f);
            promptCard.sizeDelta = new Vector2(Mathf.Clamp(x + w + 22f, 160f, 1200f), 50f);
        }

        public void SetHint(string text) { hintText.text = text ?? ""; }

        public void SetObjective(string text, Vector2? target, string targetName)
        {
            text = text ?? "";
            if (objectiveText.text != text)
            {
                objectiveText.text = text;
                objCard.gameObject.SetActive(text.Length > 0);
                objCard.sizeDelta = new Vector2(300, 38 + Mathf.Max(22f, objectiveText.preferredHeight) + 16);
            }
            objTarget = target;
            objName = targetName;
        }

        public void Toast(string msg)
        {
            if (toasts.Count > 3) toasts.Dequeue();
            toasts.Enqueue(msg);
            if (toastTimer <= 0f) NextToast();
        }

        void NextToast()
        {
            if (toasts.Count == 0) return;
            toastText.text = toasts.Dequeue();
            toastCard.sizeDelta = new Vector2(Mathf.Min(1100f, toastText.preferredWidth + 48f), 44f);
            toastTimer = ToastTime;
        }

        public void Fade(bool toDark) { fadeTarget = toDark ? 1f : 0f; }

        /// <summary>Start fully dark and ease back in.</summary>
        public void FadeIn() { fadeValue = 1f; fadeTarget = 0f; }

        public void DamagePopup(Vector2 world, float amount, bool onPlayer)
        {
            Popup p = popups.Find(x => !x.text.gameObject.activeSelf);
            if (p == null)
            {
                p = new Popup { text = UIFactory.Label(popupLayer, "Dmg", "", Theme.Logo, 28, Color.white, TextAnchor.MiddleCenter, MC, MC, Vector2.zero, new Vector2(120, 36), 2.5f) };
                popups.Add(p);
            }
            p.text.gameObject.SetActive(true);
            p.text.text = "-" + Mathf.RoundToInt(amount);
            p.color = onPlayer ? Theme.Red : Theme.Yellow;
            p.world = world + new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.15f, 0.2f));
            p.age = 0f;
        }

        // ================================================================== observers

        void OnGold(int g)
        {
            goldValue.text = g.ToString();
            if (harborPanel != null && harborPanel.activeSelf) RefreshHarbor();
        }

        void OnRep(int fear, int respect)
        {
            respectText.text = "RESPECT  " + respect;
            fearText.text = "FEAR  " + fear;
        }

        void OnChart(int count)
        {
            chartCount.text = count + "/4";
            var gm = GameManager.Instance;
            for (int i = 0; i < 4; i++)
            {
                var def = Array.Find(GameConfig.Harbors, h => h.Id == LordOrder[i]);
                chartSlots[i].color = gm.HasPiece(LordOrder[i]) ? Theme.ColorOf(def.Color) : new Color(0, 0, 0, 0);
            }
        }

        void OnHull(float cur, float max)
        {
            float f = max <= 0 ? 0 : cur / max;
            UIFactory.SetFill(hullFill, f);
            hullFill.color = f > 0.5f ? Theme.Green : f > 0.25f ? Theme.Yellow : Theme.Red;
            hullValue.text = Mathf.CeilToInt(cur) + " / " + Mathf.CeilToInt(max);
        }

        void OnPlayerHurt(float amount, Vector2 at) { hurt = Mathf.Min(1f, hurt + amount / 25f); }

        void OnAmmo(int a)
        {
            ammoValue.text = a < 0 ? "-" : a.ToString();
            ammoValue.color = a == 0 ? Theme.Red : a < 10 ? Theme.Yellow : Theme.Text;
        }

        void OnSail(int level)
        {
            sailValue.text = level == 0 ? "Furled" : level == 1 ? "Half" : level == 2 ? "Most" : "Full";
        }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (titlePanel.activeSelf && logo != null)
                logo.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 1.6f) * 0.015f);

            if (dialogue.activeSelf)
            {
                var full = dlgLines[dlgIndex].Text;
                if (dlgChars < full.Length)
                {
                    dlgChars = Mathf.Min(full.Length, dlgChars + dt * 70f);
                    dlgText.text = full.Substring(0, Mathf.FloorToInt(dlgChars));
                }
                var kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
                    AdvanceDialogue();
            }

            if (toastTimer > 0f)
            {
                toastTimer -= dt;
                float inT = Mathf.Clamp01((ToastTime - toastTimer) / 0.22f);
                float outT = Mathf.Clamp01(toastTimer / 0.3f);
                toastGroup.alpha = Mathf.Min(inT, outT);
                float e = 1f - (1f - inT) * (1f - inT);
                toastCard.anchoredPosition = new Vector2(0, Mathf.Lerp(-70f, -84f, e));
                if (toastTimer <= 0f) NextToast();
            }

            hurt = Mathf.Max(0f, hurt - dt * 2.5f);
            hurtFlash.color = new Color(0.9f, 0.15f, 0.1f, hurt * 0.18f);
            fadeValue = Mathf.MoveTowards(fadeValue, fadeTarget, dt * 2.2f);
            fadeOverlay.color = new Color(0.02f, 0.04f, 0.07f, fadeValue);
            fadeOverlay.raycastTarget = fadeValue > 0.5f;

            UpdatePopups(dt);

            bool playing = GameFlow.Instance != null && GameFlow.Instance.State == GameState.Playing;
            bool talking = dialogue.activeSelf;
            popupLayer.gameObject.SetActive(playing);
            gunsCard.gameObject.SetActive(!talking);
            mapCard.gameObject.SetActive(!talking);
            hintText.enabled = !talking;
            if (player == null || !hud.activeSelf || !playing) { objMarker.gameObject.SetActive(false); HideEnemyMarkers(0); return; }

            float pr = player.Cannons.ReloadProgress(Side.Port), sr = player.Cannons.ReloadProgress(Side.Starboard);
            UIFactory.SetFill(portFill, pr);
            UIFactory.SetFill(starboardFill, sr);
            portFill.color = pr >= 1f ? Theme.Yellow : Theme.TextMuted;
            starboardFill.color = sr >= 1f ? Theme.Yellow : Theme.TextMuted;

            var wind = WindSystem.Instance;
            if (wind != null)
            {
                windArrow.localRotation = Quaternion.Euler(0, 0, wind.Angle - 90f);
                headingShip.localRotation = Quaternion.Euler(0, 0, player.transform.eulerAngles.z);
                float f = player.Movement.WindFactor;
                windFeel.text = f > 1.05f ? "Wind behind you" : f > 0.75f ? "Wind abeam" : f > 0.5f ? "Close-hauled" : "Into the wind";
                windFeel.color = f > 0.75f ? Theme.Green : f > 0.5f ? Theme.Yellow : Theme.Red;
                windShift.text = "Shifts in " + Mathf.CeilToInt(wind.TimeToNextChange) + "s";
            }
            speedText.text = (player.Movement.Body.linearVelocity.magnitude * 2f).ToString("0.0") + " kn";

            UpdateObjectiveMarker();
            UpdateEnemyMarkers();
        }

        void UpdatePopups(float dt)
        {
            if (cam == null) return;
            foreach (var p in popups)
            {
                if (!p.text.gameObject.activeSelf) continue;
                p.age += dt;
                if (p.age > 0.9f) { p.text.gameObject.SetActive(false); continue; }
                Vector3 sp = cam.WorldToScreenPoint(p.world + Vector2.up * (0.6f + p.age * 0.9f));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(popupLayer, sp, null, out Vector2 local);
                p.text.rectTransform.anchoredPosition = local;
                var c = p.color; c.a = 1f - Mathf.Clamp01((p.age - 0.5f) / 0.4f);
                p.text.color = c;
                float s = p.age < 0.1f ? Mathf.Lerp(1.6f, 1f, p.age / 0.1f) : 1f;
                p.text.rectTransform.localScale = new Vector3(s, s, 1);
            }
        }

        bool ToEdge(Vector2 world, float margin, out Vector2 local, out float angle)
        {
            Vector3 vp = cam.WorldToViewportPoint(world);
            Vector2 size = markerLayer.rect.size;
            Vector2 p = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
            bool onScreen = vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.06f && vp.y < 0.94f;
            angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg - 90f;
            if (!onScreen)
            {
                // Keep clear of the HUD panels along the top and bottom edges.
                // Clear play area between the HUD columns (status/map on the left, wind on the right).
                float hx = size.x * 0.5f - (p.x < 0 ? 340f : 230f) - (margin - 40f) * 0.25f;
                float hy = size.y * 0.5f - (p.y > 0 ? 110f : 120f);
                float k = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(p.x)), hy / Mathf.Max(0.001f, Mathf.Abs(p.y)));
                p *= k;
            }
            local = p;
            return onScreen;
        }

        void UpdateObjectiveMarker()
        {
            if (objTarget == null || cam == null) { objMarker.gameObject.SetActive(false); return; }
            bool on = ToEdge(objTarget.Value, 80f, out var local, out float ang);
            objMarker.gameObject.SetActive(true);
            float bob = on ? Mathf.Sin(Time.unscaledTime * 3f) * 5f : 0f;
            objMarker.anchoredPosition = on ? local + new Vector2(0, 100 + bob) : local;
            objArrow.localRotation = Quaternion.Euler(0, 0, on ? 180f : ang);
            objLabel.gameObject.SetActive(!on);
            if (!on)
            {
                float dist = Vector2.Distance(player.transform.position, objTarget.Value);
                objLabel.text = objName + "  " + Mathf.RoundToInt(dist * 10f) + "m";
                objLabel.rectTransform.anchoredPosition = -(Vector2)(Quaternion.Euler(0, 0, ang) * Vector2.up) * 36f;
            }
        }

        void UpdateEnemyMarkers()
        {
            int i = 0;
            Vector2 pp = player.transform.position;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.State == EnemyState.Sunk || e.State == EnemyState.Leaving || e.State == EnemyState.Patrol) continue;
                if (Vector2.Distance(pp, e.transform.position) > 26f) continue;
                if (ToEdge(e.transform.position, 40f, out var local, out float ang)) continue;
                if (i >= enemyMarkers.Count)
                {
                    var m = UIFactory.At(markerLayer, "Enemy", MC, Vector2.zero, new Vector2(24, 24));
                    UIFactory.Img(m, Theme.Red, SpriteLibrary.Chevron(64));
                    enemyMarkers.Add(m);
                }
                var mk = enemyMarkers[i++];
                mk.gameObject.SetActive(true);
                mk.anchoredPosition = local;
                mk.localRotation = Quaternion.Euler(0, 0, ang);
                mk.GetComponent<Image>().color = e.IsGuardian ? Theme.ColorOf(e.Harbor.Color) : Theme.Red;
            }
            HideEnemyMarkers(i);
        }

        void HideEnemyMarkers(int from)
        {
            for (int j = from; j < enemyMarkers.Count; j++) enemyMarkers[j].gameObject.SetActive(false);
        }
    }
}
