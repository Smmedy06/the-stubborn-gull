using System;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// The wind turns to a new heading roughly every thirty seconds. Ships ask it how fast they
    /// can sail on a heading; the HUD listens for changes (Observer).
    /// </summary>
    public class WindSystem : MonoBehaviour
    {
        public static WindSystem Instance { get; private set; }

        /// <summary>Angle in degrees the wind blows TOWARD (0 = east, 90 = north).</summary>
        public float Angle { get; private set; }
        public Vector2 Direction => new Vector2(Mathf.Cos(Angle * Mathf.Deg2Rad), Mathf.Sin(Angle * Mathf.Deg2Rad));
        public float TimeToNextChange => nextChange;

        /// <summary>Fired when the wind starts turning: (new target angle).</summary>
        public event Action<float> WindShifting;

        float fromAngle, toAngle, turnT = 1f, nextChange;
        public bool Paused;

        void Awake()
        {
            Instance = this;
            Angle = toAngle = fromAngle = 90f; // starts blowing north: Low Tide to the Salt Ring
            nextChange = GameConfig.WindChangeInterval;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (Paused) return;
            nextChange -= Time.deltaTime;
            if (nextChange <= 0f) Shift();

            if (turnT < 1f)
            {
                turnT = Mathf.Min(1f, turnT + Time.deltaTime / GameConfig.WindTurnDuration);
                Angle = Mathf.LerpAngle(fromAngle, toAngle, Mathf.SmoothStep(0, 1, turnT));
            }
        }

        public void Shift()
        {
            float delta = UnityEngine.Random.Range(50f, 140f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            fromAngle = Angle;
            toAngle = Mathf.Repeat(Angle + delta, 360f);
            turnT = 0f;
            nextChange = GameConfig.WindChangeInterval + UnityEngine.Random.Range(-5f, 5f);
            WindShifting?.Invoke(toAngle);
        }

        public void ResetWind()
        {
            Angle = fromAngle = toAngle = 90f;
            turnT = 1f;
            nextChange = GameConfig.WindChangeInterval;
        }

        /// <summary>Speed multiplier for a ship heading in the given direction.</summary>
        public float SpeedFactor(Vector2 heading)
        {
            float dot = Vector2.Dot(heading.normalized, Direction); // -1 into the wind, +1 with it
            float t = (dot + 1f) * 0.5f;
            return Mathf.Lerp(GameConfig.WindIntoFactor, GameConfig.WindWithFactor, Mathf.Pow(t, 0.8f));
        }

        public static string CompassName(float angle)
        {
            // Name of where the wind is blowing toward, as a compass point.
            string[] names = { "E", "NE", "N", "NW", "W", "SW", "S", "SE" };
            int i = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
            return names[i];
        }
    }
}
