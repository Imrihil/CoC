namespace CoC.Game;

// The simplified state a bot may be given instead of the real game: everything a player at the table sees,
// and nothing they do not.
public sealed partial class GameState
{
    /// <summary>
    /// The game as the color may know it, on a copy of its own: the hidden fields shuffled among themselves, so
    /// that nothing looking at the view knows what lies under the fog, and the cards held in a copy of their own,
    /// of another's hand only how many of each kind there are. A bot given this view does not have to avoid
    /// looking at what it may not see; there is nothing of it here. Nothing done on the view touches the real
    /// game. The classic and the new bot still play on the real game and keep to what they may see by
    /// convention, as they always have; the planning bot, which needs copies to plan on anyway, plans on views.
    /// </summary>
    internal GameState? BotView(PlayerColor color, Random dice) =>
        BotView(GameSave.Serialize(this, history: false), this, color, dice);

    /// <summary>The view of a game already written down, its cards taken from the game it was written from.</summary>
    internal static GameState? BotView(string saved, GameState game, PlayerColor color, Random dice)
    {
        if (GameSave.TryDeserialize(saved) is not { } fork)
        {
            return null;
        }

        var hidden = fork.Hexes.Where(hex => hex.IsHidden).ToList();
        var terrains = hidden.Select(hex => hex.Terrain).ToArray();
        dice.Shuffle(terrains);
        for (var at = 0; at < hidden.Count; at++)
        {
            hidden[at].Terrain = terrains[at];
        }

        fork.Cards = game.Cards is null ? null : new BotCards(game, color);
        fork.IboDice = dice;
        fork.TileDraw = dice;
        fork.Lots = dice;
        return fork;
    }

    /// <summary>The cards as a bot may know them: its own hand, and of the others only the backs.</summary>
    private sealed class BotCards : ICardSource
    {
        private readonly Dictionary<PlayerColor, List<Card>> _hands = [];
        private readonly IReadOnlyList<Card> _deck;

        // the stand-ins dealt so far
        private int _dealt;

        /// <param name="held">
        /// Of another's cards to give only those still held. The source says every card drawn, and one played comes
        /// back as a stand-in without the name the table would know it by, so it would look held. The bots that play
        /// on <see cref="BotView(PlayerColor, Random)"/> go by the whole list, as they always have.
        /// </param>
        public BotCards(GameState game, PlayerColor color, bool held = false)
        {
            var source = game.Cards!;
            _deck = source.Deck;
            foreach (var player in game.Players)
            {
                var drawn = source.Hand(player);
                if (player == color)
                {
                    _hands[player] = [.. drawn];
                    continue;
                }

                _hands[player] =
                [
                    .. (held ? game.InHand(player, drawn) : drawn)
                    .Select((card, at) => new Card($"hidden-{player}-{at}", card.Kind)),
                ];
                // what lies face up before its holder is no secret, and the table knows it by name
                if (held)
                {
                    _hands[player].AddRange(drawn.Where(card => game.IsAside(player, card.Id)));
                }
            }
        }

        private BotCards(IReadOnlyList<Card> deck) => _deck = deck;

        public BotCards Copy()
        {
            var copy = new BotCards(_deck) { Deals = Deals, _dealt = _dealt, _onTable = _onTable };
            foreach (var (color, hand) in _hands)
            {
                copy._hands[color] = [.. hand];
            }

            return copy;
        }

        public IReadOnlyList<Card> Hand(PlayerColor color) =>
            _hands.GetValueOrDefault(color) ?? [];

        public IReadOnlyList<Card> Deck => _deck;

        // whether a draw brings a blank card; on a view nothing is drawn, and a move that would draw is judged by the
        // table waiting afterwards
        public bool Deals { get; init; }

        // the event card lying on the table is there for all to see
        private Card? _onTable;

        public Card? OnTable => _onTable;

        public void Lay(Card? card) => _onTable = card;

        public bool SeeToEvent(bool under)
        {
            var was = _onTable;
            _onTable = null;
            return was is not null;
        }

        public bool KeepEvent(PlayerColor color)
        {
            var was = _onTable;
            _onTable = null;
            return was is not null && Add(color, was);
        }

        public Card? Draw(PlayerColor color, CardKind kind, IReadOnlyCollection<string> held)
        {
            if (!Deals || kind == CardKind.Event)
            {
                return null;
            }

            var card = new Card($"{Unseen}{color}-{_dealt++}", kind);
            Add(color, card);
            return card;
        }

        public bool Pass(PlayerColor from, PlayerColor to, string id) =>
            Remove(from, id) is { } card && Add(to, card);

        public bool Take(PlayerColor color, string id) =>
            _hands.TryGetValue(color, out var hand) && hand.Any(card => card.Id == id);

        public bool Return(PlayerColor color, string id) => Discard(color, id);

        public bool Discard(PlayerColor color, string id) =>
            _hands.TryGetValue(color, out var hand) && hand.RemoveAll(card => card.Id == id) > 0;

        private Card? Remove(PlayerColor color, string id)
        {
            if (!_hands.TryGetValue(color, out var hand)
                || hand.FirstOrDefault(card => card.Id == id) is not { } card)
            {
                return null;
            }

            hand.Remove(card);
            return card;
        }

        private bool Add(PlayerColor color, Card card)
        {
            if (!_hands.TryGetValue(color, out var hand))
            {
                _hands[color] = hand = [];
            }

            hand.Add(card);
            return true;
        }
    }

}
