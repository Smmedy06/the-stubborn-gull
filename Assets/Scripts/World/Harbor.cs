using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// A Lord's harbor (or Low Tide). The dock only opens once its guardian is beaten or has
    /// surrendered. Docking is handled by GameManager when the player presses F inside the zone.
    /// </summary>
    public class Harbor : MonoBehaviour
    {
        public static readonly List<Harbor> All = new List<Harbor>();

        public HarborDef Def;
        public Vector2 DockPoint;
        public Vector2 GuardianHome;
        public EnemyAI Guardian;
        public readonly List<FortTower> Towers = new List<FortTower>();
        SpriteRenderer marker;
        float pulse;

        public bool Locked => Def.HasGuardian && !GameManager.Instance.IsHarborOpen(Def.Id);

        public void Init(HarborDef def, Vector2 dock, Vector2 guardianHome)
        {
            Def = def;
            DockPoint = dock;
            GuardianHome = guardianHome;
            transform.position = dock;

            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 3.2f;

            var m = new GameObject("DockMarker");
            m.transform.SetParent(transform, false);
            marker = m.AddComponent<SpriteRenderer>();
            marker.sprite = SpriteLibrary.Ring(128, 8);
            marker.sortingOrder = -44;
            m.transform.localScale = Vector3.one * 2.2f;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            pulse += Time.deltaTime;
            float a = 0.35f + Mathf.Sin(pulse * 2.5f) * 0.15f;
            marker.color = Locked ? new Color(0.95f, 0.3f, 0.25f, a) : new Color(1f, 0.85f, 0.3f, a + 0.15f);
            marker.transform.localScale = Vector3.one * (2.1f + Mathf.Sin(pulse * 2.5f) * 0.1f);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var p = other.GetComponentInParent<PlayerController>();
            if (p != null && GameFlow.Instance != null) GameFlow.Instance.EnterHarborZone(this);
        }

        void OnTriggerExit2D(Collider2D other)
        {
            var p = other.GetComponentInParent<PlayerController>();
            if (p != null && GameFlow.Instance != null) GameFlow.Instance.ExitHarborZone(this);
        }
    }

    /// <summary>A stone tower that shoots at the player while its harbor is still held by a guardian.</summary>
    public class FortTower : MonoBehaviour
    {
        public Harbor Harbor;
        Transform gun;
        float cooldown;
        const float Range = 10f;

        public void Init(Harbor harbor)
        {
            Harbor = harbor;
            var g = new GameObject("Gun");
            g.transform.SetParent(transform, false);
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLibrary.Part("cannonMobile");
            sr.sortingOrder = -68;
            gun = g.transform;
            cooldown = Random.Range(1f, 3f);
        }

        void Update()
        {
            if (Harbor == null || !Harbor.Locked) return;
            var p = PlayerController.Instance;
            if (p == null || p.Health.IsDead || GameFlow.Instance.State != GameState.Playing) return;
            Vector2 to = (Vector2)p.transform.position - (Vector2)transform.position;
            float dist = to.magnitude;
            if (dist > Range) return;
            float ang = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
            gun.rotation = Quaternion.Lerp(gun.rotation, Quaternion.Euler(0, 0, ang), 5f * Time.deltaTime);
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            cooldown = 3.6f + Random.Range(0f, 1f);
            var rb = p.GetComponent<Rigidbody2D>();
            Vector2 lead = (Vector2)p.transform.position + rb.linearVelocity * (dist / 11f) * 0.7f;
            Vector2 dir = (lead - (Vector2)transform.position).normalized;
            Vector2 muzzle = (Vector2)transform.position + dir * 0.6f;
            Fx.GetBall().Launch(muzzle, dir * 11f, 5f, Range * 1.1f, Team.Enemy, gameObject);
            Fx.MuzzleFlash(muzzle, dir);
            AudioManager.Play(Sfx.Cannon, transform.position, 0.6f);
        }
    }

    /// <summary>The Undertow Reef: sailing into its heart with the whole chart ends the game.</summary>
    public class Reef : MonoBehaviour
    {
        SpriteRenderer glow;
        float t;

        public void Init()
        {
            var col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 2.5f;
            var g = new GameObject("Glow");
            g.transform.SetParent(transform, false);
            glow = g.AddComponent<SpriteRenderer>();
            glow.sprite = SpriteLibrary.Circle(128, true);
            glow.sortingOrder = -44;
            g.transform.localScale = Vector3.one * 5f;
        }

        void Update()
        {
            t += Time.deltaTime;
            bool ready = GameManager.Instance != null && GameManager.Instance.ChartPieces >= 4;
            float a = (ready ? 0.55f : 0.25f) + Mathf.Sin(t * 2f) * 0.1f;
            glow.color = ready ? new Color(1f, 0.85f, 0.35f, a) : new Color(0.55f, 0.45f, 0.9f, a);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (GameFlow.Instance != null && other.GetComponentInParent<PlayerController>() != null) GameFlow.Instance.ReachReef();
        }
    }
}
