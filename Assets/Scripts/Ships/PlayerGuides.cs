using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// In-world readability aids for the player's ship:
    ///  - Broadside guides: one faint line per gun on each side. They grow out to full range as the
    ///    side reloads and light up brass when an enemy sits inside that broadside - "fire now".
    ///  - Course preview: a short dotted line showing where the current helm and speed will take you.
    /// </summary>
    public class PlayerGuides : MonoBehaviour
    {
        PlayerController player;
        Transform root;
        readonly List<SpriteRenderer> portLines = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> stbdLines = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
        readonly List<Vector2> ports = new List<Vector2>();
        const int DotCount = 14;
        const float LineWidth = 0.045f;

        public void Init(PlayerController p)
        {
            player = p;
            root = new GameObject("[PlayerGuides]").transform;
            for (int i = 0; i < p.Cannons.GunsPerSide; i++)
            {
                portLines.Add(NewSprite("PortGuide", SpriteLibrary.White(), -30));
                stbdLines.Add(NewSprite("StbdGuide", SpriteLibrary.White(), -30));
            }
            for (int i = 0; i < DotCount; i++) dots.Add(NewSprite("Course", SpriteLibrary.Circle(32, false), -31));
        }

        SpriteRenderer NewSprite(string name, Sprite s, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        void OnDestroy() { if (root != null) Destroy(root.gameObject); }

        void LateUpdate()
        {
            bool show = player != null && player.Controllable && !player.Health.IsDead &&
                        GameFlow.Instance != null && GameFlow.Instance.State == GameState.Playing;
            root.gameObject.SetActive(show);
            if (!show) return;

            DrawSide(Side.Port, portLines);
            DrawSide(Side.Starboard, stbdLines);
            DrawCourse();
        }

        void DrawSide(Side side, List<SpriteRenderer> lines)
        {
            var guns = player.Cannons;
            float progress = guns.ReloadProgress(side);
            bool ready = progress >= 1f && guns.Ammo != 0;
            bool onTarget = ready && EnemyInBroadside(side);
            Vector2 dir = guns.SideVector(side);
            guns.GunPorts(side, ports);
            float len = Mathf.Lerp(0.5f, guns.Range * 0.92f, progress);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            Color c = onTarget ? new Color(1f, 0.78f, 0.35f, 0.75f)
                    : ready ? new Color(1f, 1f, 1f, 0.22f)
                    : new Color(1f, 1f, 1f, 0.08f);
            float width = onTarget ? LineWidth * 1.6f : LineWidth;

            for (int i = 0; i < lines.Count; i++)
            {
                var sr = lines[i];
                bool active = i < ports.Count;
                sr.gameObject.SetActive(active);
                if (!active) continue;
                Vector2 start = ports[i] + dir * 0.15f;
                sr.transform.position = start + dir * len * 0.5f;
                sr.transform.rotation = Quaternion.Euler(0, 0, angle);
                sr.transform.localScale = new Vector3(len, width, 1f);
                // Fade toward the far end by stacking alpha on the middle gun.
                sr.color = c;
            }
        }

        bool EnemyInBroadside(Side side)
        {
            Vector2 pos = player.transform.position;
            Vector2 dir = player.Cannons.SideVector(side);
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.State == EnemyState.Sunk || e.State == EnemyState.Surrender || e.State == EnemyState.Leaving) continue;
                Vector2 to = (Vector2)e.transform.position - pos;
                if (to.magnitude > player.Cannons.Range * 0.95f) continue;
                if (Vector2.Angle(dir, to) < 18f) return true;
            }
            return false;
        }

        void DrawCourse()
        {
            var mv = player.Movement;
            float speed = Mathf.Max(mv.Speed, 0.01f);
            bool visible = speed > 0.6f;
            Vector2 pos = player.transform.position;
            float rot = player.transform.eulerAngles.z;
            float step = 0.16f;
            float turn = -mv.Rudder * mv.TurnRate * mv.TurnScale;
            // Start the preview a little ahead of the bow.
            Vector2 heading = new Vector2(-Mathf.Sin(rot * Mathf.Deg2Rad), Mathf.Cos(rot * Mathf.Deg2Rad));
            pos += heading * 1.1f * player.transform.lossyScale.x;
            for (int i = 0; i < dots.Count; i++)
            {
                rot += turn * step;
                heading = new Vector2(-Mathf.Sin(rot * Mathf.Deg2Rad), Mathf.Cos(rot * Mathf.Deg2Rad));
                pos += heading * speed * step;
                var d = dots[i];
                d.gameObject.SetActive(visible);
                if (!visible) continue;
                d.transform.position = pos;
                float k = i / (float)(dots.Count - 1);
                float s = Mathf.Lerp(0.13f, 0.07f, k);
                d.transform.localScale = new Vector3(s, s, 1f);
                d.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 0.05f, k));
            }
        }
    }
}
