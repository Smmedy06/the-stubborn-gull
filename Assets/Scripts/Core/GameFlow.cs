using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace StubbornGull
{
    public enum GameState { Title, Playing, Dialogue, Menu, GameOver, Ending }

    /// <summary>
    /// Scene-level game flow: title, intro, docking, the mercy-or-plunder choice, sinking and
    /// respawning, the reef and the endings. Progress values live in GameManager.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public static GameFlow Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Title;
        public event Action<GameState> StateChanged;

        public PlayerController Player { get; private set; }
        public CameraFollow Cam { get; private set; }
        public UIManager UI { get; private set; }
        public readonly List<Harbor> Harbors = new List<Harbor>();
        public readonly List<PatrolZone> Zones = new List<PatrolZone>();

        Harbor zoneHarbor;          // harbor dock zone the player is inside
        EnemyAI surrendered;        // guardian waiting for the player's decision
        bool reefMessageShown;
        bool windHintShown;
        float hintTimer;

        GameManager GM => GameManager.Instance;

        public void Init(PlayerController player, CameraFollow cam, UIManager ui, List<Harbor> harbors, List<PatrolZone> zones)
        {
            Instance = this;
            Player = player;
            Cam = cam;
            UI = ui;
            Harbors.AddRange(harbors);
            Zones.AddRange(zones);

            player.Health.Died += OnPlayerDied;
            WindSystem.Instance.WindShifting += OnWindShifting;

            foreach (var h in Harbors)
            {
                if (!h.Def.HasGuardian) continue;
                var g = EnemyFactory.Spawn(EnemyKind.Guardian, h.GuardianHome, h.Def, h.GuardianHome, 5f);
                g.Surrendered += OnGuardianSurrendered;
                g.Sunk += OnGuardianSunk;
                h.Guardian = g;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        public void SetState(GameState s)
        {
            State = s;
            Time.timeScale = (s == GameState.Playing || s == GameState.Title) ? 1f : 0f;
            if (s != GameState.Playing && UI != null) UI.SetPrompt(null);
            StateChanged?.Invoke(s);
        }

        // ------------------------------------------------------------------ start

        public void StartNewGame(bool skipIntro = false)
        {
            GM.NewGame();
            UI.HideTitle();
            Cam.Drift = false;
            UI.FadeIn();
            Player.Controllable = true;
            if (skipIntro) { BeginSailing(); return; }
            SetState(GameState.Dialogue);
            UI.ShowDialogue(GameConfig.IntroLines, BeginSailing);
        }

        void BeginSailing()
        {
            SetState(GameState.Playing);
            hintTimer = 0f;
            UI.SetHint("W / S  sail     A / D  steer     Q / E  fire broadsides     F  dock or board     Esc  all controls");
            ShowToast("Raise the sail with W. Follow the gold marker to your first Lord.");
        }

        void Update()
        {
            if (State == GameState.Playing)
            {
                GM.PlayTime += Time.deltaTime;
                hintTimer += Time.deltaTime;
                if (hintTimer > 25f) UI.SetHint(null);
                UpdatePrompt();
                UpdateObjective();
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing) { SetState(GameState.Menu); UI.ShowPause(true); }
                else if (State == GameState.Menu && UI.PauseOpen) Resume();
            }
        }

        public void Resume()
        {
            UI.ShowPause(false);
            SetState(GameState.Playing);
        }

        void UpdatePrompt()
        {
            string prompt = null;
            if (surrendered != null && Vector2.Distance(surrendered.transform.position, Player.transform.position) < 6f)
                prompt = "[F]  Board " + surrendered.Harbor.GuardianName;
            else if (zoneHarbor != null)
                prompt = zoneHarbor.Locked
                    ? zoneHarbor.Def.IslandName + " harbor is chained shut. Beat " + zoneHarbor.Def.GuardianName + " first."
                    : "[F]  Dock at " + zoneHarbor.Def.IslandName;
            UI.SetPrompt(prompt);
        }

        public void ShowToast(string msg) => UI.Toast(msg);

        /// <summary>One clear next step at all times, with a world marker to steer toward.</summary>
        void UpdateObjective()
        {
            Vector2 pp = Player.transform.position;
            if (surrendered != null)
            {
                UI.SetObjective("Sail alongside " + surrendered.Harbor.GuardianName + " and press F to decide her fate.",
                    surrendered.transform.position, "Board");
                return;
            }
            if (GM.ChartPieces >= 4)
            {
                UI.SetObjective("The chart is whole. Slip through the gap in the Undertow Reef, far to the north.",
                    GameConfig.ReefCenter + Vector2.down * (GameConfig.ReefRadius + 1f), "Undertow Reef");
                return;
            }
            foreach (var h in Harbors)
                if (h.Def.HasGuardian && GM.IsHarborOpen(h.Def.Id) && !GM.HasPiece(h.Def.Id))
                {
                    UI.SetObjective("Dock at " + h.Def.IslandName + " to claim the Lord's piece of the chart.", h.DockPoint, h.Def.IslandName);
                    return;
                }
            Harbor best = null;
            float bestD = float.MaxValue;
            foreach (var h in Harbors)
            {
                if (!h.Def.HasGuardian || !h.Locked) continue;
                float d = Vector2.Distance(pp, h.GuardianHome);
                if (d < bestD) { bestD = d; best = h; }
            }
            if (best == null) { UI.SetObjective("", null, null); return; }
            Vector2 at = best.Guardian != null && best.Guardian.gameObject.activeInHierarchy ? (Vector2)best.Guardian.transform.position : best.GuardianHome;
            string extra = Player.Health.Fraction < 0.3f ? " Your hull is weak: repair at a harbor first." : "";
            UI.SetObjective("Defeat " + best.Def.GuardianName + ", who guards " + best.Def.IslandName + "." + extra, at, best.Def.GuardianName);
        }

        void OnWindShifting(float angle)
        {
            if (State != GameState.Playing) return;
            AudioManager.Play(Sfx.Wind);
            if (!windHintShown)
            {
                windHintShown = true;
                ShowToast("The wind is shifting! Watch the wind arrow: sailing with it is fast, into it is slow.");
            }
            else ShowToast("The wind turns " + WindSystem.CompassName(angle) + "-ward.");
        }

        // ------------------------------------------------------------------ interaction & docking

        public void EnterHarborZone(Harbor h) { zoneHarbor = h; }
        public void ExitHarborZone(Harbor h) { if (zoneHarbor == h) zoneHarbor = null; }

        public void TryInteract()
        {
            if (State != GameState.Playing) return;
            if (surrendered != null && Vector2.Distance(surrendered.transform.position, Player.transform.position) < 6f)
            {
                OpenChoice(surrendered);
                return;
            }
            if (zoneHarbor != null) Dock(zoneHarbor);
        }

        void Dock(Harbor h)
        {
            if (h.Locked)
            {
                ShowToast("The harbor chain is up. Beat " + h.Def.GuardianName + " first.");
                AudioManager.Play(Sfx.Fail);
                return;
            }
            Player.Movement.SetSail(0);
            GM.LastHarborId = h.Def.Id;
            bool first = GM.FirstVisit(h.Def.Id);
            SetState(GameState.Dialogue);
            AudioManager.Play(Sfx.Click);

            if (h.Def.HasGuardian && !GM.HasPiece(h.Def.Id))
            {
                bool mercy = GM.WasMercy(h.Def.Id);
                var lines = mercy ? h.Def.MercyLines : h.Def.PlunderLines;
                UI.ShowDialogue(lines, () =>
                {
                    GM.CollectPiece(h.Def.Id);
                    AudioManager.Play(Sfx.Chart);
                    if (mercy) Player.Health.Heal(Player.Health.Max);
                    int left = 4 - GM.ChartPieces;
                    ShowToast(left > 0
                        ? "Chart piece recovered! " + left + " to go."
                        : "The chart is whole! Sail north to the Undertow Reef.");
                    OpenHarborMenu(h);
                });
            }
            else if (h.Def.Id == GameConfig.HomeHarborId && first)
            {
                UI.ShowDialogue(new[]
                {
                    new Line("Old Maren", "Back already? The Gull's still floating, I see. Patch her up while you can."),
                }, () => OpenHarborMenu(h));
            }
            else OpenHarborMenu(h);
        }

        void OpenHarborMenu(Harbor h)
        {
            SetState(GameState.Menu);
            bool freeRepair = GM.WasMercy(h.Def.Id);
            UI.ShowHarbor(h, freeRepair, () =>
            {
                SetState(GameState.Playing);
                ShowToast("Your progress is saved here: if the Gull sinks, you'll return to " + h.Def.IslandName + ".");
            });
        }

        /// <summary>Hull points restored by one repair purchase, and its cost.</summary>
        public bool BuyRepair(bool free)
        {
            var hp = Player.Health;
            if (hp.Current >= hp.Max - 0.5f) { ShowToast("The hull is already sound."); return false; }
            if (!free && !GM.SpendGold(GameConfig.RepairCostPer10Hull)) { ShowToast("Not enough gold."); AudioManager.Play(Sfx.Fail); return false; }
            hp.Heal(free ? hp.Max : 10f);
            AudioManager.Play(Sfx.Coin);
            return true;
        }

        public bool BuyAmmo()
        {
            var c = Player.Cannons;
            if (c.Ammo >= GameConfig.MaxAmmo) { ShowToast("The hold can't take any more shot."); return false; }
            if (!GM.SpendGold(GameConfig.AmmoPackCost)) { ShowToast("Not enough gold."); AudioManager.Play(Sfx.Fail); return false; }
            c.AddAmmo(GameConfig.AmmoPackSize);
            AudioManager.Play(Sfx.Coin);
            return true;
        }

        // ------------------------------------------------------------------ guardians

        void OnGuardianSurrendered(EnemyAI g)
        {
            surrendered = g;
            AudioManager.Play(Sfx.Fanfare);
            ShowToast(g.Harbor.GuardianName + " strikes her colours! Sail alongside and press F.");
        }

        void OpenChoice(EnemyAI g)
        {
            SetState(GameState.Menu);
            Player.Movement.SetSail(0);
            UI.ShowChoice(g.Harbor.GuardianName,
                "\"We yield! Take what you want, or let us limp home. Lord " + g.Harbor.LordName.Replace("Lord ", "").Replace("Lady ", "") +
                " won't thank either of us.\"",
                () => ResolveChoice(g, false),
                () => ResolveChoice(g, true));
        }

        void ResolveChoice(EnemyAI g, bool mercy)
        {
            surrendered = null;
            var def = g.Harbor;
            GM.OpenHarbor(def.Id, mercy);
            if (mercy)
            {
                GM.AddRespect();
                Player.Cannons.AddAmmo(GameConfig.MercyAmmoGift);
                g.SailAway();
                ShowToast("Mercy. The crew tosses you " + GameConfig.MercyAmmoGift + " shot in thanks. " + def.IslandName + " harbor is open. (Respected +1)");
            }
            else
            {
                GM.AddFear();
                GM.AddGold(GameConfig.PlunderGold);
                Player.Cannons.AddAmmo(GameConfig.PlunderAmmo);
                g.Scuttle();
                ShowToast("Plundered! +" + GameConfig.PlunderGold + " gold, +" + GameConfig.PlunderAmmo + " shot. " + def.IslandName + " harbor is open. (Feared +1)");
            }
            AudioManager.Play(Sfx.Coin);
            SetState(GameState.Playing);
        }

        void OnGuardianSunk(EnemyAI g)
        {
            // Only happens if a guardian was sunk outright (e.g. scuttled after plunder).
            if (!GM.IsHarborOpen(g.Harbor.Id)) GM.OpenHarbor(g.Harbor.Id, false);
            GM.CountSunk();
        }

        public void OnPatrolSunk(EnemyAI ai)
        {
            GM.CountSunk();
            int gold = ai.Kind == EnemyKind.Brig ? UnityEngine.Random.Range(14, 24) : UnityEngine.Random.Range(7, 14);
            int shot = ai.Kind == EnemyKind.Brig ? 8 : 5;
            GM.AddGold(gold);
            Player.Cannons.AddAmmo(shot);
            AudioManager.Play(Sfx.Coin);
            ShowToast("Sunk a " + (ai.Kind == EnemyKind.Brig ? "brig" : "skiff") + "! Salvaged " + gold + " gold and " + shot + " shot.");
        }

        // ------------------------------------------------------------------ sinking

        void OnPlayerDied()
        {
            Player.Controllable = false;
            Player.Movement.Frozen = true;
            Player.GetComponent<Collider2D>().enabled = false;
            surrendered = null;
            Fx.Explosion(Player.transform.position, 1.4f);
            Fx.Debris(Player.transform.position);
            AudioManager.Play(Sfx.Sink);
            Player.Visual.Sink(() =>
            {
                SetState(GameState.GameOver);
                AudioManager.Play(Sfx.Fail);
                var home = HarborById(GM.LastHarborId);
                UI.ShowGameOver("The Stubborn Gull goes down.",
                    "Half your gold sinks with her. The tide carries you back to " + home.Def.IslandName + ".",
                    Respawn);
            });
        }

        Harbor HarborById(string id)
        {
            foreach (var h in Harbors) if (h.Def.Id == id) return h;
            return Harbors[0];
        }

        void Respawn()
        {
            GM.LoseHalfGold();
            var home = HarborById(GM.LastHarborId);
            Vector2 dir = GameConfig.DockDirection(home.Def.Dock);
            Fx.ClearBalls();

            var t = Player.transform;
            t.position = home.DockPoint + dir * 1.5f;
            t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            Player.Movement.Body.position = t.position;
            Player.Movement.Body.rotation = t.eulerAngles.z;
            Player.Movement.Body.linearVelocity = Vector2.zero;
            Player.Movement.Frozen = false;
            Player.Movement.SetSail(0);
            Player.GetComponent<Collider2D>().enabled = true;
            Player.Health.Restore();
            Player.Visual.ResetVisual(Vector3.one * EnemyFactory.PlayerStats.Scale);
            Player.Cannons.ResetReload();
            if (Player.Cannons.Ammo < 30) Player.Cannons.SetAmmo(30);
            Player.Controllable = true;
            Cam.Snap();
            UI.FadeIn();

            // Undefeated guardians recover; patrols return to station.
            foreach (var h in Harbors)
                if (h.Guardian != null && !GM.IsHarborOpen(h.Def.Id))
                    h.Guardian.ResetAt(h.GuardianHome);
            foreach (var z in Zones) z.ResetZone();

            SetState(GameState.Playing);
            ShowToast("Patched and afloat again. Unbeaten guardians have repaired too.");
        }

        // ------------------------------------------------------------------ the reef & endings

        public void ReachReef()
        {
            if (State != GameState.Playing) return;
            if (GM.ChartPieces < 4)
            {
                if (reefMessageShown) { ShowToast("You need all four chart pieces to cross the Undertow Reef (" + GM.ChartPieces + "/4)."); return; }
                reefMessageShown = true;
                SetState(GameState.Dialogue);
                UI.ShowDialogue(GameConfig.ReefLockedLines, () => SetState(GameState.Playing));
                return;
            }
            bool free = GM.IsRespected;
            Player.Movement.SetSail(0);
            SetState(GameState.Dialogue);
            UI.ShowDialogue(free ? GameConfig.ReefLinesFree : GameConfig.ReefLinesTyrant, () =>
            {
                SetState(GameState.Ending);
                UI.SetObjective("", null, null);
                AudioManager.Play(Sfx.Fanfare);
                int mins = Mathf.FloorToInt(GM.PlayTime / 60f), secs = Mathf.FloorToInt(GM.PlayTime % 60f);
                string stats = "Respected " + GM.Respect + "   Feared " + GM.Fear + "   Ships sunk " + GM.ShipsSunk +
                               "   Gold " + GM.Gold + "   Time " + mins + ":" + secs.ToString("00");
                if (free)
                    UI.ShowEnding("THE FREE SEA",
                        "Kesh reads the Charter aloud on every dock of the Salt Ring. The Lords cannot answer it. " +
                        "Within a season the tithe is gone, and Low Tide's boats fish for themselves again.\n\n" +
                        "Her grandfather was right. The sea belongs to nobody.", stats, Restart, Quit);
                else
                    UI.ShowEnding("SAME SEA, NEW FLAG",
                        "Kesh keeps the Charter locked in her cabin. The Lords bend the knee to the captain who beat them all, " +
                        "and the tithe goes on. Now it is paid to her.\n\n" +
                        "The boats of Low Tide still pay their cut. Only the flag has changed.", stats, Restart, Quit);
            });
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
