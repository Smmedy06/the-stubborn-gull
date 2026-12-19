using System;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Forward-only sailing. The ship never stops dead: with sails furled it still drifts.
    /// Speed depends on how much sail is up and how the heading lines up with the wind.
    /// Inputs come from PlayerController or EnemyAI through Steer and SailLevel.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class ShipMovement : MonoBehaviour
    {
        public const int MaxSail = 3;

        [Header("Tuning")]
        public float MaxSpeed = 6f;
        public float TurnRate = 85f;          // degrees per second at speed
        public float Acceleration = 1.6f;
        public float Deceleration = 2.6f;
        public float DriftSpeed = 0.45f;      // speed with sails furled
        [Range(0, 1)] public float WindInfluence = 1f;
        public float RudderSpeed = 3.2f;      // how fast the helm swings, per second (full lock = 1)

        [Header("Inputs")]
        [Range(-1, 1)] public float Steer;    // +1 = turn right (clockwise)
        public int SailLevel = 1;
        public bool Frozen;

        public float Speed { get; private set; }
        /// <summary>Actual helm position (-1..1). Eases toward Steer so turns start and stop smoothly.</summary>
        public float Rudder { get; private set; }
        public Vector2 Heading => transform.up;
        public Rigidbody2D Body { get; private set; }
        public bool InRoughWater { get; private set; }

        public event Action<int> SailChanged;
        public event Action<float> Collided;  // relative impact speed

        float foamTimer;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Body.gravityScale = 0f;
            Body.linearDamping = 0.5f;
            Body.angularDamping = 6f;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        public void SetSail(int level)
        {
            int clamped = Mathf.Clamp(level, 0, MaxSail);
            if (clamped == SailLevel) return;
            SailLevel = clamped;
            SailChanged?.Invoke(SailLevel);
        }

        public float WindFactor
        {
            get
            {
                var wind = WindSystem.Instance;
                float f = wind != null ? wind.SpeedFactor(Heading) : 1f;
                return Mathf.Lerp(1f, f, WindInfluence);
            }
        }

        /// <summary>Turning is sluggish when barely moving, crisp at speed.</summary>
        public float TurnScale => Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Speed / (MaxSpeed * 0.6f)));

        public float TargetSpeed =>
            SailLevel == 0 ? DriftSpeed : Mathf.Max(DriftSpeed, MaxSpeed * (SailLevel / (float)MaxSail) * WindFactor);

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (Frozen)
            {
                Body.linearVelocity = Vector2.Lerp(Body.linearVelocity, Vector2.zero, 3f * dt);
                Body.angularVelocity = 0f;
                Speed = Body.linearVelocity.magnitude;
                return;
            }

            float target = TargetSpeed;
            Speed = Mathf.MoveTowards(Speed, target, (target > Speed ? Acceleration : Deceleration) * dt);

            // Turning is sluggish when barely moving, crisp at speed.
            Rudder = Mathf.MoveTowards(Rudder, Steer, RudderSpeed * dt);
            Body.MoveRotation(Body.rotation - Rudder * TurnRate * TurnScale * dt);

            Vector2 desired = Heading * Speed;

            // Rough water at the edge of the map pushes ships back toward open sea.
            Vector2 p = Body.position;
            float bx = GameConfig.MapHalfWidth - GameConfig.RoughWaterBand;
            float by = GameConfig.MapHalfHeight - GameConfig.RoughWaterBand;
            Vector2 push = Vector2.zero;
            if (p.x > bx) push.x = -(p.x - bx);
            if (p.x < -bx) push.x = (-bx - p.x);
            if (p.y > by) push.y = -(p.y - by);
            if (p.y < -by) push.y = (-by - p.y);
            InRoughWater = push.sqrMagnitude > 0.01f;
            if (InRoughWater) desired += push * 1.4f;

            // Blend toward the desired velocity, so collisions can still shove the ship around.
            Body.linearVelocity = Vector2.Lerp(Body.linearVelocity, desired, 3.5f * dt);

            // A clean V-shaped wake: foam peels off both quarters and spreads outward.
            foamTimer -= dt;
            if (foamTimer <= 0f && Speed > 0.7f)
            {
                float k = Speed / Mathf.Max(1f, MaxSpeed);
                foamTimer = Mathf.Lerp(0.16f, 0.06f, k);
                float size = transform.lossyScale.x;
                Vector2 right = transform.right;
                Vector2 stern = Body.position - Heading * 0.72f * size;
                float spread = 0.35f + 0.5f * k;
                Fx.Wake(stern + right * 0.22f * size, right * spread, size * (0.7f + 0.5f * k));
                Fx.Wake(stern - right * 0.22f * size, -right * spread, size * (0.7f + 0.5f * k));
            }
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            float impact = c.relativeVelocity.magnitude;
            Speed *= 0.4f;
            Collided?.Invoke(impact);
        }
    }
}
