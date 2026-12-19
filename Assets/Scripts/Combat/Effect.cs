using UnityEngine;

namespace StubbornGull
{
    /// <summary>A short-lived pooled sprite that scales, drifts and fades: explosions, splashes, foam, smoke.</summary>
    public class Effect : MonoBehaviour
    {
        SpriteRenderer sr;
        float life, age, startScale, endScale, spin;
        Color color;
        Vector2 drift;

        public void Init(SpriteRenderer renderer) { sr = renderer; }

        public void Play(Sprite sprite, Vector2 pos, float duration, float scaleFrom, float scaleTo, Color tint,
            int order, Vector2 velocity, float rotation = 0f, float spinSpeed = 0f)
        {
            sr.sprite = sprite;
            sr.sortingOrder = order;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, 0, rotation);
            life = Mathf.Max(0.01f, duration);
            age = 0f;
            startScale = scaleFrom;
            endScale = scaleTo;
            color = tint;
            drift = velocity;
            spin = spinSpeed;
            Apply(0f);
        }

        void Apply(float t)
        {
            float s = Mathf.Lerp(startScale, endScale, 1f - (1f - t) * (1f - t));
            transform.localScale = new Vector3(s, s, 1f);
            var c = color;
            c.a *= 1f - t * t;
            sr.color = c;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = age / life;
            if (t >= 1f) { Fx.Release(this); return; }
            transform.position += (Vector3)(drift * Time.deltaTime);
            if (spin != 0f) transform.Rotate(0, 0, spin * Time.deltaTime);
            Apply(t);
        }
    }

    /// <summary>Static front door to the effect and cannonball pools.</summary>
    public static class Fx
    {
        static Pool<Effect> effects;
        static Pool<Cannonball> balls;
        static Transform root;

        public static void Init()
        {
            root = new GameObject("[Pools]").transform;
            effects = new Pool<Effect>(() =>
            {
                var go = new GameObject("Effect");
                go.transform.SetParent(root);
                var sr = go.AddComponent<SpriteRenderer>();
                var e = go.AddComponent<Effect>();
                e.Init(sr);
                return e;
            }, 60);
            balls = new Pool<Cannonball>(() =>
            {
                var go = new GameObject("Cannonball");
                go.transform.SetParent(root);
                return Cannonball.Build(go);
            }, 30);
        }

        public static void Release(Effect e) => effects?.Release(e);
        public static void Release(Cannonball b) => balls?.Release(b);
        public static Cannonball GetBall() => balls.Get();
        public static void ClearBalls() => balls?.ReleaseAll();
        public static int ActiveBalls => balls == null ? 0 : balls.CountActive;

        public static void Play(Sprite s, Vector2 pos, float dur, float from, float to, Color c, int order,
            Vector2 vel = default, float rot = 0f, float spin = 0f)
        {
            if (effects == null) return;
            effects.Get().Play(s, pos, dur, from, to, c, order, vel, rot, spin);
        }

        // ---- Named effects ----

        public static void Explosion(Vector2 pos, float size = 1f)
        {
            Play(SpriteLibrary.Fx("explosion1"), pos, 0.45f, 0.35f * size, 0.9f * size, Color.white, 12, Vector2.zero, Random.Range(0, 360f));
            Play(SpriteLibrary.Circle(64, true), pos, 0.9f, 0.4f * size, 1.6f * size, new Color(0.35f, 0.33f, 0.3f, 0.55f), 11,
                Random.insideUnitCircle * 0.4f);
        }

        public static void MuzzleFlash(Vector2 pos, Vector2 dir)
        {
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Play(SpriteLibrary.Fx("explosion3"), pos, 0.18f, 0.35f, 0.6f, Color.white, 12, dir * 0.5f, ang);
            Play(SpriteLibrary.Circle(64, true), pos + dir * 0.2f, 1.0f, 0.3f, 1.1f, new Color(0.9f, 0.9f, 0.88f, 0.5f), 11, dir * 0.8f);
        }

        public static void Splash(Vector2 pos)
        {
            Play(SpriteLibrary.Ring(64, 6), pos, 0.6f, 0.1f, 0.8f, new Color(1, 1, 1, 0.8f), -40);
            Play(SpriteLibrary.Circle(32, true), pos, 0.4f, 0.2f, 0.5f, new Color(1, 1, 1, 0.9f), -39);
        }

        public static void Dust(Vector2 pos)
        {
            Play(SpriteLibrary.Circle(64, true), pos, 0.5f, 0.2f, 0.7f, new Color(0.85f, 0.75f, 0.55f, 0.8f), 11);
        }

        public static void Foam(Vector2 pos, float size)
        {
            Play(SpriteLibrary.Circle(32, true), pos, 1.3f, 0.25f * size, 0.7f * size, new Color(1, 1, 1, 0.45f), -45);
        }

        public static void Wake(Vector2 pos, Vector2 drift, float size)
        {
            Play(SpriteLibrary.Circle(32, true), pos, 1.7f, 0.16f * size, 0.62f * size, new Color(1, 1, 1, 0.34f), -45, drift);
        }

        /// <summary>A warm glow at a gun port: the "about to fire" tell.</summary>
        public static void Glow(Vector2 pos, Vector2 drift, float duration)
        {
            Play(SpriteLibrary.Circle(64, true), pos, duration, 0.25f, 0.7f, new Color(1f, 0.62f, 0.25f, 0.9f), 7, drift);
        }

        public static void Debris(Vector2 pos)
        {
            for (int i = 0; i < 3; i++)
            {
                var v = Random.insideUnitCircle * 1.8f;
                Play(SpriteLibrary.Part("wood (" + Random.Range(1, 5) + ")"), pos + Random.insideUnitCircle * 0.3f, 1.4f, 1f, 0.8f,
                    Color.white, 3, v, Random.Range(0, 360f), Random.Range(-200f, 200f));
            }
        }
    }
}
