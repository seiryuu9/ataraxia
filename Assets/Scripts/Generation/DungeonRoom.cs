using System.Collections.Generic;
using UnityEngine;

namespace Ataraxia.Generation
{
    public readonly struct Doorway
    {
        public WallSide Side { get; }
        public int StartCoord { get; }
        public RectInt ThresholdRect { get; } // Políčka priamo v stene miestnosti
        public RectInt StepOutRect { get; }   // Políčka 1 krok pred stenou (kolmý výstup)

        public Vector2Int StepOutAnchor => new Vector2Int(StepOutRect.xMin, StepOutRect.yMin);

        public Doorway(WallSide side, int startCoord, RectInt thresholdRect, RectInt stepOutRect)
        {
            Side = side;
            StartCoord = startCoord;
            ThresholdRect = thresholdRect;
            StepOutRect = stepOutRect;
        }
    }

    public class DungeonRoom
    {
        public int Id { get; }
        public RectInt Bounds { get; }
        public RoomRole Role { get; set; } = RoomRole.Normal;
        public List<Doorway> Doorways { get; } = new();
        public List<RectInt> RealEntrances { get; } = new();

        public int RealEntranceCount => RealEntrances.Count;

        public DungeonRoom(int id, RectInt bounds)
        {
            Id = id;
            Bounds = bounds;
        }

        public bool TryReserveDoorway(WallSide preferredSide, Vector2 targetCenter, int corridorWidth, System.Random rng, out Doorway doorway)
        {
            // Zoradíme steny od najvhodnejšej smerom k cieľovej miestnosti
            List<WallSide> candidateSides = GetOrderedSides(preferredSide, targetCenter);

            foreach (WallSide side in candidateSides)
            {
                if (TryCreateDoorwayOnSide(side, corridorWidth, rng, out doorway))
                {
                    Doorways.Add(doorway);
                    return true;
                }
            }

            doorway = default;
            return false;
        }

        private List<WallSide> GetOrderedSides(WallSide primary, Vector2 targetCenter)
        {
            Vector2 delta = targetCenter - Bounds.center;
            WallSide secondary = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                ? (delta.y >= 0 ? WallSide.Top : WallSide.Bottom)
                : (delta.x >= 0 ? WallSide.Right : WallSide.Left);

            var sides = new List<WallSide> { primary };
            if (!sides.Contains(secondary)) sides.Add(secondary);

            foreach (WallSide side in new[] { WallSide.Top, WallSide.Bottom, WallSide.Left, WallSide.Right })
            {
                if (!sides.Contains(side)) sides.Add(side);
            }

            return sides;
        }

        private bool TryCreateDoorwayOnSide(WallSide side, int width, System.Random rng, out Doorway doorway)
        {
            doorway = default;
            bool isHorizontalWall = side == WallSide.Top || side == WallSide.Bottom;

            // Nechávame aspoň 1 políčko rohu steny voľné na oboch stranách
            int minCoord = (isHorizontalWall ? Bounds.xMin : Bounds.yMin) + 1;
            int maxCoord = (isHorizontalWall ? Bounds.xMax : Bounds.yMax) - 1 - width;

            if (maxCoord < minCoord)
                return false;

            // Nájdeme všetky pozície na stene, ktoré majú odstup aspoň (width + 2) od existujúcich vchodov
            var validPositions = new List<int>();
            int minSpacing = width + 2;

            for (int pos = minCoord; pos <= maxCoord; pos++)
            {
                bool tooClose = false;
                foreach (var existing in Doorways)
                {
                    if (existing.Side == side && Mathf.Abs(pos - existing.StartCoord) < minSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (!tooClose)
                    validPositions.Add(pos);
            }

            if (validPositions.Count == 0)
                return false;

            int chosen = validPositions[rng.Next(validPositions.Count)];

            RectInt threshold;
            RectInt stepOut;

            switch (side)
            {
                case WallSide.Top:
                    threshold = new RectInt(chosen, Bounds.yMax, width, 1);
                    stepOut = new RectInt(chosen, Bounds.yMax + 1, width, 1);
                    break;
                case WallSide.Bottom:
                    threshold = new RectInt(chosen, Bounds.yMin - 1, width, 1);
                    stepOut = new RectInt(chosen, Bounds.yMin - 2, width, 1);
                    break;
                case WallSide.Left:
                    threshold = new RectInt(Bounds.xMin - 1, chosen, 1, width);
                    stepOut = new RectInt(Bounds.xMin - 2, chosen, 1, width);
                    break;
                default: // Right
                    threshold = new RectInt(Bounds.xMax, chosen, 1, width);
                    stepOut = new RectInt(Bounds.xMax + 1, chosen, 1, width);
                    break;
            }

            doorway = new Doorway(side, chosen, threshold, stepOut);
            return true;
        }
    }
}