using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// A pooled cannonball. It moves itself and sweeps a small circle along its path each frame,
    /// so fast shots never tunnel through a hull. Hits ships (via Health) and land.
    /// </summary>
    public class Cannonball : MonoBehaviour
    {
        const float Radius = 0.09f;

        SpriteRenderer sr;
        Transform shadow;
        Vector2 velocity;
        float damage, remaining, maxRange;
        Team team;
        GameObject owner;

        public static Cannonball Build(GameObject go)
        {
            var b = go.AddComponent<Cannonball>();
            b.sr = go.AddComponent<SpriteRenderer>();
            b.sr.sprite = SpriteLibrary.Part("cannonBall");
            b.sr.sortingOrder = 6;
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            var ssr = sh.AddComponent<SpriteRenderer>();
            ssr.sprite = SpriteLibrary.Circle(32, true);
            ssr.color = new Color(0, 0, 0, 0.25f);
            ssr.sortingOrder = 5;
            sh.transform.localScale = Vector3.one * 0.35f;
            b.shadow = sh.transform;
            return b;
        }

        public void Launch(Vector2 pos, Vector2 vel, float dmg, float range, Team fromTeam, GameObject from)
        {
            transform.position = pos;
            velocity = vel;
            damage = dmg;
            remaining = maxRange = range;
            team = fromTeam;
            owner = from;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector2 pos = transform.position;
            float step = velocity.magnitude * dt;
            Vector2 dir = velocity.normalized;

            var hits = Physics2D.CircleCastAll(pos, Radius, dir, step);
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                var hp = hit.collider.GetComponentInParent<Health>();
                if (hp != null)
                {
                    if (hp.gameObject == owner || hp.Team == team || hp.IsDead) continue;
                    hp.Damage(damage, hit.point);
                    Fx.Explosion(hit.point, 0.8f);
                    AudioManager.Play(Sfx.Hit, hit.point);
                    Fx.Release(this);
                    return;
                }
                if (hit.collider.GetComponentInParent<Cannonball>() != null) continue;
                // Land, rocks or forts.
                Fx.Dust(hit.point);
                AudioManager.Play(Sfx.Thud, hit.point, 0.6f);
                Fx.Release(this);
                return;
            }

            pos += dir * step;
            transform.position = pos;
            remaining -= step;

            // Fake arc: the ball "rises" then "falls", shown by its shadow offset and size.
            float t = 1f - remaining / maxRange;
            float height = Mathf.Sin(t * Mathf.PI) * 0.25f;
            shadow.localPosition = new Vector3(height * 0.6f, -height, 0) / Mathf.Max(0.01f, transform.localScale.x);
            float s = 1f + height * 1.2f;
            sr.transform.localScale = new Vector3(s, s, 1);

            if (remaining <= 0f)
            {
                Fx.Splash(pos);
                AudioManager.Play(Sfx.Splash, pos, 0.5f);
                Fx.Release(this);
            }
        }
    }
}
