using System.Globalization;
using CoC.Game;

namespace CoC.Components.Board;

/// <summary>Colors and simple hand-drawn SVG shapes. Icon paths use a 24x24 box.</summary>
public static class Art
{
    public const string White = "#ffffff";
    public const string Dark = "#1f2937";

    /// <summary>The way to a neighbouring field, on the map as it was drawn.</summary>
    public static string Arrow(HexSide side) => side switch
    {
        HexSide.UpLeft => "↖",
        HexSide.UpRight => "↗",
        HexSide.Left => "←",
        HexSide.Right => "→",
        HexSide.DownLeft => "↙",
        _ => "↘",
    };

    // buttons that have no room for their label in a narrow panel
    public const string CheckIcon = "M3 12.5 L9 18.5 L21 5.5 L23 8 L9 22.5 L1 15 Z";

    // two arrows going opposite ways: what goes from one to another and back
    public const string ExchangeIcon = "M3 5 H15 V1 L22 7 L15 13 V9 H3 Z M21 15 H9 V11 L2 17 L9 23 V19 H21 Z";
    public const string PlayIcon = "M6 3 L21 12 L6 21 Z";
    // the two signs of a player of recordings: wind forward, and pause
    public const string FastForwardIcon = "M2 4 L12 12 L2 20 Z M12 4 L22 12 L12 20 Z";
    public const string PauseIcon = "M6 4 H10 V20 H6 Z M14 4 H18 V20 H14 Z";
    public const string PlusIcon = "M10 3 H14 V10 H21 V14 H14 V21 H10 V14 H3 V10 H10 Z";
    public const string FolderIcon = "M2 4 H9 L11.5 7 H22 V20 H2 Z";

    public const string CloudIcon =
        "M6.5 19.5 A5 5 0 0 1 5.6 9.6 A6.6 6.6 0 0 1 18.2 9.2 A5.2 5.2 0 0 1 17.6 19.5 Z";
    public const string WrenchIcon =
        "M21.5 7 C21.5 10.5 18 13 14.5 12 L6 21 C5 22 3.5 22 2.5 21 S2 18.5 3 17.5 L12 9 C11 5.5 13.5 2 17 2 L19 2.5 " +
        "L15.5 6 L18 8.5 L21.5 5 Z";
    // a ring with its handle: the hole is drawn the other way round, so that the handle joins the ring without one
    public const string MagnifierIcon =
        "M10 2 a8 8 0 1 1 -0.01 0 Z M10 5 a5 5 0 1 0 0.01 0 Z M14.4 16.2 L16.2 14.4 L22 20.2 L20.2 22 Z";
    // one sheet over another
    public const string CopyIcon = "M8 2 H20 V17 H17 V5 H8 Z M4 7 H15 V22 H4 Z";
    // a shield, for the hits a side of a battle stops
    public const string BlockIcon = "M12 1 L21 4 V12 C21 17.5 16.8 21.2 12 23 C7.2 21.2 3 17.5 3 12 V4 Z";
    public const string FoldAwayIcon = "M3 3 H6 V21 H3 Z M20 5.5 L17.5 3 L8.5 12 L17.5 21 L20 18.5 L13.5 12 Z";
    public const string CloseIcon = "M5 3 L12 10 L19 3 L21 5 L14 12 L21 19 L19 21 L12 14 L5 21 L3 19 L10 12 L3 5 Z";
    // a blade with its guard and grip
    public const string SwordIcon = "M22 2 V7 L11 18 L6 13 L17 2 Z M3 12 L12 21 L10 23 L7.5 20.5 L5 23 L1 19 L3.5 16.5 L1 14 Z";
    public const string BannerIcon = "M4 1 H6.5 V23 H4 Z M7.5 3 H21 L17 8.5 L21 14 H7.5 Z";
    public const string TrashIcon = "M9 2 H15 L16 4 H21 V6.5 H3 V4 H8 Z M5 8 H19 L18 22 H6 Z";
    public const string DownloadIcon = "M10 2 H14 V11.5 L17.5 8 L20 10.5 L12 18.5 L4 10.5 L6.5 8 L10 11.5 Z M4 19.5 H20 V22.5 H4 Z";
    public const string BoxIcon = "M12 1 L22 6 L12 11 L2 6 Z M2 8 L11 12.5 V23 L2 18.5 Z M22 8 V18.5 L13 23 V12.5 Z";

    // a card with its lines, one with nothing but the sign in its corner, and one half of each; two paths that cross,
    // for what is shuffled. Drawn with the even-odd rule
    public const string WholeCardIcon =
        "M5 2 H19 V22 H5 Z M8 6 H16 V8 H8 Z M8 11 H16 V13 H8 Z M8 16 H14 V18 H8 Z";
    public const string CornerIcon = "M5 2 H19 V22 H5 Z M7 4 V20 H17 V4 Z M11 5 H16 V10 H11 Z";
    public const string HalfCardIcon = "M5 2 H19 V22 H5 Z M12 4 V20 H17 V4 Z";
    // an arrow up to a bar and one down to it: to either end
    public const string ToTopIcon = "M4 3 H20 V6 H4 Z M12 7 L20 15 H15 V21 H9 V15 H4 Z";
    public const string ToBottomIcon = "M4 18 H20 V21 H4 Z M12 17 L4 9 H9 V3 H15 V9 H20 Z";
    public const string ShuffleIcon =
        "M2 6 H8 L11 10 L9.5 12 L7 8.5 H2 Z M2 15.5 H7 L14 6 H18 V3 L23 7.2 L18 11.5 V8.5 H15 L8 18 H2 Z " +
        "M12.5 14 L14 12 L15 15.5 H18 V12.5 L23 16.8 L18 21 V18 H14 Z";

    // a die showing five, and a tile of four fields
    public const string TurnLeftIcon = "M12 4 V1 L7 5.5 L12 10 V7 A5.5 5.5 0 1 1 6.5 12.5 H3.5 A8.5 8.5 0 1 0 12 4 Z";
    public const string TurnRightIcon = "M12 4 V1 L17 5.5 L12 10 V7 A5.5 5.5 0 1 0 17.5 12.5 H20.5 A8.5 8.5 0 1 1 12 4 Z";
    // a ring with a bar across it: none
    public const string NoneIcon =
        "M12 2 A10 10 0 1 1 11.99 2 Z M12 5 A7 7 0 0 0 7.95 17.72 L17.72 7.95 A7 7 0 0 0 12 5 Z " +
        "M18.71 9.99 L9.99 18.71 A7 7 0 0 0 18.71 9.99 Z";

    // the barbarians' helmet of the rulebook, 24 by 20: two horns rising from its sides, two slits for the eyes
    public const string HelmetIcon =
        "M9.8 0.2 C7.2 2.4 1.8 3.8 0.5 8 C-0.4 11 1.2 13 4.6 13.4 C3.6 11.2 3.6 8.8 5.4 7.2 C7 5.8 10.6 4.4 9.8 0.2 Z " +
        "M14.2 0.2 C16.8 2.4 22.2 3.8 23.5 8 C24.4 11 22.8 13 19.4 13.4 C20.4 11.2 20.4 8.8 18.6 7.2 " +
        "C17 5.8 13.4 4.4 14.2 0.2 Z " +
        "M12 5.6 L16.4 7.4 L18.8 10 L18.6 13 L16.6 14.8 L16.6 19 L13.4 19 L12 19.8 L10.6 19 L7.4 19 L7.4 14.8 " +
        "L5.4 13 L5.2 10 L7.6 7.4 Z " +
        "M8.4 15.4 L11.2 17 L9 17.8 Z M15.6 15.4 L12.8 17 L15 17.8 Z";

    // a head and shoulders: a player
    public const string PersonIcon =
        "M12 2 a5 5 0 1 1 -0.01 0 Z M3 22 C3 16 7 13.5 12 13.5 S21 16 21 22 Z";

    // a square head with an antenna, two round eyes and a mouth: a computer player
    public const string BotIcon =
        "M11 1.5 H13 V6 H11 Z M4 6 H20 A2 2 0 0 1 22 8 V19 A2 2 0 0 1 20 21 H4 A2 2 0 0 1 2 19 V8 A2 2 0 0 1 4 6 Z " +
        "M8 9.8 a2.2 2.2 0 1 0 0.01 0 Z M16 9.8 a2.2 2.2 0 1 0 0.01 0 Z M8 16 H16 V18 H8 Z";

    // the computer player with a crown for its antenna: the thinking bot
    public const string ThinkingBotIcon =
        "M6 0.5 L9 3.2 L12 0.5 L15 3.2 L18 0.5 L17 6 H7 Z M4 6 H20 A2 2 0 0 1 22 8 V19 A2 2 0 0 1 20 21 H4 A2 2 0 0 1 2 19 V8 A2 2 0 0 1 4 6 Z " +
        "M8 9.8 a2.2 2.2 0 1 0 0.01 0 Z M16 9.8 a2.2 2.2 0 1 0 0.01 0 Z M8 16 H16 V18 H8 Z";

    // the computer player with battlements, as of a castle, for its antenna: the court bot
    public const string CourtBotIcon =
        "M5 0.5 H8 V3 H10.5 V0.5 H13.5 V3 H16 V0.5 H19 V6 H5 Z M4 6 H20 A2 2 0 0 1 22 8 V19 A2 2 0 0 1 20 21 H4 A2 2 0 0 1 2 19 V8 A2 2 0 0 1 4 6 Z " +
        "M8 9.8 a2.2 2.2 0 1 0 0.01 0 Z M16 9.8 a2.2 2.2 0 1 0 0.01 0 Z M8 16 H16 V18 H8 Z";

    public static string OfBot(BotKind? kind) => kind switch
    {
        BotKind.Thinking => ThinkingBotIcon,
        BotKind.Court => CourtBotIcon,
        _ => BotIcon,
    };

    // a cup on its foot: who has won
    public const string TrophyIcon =
        "M7 3 H17 V5 H21 V8 C21 10.5 19 12.3 16.6 12.4 C15.9 14 14.6 15.2 13 15.7 V18 H16 V21 H8 V18 H11 V15.7 " +
        "C9.4 15.2 8.1 14 7.4 12.4 C5 12.3 3 10.5 3 8 V5 H7 Z M5 7 V8 C5 9.2 5.8 10.2 7 10.6 V7 Z " +
        "M17 7 V10.6 C18.2 10.2 19 9.2 19 8 V7 Z";

    /// <summary>
    /// The variants a game is played with, each with its picture from the setup; the short game is told by its number
    /// and has none.
    /// </summary>
    public static IEnumerable<(string Name, string? Icon)> Modes(Variants variants)
    {
        (string, string?)?[] all =
        [
            variants.Events switch
            {
                EventRule.SignOnly => (Tr("Brak Wydarzeń", "No Events"), CornerIcon),
                EventRule.Choice => (Tr("Opcjonalne Wydarzenia", "Optional Events"), HalfCardIcon),
                _ => null,
            },
            variants.Length switch
            {
                GameLength.Short => (Tr("Skrócona gra (4 Wieki)", "Short game (4 Ages)"), null),
                GameLength.DieRoll => (Tr("Rzut na Zakończenie", "End Roll"), DiceIcon),
                GameLength.Wonder => (Tr("Cudowne Zakończenie", "Wonder Ending"), Glyph(Wonder.Pyramid)),
                _ => null,
            },
            variants.RandomLeaders ? (Tr("Losowi przywódcy", "Random leaders"), DiceIcon) : null,
            variants.SharedWonders ? (Tr("Wspólne Cuda", "Shared Wonders"), Glyph(Wonder.Pyramid)) : null,
            variants.AlternativeHistory ? (Tr("Historia Alternatywna", "Alternative History"), ShuffleIcon) : null,
        ];
        return all.OfType<(string, string?)>();
    }

    // a flag on its pole: the one picked
    public const string PickIcon = "M4 2 H6.5 V22 H4 Z M8 3 H21 L17.5 8.5 L21 14 H8 Z";

    public const string DiceIcon = "M5 2 H19 Q22 2 22 5 V19 Q22 22 19 22 H5 Q2 22 2 19 V5 Q2 2 5 2 Z M7 5 a2 2 0 1 0 0.01 0 Z M17 5 a2 2 0 1 0 0.01 0 Z M12 10 a2 2 0 1 0 0.01 0 Z M7 15 a2 2 0 1 0 0.01 0 Z M17 15 a2 2 0 1 0 0.01 0 Z";
    public const string TileIcon =
        "M5.1 3 L9.4 5.5 V10.5 L5.1 13 L0.8 10.5 V5.5 Z M14.3 3 L18.6 5.5 V10.5 L14.3 13 L10 10.5 V5.5 Z " +
        "M9.7 11.6 L14 14.1 V19.1 L9.7 21.6 L5.4 19.1 V14.1 Z M18.9 11.6 L23.2 14.1 V19.1 L18.9 21.6 L14.6 19.1 V14.1 Z";

    // a star, on the button that unfolds the wonders while none is built
    public const string WonderIcon = "M12 2 L14.9 8.6 L22 9.3 L16.7 14 L18.2 21 L12 17.4 L5.8 21 L7.3 14 L2 9.3 L9.1 8.6 Z";

    // the button that puts a field back under the fog
    public const string CompassIcon = "M12 1 L14.5 9.5 L23 12 L14.5 14.5 L12 23 L9.5 14.5 L1 12 L9.5 9.5 Z";

    public static string Fill(PlayerColor color) => color switch
    {
        PlayerColor.Blue => "#2563eb",
        PlayerColor.Red => "#dc2626",
        PlayerColor.Purple => "#9333ea",
        PlayerColor.Yellow => "#facc15",
        PlayerColor.Green => "#16a34a",
        PlayerColor.Orange => "#ea580c",
        PlayerColor.Pink => "#db2777",
        PlayerColor.Cyan => "#06b6d4",
        _ => "#6b7280",
    };

    public static string Ink(PlayerColor color) =>
        color is PlayerColor.Yellow or PlayerColor.Orange or PlayerColor.Cyan ? Dark : White;

    /// <summary>
    /// The color of a piece on the map. The grey of the barbarians is lost on the mountains, so there they are nearly
    /// black; the panels are dark themselves, and there they stay grey.
    /// </summary>
    public static string Plate(PlayerColor color) => color == PlayerColor.Barbarians ? "#14161b" : Fill(color);

    /// <summary>What reads well on the color of a terrain.</summary>
    public static string Ink(Terrain terrain) =>
        terrain is Terrain.Water or Terrain.Forest or Terrain.None ? White : Dark;

    public static string Fill(Terrain terrain) => terrain switch
    {
        Terrain.None => "transparent",
        Terrain.Water => "#4a90bd",
        Terrain.Plain => "#b9cc6e",
        Terrain.Forest => "#4f8a4b",
        Terrain.Mountains => "#a29a92",
        // the parchment of the back of a tile
        Terrain.Unknown => "#e7d6ab",
        // wasteland: baked clay, apart from both the grey of mountains and the parchment of the old map
        _ => "#c98d6b",
    };

    /// <summary>
    /// The plate under a resource's icon: a shade darker than the land it comes from; wood is the brown of the
    /// forest's trunks. For the culture token, the color of its vase.
    /// </summary>
    public static string Fill(Resource resource) => resource switch
    {
        Resource.Food => "#7a9427",
        Resource.Ore => "#57514c",
        Resource.Wood => "#754520",
        Resource.Ideas => "#7e22ce",
        Resource.Gold => "#d9a514",
        Resource.Captive => "#7f1d1d",
        _ => "#1d4ed8",
    };

    /// <summary>
    /// The color of a group of advances, taken where it can be from the resource, land or token the group goes
    /// with; a form of government has the color of the group whose advance it asks for.
    /// </summary>
    /// <summary>The style of a button that waits for an advance of the group: a quiet tint of its color.</summary>
    public static string Tint(AdvanceGroup group) =>
        // the grey of ore, as quiet as the other tints, would pass for a plain disabled button
        group == AdvanceGroup.Construction
            ? $"--group:{Fill(group)};--strength:100%;--edge:{Fill(Terrain.Mountains)}"
            : $"--group:{Fill(group)}";

    public static string Fill(AdvanceGroup group) => group switch
    {
        AdvanceGroup.Agriculture => Fill(Resource.Food),
        AdvanceGroup.Construction => Fill(Resource.Ore),
        AdvanceGroup.Seafaring => Fill(Terrain.Water),
        AdvanceGroup.Education => Fill(Resource.Ideas),
        AdvanceGroup.Warfare => "#b91c1c",
        // toward magenta, away from the violet of education
        AdvanceGroup.Spirituality => "#a81f8f",
        // gold pushed toward orange, further from the lemon of traditions
        AdvanceGroup.Economy => "#e08a12",
        // near the yellow of a happy city, but lemon, to stand apart from gold
        AdvanceGroup.Culture => "#f2e63d",
        AdvanceGroup.Science => Fill(Resource.CultureToken),
        // democracy asks for philosophy, autocracy for the draft, theocracy for a state religion
        _ => Fill(group.Requirement()!.Value.Group()),
    };

    public static string Ink(AdvanceGroup group) =>
        group is AdvanceGroup.Economy or AdvanceGroup.Culture ? Dark : White;

    public static string Glyph(AdvanceGroup group) => group switch
    {
        // a stalk with its leaves and grain
        AdvanceGroup.Agriculture => "M11 23 V12 H13 V23 Z M12 1 C15 3 15 6 12 9 C9 6 9 3 12 1 Z M11 13 C7 13 5 10.5 5 7 C9 7 11 9.5 11 13 Z M13 13 C17 13 19 10.5 19 7 C15 7 13 9.5 13 13 Z M11 19 C7 19 5 16.500 5 13 C9 13 11 15.500 11 19 Z M13 19 C17 19 19 16.500 19 13 C15 13 13 15.500 13 19 Z",
        // a hammer
        AdvanceGroup.Construction => "M2 8 L9 1 L14 2.500 L12.500 4 L16 7.500 L11.500 12 L9 9.500 L6.500 12 Z M11.500 12.500 L14.500 9.500 L23 19.500 L19.500 23 Z",
        AdvanceGroup.Seafaring => Glyph(UnitType.Ship),
        // an open book
        AdvanceGroup.Education => Glyph(Wonder.Library),
        // two crossed swords
        AdvanceGroup.Warfare => "M2 2 H6 L17.500 13.500 L13.500 17.500 L2 6 Z M11.500 18.500 L18.500 11.500 L20.500 13.500 L13.500 20.500 Z M16 18 L18 16 L23 21 L21 23 Z M22 2 H18 L6.500 13.500 L10.500 17.500 L22 6 Z M12.500 18.500 L5.500 11.500 L3.500 13.500 L10.500 20.500 Z M8 18 L6 16 L1 21 L3 23 Z",
        // a flame over an altar
        AdvanceGroup.Spirituality => "M12 1 C13 5 18.500 7 18.500 12 C18.500 16 15.500 18 12 18 C8.500 18 5.500 16 5.500 12.500 C5.500 10 7 8.500 8 7.500 C8 10 9.500 11 10.500 11 C9.500 8 10 4 12 1 Z M5 20 H19 V23 H5 Z",
        // a stack of coins
        AdvanceGroup.Economy => "M12 2 C17 2 21 3.300 21 5 S17 8 12 8 S3 6.700 3 5 S7 2 12 2 Z M3 8 C5 9.500 8.500 10 12 10 S19 9.500 21 8 V11 C21 12.700 17 14 12 14 S3 12.700 3 11 Z M3 14 C5 15.500 8.500 16 12 16 S19 15.500 21 14 V17 C21 18.700 17 20 12 20 S3 18.700 3 17 Z",
        // a lyre
        AdvanceGroup.Culture => "M4 1 C2 8 5 14 10 15.500 V19 H7 V23 H17 V19 H14 V15.500 C19 14 22 8 20 1 L17.500 2 C19 7 17.500 11 15.500 12.500 V6 H13.500 V13 H10.500 V6 H8.500 V12.500 C6.500 11 5 7 6.500 2 Z M7 3.500 H17 V5.500 H7 Z",
        // a flask
        AdvanceGroup.Science => "M8 1 H16 V3.500 H14.500 V9 L21 19.500 C22 21.500 21 23 19 23 H5 C3 23 2 21.500 3 19.500 L9.500 9 V3.500 H8 Z",
        // a pair of scales
        AdvanceGroup.Democracy => "M11 2 H13 V4 L20 6 L23.500 13 C23.500 15 22 16 19.500 16 S15.500 15 15.500 13 L18.500 7.500 L13 6 V19 H17 V22 H7 V19 H11 V6 L5.500 7.500 L8.500 13 C8.500 15 7 16 4.500 16 S0.500 15 0.500 13 L4 6 L11 4 Z",
        AdvanceGroup.Autocracy => Glyph(UnitType.Leader),
        // a sun with rays
        _ => "M12 7 a5 5 0 1 1 -0.01 0 Z M12 0 L14 5 H10 Z M12 24 L10 19 H14 Z M0 12 L5 10 V14 Z M24 12 L19 14 V10 Z M3.500 3.500 L8.500 5.700 L5.700 8.500 Z M20.500 20.500 L15.500 18.300 L18.300 15.500 Z M20.500 3.500 L18.300 8.500 L15.500 5.700 Z M3.500 20.500 L5.700 15.500 L8.500 18.300 Z",
    };

    // taking back the last step
    public const string UndoIcon = "M8 3 L2 9 L8 15 V11 H14 C17 11 18.5 12.7 18.5 15 S17 19 14 19 H9 V22 H14 C19 22 21.5 19 21.5 15 S19 7.5 14 7.5 H8 Z";

    /// <summary>The six actions of a turn; drawn with the even-odd rule, which opens the eyes of the mask.</summary>
    public static string Glyph(TurnAction action) => action switch
    {
        // a light bulb
        TurnAction.Advance => "M12 1.5 C7.900 1.500 5 4.600 5 8.500 C5 11 6.300 12.700 7.500 14 C8.300 14.900 8.700 15.700 8.800 17 H15.200 C15.300 15.700 15.700 14.900 16.500 14 C17.700 12.700 19 11 19 8.500 C19 4.600 16.100 1.500 12 1.500 Z M9 18.500 H15 V20.200 H9 Z M10 21.500 H14 V23 H10 Z",
        // a flag on its pole
        TurnAction.FoundCity => "M4 1.5 H6.5 V23 H4 Z M7.5 2.5 H21 L17.5 8 L21 13.5 H7.5 Z",
        // a cog wheel
        TurnAction.ActivateCity => "M10.3 1 H13.7 L14.3 4 L16.2 4.8 L18.8 3.1 L21.2 5.5 L19.5 8.1 L20.3 10 L23.3 10.6 V13.9 L20.3 14.5 L19.5 16.4 L21.2 19 L18.8 21.4 L16.2 19.7 L14.3 20.5 L13.7 23.5 H10.3 L9.7 20.5 L7.8 19.7 L5.2 21.4 L2.8 19 L4.5 16.4 L3.7 14.5 L0.7 13.9 V10.6 L3.7 10 L4.5 8.1 L2.8 5.5 L5.2 3.1 L7.8 4.8 L9.7 4 Z M12 8.250 a4 4 0 1 0 0.01 0 Z",
        // an arrow leading on
        TurnAction.Move => "M2 9 H12 V4 L22.5 12 L12 20 V15 H2 Z",
        // the happy mask
        TurnAction.Happiness => "M3.5 2 H20.5 V11 C20.5 17.5 16.5 21.5 12 23 C7.5 21.5 3.5 17.5 3.5 11 Z M7 7.5 H10.5 V9.8 H7 Z M13.5 7.5 H17 V9.8 H13.5 Z M7 13 H17 C16 17 8 17 7 13 Z",
        // the vase of the culture token
        _ => Glyph(Resource.CultureToken),
    };

    public static string Glyph(CityElement element) => element switch
    {
        CityElement.Settlement => "M12 2 L2 11 H5 V21 H10 V15 H14 V21 H19 V11 H22 Z",
        CityElement.Port => "M12 2a3.2 3.2 0 0 0-1.3 6.1V9.5H8v2.4h2.7v7.6c-2.600-.4-4.400-1.900-5-4L8 16l-3.500-4.500L2 16.8h1.400C4.300 20.4 7.800 22.500 12 22.500s7.700-2.100 8.600-5.700H22l-2.500-5.300L16 16l2.300-.5c-.6 2.100-2.400 3.600-5 4v-7.6H16V9.500h-2.700V8.100A3.200 3.200 0 0 0 12 2zm0 2.200a1 1 0 1 1 0 2 1 1 0 0 1 0-2z",
        CityElement.Temple => "M12 2 L2 7.5 V9.5 H22 V7.5 Z M4 11 H7 V18 H4 Z M10.5 11 H13.5 V18 H10.5 Z M17 11 H20 V18 H17 Z M2 19 H22 V22 H2 Z",
        CityElement.Fortress => "M3 3 H7 V6 H10 V3 H14 V6 H17 V3 H21 V9 L19 11 V22 H14.5 V17 A2.5 2.5 0 0 0 9.5 17 V22 H5 V11 L3 9 Z",
        CityElement.Academy => "M12 3 L1 8.5 L12 14 L20 10 V17 H22 V8.5 Z M5 12.5 V17 C6.5 19.5 9 21 12 21 S17.5 19.5 19 17 V12.5 L12 16 Z",
        CityElement.Obelisk => "M12 1 L15.5 6 L14.5 18 H9.5 L8.5 6 Z M6 19.5 H18 V23 H6 Z",
        CityElement.Market => "M4 3 H20 L23 9 C23 11.8 19.5 12.8 17.5 10.5 C15.5 12.8 13.8 12.8 12 10.5 C10.2 12.8 8.5 12.8 6.5 10.5 C4.5 12.8 1 11.8 1 9 Z M3.5 13 H6 V22 H3.5 Z M18 13 H20.5 V22 H18 Z M6 15.5 H18 V19 H6 Z",
        _ => "M3 22 V14 C3 9 7 6 12 6 L13 11 L18 2 L22.5 4.5 L17.5 12 C19.5 12.5 21 13.5 21 14 V22 H14.5 V17 H9.5 V22 Z",
    };

    public static string Glyph(Wonder wonder) => wonder switch
    {
        Wonder.Arena => "M12 3 C6 3 2 5 2 8 V18 C2 20 6 22 12 22 S22 20 22 18 V8 C22 5 18 3 12 3 Z M12 5.5 C16.5 5.5 19.5 7 19.5 8 S16.5 10.5 12 10.5 S4.5 9 4.5 8 S7.5 5.5 12 5.5 Z M5 13 V17.5 L8 18.3 V14 Z M10.5 14.3 V18.8 H13.5 V14.3 Z M16 14 V18.3 L19 17.5 V13 Z",
        Wonder.Mausoleum => "M12 1 L13 3.5 C16.5 4.5 18 7.5 18 10 H6 C6 7.5 7.5 4.5 11 3.5 Z M4 11 H20 V13.5 H4 Z M5.5 14.5 H8 V19 H5.5 Z M10.8 14.5 H13.2 V19 H10.8 Z M16 14.5 H18.5 V19 H16 Z M2 20 H22 V23 H2 Z",
        Wonder.Gardens => "M12 1 C9 1 7 3.5 7.5 5.5 C4.5 5.5 3 8 4 10 C2 11.5 2.5 16 7 16 H10.5 V20 H7 V23 H17 V20 H13.5 V16 H17 C21.5 16 22 11.5 20 10 C21 8 19.5 5.5 16.5 5.5 C17 3.5 15 1 12 1 Z",
        Wonder.Pyramid => "M12 2 L23 21 H1 Z M13 8.5 L18 18.5 H14.5 Z",
        Wonder.Library => "M11 5 C8 3 4 3 1.5 4 V19 C4 18 8 18 11 20 Z M13 5 C16 3 20 3 22.5 4 V19 C20 18 16 18 13 20 Z",
        Wonder.Statue => "M11.5 1 a3 3 0 1 1 -0.01 0 Z M18 1 C20 3 20 5 18.5 6 V8 L15 13 V18 H17 V20 H19 V23 H5 V20 H7 V18 H9 V13 L5 12 V9.5 L10 8.5 H14 L16 6.5 C15 5 16 3 18 1 Z",
        Wonder.Lighthouse => "M9 9 H15 L17 23 H7 Z M8.5 13.5 L8.2 16.5 H15.8 L15.5 13.5 Z M8.5 6.5 H15.5 V8 H8.5 Z M10 3.5 H14 V6 H10 Z M9 3 L12 0.5 L15 3 Z M1 2 L8 4 V5 L1 7 Z M23 2 L16 4 V5 L23 7 Z",
        _ => "M2 4 H10 V9 H2 Z M11.5 4 H22 V9 H11.5 Z M2 10.5 H6 V15.5 H2 Z M7.5 10.5 H16.5 V15.5 H7.5 Z M18 10.5 H22 V15.5 H18 Z M2 17 H12.5 V22 H2 Z M14 17 H22 V22 H14 Z",
    };

    public static string Glyph(UnitType unit) => unit switch
    {
        // A shepherd standing still: head, one outline for the body with the hand on the staff, and the crook.
        UnitType.Settler => "M9.1 0.6 a3.2 3.2 0 1 1 -0.01 0 Z M6.4 8 H11.8 C13.2 8 14 8.8 14.4 9.8 L15.6 11.8 L18.2 12.2 V14.8 L14.4 14.4 L12.2 11.8 V23.8 H9.7 V16.4 H8.5 V23.8 H6 V11.6 L4.8 16.4 L2.4 16 L3.8 9.8 C4.2 8.8 5.2 8 6.4 8 Z M18.2 23.8 V5.4 C18.2 4.4 17.6 3.8 16.8 3.8 S15.6 4.4 15.5 5.2 H13.4 C13.5 3 15 1.2 17 1.2 S20.8 3 20.8 5.4 V23.8 Z",
        UnitType.Infantry => "M18 2 H22 V6 L11.5 16 L13.5 18 L11.5 19.5 L9 17 L5 22 L2 19 L7 15 L4.5 12.5 L6 10.5 L8 12.5 Z",
        UnitType.Elephant => "M9 4 C13 3 18 4 20.5 7 C22.5 9.5 22.5 13 22 16 H21 V21 H18 V16.5 H13 V21 H10 V14.5 C9 14.5 8 14 7.5 13 C7 15 7 17.5 6 19 C5 20.5 2.5 20.5 2 18.5 L3.5 18 C4 19 5 18.5 5 17.5 C5 15 3 14 3 10 C3 6.5 5.5 4.5 9 4 Z",
        UnitType.Cavalry => "M9 1.5 L11 4 C17 4 20.5 9 20 19 H8 C8 15 11 14 12 11.5 C10 12.5 9 13 7.5 14 L5.5 15.5 L3 13 L6 7.5 C6.5 6 7.5 5 9 4.5 Z M6 20.5 H21 V23 H6 Z",
        UnitType.Leader => "M2 6 L7.5 11.5 L12 3 L16.5 11.5 L22 6 L19.5 18 H4.5 Z M4.5 19.5 H19.5 V22.5 H4.5 Z",
        _ => "M11 1.5 V14.5 H2.5 Z M13 4.5 L20.5 14.5 H13 Z M1.5 16.5 H22.5 L18.5 22 H5.5 Z",
    };

    /// <summary>The icons drawn as one shape; maize, logs, ingots and the mask have their parts in ResourceIcon.</summary>
    public static string Glyph(Resource resource) => resource switch
    {
        // two rough rocks
        Resource.Ore => "M1 21 L3.500 11.500 L9 8.500 L13.500 14 L12.500 21 Z M11.500 9.500 L15.500 3 L21 5 L23.500 13.500 L20 21 H14 L15.500 14 Z",
        // an exclamation mark whose stroke is a bolt of lightning
        Resource.Ideas => "M11 0.5 H19 L14 8 H18 L8 17.500 L10.500 10.500 H6.500 Z M9 18.600 a2.600 2.600 0 1 1 -0.01 0 Z",
        // an antique jug with two handles
        Resource.CultureToken => "M7.500 1.500 H16.500 V3.800 H7.500 Z M9.800 3.800 H14.200 V7 C18 9 19 12.500 17 15.500 C16 17.500 14.500 18.500 14 20 H10 C9.500 18.500 8 17.500 7 15.500 C5 12.500 6 9 9.800 7 Z M9.800 4.500 C4.500 3.500 2.500 8.500 6.800 11 L7.600 9.400 C5 7.800 5.800 5.500 9.800 6.300 Z M14.200 4.500 C19.500 3.500 21.500 8.500 17.200 11 L16.400 9.400 C19 7.800 18.200 5.500 14.200 6.300 Z M8 20.800 H16 V23 H8 Z",
        // a captive: a figure with its hands tied
        Resource.Captive => "M12 1.500 a3.800 3.800 0 1 1 -0.01 0 Z M7 10.500 H17 L19.500 16.500 L16.500 17.500 L15.500 15 V22.500 H8.500 V15 L7.500 17.500 L4.500 16.500 Z M7 15.500 H17 V18 H7 Z",
        _ => "",
    };

    public static PieceBadge.BadgeShape Shape(CityElement element) =>
        element == CityElement.Settlement ? PieceBadge.BadgeShape.Settlement : PieceBadge.BadgeShape.Building;

    public static PieceBadge.BadgeShape Shape(UnitType unit) => unit switch
    {
        UnitType.Settler => PieceBadge.BadgeShape.Arch,
        UnitType.Ship => PieceBadge.BadgeShape.Pill,
        _ => PieceBadge.BadgeShape.Patch,
    };

    /// <summary>
    /// The outline of a star in the middle of a 32 by 32 box, its first tip at the top; with a circle over it, the
    /// shape of a token from the game.
    /// </summary>
    public static string Star(int tips, double outer, double inner) => string.Join(" ", Enumerable.Range(0, 2 * tips).Select(i =>
    {
        // tips and the corners between them
        var (radius, angle) = (i % 2 == 0 ? outer : inner, (i * 180.0 / tips - 90) * Math.PI / 180);
        return $"{(i == 0 ? "M" : "L")}{N(16 + radius * Math.Cos(angle))},{N(16 + radius * Math.Sin(angle))}";
    })) + " Z";

    /// <summary>Twelve rays around a disc, where the hours stand on a clock: the sun of the cards.</summary>
    public static string Rays(double x, double y, double inner, double outer) => string.Concat(
        Enumerable.Range(0, 12).Select(hour =>
        {
            var at = hour * Math.PI / 6;
            string Point(double angle, double radius) =>
                $"{N(x + radius * Math.Sin(angle))} {N(y - radius * Math.Cos(angle))}";
            return $"M{Point(at - .18, inner)} L{Point(at, outer)} L{Point(at + .18, inner)} Z";
        }));

    /// <summary>SVG needs a dot as the decimal separator, whatever the machine's culture says.</summary>
    public static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
