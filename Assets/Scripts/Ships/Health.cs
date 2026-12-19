using System;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Hull strength, shared by the player and every enemy. Observer pattern: it announces changes
    /// through events and has no idea who is listening (HUD, visuals, AI, sound).
    /// </summary>
    public class Health : MonoBehaviour
    {
        public Team Team;
        public float Max = 100f;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public bool Invulnerable;
        /// <summary>Hull never drops below this from damage. Guardians use 1 so they always surrender instead of sinking.</summary>
        public float Floor;

        /// <summary>(current, max)</summary>
        public event Action<float, float> Changed;
        /// <summary>(amount, where)</summary>
        public event Action<float, Vector2> Damaged;
        public event Action Died;

        public float Fraction => Max <= 0 ? 0 : Current / Max;

        public void Setup(Team team, float max)
        {
            Team = team;
            Max = max;
            Current = max;
            IsDead = false;
            Changed?.Invoke(Current, Max);
        }

        public void Damage(float amount, Vector2 at)
        {
            if (IsDead || Invulnerable || amount <= 0f) return;
            Current = Mathf.Max(Floor, Current - amount);
            Damaged?.Invoke(amount, at);
            Changed?.Invoke(Current, Max);
            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(Max, Current + amount);
            Changed?.Invoke(Current, Max);
        }

        public void Restore()
        {
            IsDead = false;
            Current = Max;
            Changed?.Invoke(Current, Max);
        }
    }
}
