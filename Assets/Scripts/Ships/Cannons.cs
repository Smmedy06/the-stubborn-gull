using System;
using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    public enum Side { Port, Starboard } // Port = left, Starboard = right

    /// <summary>
    /// Broadside cannons. They sit on the sides of the hull, so a ship can only hit what is
    /// alongside it. Each side reloads on its own.
    /// </summary>
    public class Cannons : MonoBehaviour
    {
        public int GunsPerSide = 3;
        public float ReloadTime = 2.4f;
        public float Range = 10f;
        public float BallSpeed = 12f;
        public float Damage = 10f;
        public float SpreadDegrees = 4f;
        /// <summary>Cannonballs left. -1 = unlimited (enemies).</summary>
        public int Ammo = -1;

        public event Action<int> AmmoChanged;
        public event Action<Side> Fired;

        float portReady, starboardReady;
        Health health;
        ShipMovement movement;

        void Awake()
        {
            health = GetComponent<Health>();
            movement = GetComponent<ShipMovement>();
        }

        public float ReloadProgress(Side side)
        {
            float readyAt = side == Side.Port ? portReady : starboardReady;
            float left = readyAt - Time.time;
            return left <= 0f ? 1f : 1f - left / ReloadTime;
        }

        public bool IsReady(Side side) => ReloadProgress(side) >= 1f && (Ammo < 0 || Ammo > 0);

        public Vector2 SideVector(Side side) => side == Side.Port ? -(Vector2)transform.right : (Vector2)transform.right;

        public void SetAmmo(int value)
        {
            Ammo = value < 0 ? -1 : Mathf.Clamp(value, 0, GameConfig.MaxAmmo);
            AmmoChanged?.Invoke(Ammo);
        }

        public void AddAmmo(int amount) => SetAmmo(Ammo + amount);

        public bool Fire(Side side)
        {
            if (health != null && health.IsDead) return false;
            if (!IsReady(side)) return false;

            int guns = GunsPerSide;
            if (Ammo >= 0)
            {
                guns = Mathf.Min(guns, Ammo);
                SetAmmo(Ammo - guns);
            }

            Vector2 dir = SideVector(side);
            float scale = transform.lossyScale.x;
            Vector2 inherit = movement != null ? movement.Body.linearVelocity * 0.6f : Vector2.zero;
            float hullLen = 1.1f * scale;
            for (int i = 0; i < guns; i++)
            {
                float t = guns == 1 ? 0f : (i / (float)(guns - 1) - 0.5f);
                Vector2 pos = (Vector2)transform.position + (Vector2)transform.up * (t * hullLen) + dir * 0.45f * scale;
                float spread = UnityEngine.Random.Range(-SpreadDegrees, SpreadDegrees);
                Vector2 shotDir = Quaternion.Euler(0, 0, spread) * dir;
                var ball = Fx.GetBall();
                ball.Launch(pos, shotDir * BallSpeed + inherit, Damage, Range * UnityEngine.Random.Range(0.93f, 1.05f),
                    health != null ? health.Team : Team.Enemy, gameObject);
                Fx.MuzzleFlash(pos + dir * 0.1f, dir);
            }

            float readyAt = Time.time + ReloadTime;
            if (side == Side.Port) portReady = readyAt; else starboardReady = readyAt;
            AudioManager.Play(Sfx.Cannon, transform.position);
            Fired?.Invoke(side);
            return true;
        }

        public void ResetReload() { portReady = starboardReady = 0f; }

        /// <summary>World positions of the gun ports on one side (same spacing Fire uses).</summary>
        public void GunPorts(Side side, List<Vector2> into)
        {
            into.Clear();
            Vector2 dir = SideVector(side);
            float scale = transform.lossyScale.x;
            float hullLen = 1.1f * scale;
            for (int i = 0; i < GunsPerSide; i++)
            {
                float t = GunsPerSide == 1 ? 0f : (i / (float)(GunsPerSide - 1) - 0.5f);
                into.Add((Vector2)transform.position + (Vector2)transform.up * (t * hullLen) + dir * 0.45f * scale);
            }
        }
    }
}
