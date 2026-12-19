using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>Keeps a few patrol ships circling a stretch of sea, and respawns them a while after they sink.</summary>
    public class PatrolZone : MonoBehaviour
    {
        PatrolZoneDef def;
        readonly List<EnemyAI> ships = new List<EnemyAI>();
        readonly List<float> respawnAt = new List<float>();
        const float RespawnDelay = 75f;

        public void Init(PatrolZoneDef d)
        {
            def = d;
            transform.position = d.Center;
            for (int i = 0; i < d.Ships.Length; i++)
            {
                ships.Add(null);
                respawnAt.Add(0f);
                SpawnSlot(i);
            }
        }

        void SpawnSlot(int i)
        {
            Vector2 p = def.Center + Random.insideUnitCircle.normalized * def.Radius;
            var ai = EnemyFactory.Spawn(def.Ships[i], p, null, def.Center, def.Radius);
            ai.Sunk += OnSunk;
            ships[i] = ai;
        }

        void OnSunk(EnemyAI ai)
        {
            int i = ships.IndexOf(ai);
            if (i < 0) return;
            respawnAt[i] = Time.time + RespawnDelay;
            GameFlow.Instance.OnPatrolSunk(ai);
        }

        void Update()
        {
            var p = PlayerController.Instance;
            for (int i = 0; i < ships.Count; i++)
            {
                var s = ships[i];
                if (s != null && s.State != EnemyState.Sunk) continue;
                if (Time.time < respawnAt[i]) continue;
                if (p != null && Vector2.Distance(p.transform.position, def.Center) < 28f) continue;
                if (s != null) Destroy(s.gameObject);
                SpawnSlot(i);
            }
        }

        /// <summary>After the player sinks: put every patrol back on station at full health.</summary>
        public void ResetZone()
        {
            for (int i = 0; i < ships.Count; i++)
            {
                if (ships[i] != null) Destroy(ships[i].gameObject);
                SpawnSlot(i);
            }
        }
    }

    /// <summary>Drifting wave crests around the camera. They drift with the wind, so they show it too.</summary>
    public class WaveField : MonoBehaviour
    {
        class Crest { public Transform t; public SpriteRenderer sr; public float age, life; }
        readonly List<Crest> crests = new List<Crest>();
        Camera cam;

        public void Init(Camera camera, int count)
        {
            cam = camera;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Wave");
                go.transform.SetParent(transform);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteLibrary.Wave();
                sr.sortingOrder = -95;
                var c = new Crest { t = go.transform, sr = sr };
                Respawn(c, true);
                crests.Add(c);
            }
        }

        void Respawn(Crest c, bool randomAge)
        {
            float hh = cam.orthographicSize + 2f, hw = hh * cam.aspect + 2f;
            Vector2 cp = cam.transform.position;
            c.t.position = cp + new Vector2(Random.Range(-hw, hw), Random.Range(-hh, hh));
            c.life = Random.Range(3f, 6f);
            c.age = randomAge ? Random.Range(0f, c.life) : 0f;
            float s = Random.Range(0.6f, 1.2f);
            c.t.localScale = new Vector3(s, s, 1);
        }

        void Update()
        {
            if (cam == null) return;
            var wind = WindSystem.Instance;
            Vector2 drift = wind != null ? wind.Direction * 0.5f : Vector2.zero;
            float angle = wind != null ? wind.Angle - 90f : 0f;
            float hh = cam.orthographicSize + 3f, hw = hh * cam.aspect + 3f;
            Vector2 cp = cam.transform.position;
            foreach (var c in crests)
            {
                c.age += Time.deltaTime;
                Vector2 p = c.t.position;
                if (c.age > c.life || Mathf.Abs(p.x - cp.x) > hw || Mathf.Abs(p.y - cp.y) > hh) { Respawn(c, false); continue; }
                c.t.position = p + drift * Time.deltaTime;
                // Crest lies across the wind.
                c.t.rotation = Quaternion.Euler(0, 0, angle);
                float k = c.age / c.life;
                c.sr.color = new Color(1, 1, 1, Mathf.Sin(k * Mathf.PI) * 0.35f);
            }
        }
    }

    /// <summary>
    /// Follow camera. Leads ahead of the bow so you see where you're going, eases out a little at
    /// speed, shakes on impacts (trauma model), and drifts slowly behind the title screen.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform Target;
        public float Zoom = 7.5f;
        public bool Drift;

        static float trauma;
        Vector3 vel;
        Vector2 lead;
        Vector3 basePos;
        Camera cam;
        float driftT;

        public static void Shake(float amount) { trauma = Mathf.Clamp01(trauma + amount); }

        void Awake() { cam = GetComponent<Camera>(); trauma = 0f; }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            bool playing = GameFlow.Instance != null && GameFlow.Instance.State == GameState.Playing;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && playing)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Zoom = Mathf.Clamp(Zoom - Mathf.Sign(scroll) * 0.75f, 5.5f, 13f);
            }

            ShipMovement move = Target != null ? Target.GetComponent<ShipMovement>() : null;
            float speedK = move != null ? Mathf.Clamp01(move.Speed / Mathf.Max(1f, move.MaxSpeed)) : 0f;
            float targetSize = Drift ? 8.5f : Zoom + speedK * 1.1f;
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetSize, 1f - Mathf.Exp(-dt * 2.5f));

            Vector3 goal;
            if (Drift || Target == null)
            {
                driftT += dt;
                Vector3 origin = Target != null ? Target.position : Vector3.zero;
                goal = origin + new Vector3(Mathf.Sin(driftT * 0.07f) * 7f + 4f, Mathf.Sin(driftT * 0.05f) * 3f + 5f, 0f);
                basePos = Vector3.SmoothDamp(basePos, new Vector3(goal.x, goal.y, -10f), ref vel, 1.5f, Mathf.Infinity, dt);
            }
            else
            {
                // Lead along the heading, proportional to speed, smoothed so turns don't whip the view.
                Vector2 wantLead = move != null ? (Vector2)Target.up * move.Speed * 0.55f : Vector2.zero;
                lead = Vector2.Lerp(lead, wantLead, 1f - Mathf.Exp(-dt * 1.8f));
                goal = Target.position + (Vector3)lead;
                float hh = cam.orthographicSize, hw = hh * cam.aspect;
                goal.x = Mathf.Clamp(goal.x, -GameConfig.MapHalfWidth - 4 + hw, GameConfig.MapHalfWidth + 4 - hw);
                goal.y = Mathf.Clamp(goal.y, -GameConfig.MapHalfHeight - 4 + hh, GameConfig.MapHalfHeight + 4 - hh);
                goal.z = -10f;
                basePos = Vector3.SmoothDamp(basePos, goal, ref vel, 0.28f, Mathf.Infinity, dt);
            }

            // Trauma-based shake: offset ~ trauma^2, decays quickly; frozen while paused.
            Vector3 shake = Vector3.zero;
            if (trauma > 0f && Time.timeScale > 0f)
            {
                float s = trauma * trauma * 0.45f;
                float t = Time.time * 28f;
                shake = new Vector3((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * s, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * s, 0f);
                trauma = Mathf.Max(0f, trauma - dt * 1.6f);
            }
            transform.position = basePos + shake;
        }

        public void Snap()
        {
            if (Target == null) return;
            lead = Vector2.zero;
            basePos = new Vector3(Target.position.x, Target.position.y, -10f);
            transform.position = basePos;
            vel = Vector3.zero;
        }
    }
}