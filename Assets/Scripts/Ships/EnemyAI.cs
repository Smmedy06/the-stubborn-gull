using System;
using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    public enum EnemyState { Patrol, Chase, Broadside, Return, Surrender, Leaving, Sunk }

    /// <summary>
    /// State pattern for enemy captains:
    /// Patrol (circle waypoints at home) -> Chase (player in range) -> Broadside (swing alongside and fire)
    /// -> Surrender (guardians only, hull low) ; Return when the player escapes.
    /// </summary>
    public class EnemyAI : MonoBehaviour
    {
        public static readonly List<EnemyAI> All = new List<EnemyAI>();

        public EnemyKind Kind { get; private set; }
        public HarborDef Harbor { get; private set; }
        public EnemyState State { get; private set; }
        public Health Health { get; private set; }
        public Vector2 Home { get; private set; }
        public bool IsGuardian => Kind == EnemyKind.Guardian;

        public event Action<EnemyAI> Surrendered;
        public event Action<EnemyAI> Sunk;

        ShipMovement move;
        Cannons guns;
        ShipVisual visual;
        float patrolRadius, scale;
        float patrolAngle;
        int patrolDir;
        float stateTime;
        Vector2 leaveTarget;

        float DetectRange => IsGuardian ? 15f : 13f;
        float LeashRange => IsGuardian ? 26f : 32f;
        float IdealRange => guns.Range * 0.6f;

        public void Setup(EnemyKind kind, HarborDef harbor, Vector2 home, float radius, float shipScale)
        {
            Kind = kind;
            Harbor = harbor;
            Home = home;
            patrolRadius = radius;
            scale = shipScale;
            move = GetComponent<ShipMovement>();
            guns = GetComponent<Cannons>();
            visual = GetComponent<ShipVisual>();
            Health = GetComponent<Health>();
            Health.Died += OnDied;
            patrolAngle = UnityEngine.Random.Range(0f, 360f);
            patrolDir = UnityEngine.Random.value < 0.5f ? 1 : -1;
            SetState(EnemyState.Patrol);
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void SetState(EnemyState s)
        {
            State = s;
            stateTime = 0f;
        }

        Transform Player
        {
            get
            {
                var p = PlayerController.Instance;
                if (p == null || p.Health.IsDead || !p.Controllable) return null;
                if (InSafeWaters(p.transform.position)) return null;
                return p.transform;
            }
        }

        static Vector2? homeCenter;
        static bool InSafeWaters(Vector2 pos)
        {
            if (homeCenter == null)
                foreach (var h in GameConfig.Harbors)
                    if (h.Id == GameConfig.HomeHarborId) homeCenter = h.Center;
            return homeCenter.HasValue && Vector2.Distance(pos, homeCenter.Value) < GameConfig.SafeWatersRadius;
        }

        // Telegraphed broadside: glow at the gun ports, then fire.
        Side? pendingSide;
        float aimTimer;
        readonly List<Vector2> ports = new List<Vector2>();
        const float AimTime = 0.45f;

        void Update()
        {
            if (Health.IsDead || State == EnemyState.Sunk) return;
            stateTime += Time.deltaTime;

            if (pendingSide.HasValue)
            {
                aimTimer -= Time.deltaTime;
                if (aimTimer <= 0f)
                {
                    if (State == EnemyState.Chase || State == EnemyState.Broadside) guns.Fire(pendingSide.Value);
                    pendingSide = null;
                }
            }
            var player = Player;
            Vector2 pos = transform.position;
            float dist = player != null ? Vector2.Distance(pos, player.position) : 999f;
            float fromHome = Vector2.Distance(pos, Home);

            switch (State)
            {
                case EnemyState.Patrol:
                    DoPatrol(pos);
                    if (player != null && dist < DetectRange) SetState(EnemyState.Chase);
                    break;

                case EnemyState.Chase:
                    if (player == null || fromHome > LeashRange) { SetState(EnemyState.Return); break; }
                    SteerToward(pos, (Vector2)player.position + (Vector2)player.up * 2f);
                    move.SetSail(3);
                    if (dist < guns.Range * 0.85f) SetState(EnemyState.Broadside);
                    TryFire(player, dist);
                    break;

                case EnemyState.Broadside:
                    if (player == null || fromHome > LeashRange) { SetState(EnemyState.Return); break; }
                    DoBroadside(pos, player, dist);
                    if (dist > guns.Range * 1.3f) SetState(EnemyState.Chase);
                    break;

                case EnemyState.Return:
                    SteerToward(pos, Home);
                    move.SetSail(2);
                    if (fromHome < patrolRadius) SetState(EnemyState.Patrol);
                    else if (player != null && dist < DetectRange * 0.7f && fromHome < LeashRange * 0.8f) SetState(EnemyState.Chase);
                    break;

                case EnemyState.Surrender:
                    move.SetSail(0);
                    move.Steer = 0f;
                    break;

                case EnemyState.Leaving:
                    SteerToward(pos, leaveTarget);
                    move.SetSail(3);
                    if (Vector2.Distance(pos, leaveTarget) < 4f || stateTime > 25f)
                    {
                        SetState(EnemyState.Sunk);
                        gameObject.SetActive(false);
                    }
                    break;
            }

            // Guardians strike their colours instead of sinking.
            if (IsGuardian && State != EnemyState.Surrender && State != EnemyState.Leaving && Health.Fraction <= 0.25f)
            {
                SetState(EnemyState.Surrender);
                Health.Invulnerable = true;
                visual.SetSurrendered(true);
                Surrendered?.Invoke(this);
            }
        }

        void DoPatrol(Vector2 pos)
        {
            patrolAngle += patrolDir * Time.deltaTime * (move.MaxSpeed * 0.45f / Mathf.Max(3f, patrolRadius)) * Mathf.Rad2Deg;
            Vector2 wp = Home + new Vector2(Mathf.Cos(patrolAngle * Mathf.Deg2Rad), Mathf.Sin(patrolAngle * Mathf.Deg2Rad)) * patrolRadius;
            SteerToward(pos, wp);
            move.SetSail(1);
        }

        void DoBroadside(Vector2 pos, Transform player, float dist)
        {
            Vector2 toPlayer = ((Vector2)player.position - pos).normalized;
            // Two headings put the player square on a side; keep the one closest to our current heading.
            Vector2 a = new Vector2(-toPlayer.y, toPlayer.x);
            Vector2 b = -a;
            Vector2 heading = transform.up;
            Vector2 desired = Vector2.Dot(heading, a) > Vector2.Dot(heading, b) ? a : b;
            // Close in or open up to hold the ideal range.
            if (dist > IdealRange * 1.25f) desired = (desired + toPlayer * 0.6f).normalized;
            else if (dist < IdealRange * 0.6f) desired = (desired - toPlayer * 0.6f).normalized;
            SteerDirection(desired);
            move.SetSail(dist < IdealRange * 0.6f ? 3 : 2);
            TryFire(player, dist);
        }

        void TryFire(Transform player, float dist)
        {
            if (pendingSide.HasValue || dist > guns.Range * 0.95f) return;
            Vector2 toPlayer = ((Vector2)player.position - (Vector2)transform.position).normalized;
            // Lead the target a little.
            var prb = player.GetComponent<Rigidbody2D>();
            if (prb != null)
            {
                Vector2 lead = (Vector2)player.position + prb.linearVelocity * (dist / guns.BallSpeed) * 0.8f;
                toPlayer = (lead - (Vector2)transform.position).normalized;
            }
            foreach (Side side in new[] { Side.Port, Side.Starboard })
            {
                if (Vector2.Angle(guns.SideVector(side), toPlayer) < 18f && guns.IsReady(side))
                {
                    pendingSide = side;
                    aimTimer = AimTime;
                    guns.GunPorts(side, ports);
                    foreach (var p in ports) Fx.Glow(p, move.Body.linearVelocity, AimTime + 0.1f);
                    break;
                }
            }
        }

        void SteerToward(Vector2 pos, Vector2 target) => SteerDirection(target - pos);

        float stuckTime, unstickTime;
        int unstickDir = 1;

        void SteerDirection(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.001f) { move.Steer = 0; return; }

            // Wedged against land? Swing hard one way for a moment.
            if (move.SailLevel > 0 && move.Body.linearVelocity.magnitude < 0.6f) stuckTime += Time.deltaTime; else stuckTime = 0f;
            if (stuckTime > 1.5f) { unstickTime = 2f; stuckTime = 0f; unstickDir = -unstickDir; }
            if (unstickTime > 0f)
            {
                unstickTime -= Time.deltaTime;
                move.Steer = unstickDir;
                move.SetSail(1);
                return;
            }

            dir = AvoidLand(dir.normalized);
            float signed = Vector2.SignedAngle(transform.up, dir); // + = target is to the left
            move.Steer = Mathf.Clamp(-signed / 25f, -1f, 1f);
        }

        /// <summary>Feelers ahead of the bow: if land or rocks are close, pick the clearer side.</summary>
        Vector2 AvoidLand(Vector2 dir)
        {
            Vector2 pos = transform.position;
            Vector2 fwd = transform.up;
            float look = 3f + move.Speed * 0.6f;
            if (!Blocked(pos, fwd, look) && !Blocked(pos, dir, look)) return dir;
            Vector2 left = Quaternion.Euler(0, 0, 50f) * fwd;
            Vector2 right = Quaternion.Euler(0, 0, -50f) * fwd;
            bool bl = Blocked(pos, left, look), br = Blocked(pos, right, look);
            if (!bl && (br || Vector2.Dot(left, dir) >= Vector2.Dot(right, dir))) return left;
            if (!br) return right;
            return Quaternion.Euler(0, 0, 110f * unstickDir) * fwd;
        }

        bool Blocked(Vector2 pos, Vector2 d, float len)
        {
            var hits = Physics2D.RaycastAll(pos + d * 0.9f * scale, d, len);
            foreach (var h in hits)
            {
                if (h.collider.isTrigger) continue;
                if (h.collider.GetComponentInParent<Health>() != null) continue; // ships are handled by combat, not avoidance
                return true;
            }
            return false;
        }

        // ---- Called by the mercy / plunder choice ----

        public void SailAway()
        {
            visual.SetSurrendered(true);
            Vector2 away = ((Vector2)transform.position - (Vector2)Harbor.Center).normalized;
            if (away.sqrMagnitude < 0.1f) away = Vector2.down;
            leaveTarget = (Vector2)transform.position + away * 40f;
            leaveTarget.x = Mathf.Clamp(leaveTarget.x, -GameConfig.MapHalfWidth + 9, GameConfig.MapHalfWidth - 9);
            leaveTarget.y = Mathf.Clamp(leaveTarget.y, -GameConfig.MapHalfHeight + 9, GameConfig.MapHalfHeight - 9);
            move.WindInfluence = 0f;
            move.MaxSpeed = 3f;
            SetState(EnemyState.Leaving);
        }

        public void Scuttle()
        {
            Health.Invulnerable = false;
            Health.Floor = 0f;
            OnDied();
        }

        void OnDied()
        {
            if (State == EnemyState.Sunk) return;
            SetState(EnemyState.Sunk);
            move.Frozen = true;
            GetComponent<Collider2D>().enabled = false;
            Fx.Explosion(transform.position, 1.3f);
            Fx.Debris(transform.position);
            AudioManager.Play(Sfx.Sink, transform.position);
            Sunk?.Invoke(this);
            visual.Sink(() => gameObject.SetActive(false));
        }

        /// <summary>Put a guardian back at full strength (player sank and is retrying).</summary>
        public void ResetAt(Vector2 pos)
        {
            gameObject.SetActive(true);
            transform.position = pos;
            GetComponent<Collider2D>().enabled = true;
            move.Frozen = false;
            Health.Invulnerable = false;
            Health.Restore();
            visual.ResetVisual(Vector3.one * scale);
            visual.SetSurrendered(false);
            guns.ResetReload();
            SetState(EnemyState.Patrol);
        }
    }
}
