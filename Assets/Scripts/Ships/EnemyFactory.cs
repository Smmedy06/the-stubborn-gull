using UnityEngine;

namespace StubbornGull
{
    public enum EnemyKind { Skiff, Brig, Guardian }

    /// <summary>Stats for one ship type. Data, not code.</summary>
    public struct ShipStats
    {
        public float Scale, Hull, MaxSpeed, TurnRate, Reload, Damage, Range, WindInfluence;
        public int Guns;
    }

    /// <summary>
    /// Factory pattern: the one place ships are assembled. A ship is just components on one
    /// GameObject: Movement, Health, Cannons, Visual, plus PlayerController or EnemyAI.
    /// </summary>
    public static class EnemyFactory
    {
        public static readonly ShipStats PlayerStats = new ShipStats
        {
            Scale = 0.9f, Hull = 120, MaxSpeed = 6.4f, TurnRate = 95f, Reload = 2.2f, Damage = 10f, Range = 10.5f,
            WindInfluence = 1f, Guns = 3,
        };

        public static ShipStats StatsFor(EnemyKind kind, HarborDef harbor)
        {
            switch (kind)
            {
                case EnemyKind.Skiff:
                    return new ShipStats { Scale = 0.68f, Hull = 45, MaxSpeed = 5.4f, TurnRate = 100f, Reload = 3.4f,
                        Damage = 6f, Range = 8.5f, WindInfluence = 0.5f, Guns = 2 };
                case EnemyKind.Brig:
                    return new ShipStats { Scale = 0.88f, Hull = 95, MaxSpeed = 4.7f, TurnRate = 70f, Reload = 3.1f,
                        Damage = 8f, Range = 9.5f, WindInfluence = 0.5f, Guns = 3 };
                default:
                    return new ShipStats { Scale = 1.05f, Hull = harbor != null ? harbor.GuardianHull : 200, MaxSpeed = 4.5f,
                        TurnRate = 65f, Reload = 2.9f, Damage = 9f, Range = 10f, WindInfluence = 0.45f,
                        Guns = harbor != null ? harbor.GuardianGuns : 3 };
            }
        }

        static Transform shipRoot;

        public static GameObject BuildShip(string name, ShipColor color, ShipStats stats, Team team, Vector2 pos, float rotation)
        {
            if (shipRoot == null) shipRoot = new GameObject("[Ships]").transform;
            var go = new GameObject(name);
            go.transform.SetParent(shipRoot);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, 0, rotation);
            go.transform.localScale = Vector3.one * stats.Scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLibrary.Ship(color, 0);
            sr.sortingOrder = team == Team.Player ? 2 : 1;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.mass = 2f;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.78f, 1.62f);

            var move = go.AddComponent<ShipMovement>();
            move.MaxSpeed = stats.MaxSpeed;
            move.TurnRate = stats.TurnRate;
            move.WindInfluence = stats.WindInfluence;

            var hp = go.AddComponent<Health>();
            hp.Setup(team, stats.Hull);

            var guns = go.AddComponent<Cannons>();
            guns.GunsPerSide = stats.Guns;
            guns.ReloadTime = stats.Reload;
            guns.Damage = stats.Damage;
            guns.Range = stats.Range;

            var vis = go.AddComponent<ShipVisual>();
            vis.Init(sr, hp, color, team != Team.Player);

            // Feedback: damage numbers and camera shake.
            hp.Damaged += (amount, at) =>
            {
                if (UIManager.Instance != null) UIManager.Instance.DamagePopup(at, amount, team == Team.Player);
                CameraFollow.Shake(team == Team.Player ? 0.25f + amount * 0.02f : 0.06f);
            };

            // Ramming hurts both ships (and the player when hitting rocks).
            move.Collided += impact =>
            {
                if (impact > 3f) hp.Damage((impact - 3f) * 3f, go.transform.position);
                if (impact > 2f) AudioManager.Play(Sfx.Thud, go.transform.position, Mathf.Clamp01(impact / 6f));
            };
            return go;
        }

        public static PlayerController CreatePlayer(Vector2 pos, float rotation)
        {
            var go = BuildShip("The Stubborn Gull", ShipColor.White, PlayerStats, Team.Player, pos, rotation);
            go.GetComponent<Cannons>().SetAmmo(GameConfig.StartAmmo);
            go.GetComponent<ShipMovement>().SailLevel = 0;
            return go.AddComponent<PlayerController>();
        }

        public static EnemyAI Spawn(EnemyKind kind, Vector2 pos, HarborDef harbor = null, Vector2? home = null, float patrolRadius = 8f)
        {
            var stats = StatsFor(kind, harbor);
            var color = kind == EnemyKind.Guardian && harbor != null ? harbor.Color : ShipColor.Black;
            string name = kind == EnemyKind.Guardian && harbor != null ? harbor.GuardianName : kind.ToString();
            var go = BuildShip(name, color, stats, Team.Enemy, pos, Random.Range(0f, 360f));
            go.GetComponent<Cannons>().SetAmmo(-1);
            if (kind == EnemyKind.Guardian) go.GetComponent<Health>().Floor = 1f;
            var ai = go.AddComponent<EnemyAI>();
            ai.Setup(kind, harbor, home ?? pos, patrolRadius, stats.Scale);
            return ai;
        }
    }
}
