using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Automated play-through used to check a build without a human at the keyboard.
    /// Run the player with:  -autotest "C:\some\folder"
    /// It starts a game, reads the intro, sails to Brinehold, fights the guardian, decides its fate,
    /// docks, takes screenshots along the way and writes a log, then quits.
    /// Never active in normal play.
    /// </summary>
    public class AutoTest : MonoBehaviour, IShipPilot
    {
        public string OutputDir;
        StreamWriter log;
        int shot;
        Harbor target;
        bool wantDock;

        public static bool Requested(out string dir)
        {
            dir = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-autotest")
                {
                    dir = i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "autotest");
                    return true;
                }
            return false;
        }

        void Start()
        {
            Directory.CreateDirectory(OutputDir);
            log = new StreamWriter(Path.Combine(OutputDir, "autotest.log")) { AutoFlush = true };
            Log("AutoTest started. Screen " + Screen.width + "x" + Screen.height);
            StartCoroutine(Run());
        }

        void Log(string msg)
        {
            string line = "[" + Time.realtimeSinceStartup.ToString("0.0") + "s] " + msg;
            log?.WriteLine(line);
            Debug.Log("[AutoTest] " + msg);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.3f); // let panel fades finish
            yield return new WaitForEndOfFrame();
            string file = Path.Combine(OutputDir, (++shot).ToString("00") + "_" + name + ".png");
            ScreenCapture.CaptureScreenshot(file);
            Log("Screenshot " + file);
        }

        IEnumerator Run()
        {
            var flow = GameFlow.Instance;
            var ui = flow.UI;
            var gm = GameManager.Instance;
            var p = flow.Player;
            target = flow.Harbors.Find(h => h.Def.Id == "brinehold");

            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("title");

            flow.StartNewGame();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("intro_dialogue");
            int guard = 0;
            while (ui.DialogueOpen && guard++ < 50) { ui.AdvanceDialogue(); yield return new WaitForSecondsRealtime(0.05f); }
            Log("Intro done. State=" + flow.State);

            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("sailing_start");

            p.Pilot = this;
            float start = Time.realtimeSinceStartup;
            float nextShot = start + 6f, nextLog = start;
            bool choiceMade = false, docked = false, pausedShot = false;
            int deaths = 0;
            while (Time.realtimeSinceStartup - start < 240f)
            {
                if (Time.realtimeSinceStartup > nextLog)
                {
                    nextLog += 3f;
                    var g = target.Guardian;
                    Log($"state={flow.State} pos={(Vector2)p.transform.position} hull={p.Health.Current:0} ammo={p.Cannons.Ammo} gold={gm.Gold} " +
                        $"sail={p.Movement.SailLevel} speed={p.Movement.Speed:0.0} wind={WindSystem.Instance.Angle:0} " +
                        $"guardian={(g != null ? g.State + " " + g.Health.Current.ToString("0") : "none")} enemies={EnemyAI.All.Count} balls={Fx.ActiveBalls} fps={1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0}");
                }
                if (Time.realtimeSinceStartup > nextShot && flow.State == GameState.Playing)
                {
                    nextShot += 9f;
                    yield return Shot("play");
                }
                if (!pausedShot && Time.realtimeSinceStartup - start > 20f && flow.State == GameState.Playing)
                {
                    pausedShot = true;
                    flow.SetState(GameState.Menu);
                    ui.ShowPause(true);
                    yield return Shot("pause");
                    flow.Resume();
                }

                if (ui.GameOverOpen)
                {
                    deaths++;
                    Log("Player sank (" + deaths + ")");
                    yield return Shot("game_over");
                    ui.PressGameOver();
                    if (deaths >= 2) { p.Health.Max = 1000; p.Health.Restore(); Log("Test mode: hull boosted to finish the run."); }
                }
                if (ui.ChoiceOpen)
                {
                    yield return Shot("choice");
                    ui.PickChoice(true);
                    choiceMade = true;
                    wantDock = true;
                    Log("Chose mercy. Harbor open=" + gm.IsHarborOpen("brinehold"));
                }
                if (ui.DialogueOpen)
                {
                    yield return Shot("dock_dialogue");
                    guard = 0;
                    while (ui.DialogueOpen && guard++ < 50) { ui.AdvanceDialogue(); yield return new WaitForSecondsRealtime(0.05f); }
                }
                if (ui.HarborOpen)
                {
                    docked = true;
                    yield return Shot("harbor_menu");
                    Log("Docked. Chart pieces=" + gm.ChartPieces + " hull=" + p.Health.Current);
                    ui.LeaveHarbor();
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return Shot("after_dock");
                    break;
                }
                yield return null;
            }

            Log($"RESULT choiceMade={choiceMade} docked={docked} pieces={gm.ChartPieces} fear={gm.Fear} respect={gm.Respect} deaths={deaths}");
            yield return new WaitForSecondsRealtime(0.5f);
            log.Close();
            Application.Quit();
        }

        // ---- IShipPilot: a simple captain for the test run ----
        public void Drive(PlayerController ship)
        {
            var flow = GameFlow.Instance;
            var mv = ship.Movement;
            Vector2 pos = ship.transform.position;
            var g = target.Guardian;

            Vector2 goal;
            bool fight = false;
            if (wantDock || g == null || g.State == EnemyState.Sunk || g.State == EnemyState.Leaving)
            {
                goal = target.DockPoint;
                if (Vector2.Distance(pos, goal) < 2.5f) { flow.TryInteract(); }
            }
            else if (g.State == EnemyState.Surrender)
            {
                goal = g.transform.position;
                if (Vector2.Distance(pos, goal) < 5f) flow.TryInteract();
            }
            else
            {
                goal = g.transform.position;
                fight = Vector2.Distance(pos, goal) < 11f;
            }

            // Fight any nearby patrol that is blocking the way.
            EnemyAI nearest = null;
            float nd = 9f;
            foreach (var e in EnemyAI.All)
            {
                if (e.State == EnemyState.Sunk || e.State == EnemyState.Surrender || e.State == EnemyState.Leaving) continue;
                float d = Vector2.Distance(pos, e.transform.position);
                if (d < nd) { nd = d; nearest = e; }
            }

            Vector2 to = goal - pos;
            Vector2 desired = to.normalized;
            if (fight)
            {
                Vector2 a = new Vector2(-desired.y, desired.x);
                desired = Vector2.Dot(ship.transform.up, a) > 0 ? a : -a;
                if (to.magnitude > 7f) desired = (desired + to.normalized * 0.5f).normalized;
                if (to.magnitude < 4f) desired = (desired - to.normalized * 0.6f).normalized;
                mv.SetSail(2);
            }
            else mv.SetSail(to.magnitude < 6f ? 1 : 3);

            // Avoid land: probe ahead and turn away.
            var hit = Physics2D.Raycast(pos + (Vector2)ship.transform.up * 1.2f, ship.transform.up, 4f);
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.GetComponentInParent<Health>() == null)
                desired = Quaternion.Euler(0, 0, 70f) * (Vector2)ship.transform.up;

            float signed = Vector2.SignedAngle(ship.transform.up, desired);
            mv.Steer = Mathf.Clamp(-signed / 25f, -1f, 1f);

            // Fire at whatever sits on a side.
            foreach (var e in EnemyAI.All)
            {
                if (e.State == EnemyState.Sunk || e.State == EnemyState.Surrender || e.State == EnemyState.Leaving) continue;
                Vector2 te = (Vector2)e.transform.position - pos;
                if (te.magnitude > ship.Cannons.Range * 0.9f) continue;
                foreach (Side s in new[] { Side.Port, Side.Starboard })
                    if (Vector2.Angle(ship.Cannons.SideVector(s), te) < 15f) ship.TryFire(s);
            }
        }
    }
}
