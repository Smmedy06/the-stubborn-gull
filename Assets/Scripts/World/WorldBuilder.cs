using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace StubbornGull
{
    /// <summary>
    /// Paints the Salt Ring from GameConfig: open water, sandy islands on a Tilemap (with
    /// auto-picked shoreline tiles and a shallow-water ring), palms and rocks, forts at each
    /// Lord's harbor, and the Undertow Reef.
    /// </summary>
    public class WorldBuilder
    {
        // Kenney tile indices (see tiles_sheet.png). Sand edges; shallow water uses the same layout +9 / +54.
        const int SandTL = 1, SandT = 2, SandTR = 3, SandL = 17, SandC = 18, SandR = 19, SandBL = 33, SandB = 34, SandBR = 35;
        const int InnerSE = 4, InnerSW = 5, InnerNE = 20, InnerNW = 21;
        const int ShallowEdgeOffset = 9, ShallowInnerOffset = 54;
        const int Water = 73;
        static readonly int[] SandSpeckle = { 68, 69 };
        static readonly int[] Palms = { 70, 71, 72 };
        static readonly int[] Rocks = { 49, 50, 51, 65, 66, 67 };
        const int Tower = 13, WallH = 16, WallV = 15, GateH = 76, GateV = 60;

        readonly int w, h, ox, oy;
        readonly bool[,] land;
        readonly bool[,] shallowExtra;
        readonly Dictionary<int, Tile> tiles = new Dictionary<int, Tile>();
        Transform root, decoRoot;
        Tilemap landMap, shallowMap;

        public readonly List<Harbor> Harbors = new List<Harbor>();

        public WorldBuilder()
        {
            w = Mathf.CeilToInt(GameConfig.MapHalfWidth * 2) + 2;
            h = Mathf.CeilToInt(GameConfig.MapHalfHeight * 2) + 2;
            ox = w / 2;
            oy = h / 2;
            land = new bool[w, h];
            shallowExtra = new bool[w, h];
        }

        bool Land(int x, int y) => x >= -ox && y >= -oy && x < w - ox && y < h - oy && land[x + ox, y + oy];
        void SetLand(int x, int y, bool v) { if (x >= -ox && y >= -oy && x < w - ox && y < h - oy) land[x + ox, y + oy] = v; }

        Tile T(int index, bool solid)
        {
            int key = solid ? index : -index;
            if (tiles.TryGetValue(key, out var t)) return t;
            t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = SpriteLibrary.Tile(index);
            t.colliderType = solid ? Tile.ColliderType.Sprite : Tile.ColliderType.None;
            tiles[key] = t;
            return t;
        }

        public void Build()
        {
            root = new GameObject("[World]").transform;
            decoRoot = new GameObject("Decorations").transform;
            decoRoot.SetParent(root);

            BuildWater();

            // 1) Rasterise island shapes into the land mask.
            foreach (var def in GameConfig.Harbors) Blob(def.Center, def.Radius, def.Seed);
            for (int i = 0; i < GameConfig.Islets.Length; i++)
            {
                var v = GameConfig.Islets[i];
                Blob(new Vector2Int((int)v.x, (int)v.y), new Vector2Int((int)v.z, (int)v.w), 100 + i * 7);
            }
            CleanMask(land, Land, SetLand);
            MarkReefLagoon();

            // 2) Tilemaps.
            var grid = new GameObject("Grid").AddComponent<Grid>();
            grid.transform.SetParent(root);
            shallowMap = NewTilemap(grid.transform, "Shallows", -90, false);
            landMap = NewTilemap(grid.transform, "Land", -80, true);

            PaintShallows();
            PaintLand();

            // 3) Harbors, forts, decoration, reef.
            foreach (var def in GameConfig.Harbors) BuildHarbor(def);
            Decorate();
            BuildReef();
            BuildRoughWater();
        }

        // ------------------------------------------------------------------ water

        void BuildWater()
        {
            var go = new GameObject("Sea");
            go.transform.SetParent(root);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLibrary.Tile(Water);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(GameConfig.MapHalfWidth * 2 + 60, GameConfig.MapHalfHeight * 2 + 60);
            sr.sortingOrder = -100;
        }

        void BuildRoughWater()
        {
            // A darker, choppy band around the edge of the sea.
            float W = GameConfig.MapHalfWidth, H = GameConfig.MapHalfHeight, band = GameConfig.RoughWaterBand;
            var color = new Color(0.05f, 0.18f, 0.35f, 0.35f);
            Rect[] rects =
            {
                new Rect(-W - 30, H - band, 2 * W + 60, band + 30),
                new Rect(-W - 30, -H - 30, 2 * W + 60, band + 30),
                new Rect(-W - 30, -H + band, band + 30, 2 * H - 2 * band),
                new Rect(W - band, -H + band, band + 30, 2 * H - 2 * band),
            };
            foreach (var r in rects)
            {
                var go = new GameObject("RoughWater");
                go.transform.SetParent(root);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteLibrary.White();
                sr.color = color;
                sr.sortingOrder = -60;
                go.transform.position = r.center;
                go.transform.localScale = new Vector3(r.width, r.height, 1);
            }
        }

        // ------------------------------------------------------------------ islands

        void Blob(Vector2Int c, Vector2Int r, int seed)
        {
            float s1 = seed * 1.37f, s2 = seed * 2.11f;
            for (int y = -r.y - 3; y <= r.y + 3; y++)
            for (int x = -r.x - 3; x <= r.x + 3; x++)
            {
                float nx = x / (float)r.x, ny = y / (float)r.y;
                float a = Mathf.Atan2(ny, nx);
                float rad = 1f + 0.16f * Mathf.Sin(3 * a + s1) + 0.09f * Mathf.Sin(5 * a + s2);
                if (nx * nx + ny * ny < rad * rad) SetLand(c.x + x, c.y + y, true);
            }
        }

        delegate bool MaskGet(int x, int y);
        delegate void MaskSet(int x, int y, bool v);

        /// <summary>Removes one-tile-thin spits that no shoreline tile can draw.</summary>
        void CleanMask(bool[,] mask, MaskGet get, MaskSet set)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                bool changed = false;
                for (int y = -oy; y < h - oy; y++)
                for (int x = -ox; x < w - ox; x++)
                {
                    if (!get(x, y)) continue;
                    bool n = get(x, y + 1), s = get(x, y - 1), e = get(x + 1, y), wv = get(x - 1, y);
                    if ((!n && !s) || (!e && !wv))
                    {
                        set(x, y, false);
                        changed = true;
                    }
                }
                if (!changed) break;
            }
        }

        /// <summary>Shoreline auto-tiling: picks the edge/corner tile from the four neighbours and diagonals.</summary>
        static int PickTile(MaskGet m, int x, int y, int edgeOffset, int innerOffset, int center)
        {
            bool n = m(x, y + 1), s = m(x, y - 1), e = m(x + 1, y), wv = m(x - 1, y);
            if (!n && !wv) return SandTL + edgeOffset;
            if (!n && !e) return SandTR + edgeOffset;
            if (!n) return SandT + edgeOffset;
            if (!s && !wv) return SandBL + edgeOffset;
            if (!s && !e) return SandBR + edgeOffset;
            if (!s) return SandB + edgeOffset;
            if (!wv) return SandL + edgeOffset;
            if (!e) return SandR + edgeOffset;
            if (!m(x + 1, y - 1)) return InnerSE + innerOffset;
            if (!m(x - 1, y - 1)) return InnerSW + innerOffset;
            if (!m(x + 1, y + 1)) return InnerNE + innerOffset;
            if (!m(x - 1, y + 1)) return InnerNW + innerOffset;
            return center;
        }

        void PaintLand()
        {
            var rng = new System.Random(7);
            var pos = new List<Vector3Int>();
            var tl = new List<TileBase>();
            for (int y = -oy; y < h - oy; y++)
            for (int x = -ox; x < w - ox; x++)
            {
                if (!Land(x, y)) continue;
                // Light sand inside; tile 18 is the darker shore-band colour, so it is not used here.
                int center = SandSpeckle[rng.Next(SandSpeckle.Length)];
                int idx = PickTile(Land, x, y, 0, 0, center);
                pos.Add(new Vector3Int(x, y, 0));
                tl.Add(T(idx, true));
            }
            landMap.SetTiles(pos.ToArray(), tl.ToArray());
        }

        void PaintShallows()
        {
            var shallow = new bool[w, h];
            bool S(int x, int y) => x >= -ox && y >= -oy && x < w - ox && y < h - oy && shallow[x + ox, y + oy];
            void SetS(int x, int y, bool v) { if (x >= -ox && y >= -oy && x < w - ox && y < h - oy) shallow[x + ox, y + oy] = v; }

            for (int y = -oy; y < h - oy; y++)
            for (int x = -ox; x < w - ox; x++)
            {
                bool any = shallowExtra[x + ox, y + oy];
                for (int dy = -1; dy <= 1 && !any; dy++)
                for (int dx = -1; dx <= 1 && !any; dx++)
                    if (Land(x + dx, y + dy)) any = true;
                shallow[x + ox, y + oy] = any;
            }
            CleanMask(shallow, S, SetS);

            var pos = new List<Vector3Int>();
            var tl = new List<TileBase>();
            for (int y = -oy; y < h - oy; y++)
            for (int x = -ox; x < w - ox; x++)
            {
                if (!S(x, y)) continue;
                int idx = PickTile(S, x, y, ShallowEdgeOffset, ShallowInnerOffset, 27);
                pos.Add(new Vector3Int(x, y, 0));
                tl.Add(T(idx, false));
            }
            shallowMap.SetTiles(pos.ToArray(), tl.ToArray());
        }

        Tilemap NewTilemap(Transform parent, string name, int order, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            var map = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingOrder = order;
            if (solid)
            {
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
                var tc = go.AddComponent<TilemapCollider2D>();
                tc.compositeOperation = Collider2D.CompositeOperation.Merge;
                var cc = go.AddComponent<CompositeCollider2D>();
                cc.geometryType = CompositeCollider2D.GeometryType.Polygons;
            }
            return map;
        }

        // ------------------------------------------------------------------ harbors & forts

        void BuildHarbor(HarborDef def)
        {
            Vector2 dir = GameConfig.DockDirection(def.Dock);
            Vector2Int step = new Vector2Int(Mathf.RoundToInt(dir.x), Mathf.RoundToInt(dir.y));

            // Walk from the island centre toward the harbor side until we leave the sand.
            Vector2Int cell = def.Center;
            int guard = 0;
            while (Land(cell.x + step.x, cell.y + step.y) && guard++ < 40) cell += step;
            Vector2Int shoreCell = cell;                // last sand cell
            Vector2Int fortCell = shoreCell - step;      // one cell inland: fort line

            Vector2 dock = (Vector2)shoreCell + dir * 3.2f + new Vector2(0.5f, 0.5f);
            Vector2 guardianHome = dock + dir * 7f;

            var go = new GameObject("Harbor_" + def.Id);
            go.transform.SetParent(root);
            var harbor = go.AddComponent<Harbor>();
            harbor.Init(def, dock, guardianHome);
            Harbors.Add(harbor);

            // Fort wall across the harbor side with a gate in the middle and towers at the ends.
            bool horizontal = def.Dock == DockSide.North || def.Dock == DockSide.South;
            Vector2Int along = horizontal ? Vector2Int.right : Vector2Int.up;
            int half = 3;
            for (int i = -half; i <= half; i++)
            {
                Vector2Int c = fortCell + along * i;
                if (!Land(c.x, c.y)) continue;
                int idx;
                if (Mathf.Abs(i) == half) idx = Tower;
                else if (i == 0) idx = horizontal ? GateH : GateV;
                else idx = horizontal ? WallH : WallV;
                var deco = Deco(idx, new Vector2(c.x + 0.5f, c.y + 0.5f), Mathf.Abs(i) == half ? -69 : -70);
                if (def.HasGuardian && Mathf.Abs(i) == half)
                {
                    var tower = deco.gameObject.AddComponent<FortTower>();
                    tower.Init(harbor);
                    harbor.Towers.Add(tower);
                }
                reserved.Add(c);
                foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    reserved.Add(c + d);
            }
        }

        readonly HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();

        Transform Deco(int tileIndex, Vector2 pos, int order, float scale = 1f, float rot = 0f)
        {
            var go = new GameObject("Deco_" + tileIndex);
            go.transform.SetParent(decoRoot);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(0, 0, rot);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLibrary.Tile(tileIndex);
            sr.sortingOrder = order;
            return go.transform;
        }

        void Decorate()
        {
            var rng = new System.Random(1234);
            for (int y = -oy; y < h - oy; y++)
            for (int x = -ox; x < w - ox; x++)
            {
                if (!Land(x, y)) continue;
                var c = new Vector2Int(x, y);
                if (reserved.Contains(c)) continue;
                bool interior = true;
                for (int dy = -1; dy <= 1 && interior; dy++)
                for (int dx = -1; dx <= 1 && interior; dx++)
                    if (!Land(x + dx, y + dy)) interior = false;
                if (!interior) continue;
                double r = rng.NextDouble();
                var p = new Vector2(x + 0.5f + (float)(rng.NextDouble() - 0.5) * 0.4f, y + 0.5f + (float)(rng.NextDouble() - 0.5) * 0.4f);
                if (r < 0.16) Deco(Palms[rng.Next(Palms.Length)], p, -66, 0.8f + (float)rng.NextDouble() * 0.5f, rng.Next(360));
                else if (r < 0.22) Deco(Rocks[rng.Next(Rocks.Length)], p, -67, 0.6f + (float)rng.NextDouble() * 0.4f, rng.Next(360));
            }
        }

        // ------------------------------------------------------------------ reef

        /// <summary>Shallow water inside the reef ring.</summary>
        void MarkReefLagoon()
        {
            Vector2 c = GameConfig.ReefCenter;
            for (int y = -8; y <= 8; y++)
            for (int x = -8; x <= 8; x++)
                if (x * x + y * y <= 64)
                {
                    int gx = Mathf.FloorToInt(c.x) + x + ox, gy = Mathf.FloorToInt(c.y) + y + oy;
                    if (gx >= 0 && gy >= 0 && gx < w && gy < h) shallowExtra[gx, gy] = true;
                }
        }

        void BuildReef()
        {
            Vector2 c = GameConfig.ReefCenter;
            var rng = new System.Random(99);
            int ringCount = 26;
            for (int i = 0; i < ringCount; i++)
            {
                float ang = i / (float)ringCount * 360f;
                if (ang > 250f && ang < 290f) continue; // the channel opens to the south
                float rad = GameConfig.ReefRadius + (float)(rng.NextDouble() - 0.5) * 1.2f;
                Vector2 p = c + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * rad;
                var t = Deco(Rocks[rng.Next(Rocks.Length)], p, -67, 0.9f + (float)rng.NextDouble() * 0.5f, rng.Next(360));
                var col = t.gameObject.AddComponent<CircleCollider2D>();
                col.radius = 0.32f;
            }
            var reefGo = new GameObject("UndertowReef");
            reefGo.transform.SetParent(root);
            reefGo.transform.position = c;
            reefGo.AddComponent<Reef>().Init();
        }
    }
}
