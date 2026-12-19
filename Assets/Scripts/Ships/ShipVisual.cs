using System;
using System.Collections;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Shows a ship's condition: swaps the Kenney sprite between intact, damaged, badly damaged
    /// and wreck; flickers fire on a low hull; flashes on hits; draws a hull bar; sinks.
    /// It only listens to Health, so ship logic never touches visuals.
    /// </summary>
    public class ShipVisual : MonoBehaviour
    {
        public ShipColor Color;
        public bool ShowHullBar = true;

        SpriteRenderer body;
        Health health;
        Transform barRoot, barFill;
        SpriteRenderer barFillSr;
        SpriteRenderer[] fires = new SpriteRenderer[2];
        SpriteRenderer whiteFlag;
        float flash;
        int stage = -1;
        bool sinking;

        public void Init(SpriteRenderer renderer, Health hp, ShipColor color, bool hullBar)
        {
            body = renderer;
            health = hp;
            Color = color;
            ShowHullBar = hullBar;
            health.Changed += OnChanged;
            health.Damaged += (a, at) => flash = 0.15f;

            for (int i = 0; i < fires.Length; i++)
            {
                var f = new GameObject("Fire" + i);
                f.transform.SetParent(transform, false);
                f.transform.localPosition = new Vector3(i == 0 ? -0.18f : 0.2f, i == 0 ? 0.25f : -0.3f, 0);
                fires[i] = f.AddComponent<SpriteRenderer>();
                fires[i].sprite = SpriteLibrary.Fx(i == 0 ? "fire1" : "fire2");
                fires[i].sortingOrder = 4;
                f.SetActive(false);
            }

            var flag = new GameObject("WhiteFlag");
            flag.transform.SetParent(transform, false);
            flag.transform.localPosition = new Vector3(0, 0.15f, 0);
            whiteFlag = flag.AddComponent<SpriteRenderer>();
            whiteFlag.sprite = SpriteLibrary.Part("sailLarge (13)");
            whiteFlag.sortingOrder = 3;
            flag.SetActive(false);

            if (ShowHullBar)
            {
                barRoot = new GameObject("HullBar").transform;
                barRoot.SetParent(transform, false);
                var bg = new GameObject("Bg").AddComponent<SpriteRenderer>();
                bg.transform.SetParent(barRoot, false);
                bg.sprite = SpriteLibrary.White();
                bg.color = new UnityEngine.Color(0, 0, 0, 0.55f);
                bg.sortingOrder = 20;
                bg.transform.localScale = new Vector3(1.1f, 0.14f, 1);
                barFillSr = new GameObject("Fill").AddComponent<SpriteRenderer>();
                barFill = barFillSr.transform;
                barFill.SetParent(barRoot, false);
                barFillSr.sprite = SpriteLibrary.White();
                barFillSr.sortingOrder = 21;
                barFill.localScale = new Vector3(1.0f, 0.08f, 1);
            }
            OnChanged(health.Current, health.Max);
        }

        void OnDestroy() { if (health != null) health.Changed -= OnChanged; }

        void OnChanged(float cur, float max)
        {
            float f = max <= 0 ? 0 : cur / max;
            int s = cur <= 0 ? 3 : f > 0.66f ? 0 : f > 0.33f ? 1 : 2;
            if (s != stage)
            {
                stage = s;
                body.sprite = SpriteLibrary.Ship(Color, s);
            }
            if (!sinking)
            {
                fires[0].gameObject.SetActive(f < 0.45f && cur > 0);
                fires[1].gameObject.SetActive(f < 0.25f && cur > 0);
            }
            if (barFill != null)
            {
                barFill.localScale = new Vector3(Mathf.Max(0.001f, f), 0.08f, 1);
                barFill.localPosition = new Vector3(-(1f - f) * 0.5f, 0, 0);
                barFillSr.color = UnityEngine.Color.Lerp(new UnityEngine.Color(0.9f, 0.2f, 0.15f), new UnityEngine.Color(0.3f, 0.85f, 0.3f), f);
                barRoot.gameObject.SetActive(f < 0.999f && cur > 0);
            }
        }

        public void SetSurrendered(bool on)
        {
            whiteFlag.gameObject.SetActive(on);
        }

        void LateUpdate()
        {
            if (flash > 0f) flash -= Time.deltaTime;
            body.color = flash > 0f ? new UnityEngine.Color(1f, 0.55f, 0.5f) : (sinking ? body.color : UnityEngine.Color.white);

            if (barRoot != null)
            {
                float scale = transform.lossyScale.x;
                barRoot.rotation = Quaternion.identity;
                barRoot.position = transform.position + new Vector3(0, 1.25f * scale, 0);
                barRoot.localScale = Vector3.one / Mathf.Max(0.01f, scale);
            }
            for (int i = 0; i < fires.Length; i++)
            {
                if (!fires[i].gameObject.activeSelf) continue;
                float w = 1f + Mathf.Sin(Time.time * (14f + i * 5f)) * 0.12f;
                fires[i].transform.localScale = new Vector3(w, 2f - w, 1f);
                fires[i].transform.rotation = Quaternion.identity;
            }
        }

        /// <summary>Plays the sinking animation, then calls back.</summary>
        public void Sink(Action done)
        {
            if (sinking) return;
            StartCoroutine(SinkRoutine(done));
        }

        IEnumerator SinkRoutine(Action done)
        {
            sinking = true;
            body.sprite = SpriteLibrary.Ship(Color, 3);
            foreach (var f in fires) f.gameObject.SetActive(false);
            if (barRoot != null) barRoot.gameObject.SetActive(false);
            whiteFlag.gameObject.SetActive(false);
            Vector3 start = transform.localScale;
            float t = 0f;
            float spin = UnityEngine.Random.Range(-25f, 25f);
            while (t < 1f)
            {
                t += Time.deltaTime / 2.2f;
                transform.localScale = start * Mathf.Lerp(1f, 0.75f, t);
                transform.Rotate(0, 0, spin * Time.deltaTime);
                body.color = new UnityEngine.Color(1, 1, 1, 1f - t);
                if (UnityEngine.Random.value < 0.2f) Fx.Foam((Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f, start.x * 1.5f);
                yield return null;
            }
            done?.Invoke();
        }

        public void ResetVisual(Vector3 scale)
        {
            StopAllCoroutines();
            sinking = false;
            transform.localScale = scale;
            body.color = UnityEngine.Color.white;
            stage = -1;
            OnChanged(health.Current, health.Max);
        }
    }
}
