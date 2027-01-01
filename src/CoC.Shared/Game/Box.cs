namespace CoC.Game;

/// <summary>
/// The pieces in the game box, per color. With <see cref="GameState.LimitedPieces"/> on, the map cannot hold
/// more of them. Wonders are not listed: there is one of each, which is always enforced.
/// </summary>
public static class Box
{
    public static int Count(PlayerColor color, UnitType type)
    {
        // The grey pieces are the barbarians'; their four ships are the (black) pirate ships of the box.
        if (color == PlayerColor.Barbarians)
        {
            return type switch
            {
                UnitType.Infantry => 20,
                UnitType.Elephant or UnitType.Cavalry or UnitType.Ship => 4,
                _ => 0,
            };
        }

        return type switch
        {
            UnitType.Infantry => 16,
            UnitType.Leader => 1,
            _ => 4,
        };
    }

    public static int Count(PlayerColor color, CityElement element) => (color, element) switch
    {
        (PlayerColor.Barbarians, CityElement.Settlement) => 10,
        (PlayerColor.Barbarians, _) => 0,
        (_, CityElement.Settlement) => 7,
        _ => 5,
    };
}
