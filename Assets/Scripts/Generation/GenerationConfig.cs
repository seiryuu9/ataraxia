using System;
using UnityEngine;

namespace Ataraxia.Generation
{
    [Serializable]
    public class GenerationConfig
    {
        [Header("Rozmery mapy")]
        [Range(45, 150)] public int mapWidth = 60;
        [Range(45, 150)] public int mapHeight = 60;

        [Header("BSP strom")]
        [Range(10, 30)] public int minLeafSize = 13;
        [Range(2, 6)] public int maxIterations = 4;

        [Header("Miestnosti a chodby")]
        [Range(1, 4)] public int roomPadding = 2;
        [Range(5, 14)] public int minRoomSize = 6;
        [Range(2, 3)] public int corridorWidth = 2;

        [Header("Determinizmus")]
        [Range(0, 999999)] public int seed = 42;


        public void Sanitize()
        {
            mapWidth = Mathf.Clamp(mapWidth, 45, 150);
            mapHeight = Mathf.Clamp(mapHeight, 45, 150);
            maxIterations = Mathf.Clamp(maxIterations, 2, 6);
            roomPadding = Mathf.Clamp(roomPadding, 1, 4);
            minRoomSize = Mathf.Clamp(minRoomSize, 5, 14);
            corridorWidth = Mathf.Clamp(corridorWidth, 2, 3);
            seed = Mathf.Clamp(seed, 0, 999999);

            // List musí byť dosť veľký pre najmenšiu miestnosť + padding z oboch strán
            int requiredLeafSize = minRoomSize + (roomPadding * 2);
            // Zároveň nesmie byť väčší než polovica kratšej strany mapy, aby prebehlo aspoň 1 delenie
            int maxAllowedLeafSize = Mathf.Min(mapWidth, mapHeight) / 2;

            minLeafSize = Mathf.Clamp(minLeafSize, requiredLeafSize, Mathf.Max(requiredLeafSize, maxAllowedLeafSize));
        }
    }
}