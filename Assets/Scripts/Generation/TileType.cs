namespace Ataraxia.Generation
{
    public enum TileType
    {
        Empty = 0,
        Floor = 1,
        Wall = 2
    }

    public enum RoomRole
    {
        Normal,
        Spawn,
        Boss,
        Extraction
    }

    public enum WallSide
    {
        Top,
        Bottom,
        Left,
        Right
    }
}