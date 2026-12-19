#if AUTOPILOT
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StubbornGull
{
    /// <summary>
    /// Demo autopilot, compiled ONLY into the separate "Autopilot" build (scripting define AUTOPILOT).
    /// The normal game does not contain this code.
    ///
    /// After you click "Set sail" on the title screen, an AI captain plays the whole voyage the way a
    /// person would: reads the dialogue, sails around the islands, fights patrols and all four guardians
    /// with broadsides, spares each one, docks, repairs, buys shot, then crosses the Undertow Reef to the
    /// good ending. It drives the ship through the same IShipPilot interface the AutoTest bot uses,
    /// so every input goes through the real game rules.
    ///
    /// F1 hands the helm back to the keyboard (and F1 again returns it to the autopilot).
    /// Two quiet safety nets keep the demo from failing: the hull never drops below 12%, and the
    /// hold is topped up if it is about to run dry.
    /// </summary>
    public class Autopilot : MonoBehaviour, IShipPilot
    {
        GameFlow flow;
        UIManager ui;
        GameManager gm;
        PlayerController ship;
        bool engaged = true;

        // ---------------------------------------------------------------- navigation grid
        const int MinX = -72, MaxX = 72, MinY = -52, MaxY = 52;
        const float Clearance = 1.3f, Comfort = 2.6f;
        int gw, gh;
        bool[] walk;
        float[] extraCost;
        bool gridReady;

        readonly List<Vector2> path = new List<Vector2>();
        int pathIndex;
        Vector2 pathGoal;
        float replanTimer;
        Vector2 steerTarget;
        float lookTimer;

        // ---------------------------------------------------------------- behaviour state
        Harbor quarry;                  // the Lord we are currently going after
        readonly Dictionary<EnemyAI, float> engageTime = new Dictionary<EnemyAI, float>();
        Harbor repairHarbor;            // sticky "go and repair" errand
        float repairCooldown;           // don't head straight back to a harbor we just left
        EnemyAI foe;
        float orbitSign = 1f, orbitFlipCooldown;
        float sailCooldown;
        float stuckTimer, unstickTimer;
        float noiseSeed;
        readonly float[] fireHesitation = new float[2];
        readonly List<Collider2D> overlap = new List<Collider2D>();
        readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        ContactFilter2D solid;

        void Start()
        {
            flow = GameFlow.Instance;
            ui = flow.UI;
            gm = GameManager.Instance;
            ship = flow.Player;
            noiseSeed = Random.value * 100f;
            solid = new ContactFilter2D();
            solid.useTriggers = false;
            StartCoroutine(Director());
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame)
            {
                engaged = !engaged;
                ship.Pilot = engaged && flow.State != GameState.Title ? this : null;
                if (!engaged) ship.Movement.Steer = 0f;
            }
        }

        // ================================================================ menus, dialogue, choices
        // Runs on real time, because menus pause the game (timeScale 0).

        // ---- self-test (only with the -autopilot-selftest <folder> argument): logs progress, no effect otherwise
        string testDir;
        System.IO.StreamWriter testLog;

        void TestLog(string msg)
        {
            if (testLog == null) return;
            testLog.WriteLine("[" + Time.realtimeSinceStartup.ToString("0") + "s] " + msg);
        }

        IEnumerator SelfTest()
        {
            yield return new WaitForSecondsRealtime(2f);
            flow.StartNewGame();
            while (true)
            {
                yield return new WaitForSecondsRealtime(5f);
                var g = foe;
                TestLog($"state={flow.State} pos={(Vector2)ship.transform.position} hull={ship.Health.Current:0}/{ship.Health.Max:0} ammo={ship.Cannons.Ammo} " +
                        $"gold={gm.Gold} pieces={gm.ChartPieces} respect={gm.Respect} fear={gm.Fear} speed={ship.Movement.Speed:0.0} " +
                        $"foe={(g != null ? g.Kind + " " + g.State + " " + g.Health.Current.ToString("0") : "none")} path={path.Count}");
                if (flow.State == GameState.Ending)
                {
                    TestLog("ENDING REACHED");
                    yield return new WaitForSecondsRealtime(2f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(testDir, "ending.png"));
                    yield return new WaitForSecondsRealtime(4f);
                    testLog.Close();
                    Application.Quit();
                    yield break;
                }
            }
        }

        IEnumerator Director()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-autopilot-selftest" && i + 1 < args.Length)
                {
                    testDir = args[i + 1];
                    System.IO.Directory.CreateDirectory(testDir);
                    testLog = new System.IO.StreamWriter(System.IO.Path.Combine(testDir, "autopilot.log")) { AutoFlush = true };
                    StartCoroutine(SelfTest());
                }

            // Wait for the human to click "Set sail" on the title screen.
            while (flow.State == GameState.Title) yield return null;

            ship.Health.Floor = ship.Health.Max * 0.12f;   // safety net: never sinks during the demo
            if (engaged) ship.Pilot = this;

            while (true)
            {
                if (!engaged) { yield return null; continue; }

                if (ui.DialogueOpen)
                {
                    // Let the line type out, give it time to be read, then advance like a player would.
                    while (ui.DialogueTyping) yield return null;
                    yield return Wait(1.1f + ui.DialogueLineLength * 0.022f);
                    if (ui.DialogueOpen && !ui.DialogueTyping) ui.AdvanceDialogue();
                    yield return Wait(0.25f);
                    continue;
                }
                if (ui.ChoiceOpen)
                {
                    yield return Wait(2.4f);                 // "thinking" about plunder or mercy
                    if (ui.ChoiceOpen) ui.PickChoice(true);  // mercy: the hopeful ending
                    yield return Wait(0.5f);
                    continue;
                }
                if (ui.HarborOpen)
                {
                    yield return Wait(1.6f);
                    int guard = 0;
                    while (ui.HarborOpen && ui.CanRepair && guard++ < 25)
                    {
                        ui.ClickRepair();
                        yield return Wait(0.45f);
                    }
                    guard = 0;
                    while (ui.HarborOpen && ui.CanBuyAmmo && ship.Cannons.Ammo < 105 && guard++ < 8)
                    {
                        ui.ClickBuyAmmo();
                        yield return Wait(0.45f);
                    }
                    yield return Wait(1.2f);
                    if (ui.HarborOpen) ui.LeaveHarbor();
                    repairHarbor = null;
                    repairCooldown = 45f;
                    path.Clear();
                    yield return Wait(0.5f);
                    continue;
                }
                if (ui.GameOverOpen)
                {
                    yield return Wait(2.5f);
                    if (ui.GameOverOpen) ui.PressGameOver();
                    continue;
                }
                if (flow.State == GameState.Ending) { ship.Pilot = null; yield break; }

                if (flow.State == GameState.Playing && ship.Pilot == null && engaged) ship.Pilot = this;
                yield return null;
            }
        }

        static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        // ================================================================ IShipPilot: sailing and fighting

        public void Drive(PlayerController p)
        {
            if (!gridReady) BuildGrid();
            float dt = Time.deltaTime;
            sailCooldown -= dt;
            orbitFlipCooldown -= dt;
            replanTimer -= dt;
            lookTimer -= dt;

            // Safety net for the hold: a near-empty hold would stall the demo.
            if (p.Cannons.Ammo >= 0 && p.Cannons.Ammo < 6) p.Cannons.AddAmmo(15);

            Vector2 pos = p.transform.position;
            var mv = p.Movement;

            // ---- 1. Decide what we are doing right now (same priorities the objective card shows).
            Vector2 goal;
            float arriveRadius = 2.2f;
            bool dockAtGoal = false, boardAtGoal = false;
            EnemyAI guardianTarget = null;

            EnemyAI surrendered = null;
            foreach (var e in EnemyAI.All)
                if (e.IsGuardian && e.State == EnemyState.Surrender) { surrendered = e; break; }

            Harbor openWithPiece = null;
            foreach (var h in flow.Harbors)
                if (h.Def.HasGuardian && gm.IsHarborOpen(h.Def.Id) && !gm.HasPiece(h.Def.Id)) { openWithPiece = h; break; }

            repairCooldown -= dt;
            if (repairHarbor == null && repairCooldown <= 0f && p.Health.Fraction < 0.3f && surrendered == null && openWithPiece == null)
                repairHarbor = PickRepairHarbor(pos);

            if (surrendered != null)
            {
                goal = surrendered.transform.position; arriveRadius = 4.2f; boardAtGoal = true;
            }
            else if (openWithPiece != null)
            {
                goal = openWithPiece.DockPoint; dockAtGoal = true;
            }
            else if (repairHarbor != null)
            {
                goal = repairHarbor.DockPoint; dockAtGoal = true;
            }
            else if (gm.ChartPieces >= 4)
            {
                goal = GameConfig.ReefCenter; arriveRadius = 0.5f;
            }
            else
            {
                // Commit to one Lord at a time, weakest guardian first, like a sensible captain.
                if (quarry == null || !quarry.Locked)
                {
                    quarry = null;
                    foreach (var h in flow.Harbors)
                        if (h.Def.HasGuardian && h.Locked && (quarry == null || h.Def.GuardianHull < quarry.Def.GuardianHull)) quarry = h;
                }
                var best = quarry;
                guardianTarget = best != null ? best.Guardian : null;
                goal = guardianTarget != null && guardianTarget.gameObject.activeInHierarchy
                    ? (Vector2)guardianTarget.transform.position
                    : best != null ? best.GuardianHome : GameConfig.ReefCenter;
            }

            // ---- 2. Pick a fight if one is on us (or it is the guardian we came for).
            foe = null;
            if (repairHarbor == null || p.Health.Fraction > 0.2f)
            {
                if (guardianTarget != null && IsHostile(guardianTarget) &&
                    Vector2.Distance(pos, guardianTarget.transform.position) < 14f)
                    foe = guardianTarget;
                else
                {
                    // Patrols: duel them briefly, but don't get dragged around the map by a fast skiff.
                    float nd = 9f;
                    foreach (var e in EnemyAI.All)
                    {
                        if (e.IsGuardian || !IsHostile(e)) continue;
                        if (e.State != EnemyState.Chase && e.State != EnemyState.Broadside) continue;
                        engageTime.TryGetValue(e, out float spent);
                        if (spent > 14f) continue;
                        float d = Vector2.Distance(pos, e.transform.position);
                        if (d < nd) { nd = d; foe = e; }
                    }
                    if (foe != null) { engageTime.TryGetValue(foe, out float t); engageTime[foe] = t + dt; }
                }
            }

            // ---- 3. Steering.
            Vector2 desired;
            int sail;
            if (foe != null)
            {
                desired = CombatHeading(p, pos, foe.transform.position);
                sail = 2;
            }
            else
            {
                float dist = Vector2.Distance(pos, goal);
                if (dist <= arriveRadius)
                {
                    if (dockAtGoal || boardAtGoal) flow.TryInteract();
                    else if (gm.ChartPieces >= 4) flow.ReachReef();
                }
                desired = NavigateTo(pos, goal);
                sail = dist < 5f ? 1 : dist < 10f ? 2 : 3;
                if (boardAtGoal && dist < 7f) sail = 1;
                // A long tack straight into the wind is slow; a human eases the turn rather than fight it.
            }

            // Last-moment land check straight ahead.
            Vector2 fwd = p.transform.up;
            if (Blocked(pos + fwd * 0.9f, fwd, 3.2f, 0.45f))
            {
                Vector2 left = Quaternion.Euler(0, 0, 60f) * fwd, right = Quaternion.Euler(0, 0, -60f) * fwd;
                bool lFree = !Blocked(pos, left, 4f, 0.45f), rFree = !Blocked(pos, right, 4f, 0.45f);
                desired = lFree && (!rFree || Vector2.Dot(left, desired) >= Vector2.Dot(right, desired)) ? left : right;
                if (foe != null && orbitFlipCooldown <= 0f) { orbitSign = -orbitSign; orbitFlipCooldown = 3f; }
            }

            // Stuck against something? Furl, swing hard, then try again.
            if (mv.SailLevel > 0 && mv.Speed < 0.6f && flow.State == GameState.Playing) stuckTimer += dt; else stuckTimer = 0f;
            if (stuckTimer > 2.5f) { unstickTimer = 2f; stuckTimer = 0f; path.Clear(); }
            if (unstickTimer > 0f)
            {
                unstickTimer -= dt;
                desired = Quaternion.Euler(0, 0, 110f) * fwd;
                sail = 1;
            }

            float signed = Vector2.SignedAngle(fwd, desired);
            float wobble = (Mathf.PerlinNoise(Time.time * 0.6f, noiseSeed) - 0.5f) * 0.18f;  // a human hand on the wheel
            mv.Steer = Mathf.Clamp(-signed / 28f + wobble, -1f, 1f);

            // Hard turns need speed; ease the sail rather than flip it every frame.
            if (Mathf.Abs(signed) > 100f && sail > 2) sail = 2;
            if (sailCooldown <= 0f && sail != mv.SailLevel)
            {
                p.ChangeSail(sail > mv.SailLevel ? 1 : -1);
                sailCooldown = 0.55f;
            }

            // ---- 4. Guns: fire a side when a hostile ship sits on it, leading the shot a little.
            for (int s = 0; s < 2; s++)
            {
                var side = s == 0 ? Side.Port : Side.Starboard;
                if (!p.Cannons.IsReady(side)) { fireHesitation[s] = 0f; continue; }
                bool onTarget = false;
                foreach (var e in EnemyAI.All)
                {
                    if (!IsHostile(e)) continue;
                    Vector2 ep = e.transform.position;
                    var rb = e.GetComponent<Rigidbody2D>();
                    float d = Vector2.Distance(pos, ep);
                    if (d > p.Cannons.Range * 0.92f) continue;
                    Vector2 lead = ep + (rb != null ? rb.linearVelocity : Vector2.zero) * (d / p.Cannons.BallSpeed) * 0.8f;
                    if (Vector2.Angle(p.Cannons.SideVector(side), lead - pos) < 13f) { onTarget = true; break; }
                }
                if (!onTarget) { fireHesitation[s] = 0f; continue; }
                fireHesitation[s] += dt;
                if (fireHesitation[s] > 0.12f) { p.TryFire(side); fireHesitation[s] = 0f; }
            }
        }

        static bool IsHostile(EnemyAI e) =>
            e != null && e.gameObject.activeInHierarchy &&
            e.State != EnemyState.Sunk && e.State != EnemyState.Surrender && e.State != EnemyState.Leaving;

        Harbor PickRepairHarbor(Vector2 pos)
        {
            Harbor best = null; float bd = float.MaxValue;
            foreach (var h in flow.Harbors)
            {
                if (h.Locked) continue;
                bool free = gm.WasMercy(h.Def.Id);
                if (!free && gm.Gold < GameConfig.RepairCostPer10Hull * 3) continue;
                float d = Vector2.Distance(pos, h.DockPoint);
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }

        /// <summary>Circle the enemy at broadside range, keeping it abeam.</summary>
        Vector2 CombatHeading(PlayerController p, Vector2 pos, Vector2 enemy)
        {
            Vector2 to = enemy - pos;
            float d = to.magnitude;
            Vector2 n = to / Mathf.Max(0.01f, d);
            Vector2 tangent = new Vector2(-n.y, n.x) * orbitSign;
            // Pick the orbit direction that matches where the bow already points, so we don't U-turn.
            if (Vector2.Dot(p.transform.up, tangent) < -0.3f && orbitFlipCooldown <= 0f)
            {
                orbitSign = -orbitSign; tangent = -tangent; orbitFlipCooldown = 4f;
            }
            Vector2 desired = tangent;
            if (d > 8f) desired += n * Mathf.Clamp01((d - 8f) / 4f) * 1.4f;   // close in
            if (d < 5f) desired -= n * Mathf.Clamp01((5f - d) / 2f) * 1.2f;   // don't ram
            return desired.normalized;
        }

        // ================================================================ path finding (A* on a grid built from the colliders)

        void BuildGrid()
        {
            Physics2D.SyncTransforms();
            gw = MaxX - MinX + 1;
            gh = MaxY - MinY + 1;
            walk = new bool[gw * gh];
            extraCost = new float[gw * gh];
            for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                Vector2 c = CellCenter(x, y);
                int i = y * gw + x;
                walk[i] = !SolidNear(c, Clearance);
                extraCost[i] = walk[i] && SolidNear(c, Comfort) ? 4f : 0f;
            }
            gridReady = true;
        }

        bool SolidNear(Vector2 c, float r)
        {
            overlap.Clear();
            Physics2D.OverlapCircle(c, r, solid, overlap);
            foreach (var col in overlap)
                if (IsObstacle(col)) return true;
            return false;
        }

        static bool IsObstacle(Collider2D col) =>
            col != null && !col.isTrigger && col.GetComponentInParent<Health>() == null;

        bool Blocked(Vector2 from, Vector2 dir, float dist, float radius)
        {
            hits.Clear();
            Physics2D.CircleCast(from, radius, dir, solid, hits, dist);
            foreach (var h in hits) if (IsObstacle(h.collider)) return true;
            return false;
        }

        Vector2 CellCenter(int x, int y) => new Vector2(MinX + x + 0.5f, MinY + y + 0.5f);

        bool ToCell(Vector2 p, out int x, out int y)
        {
            x = Mathf.FloorToInt(p.x) - MinX;
            y = Mathf.FloorToInt(p.y) - MinY;
            x = Mathf.Clamp(x, 0, gw - 1);
            y = Mathf.Clamp(y, 0, gh - 1);
            return true;
        }

        int NearestWalkable(int x, int y)
        {
            if (walk[y * gw + x]) return y * gw + x;
            for (int r = 1; r < 14; r++)
            {
                int best = -1; float bd = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= gw || ny >= gh || !walk[ny * gw + nx]) continue;
                    float d = dx * dx + dy * dy;
                    if (d < bd) { bd = d; best = ny * gw + nx; }
                }
                if (best >= 0) return best;
            }
            return -1;
        }

        Vector2 NavigateTo(Vector2 pos, Vector2 goal)
        {
            // Open water straight to the goal? Just go.
            Vector2 to = goal - pos;
            if (to.magnitude < 3f || !Blocked(pos, to.normalized, to.magnitude, 0.9f))
            {
                path.Clear();
                return to.normalized;
            }

            if (path.Count == 0 || replanTimer <= 0f || Vector2.Distance(goal, pathGoal) > 4f)
            {
                Plan(pos, goal);
                replanTimer = 1.5f;
            }
            if (path.Count == 0) return to.normalized;

            // Drop waypoints we have passed, then aim at the furthest one we can see.
            while (pathIndex < path.Count - 1 && Vector2.Distance(pos, path[pathIndex]) < 2.5f) pathIndex++;
            if (lookTimer <= 0f)
            {
                lookTimer = 0.2f;
                steerTarget = path[pathIndex];
                for (int i = Mathf.Min(path.Count - 1, pathIndex + 14); i > pathIndex; i--)
                {
                    Vector2 d = path[i] - pos;
                    if (!Blocked(pos, d.normalized, d.magnitude, 0.8f)) { steerTarget = path[i]; break; }
                }
            }
            Vector2 aim = steerTarget - pos;
            return aim.sqrMagnitude > 0.01f ? aim.normalized : to.normalized;
        }

        void Plan(Vector2 from, Vector2 goal)
        {
            path.Clear();
            pathIndex = 0;
            pathGoal = goal;
            ToCell(from, out int sx, out int sy);
            ToCell(goal, out int gx, out int gy);
            int start = NearestWalkable(sx, sy), end = NearestWalkable(gx, gy);
            if (start < 0 || end < 0) return;

            int n = gw * gh;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }
            var open = new MinHeap(n);
            g[start] = 0f;
            open.Push(start, H(start, end));

            int[] dxs = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dys = { 0, 0, 1, -1, 1, -1, 1, -1 };
            int expanded = 0;
            while (open.Count > 0 && expanded++ < 40000)
            {
                int cur = open.Pop();
                if (cur == end) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                int cx = cur % gw, cy = cur / gw;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + dxs[k], ny = cy + dys[k];
                    if (nx < 0 || ny < 0 || nx >= gw || ny >= gh) continue;
                    int ni = ny * gw + nx;
                    if (!walk[ni] || closed[ni]) continue;
                    if (k >= 4 && (!walk[cy * gw + nx] || !walk[ny * gw + cx])) continue; // no corner cutting
                    float cost = g[cur] + (k >= 4 ? 1.4142f : 1f) + extraCost[ni];
                    if (cost < g[ni]) { g[ni] = cost; came[ni] = cur; open.Push(ni, cost + H(ni, end)); }
                }
            }
            if (came[end] < 0 && end != start) return;

            for (int c = end; c >= 0; c = came[c])
            {
                path.Add(CellCenter(c % gw, c / gw));
                if (c == start) break;
            }
            path.Reverse();
            path.Add(goal);
        }

        float H(int a, int b)
        {
            int dx = Mathf.Abs(a % gw - b % gw), dy = Mathf.Abs(a / gw - b / gw);
            return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
        }

        /// <summary>Small binary heap of (cell, priority) for A*.</summary>
        class MinHeap
        {
            readonly int[] items; readonly float[] pri; public int Count;
            public MinHeap(int capacity) { items = new int[capacity * 4]; pri = new float[capacity * 4]; }
            public void Push(int item, float p)
            {
                if (Count >= items.Length) return;
                int i = Count++;
                items[i] = item; pri[i] = p;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (pri[parent] <= pri[i]) break;
                    Swap(i, parent); i = parent;
                }
            }
            public int Pop()
            {
                int top = items[0];
                Count--;
                items[0] = items[Count]; pri[0] = pri[Count];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < Count && pri[l] < pri[m]) m = l;
                    if (r < Count && pri[r] < pri[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return top;
            }
            void Swap(int a, int b)
            {
                (items[a], items[b]) = (items[b], items[a]);
                (pri[a], pri[b]) = (pri[b], pri[a]);
            }
        }
    }
}
#endif
