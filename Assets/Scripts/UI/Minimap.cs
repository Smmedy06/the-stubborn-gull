using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StubbornGull
{
    /// <summary>Corner sea chart: islands, harbors (locked = solid ring, open = pulsing), the reef, ships and the Gull.</summary>
    public class Minimap : MonoBehaviour
    {
        RectTransform map;
        RectTransform playerMark;
        readonly List<Image> enemyMarks = new List<Image>();
        readonly List<(Harbor harbor, Image ring)> harborMarks = new List<(Harbor, Image)>();
        Image reefMark;
        Vector2 size;

        public void Build(RectTransform card, List<Harbor> harbors, Vector2 mapSize)
        {
            size = mapSize;
            var frame = UIFactory.At(card, "Frame", UIFactory.BC, UIFactory.BC, new Vector2(0, 10), size + new Vector2(4, 4));
            UIFactory.Img(frame, Theme.Ink, SpriteLibrary.RoundedRect(8), true);
            map = UIFactory.At(frame, "Map", UIFactory.MC, Vector2.zero, size);
            UIFactory.Img(map, new Color(0.25f, 0.55f, 0.74f), SpriteLibrary.RoundedRect(7), true);

            var sand = new Color(0.98f, 0.9f, 0.68f);
            foreach (var h in GameConfig.Harbors) Blob(h.Center, h.Radius, sand);
            foreach (var v in GameConfig.Islets) Blob(new Vector2(v.x, v.y), new Vector2(v.z, v.w), sand);

            reefMark = Mark(GameConfig.ReefCenter, new Vector2(20, 20), new Color(0.7f, 0.62f, 1f, 0.9f), SpriteLibrary.Ring(64, 8));

            foreach (var h in harbors)
            {
                var c = h.Def.HasGuardian ? Theme.ColorOf(h.Def.Color) : Theme.Text;
                harborMarks.Add((h, Mark(h.DockPoint, new Vector2(14, 14), c, SpriteLibrary.Ring(64, 14))));
            }

            playerMark = Mark(Vector2.zero, new Vector2(12, 18), Color.white, SpriteLibrary.Arrow(32)).rectTransform;
        }

        Vector2 ToMap(Vector2 world) => new Vector2(world.x / (GameConfig.MapHalfWidth * 2f) * size.x, world.y / (GameConfig.MapHalfHeight * 2f) * size.y);
        Vector2 ToMapSize(Vector2 w) => new Vector2(w.x / (GameConfig.MapHalfWidth * 2f) * size.x, w.y / (GameConfig.MapHalfHeight * 2f) * size.y);

        void Blob(Vector2 center, Vector2 radius, Color c)
        {
            var rt = UIFactory.At(map, "Island", UIFactory.MC, ToMap(center), ToMapSize(radius * 2f));
            UIFactory.Img(rt, c, SpriteLibrary.Circle(64, false));
        }

        Image Mark(Vector2 world, Vector2 px, Color c, Sprite s)
        {
            var rt = UIFactory.At(map, "Mark", UIFactory.MC, ToMap(world), px);
            return UIFactory.Img(rt, c, s);
        }

        void Update()
        {
            var p = PlayerController.Instance;
            if (p != null)
            {
                playerMark.anchoredPosition = ToMap(p.transform.position);
                playerMark.localRotation = Quaternion.Euler(0, 0, p.transform.eulerAngles.z);
                playerMark.SetAsLastSibling();
            }

            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
            foreach (var (h, ring) in harborMarks)
            {
                var col = ring.color;
                col.a = h.Locked ? 0.95f : pulse;
                ring.color = col;
                ring.rectTransform.sizeDelta = h.Locked ? new Vector2(14, 14) : new Vector2(18, 18);
            }
            var gm = GameManager.Instance;
            if (gm != null && gm.ChartPieces >= 4) reefMark.color = Theme.WithAlpha(Theme.Brass, pulse);

            int i = 0;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.State == EnemyState.Sunk || e.State == EnemyState.Leaving) continue;
                if (i >= enemyMarks.Count)
                {
                    var rt = UIFactory.At(map, "Enemy", UIFactory.MC, Vector2.zero, new Vector2(6, 6));
                    enemyMarks.Add(UIFactory.Img(rt, Color.white, SpriteLibrary.Circle(32, false)));
                }
                var m = enemyMarks[i++];
                m.gameObject.SetActive(true);
                m.rectTransform.anchoredPosition = ToMap(e.transform.position);
                m.rectTransform.sizeDelta = e.IsGuardian ? new Vector2(10, 10) : new Vector2(6, 6);
                m.color = e.IsGuardian ? Theme.ColorOf(e.Harbor.Color) : new Color(0.08f, 0.1f, 0.12f, 0.9f);
                if (e.State == EnemyState.Surrender) m.color = new Color(1, 1, 1, pulse);
            }
            for (; i < enemyMarks.Count; i++) enemyMarks[i].gameObject.SetActive(false);
        }
    }
}
