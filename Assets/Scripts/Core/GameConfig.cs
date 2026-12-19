using UnityEngine;

namespace StubbornGull
{
    /// <summary>Sail colours, in the column order used by the Kenney "ship (n).png" sprites.</summary>
    public enum ShipColor { White = 0, Black = 1, Red = 2, Green = 3, Blue = 4, Yellow = 5 }

    public enum DockSide { North, South, East, West }

    public enum Team { Player, Enemy }

    /// <summary>One line of dialogue: who speaks, and what they say.</summary>
    public struct Line
    {
        public string Speaker;
        public string Text;
        public Line(string speaker, string text) { Speaker = speaker; Text = text; }
    }

    /// <summary>Static description of one harbor island. Island layout is data, not code.</summary>
    public class HarborDef
    {
        public string Id;
        public string IslandName;
        public string LordName;
        public Vector2Int Center;
        public Vector2Int Radius;
        public DockSide Dock;
        public ShipColor Color;
        public bool HasGuardian;
        public string GuardianName;
        public float GuardianHull;
        public int GuardianGuns;
        public int Seed;
        public Line[] MercyLines;
        public Line[] PlunderLines;
    }

    public class PatrolZoneDef
    {
        public Vector2 Center;
        public float Radius;
        public EnemyKind[] Ships;
        public PatrolZoneDef(Vector2 c, float r, params EnemyKind[] ships) { Center = c; Radius = r; Ships = ships; }
    }

    public static class GameConfig
    {
        // ---- World ----
        public const float MapHalfWidth = 80f;
        public const float MapHalfHeight = 60f;
        public const float RoughWaterBand = 7f;   // inside the edge, the sea pushes you back

        // ---- Wind ----
        public const float WindChangeInterval = 30f;
        public const float WindTurnDuration = 4f;
        public const float WindIntoFactor = 0.32f;   // speed multiplier sailing straight into the wind
        public const float WindWithFactor = 1.3f;    // speed multiplier sailing straight downwind

        // ---- Economy ----
        public const int StartGold = 40;
        public const int StartAmmo = 60;
        public const int MaxAmmo = 120;
        public const int RepairCostPer10Hull = 6;
        public const int AmmoPackSize = 15;
        public const int AmmoPackCost = 8;
        public const int PlunderGold = 90;
        public const int PlunderAmmo = 30;
        public const int MercyAmmoGift = 20;

        /// <summary>Enemies ignore the player this close to Low Tide: a safe place to learn the controls.</summary>
        public const float SafeWatersRadius = 15f;
        public const string HomeHarborId = "lowtide";
        public static readonly Vector2 ReefCenter = new Vector2(0f, 47f);
        public const float ReefRadius = 7f;

        public static readonly HarborDef[] Harbors =
        {
            new HarborDef
            {
                Id = HomeHarborId, IslandName = "Low Tide", LordName = "Old Maren",
                Center = new Vector2Int(0, -44), Radius = new Vector2Int(10, 6), Dock = DockSide.North,
                Color = ShipColor.White, HasGuardian = false, Seed = 11,
            },
            new HarborDef
            {
                Id = "brinehold", IslandName = "Brinehold", LordName = "Lord Varrow",
                Center = new Vector2Int(-52, -16), Radius = new Vector2Int(8, 7), Dock = DockSide.East,
                Color = ShipColor.Red, HasGuardian = true, GuardianName = "The Red Toll",
                GuardianHull = 170, GuardianGuns = 3, Seed = 23,
                MercyLines = new[]
                {
                    new Line("Harbormaster", "You let the Red Toll limp home. Varrow's own crew is telling that story in every tavern."),
                    new Line("Harbormaster", "The Lord's gone to ground in his tower. He left this behind. Said it was worthless."),
                    new Line("Kesh", "It's the first piece of my grandfather's chart. Not worthless to me."),
                    new Line("Harbormaster", "Our carpenters will patch your hull for nothing while you're here. Fair winds, captain."),
                },
                PlunderLines = new[]
                {
                    new Line("Harbormaster", "You stripped the Red Toll to the ribs. Nobody on this dock will meet your eye."),
                    new Line("Harbormaster", "Take your scrap of paper and go. Varrow won't be needing it."),
                    new Line("Kesh", "One piece down. Three Lords left."),
                },
            },
            new HarborDef
            {
                Id = "ironkeep", IslandName = "Ironkeep", LordName = "Lady Ilse",
                Center = new Vector2Int(54, -12), Radius = new Vector2Int(8, 7), Dock = DockSide.West,
                Color = ShipColor.Yellow, HasGuardian = true, GuardianName = "The Gilded Debt",
                GuardianHull = 210, GuardianGuns = 3, Seed = 37,
                MercyLines = new[]
                {
                    new Line("Lady Ilse", "You spared my captain. I keep ledgers, girl. I know a debt when I see one."),
                    new Line("Lady Ilse", "Here. Your grandfather's scrap. Consider us even."),
                    new Line("Kesh", "Even would be every tithe you ever took from Low Tide. But I'll take the chart."),
                },
                PlunderLines = new[]
                {
                    new Line("Lady Ilse", "You robbed the Gilded Debt and now you come to my dock with your hand out?"),
                    new Line("Lady Ilse", "Fine. Take the chart. Every Lord in the Salt Ring will hear what you are."),
                    new Line("Kesh", "Let them hear it."),
                },
            },
            new HarborDef
            {
                Id = "gullwatch", IslandName = "Gullwatch", LordName = "Lady Sennet",
                Center = new Vector2Int(-44, 32), Radius = new Vector2Int(9, 6), Dock = DockSide.South,
                Color = ShipColor.Green, HasGuardian = true, GuardianName = "The Green Warden",
                GuardianHull = 250, GuardianGuns = 4, Seed = 41,
                MercyLines = new[]
                {
                    new Line("Lady Sennet", "My Warden came home with every sailor alive. I did not expect that from a fisher's kid."),
                    new Line("Lady Sennet", "Your grandfather sat at this table once. He said the sea belongs to nobody. I laughed."),
                    new Line("Lady Sennet", "Take his chart. Prove him right, if you can."),
                },
                PlunderLines = new[]
                {
                    new Line("Lady Sennet", "You sank my Warden's pride and took her powder. You are learning our trade fast."),
                    new Line("Lady Sennet", "The chart is yours. Be careful what you become on the way to that reef."),
                },
            },
            new HarborDef
            {
                Id = "saltspire", IslandName = "Saltspire", LordName = "Lord Oruk",
                Center = new Vector2Int(46, 33), Radius = new Vector2Int(8, 7), Dock = DockSide.South,
                Color = ShipColor.Blue, HasGuardian = true, GuardianName = "The Long Tithe",
                GuardianHull = 290, GuardianGuns = 4, Seed = 53,
                MercyLines = new[]
                {
                    new Line("Lord Oruk", "The Long Tithe was the pride of the Salt Ring. You beat her and let her go."),
                    new Line("Lord Oruk", "The last piece. The Undertow Reef lies due north of the Ring. Sail into the rocks if you dare."),
                    new Line("Kesh", "I'll dare."),
                },
                PlunderLines = new[]
                {
                    new Line("Lord Oruk", "You took everything the Long Tithe carried. I have seen hungry captains before. You have the look."),
                    new Line("Lord Oruk", "The last piece. The Undertow Reef lies due north. Whatever you find there, it will change you."),
                },
            },
        };

        public static readonly PatrolZoneDef[] PatrolZones =
        {
            new PatrolZoneDef(new Vector2(  0, -16), 7f, EnemyKind.Skiff),
            new PatrolZoneDef(new Vector2(-30, -30), 8f, EnemyKind.Skiff, EnemyKind.Skiff),
            new PatrolZoneDef(new Vector2( 30, -28), 8f, EnemyKind.Skiff, EnemyKind.Brig),
            new PatrolZoneDef(new Vector2(-62,   8), 9f, EnemyKind.Brig),
            new PatrolZoneDef(new Vector2( 64,  12), 9f, EnemyKind.Brig, EnemyKind.Skiff),
            new PatrolZoneDef(new Vector2(  0,  14), 10f, EnemyKind.Brig, EnemyKind.Skiff),
            new PatrolZoneDef(new Vector2(-20,  44), 8f, EnemyKind.Brig),
            new PatrolZoneDef(new Vector2( 22,  46), 8f, EnemyKind.Brig, EnemyKind.Skiff),
        };

        /// <summary>Small decorative islets: (center x, center y, radius x, radius y, seed).</summary>
        public static readonly Vector4[] Islets =
        {
            new Vector4(-18, -34, 3, 3), new Vector4(22, -40, 4, 3), new Vector4(-10, 2, 4, 3),
            new Vector4(18, 4, 3, 4), new Vector4(-66, -40, 4, 3), new Vector4(68, -40, 3, 3),
            new Vector4(-68, 44, 3, 3), new Vector4(70, 46, 4, 3), new Vector4(-26, 18, 3, 3),
            new Vector4(28, 20, 3, 3), new Vector4(-38, -2, 3, 2), new Vector4(36, 2, 3, 3),
        };

        public static Vector2 DockDirection(DockSide side)
        {
            switch (side)
            {
                case DockSide.North: return Vector2.up;
                case DockSide.South: return Vector2.down;
                case DockSide.East: return Vector2.right;
                default: return Vector2.left;
            }
        }

        public static readonly Line[] IntroLines =
        {
            new Line("Kesh", "Low Tide is starving. Four Harbor Lords own the Salt Ring, and every boat that fishes it owes them a cut."),
            new Line("Kesh", "When the fish got thin, the cut stayed exactly the same."),
            new Line("Kesh", "Grandfather swore an old chart led to the Charter, a sealed paper from before the Lords. It says the sea belongs to nobody."),
            new Line("Kesh", "He died before he could prove it. He left me a half-sunk sloop called the Stubborn Gull, and his chart, torn in four."),
            new Line("Old Maren", "Each Lord took a piece. Each Lord keeps a guardian ship parked at their harbor. You'll have to beat them all, girl."),
            new Line("Old Maren", "Mind the wind. Sail with it and the Gull flies. Sail into it and she crawls. Your cannons fire from the sides, so swing alongside before you shoot."),
            new Line("Kesh", "Then let's go take them back."),
        };

        public static readonly Line[] ReefLockedLines =
        {
            new Line("Kesh", "The Undertow Reef. The channels twist every way at once. Without the whole chart, I'd tear the Gull's belly open."),
        };

        public static readonly Line[] ReefLinesFree =
        {
            new Line("Kesh", "Four pieces, one chart. The channel opens just where grandfather said it would."),
            new Line("Kesh", "A lead box, sealed with wax older than any Lord. The Charter."),
            new Line("Kesh", "'The sea is held by no hand, and its harvest is owed to no throne.'"),
            new Line("Kesh", "I'm going to read this aloud in every harbor of the Salt Ring."),
        };

        public static readonly Line[] ReefLinesTyrant =
        {
            new Line("Kesh", "Four pieces, one chart. The channel opens just where grandfather said it would."),
            new Line("Kesh", "A lead box, sealed with wax older than any Lord. The Charter."),
            new Line("Kesh", "'The sea is held by no hand...' Grandfather believed every word."),
            new Line("Kesh", "But the Lords already fear me. A paper like this could make them obey me instead."),
        };
    }
}
