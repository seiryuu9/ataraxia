using System.Collections.Generic;
using UnityEngine;

namespace Ataraxia.Generation
{
    public class BspNode
    {
        public RectInt Area { get; }
        public BspNode Left { get; private set; }
        public BspNode Right { get; private set; }
        public DungeonRoom Room { get; set; }

        public bool IsLeaf => Left == null && Right == null;

        public BspNode(RectInt area)
        {
            Area = area;
        }

        public bool Split(int minLeafSize, System.Random rng)
        {
            if (!IsLeaf)
                return false;

            bool splitHorizontally;
            if (Area.width / (float)Area.height >= 1.25f)
                splitHorizontally = false;
            else if (Area.height / (float)Area.width >= 1.25f)
                splitHorizontally = true;
            else
                splitHorizontally = rng.NextDouble() > 0.5;

            int maxSplit = (splitHorizontally ? Area.height : Area.width) - minLeafSize;
            if (maxSplit < minLeafSize)
                return false;

            int splitPosition = rng.Next(minLeafSize, maxSplit + 1);

            if (splitHorizontally)
            {
                Left = new BspNode(new RectInt(Area.x, Area.y, Area.width, splitPosition));
                Right = new BspNode(new RectInt(Area.x, Area.y + splitPosition, Area.width, Area.height - splitPosition));
            }
            else
            {
                Left = new BspNode(new RectInt(Area.x, Area.y, splitPosition, Area.height));
                Right = new BspNode(new RectInt(Area.x + splitPosition, Area.y, Area.width - splitPosition, Area.height));
            }

            return true;
        }

        public List<BspNode> GetLeaves()
        {
            var leaves = new List<BspNode>();
            CollectLeaves(this, leaves);
            return leaves;
        }

        private static void CollectLeaves(BspNode node, List<BspNode> leaves)
        {
            if (node == null) return;
            if (node.IsLeaf)
            {
                leaves.Add(node);
                return;
            }
            CollectLeaves(node.Left, leaves);
            CollectLeaves(node.Right, leaves);
        }

        public List<(DungeonRoom a, DungeonRoom b)> CollectRoomPairs()
        {
            var pairs = new List<(DungeonRoom, DungeonRoom)>();
            CollectPairsRecursive(this, pairs);
            return pairs;
        }

        private static void CollectPairsRecursive(BspNode node, List<(DungeonRoom, DungeonRoom)> pairs)
        {
            if (node == null || node.IsLeaf)
                return;

            CollectPairsRecursive(node.Left, pairs);
            CollectPairsRecursive(node.Right, pairs);

            if (node.Left == null || node.Right == null)
                return;

            if (TryGetClosestRooms(node.Left, node.Right, out DungeonRoom roomA, out DungeonRoom roomB))
            {
                pairs.Add((roomA, roomB));
            }
        }

        private static bool TryGetClosestRooms(BspNode leftSubtree, BspNode rightSubtree, out DungeonRoom bestLeft, out DungeonRoom bestRight)
        {
            bestLeft = null;
            bestRight = null;
            float minDistSq = float.MaxValue;

            foreach (var l in leftSubtree.GetLeaves())
            {
                if (l.Room == null) continue;
                foreach (var r in rightSubtree.GetLeaves())
                {
                    if (r.Room == null) continue;
                    float distSq = (l.Room.Bounds.center - r.Room.Bounds.center).sqrMagnitude;
                    if (distSq < minDistSq)
                    {
                        minDistSq = distSq;
                        bestLeft = l.Room;
                        bestRight = r.Room;
                    }
                }
            }

            return bestLeft != null && bestRight != null;
        }
    }
}