namespace CoC.Game;

// what a card or a discovery asks of somebody, and what each answer does
/// <summary>
/// What an answer to a card gives up for good, and the points it is paid for that: a part of a city, a whole one (no
/// element or wonder named), a unit, a resource, an action or the leaders still to come.
/// </summary>
public sealed record Forfeit(
    CityElement? Element = null, HexCoord? City = null, Wonder? Wonder = null, UnitType? Unit = null,
    Resource? Resource = null, bool Action = false, bool Leaders = false, decimal Points = 0);

public sealed partial class GameState
{
    /// <summary>What the panel asks, or null when no event waits for anybody.</summary>
    public string? ChoreTitle =>
        Chore is not { } chore
            ? null
            : $"{Called(chore.Player)} · {LogPolish.Of(TitleOf(chore), this)}: " + chore.Kind switch
            {
                ChoreKind.GiveFood => Tr($"komu dać {{Food}} (zostało {chore.Left})",
                    $"who gets {{Food}} ({chore.Left} left)"),
                ChoreKind.Anger => Tr("które miasto ma się rozgniewać", "which city gets angry"),
                ChoreKind.LowerMood => chore.Left > 1
                    ? Tr($"obniż nastrój (jeszcze {chore.Left})", $"lower the mood ({chore.Left} more)")
                    : Tr("obniż nastrój", "lower the mood"),
                ChoreKind.Lay => Tr("jak położyć odkryty kafel", "how to lay the explored tile"),
                ChoreKind.Boarding => Tr("dzielić pole czy atakować", "share the space or attack"),
                ChoreKind.LoseUnit => Tr($"usuń jednostkę (jeszcze {chore.Left})",
                    $"remove a unit ({chore.Left} more)"),
                ChoreKind.PlaceSettler => Tr("gdzie postawić darmowego osadnika", "where to place the free settler"),
                ChoreKind.ChooseSettler => Tr("który inny gracz dostaje osadnika", "which other player gets a settler"),
                ChoreKind.Tokens => Tr($"{{MoodToken}} czy {{CultureToken}} (jeszcze {chore.Left})",
                    $"{{MoodToken}} or {{CultureToken}} ({chore.Left} more)"),
                ChoreKind.ChooseCulture => Tr("który inny gracz dostaje {CultureToken}",
                    "which other player gets {CultureToken}"),
                ChoreKind.Uprising => Tr($"odrzuć od 1 do 4 żetonów (odrzucone: {chore.Done})",
                    $"discard 1 to 4 tokens (discarded: {chore.Done})"),
                ChoreKind.CivilWar => Tr("w którym mieście wybucha", "in which city it breaks out"),
                ChoreKind.Fire => Tr("które miasto płonie", "which city burns"),
                ChoreKind.Volcano => Tr("które miasto niszczy wulkan", "which city the volcano destroys"),
                ChoreKind.Quake => Tr($"usuń od 1 do 3 elementów miast (usunięte: {chore.Done})",
                    $"remove 1 to 3 city pieces (removed: {chore.Done})"),
                ChoreKind.RevolutionAction => Tr("tracisz akcję, chyba że poświęcisz jednostkę",
                    "you lose an action unless you sacrifice a unit"),
                ChoreKind.RevolutionGovernment => Tr("nowa forma rządów, chyba że poświęcisz jednostkę",
                    "a new government unless you sacrifice a unit"),
                ChoreKind.Brutus => Tr("nowy przywódca albo karta za 2 punkty", "a new leader or a card worth 2 VP"),
                ChoreKind.PassReform => Tr("nie masz świątyni: kto rozpatruje kartę",
                    "you have no temple: who resolves the card"),
                ChoreKind.ReformPlayer => Tr("kto przejmie wpływem Twoją świątynię",
                    "who takes your temple over by influence"),
                ChoreKind.ReformTemple => Tr("którą świątynię przejmujesz wpływem",
                    "which temple you take over by influence"),
                ChoreKind.Pandemic => Tr($"co tracisz (jeszcze {chore.Left})", $"what you lose ({chore.Left} more)"),
                ChoreKind.Explore or ChoreKind.Expedition => Tr("który obszar odkryć", "which region to explore"),
                ChoreKind.ExploreCity => Tr("czy założyć miasto na odkrytym obszarze (2 {Food})",
                    "found a city in the explored region? (2 {Food})"),
                ChoreKind.MakeHappy => Tr("które miasto ma być zadowolone", "which city becomes happy"),
                ChoreKind.RaiseTemple => Tr("gdzie wznieść świątynię", "where to build the temple"),
                ChoreKind.RaiseBuilding => Tr("jaki budynek i gdzie wznieść", "which building to build, and where"),
                ChoreKind.Exchange => Tr("wymień żetony w jedną stronę", "exchange tokens one way"),
                ChoreKind.Pact => Tr("z którym graczem", "with which player"),
                ChoreKind.OpenWonder => Tr("skąd karta cudu", "where the wonder card comes from"),
                ChoreKind.Counter => Tr($"anulować kartę ({Called(chore.Other ?? chore.Player)})",
                    $"cancel the card ({Called(chore.Other ?? chore.Player)})"),
                ChoreKind.Peek => Tr("co z wierzchnią kartą wydarzenia", "what to do with the top event card"),
                ChoreKind.DenyIbo => Tr("anulować darmową akcję IBO", "cancel the IBO's free action"),
                ChoreKind.Restore => Tr("co cofnąć w jego mieście", "what to undo in the leader's city"),
                ChoreKind.Discards => Tr("skąd karta akcji", "where the action card comes from"),
                ChoreKind.DiscardedEvent => Tr("skąd karta wydarzenia", "where the event card comes from"),
                ChoreKind.Recover => Tr("czy odzyskać kartę z bitwy (1 {CultureToken})",
                    "take back a card from the battle? (1 {CultureToken})"),
                ChoreKind.Foretell => Tr($"która karta celu ({Called(chore.Other ?? chore.Player)})",
                    $"which objective card ({Called(chore.Other ?? chore.Player)})"),
                _ => Tr("wybierz", "choose"),
            };

    public IReadOnlyList<string> ChoreOptions() =>
        Chore is { } chore ? [.. Options(chore).Select(option => option.Label)] : [];

    /// <summary>Which of those answers confirm what was being chosen, and so end the asking.</summary>
    public IReadOnlyList<bool> ChoreConfirms() =>
        Chore is { } chore ? [.. Options(chore).Select(option => option.Confirms)] : [];

    /// <summary>
    /// Which of those answers are not to be read by whoever looks on: the ones naming a card, while the one asked is
    /// not the player whose turn it is.
    /// </summary>
    /// <summary>The player each answer picks, where it picks one.</summary>
    public IReadOnlyList<PlayerColor?> ChoreSeats() =>
        Chore is { } chore ? [.. Options(chore).Select(option => option.Seat)] : [];

    public IReadOnlyList<bool> ChoreSecrets() =>
        Chore is { } chore
            ? [.. Options(chore).Select(option => option.NamesCard && (chore.Player != Turn.Current || IsBot(chore.Player)))]
            : [];

    /// <summary>The fields each of those answers is about, none for one that is about no field.</summary>
    public IReadOnlyList<IReadOnlyList<HexCoord>> ChoreFields() =>
        Chore is { } chore ? [.. Options(chore).Select(option => option.Fields)] : [];

    /// <summary>What each of those answers gives up for good, for those that give up anything.</summary>
    public IReadOnlyList<Forfeit?> ChoreForfeits() =>
        Chore is { } chore
            ? [.. Options(chore).Select(option =>
                option.Forfeit ?? (option.Unit is { } unit ? new Forfeit(Unit: unit.Type) : null))]
            : [];

    /// <summary>The token each of the answers brings, where it is for one.</summary>
    public IReadOnlyList<Resource?> ChoreGains() =>
        Chore is { } chore ? [.. Options(chore).Select(option => option.Gets)] : [];

    public bool DoChore(int at)
    {
        if (Phase != GamePhase.Play || IsFighting || Chore is not { } chore || at < 0 || at >= Options(chore).Count)
        {
            return false;
        }

        var option = Options(chore)[at];
        Keep(() =>
        {
            option.Apply();
            MoveOnChores();
            AfterTheStorm();
        });
        return true;
    }

    // passes over what there is nothing to choose about
    private void MoveOnChores()
    {
        while (Turn.Chores.Count > 0 && Options(Turn.Chores[0]).Count == 0)
        {
            Turn.Chores.RemoveAt(0);
        }
    }

    // an answer to a chore, with the fields it is about, if it is about any: the map offers those
    private sealed record Answer(
        string Label, Action Apply, IReadOnlyList<HexCoord> Fields, (PlayerColor Color, UnitType Type)? Unit = null,
        bool NamesCard = false, PlayerColor? Seat = null, Forfeit? Forfeit = null, Resource? Gets = null,
        bool Confirms = false);

    // the answers to a chore, in the order the buttons show them
    private sealed class Choices : List<Answer>
    {
        public void Add(string label, Action apply) => Add(new Answer(label, apply, []));

        // an answer that says what has been chosen is the way it stays
        public void Confirm(string label, Action apply) => Add(new Answer(label, apply, [], Confirms: true));

        // an answer that brings a token
        public void Add(string label, Action apply, Resource gets) =>
            Add(new Answer(label, apply, [], Gets: gets));

        // an answer that gives something up for good
        public void Add(string label, Action apply, Forfeit forfeit, params HexCoord[] at) =>
            Add(new Answer(label, apply, at, Forfeit: forfeit));

        // an answer that picks a player, which wears that player's color
        public void For(PlayerColor seat, string label, Action apply) => Add(new Answer(label, apply, [], Seat: seat));

        // an answer that says which card it is about, which the others may not be meant to know
        public void AddNaming(string label, Action apply) => Add(new Answer(label, apply, [], NamesCard: true));

        public void Add(string label, Action apply, params HexCoord[] at) => Add(new Answer(label, apply, at));

        // an answer that gives up a unit standing on a field, which can be pointed at on the map
        public void Add(string label, Action apply, HexCoord at, PlayerColor color, UnitType type) =>
            Add(new Answer(label, apply, [at], (color, type)));
    }

    // round the table from the one asked; Rivals() is about whose turn it is
    private IEnumerable<PlayerColor> OthersRound(PlayerColor player) => Clockwise(player).Where(other => other != player);

    // those of them a card can give something to: an IBO gets nothing written on a card, so what would go to one is lost
    private IEnumerable<PlayerColor> Takers(PlayerColor player) => OthersRound(player).Where(other => !IsIbo(other));

    private Choices Options(Chore chore)
    {
        var choices = new Choices();
        switch (chore.Kind)
        {
            case ChoreKind.Counter:
                CounterOptions(chore, choices);
                break;
            case ChoreKind.DenyIbo:
                DenyIboOptions(chore, choices);
                break;
            case ChoreKind.Peek:
                PeekOptions(chore, choices.Add);
                break;
            case ChoreKind.Lay:
                LayOptions(chore, choices);
                break;
            case ChoreKind.Restore:
                RestoreOptions(chore, choices.Add);
                break;
            case ChoreKind.Recover:
                RecoverOptions(chore, choices);
                break;
            case ChoreKind.Discards or ChoreKind.DiscardedEvent:
                DiscardOptions(chore, choices);
                break;
            case ChoreKind.Pact:
                PactOptions(chore, choices);
                break;
            case ChoreKind.OpenWonder:
                OpenWonderOptions(chore, choices);
                break;
            case ChoreKind.Foretell:
                ForetellOptions(chore, choices);
                break;
            case ChoreKind.GiveFood:
                GiveFoodOptions(chore, choices);
                break;
            case ChoreKind.Anger:
                AngerOptions(chore, choices);
                break;
            case ChoreKind.LowerMood:
                LowerMoodOptions(chore, choices);
                break;
            case ChoreKind.Boarding:
                BoardingOptions(chore, choices.Add);
                break;
            case ChoreKind.LoseUnit:
                LoseUnitOptions(chore, choices);
                break;
            case ChoreKind.PlaceSettler:
                PlaceSettlerOptions(chore, choices);
                break;
            case ChoreKind.ChooseSettler:
                ChooseSettlerOptions(chore, choices);
                break;
            case ChoreKind.Tokens:
                TokensOptions(chore, choices);
                break;
            case ChoreKind.ChooseCulture:
                ChooseCultureOptions(chore, choices);
                break;
            case ChoreKind.Uprising:
                UprisingOptions(chore, choices);
                break;
            case ChoreKind.CivilWar:
                CivilWarOptions(chore, choices);
                break;
            case ChoreKind.Fire:
                FireOptions(chore, choices);
                break;
            case ChoreKind.Volcano:
                VolcanoOptions(chore, choices);
                break;
            case ChoreKind.Quake:
                QuakeOptions(chore, choices);
                break;
            case ChoreKind.RevolutionAction:
                RevolutionActionOptions(chore, choices);
                break;
            case ChoreKind.RevolutionGovernment:
                RevolutionGovernmentOptions(chore, choices);
                break;
            case ChoreKind.Brutus:
                BrutusOptions(chore, choices);
                break;
            case ChoreKind.PassReform:
                PassReformOptions(chore, choices);
                break;
            case ChoreKind.ReformPlayer:
                ReformPlayerOptions(chore, choices);
                break;
            case ChoreKind.ReformTemple:
                ReformTempleOptions(chore, choices);
                break;
            case ChoreKind.Pandemic:
                PandemicOptions(chore, choices);
                break;
            case ChoreKind.Explore:
                ExploreOptions(chore, choices, founding: true);
                break;
            case ChoreKind.Expedition:
                ExploreOptions(chore, choices, founding: false);
                break;
            case ChoreKind.ExploreCity:
                ExploreCityOptions(chore, choices);
                break;
            case ChoreKind.MakeHappy:
                MakeHappyOptions(chore, choices);
                break;
            case ChoreKind.RaiseTemple:
            case ChoreKind.RaiseBuilding:
                RaiseOptions(chore, choices);
                break;
            case ChoreKind.Exchange:
                ExchangeOptions(chore, choices);
                break;
        }

        return choices;
    }

    private void PactOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var other in OthersRound(player))
        {
            choices.For(other, Called(other), () =>
            {
                Turn.Pact = new Pact(player, other, chore.Card);
                Turn.Chores.Remove(chore);
                Write(player, null, new(LogCode.PactWith, TitleOf(chore), other), []);
            });
        }
    }

    private void OpenWonderOptions(Chore chore, Choices choices)
    {
        if (Turn.OpenWonder is { } open)
        {
            choices.AddNaming(Tr($"Ze stołu: *{NameOfCard(open.Card)}*", $"From the table: *{NameOfCard(open.Card)}*"),
                () => TakeOpenWonder(chore, fromTable: true));
        }

        choices.Add(Tr("Z talii", "From the deck"), () => TakeOpenWonder(chore, fromTable: false));
    }

    private void ForetellOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var card in Undealt(player))
        {
            var known = CardOf(card.Card);
            choices.AddNaming(known is null ? card.Card : $"*{known.Name}* / *{known.BottomName}*", () =>
            {
                Turn.Chores.Remove(chore);
                HandOver(card, chore.Other ?? player);
                Deal(chore);
            });
        }
    }

    private void GiveFoodOptions(Chore chore, Choices choices)
    {
        // two can go to one or one each to two; three are dealt out one at a time, as one sees fit
        var free = chore.Amount >= 3;
        var left = Takers(chore.Player).Where(other => free || !chore.Given.Contains(other)).ToList();
        var roomy = left.Where(other => Limit(other, Resource.Food) is not { } most
                                        || Amount(other, Resource.Food) < most).ToList();
        foreach (var other in roomy.Count > 0 ? roomy : left)
        {
            var room = Limit(other, Resource.Food) is { } limit ? limit - Amount(other, Resource.Food) : int.MaxValue;
            for (var give = 1; give <= (free ? 1 : chore.Left); give++)
            {
                // the rest of the food needs somebody to take it, and somebody with room while anybody has any
                if (!free && give < chore.Left && (left.Count < 2 || (roomy is [var only] && only == other)))
                {
                    continue;
                }

                // all of it goes to one only when that wastes nothing, or nobody could share it
                if (!free && chore.Left > 1 && give == chore.Left && room < give && roomy.Count > 1)
                {
                    continue;
                }

                var (to, amount) = (other, give);
                choices.For(to, $"{Called(to)}: +{amount} {{Food}}", () =>
                {
                    Grant(TitleOf(chore), to, Resource.Food, amount);
                    chore.Given.Add(to);
                    Tick(chore, amount);
                });
            }
        }
    }

    private void AngerOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        // a drought says which cities it may be
        foreach (var at in Cities(player).Where(c => this[c].Mood != Mood.Angry
                                                     && (chore.Fields.Count == 0 || chore.Fields.Contains(c))))
        {
            choices.Add(Tr($"Rozgniewane: {CityName(at)}", $"Angry: {CityName(at)}"), () =>
            {
                LowerCity(chore, at, Mood.Angry);
                Tick(chore);
            }, at);
        }

        MythsOption(chore, choices);
    }

    private void LowerMoodOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player).Where(c =>
                     this[c].Mood != Mood.Angry && !chore.Fields.Contains(c)
                     && (!chore.Coast || IsCoastal(c)) && (chore.Target is not { } only || only == c)))
        {
            choices.Add(Tr($"Obniż nastrój: {CityName(at)}", $"Lower mood: {CityName(at)}"), () =>
            {
                LowerCity(chore, at);
                chore.Fields.Add(at);
                Tick(chore);
            }, at);
        }

        MythsOption(chore, choices);
    }

    private void LoseUnitOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        // only the black death counts its losses, and Carthage's pirates are no part of them
        UnitOptions(chore, choices, Tr("Usuń", "Remove"), _ => true, pirates: chore.Amount == 0, then: _ =>
        {
            if (chore.Amount > 0)
            {
                AddTrophy(player, chore.Card, chore.Amount);
            }

            Tick(chore);
        });
    }

    private void PlaceSettlerOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player).Where(c =>
                     HasPieceLeft(player, UnitType.Settler) && HasRoom(c, player, UnitType.Settler)))
        {
            choices.Add(Tr($"Osadnik: {CityName(at)}", $"Settler: {CityName(at)}"), () =>
            {
                PutUnits(this[at], player, UnitType.Settler, 1);
                Write(player, null, new(LogCode.PlacesSettler, TitleOf(chore), StoredCityName(at)), []);
                Tick(chore);
            }, at);
        }
    }

    private void ChooseSettlerOptions(Chore chore, Choices choices)
    {
        foreach (var to in Takers(chore.Player).Where(CanTakeSettler))
        {
            var said = Tr($"{Labels.Does(this, to, "dostaje", "dostają")} osadnika",
                $"{Labels.Does(this, to, "gets", "get")} a settler");
            choices.For(to, said, () =>
            {
                Tick(chore);
                Next(chore, to, ChoreKind.PlaceSettler);
            });
        }
    }

    private bool CanTakeSettler(PlayerColor player) =>
        HasPieceLeft(player, UnitType.Settler) && Cities(player).Any(c => HasRoom(c, player, UnitType.Settler));

    private void TokensOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var taken in new[] { Resource.MoodToken, Resource.CultureToken })
        {
            choices.Add($"+1 {{{taken}}}", () =>
            {
                Grant(TitleOf(chore), player, taken, 1);
                Tick(chore);
            }, taken);
        }
    }

    private void ChooseCultureOptions(Chore chore, Choices choices)
    {
        foreach (var to in Takers(chore.Player))
        {
            choices.For(to, $"{Called(to)}: +1 {{CultureToken}}", () =>
            {
                Grant(TitleOf(chore), to, Resource.CultureToken, 1);
                Tick(chore);
            });
        }
    }

    private void UprisingOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var given in new[] { Resource.MoodToken, Resource.CultureToken }
                     .Where(t => Amount(player, t) > 0))
        {
            choices.Add(Tr($"Odrzuć 1 {{{given}}}", $"Discard 1 {{{given}}}"), () =>
            {
                var stock = StockOf(player);
                Pay(player, given);
                AddTrophy(player, chore.Card, 0.5m);
                Write(player, null, chore.Source, Changes(player, stock));
                Tick(chore);
            }, new Forfeit(Resource: given, Points: 0.5m));
        }

        if (chore.Done > 0 && choices.Count > 0)
        {
            choices.Confirm(Tr("Wystarczy", "Enough"), () => Turn.Chores.Remove(chore));
        }
    }

    private void CivilWarOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        var strife = Cities(player)
            .Where(c => this[c].Mood != Mood.Happy
                        && this[c].Units.GetValueOrDefault((player, UnitType.Infantry)) > 0)
            .ToList();
        foreach (var at in strife.Count > 0 ? strife : [.. Cities(player).Where(c => this[c].Mood != Mood.Angry)])
        {
            var said = strife.Count > 0
                ? Tr($"{CityName(at)}: ginie {{Infantry}}", $"{CityName(at)}: {{Infantry}} dies")
                : Tr($"Obniż nastrój: {CityName(at)}", $"Lower mood: {CityName(at)}");
            choices.Add(said, () =>
            {
                if (strife.Count > 0)
                {
                    TakeUnits(this[at], player, UnitType.Infantry, 1);
                    // the infantry is lost whatever myths save of the mood
                    Dishearten(chore, player, at);
                }
                else
                {
                    LowerCity(chore, at);
                }

                Tick(chore);
            }, at);
        }

        if (strife.Count == 0)
        {
            MythsOption(chore, choices);
        }
    }

    private void FireOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player).Where(c => IsWoodland(this[c])))
        {
            choices.Add(Tr($"Płonie {CityName(at)}", $"{CityName(at)} burns"), () =>
            {
                Tick(chore);
                Burn(chore, at);
            }, at);
        }
    }

    private void VolcanoOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player).Where(at => !IsOnlyCity(at)))
        {
            choices.Add(Tr($"Wulkan niszczy: {CityName(at)}", $"Volcano destroys: {CityName(at)}"), () =>
            {
                Erupt(chore, at);
                Tick(chore);
            }, new Forfeit(City: at, Points: PointsAnElement * this[at].CityElements.Count), at);
        }
    }

    private void QuakeOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player))
        {
            var hex = this[at];
            foreach (var element in hex.CityElements.Keys.ToList())
            {
                // the settlement goes only as the last of its city, and never with the last of the cities
                if (element == CityElement.Settlement
                    && (hex.CityElements.Count > 1 || hex.Wonders.Count > 0 || IsOnlyCity(at)))
                {
                    continue;
                }

                var said = Tr($"Usuń: {Labels.Of(element)} ({CityName(at)})",
                    $"Remove: {Labels.Of(element)} ({CityName(at)})");
                choices.Add(said, () =>
                {
                    Shake(chore, at, element, null);
                    Tick(chore);
                }, new Forfeit(Element: element, City: at, Points: PointsAnElement), at);
            }

            foreach (var piece in hex.Wonders)
            {
                var said = Tr($"Usuń: {Labels.Of(piece.Type)} ({CityName(at)})",
                    $"Remove: {Labels.Of(piece.Type)} ({CityName(at)})");
                choices.Add(said, () =>
                {
                    Shake(chore, at, null, piece);
                    Tick(chore);
                }, new Forfeit(Wonder: piece.Type, City: at), at);
            }
        }

        // nothing left to give up ends it as well
        if (chore.Done > 0 || choices.Count == 0)
        {
            choices.Confirm(Tr("Wystarczy", "Enough"), () => Turn.Chores.Remove(chore));
        }
    }

    private void RevolutionActionOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        choices.Add(Tr("Strać akcję", "Lose an action"), () =>
        {
            LoseAction(player);
            Write(player, null, new(LogCode.LosesAction, TitleOf(chore)), []);
            Tick(chore);
        }, new Forfeit(Action: true));
        UnitOptions(chore, choices, Tr("Zamiast tego poświęć", "Sacrifice instead"), type => type.IsMilitary(),
            _ => Tick(chore));
    }

    private void RevolutionGovernmentOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        if (Government(player) is not { } now)
        {
            return;
        }

        foreach (var to in OtherGovernments(player, now))
        {
            var others = to.All().Where(a => a != to.Top()).ToList();
            foreach (var taken in Picks(others, AdvanceCount(player, now) - 1))
            {
                var named = string.Join(", ", taken.Prepend(to.Top()).Select(Labels.Of));
                choices.Add($"{Labels.Of(to)}: {named}", () =>
                {
                    MoveGovernment(player, now, to, taken);
                    ShedIdeas(player);
                    Write(player, null, new(LogCode.Changes, TitleOf(chore), now, to), []);
                    Tick(chore);
                });
            }
        }

        if (choices.Count > 0)
        {
            UnitOptions(chore, choices, Tr("Zamiast tego poświęć", "Sacrifice instead"), type => type.IsMilitary(),
                _ => Tick(chore));
        }
    }

    private void BrutusOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        choices.Add(Tr("Zatrzymaj kartę (2 pkt), bez przywódców do końca gry",
            "Keep the card (2 VP), no leaders until the end of the game"), () =>
        {
            AddTrophy(player, chore.Card, 2, asObjective: true);
            Turn.Leaderless.Add(player);
            Write(player, null, new(LogCode.TakesCardForLeader, TitleOf(chore)), []);
            Tick(chore);
        }, new Forfeit(Leaders: true, Points: 2));
        var places = _hexes
            .Where(h => h.CityOwner == player
                        || h.Units.Keys.Any(u => u.Color == player && u.Type.IsMilitary()))
            .Select(h => h.Coord)
            .Where(c => HasRoom(c, player, UnitType.Leader)
                        && (this[c].IsLand || Cargo(this[c], player) < RoomOnShips(c, player)))
            .ToList();
        // with random leaders only the field is said, and the leader comes by lot
        var cards = LeadersOf(player);
        var lot = Variants.RandomLeaders && cards.Count > 0;
        int?[] leaders = cards.Count == 0 || lot ? [null] : [.. LeadersLeft(player).Select(i => (int?)i)];
        foreach (var leader in leaders)
        {
            foreach (var place in places)
            {
                var name = leader is { } i ? cards[i].Name : Tr("Nowy przywódca", "New leader");
                choices.Add($"{name} → {Place(place)}", () =>
                {
                    var drawn = leader is { } chosen ? TakeLeader(player, chosen)
                        : lot ? DrawLeader(player, Lots)
                        : null;
                    // a drawn leader stays drawn
                    _drew |= lot;
                    PutUnits(this[place], player, UnitType.Leader, 1);
                    Write(player, null, new(LogCode.TitleWhatWhere, TitleOf(chore),
                        drawn ?? new LogText(LogCode.NewLeader), PlaceTag(place)), []);
                    Tick(chore);
                }, place);
            }
        }
    }

    private void PassReformOptions(Chore chore, Choices choices)
    {
        foreach (var to in Takers(chore.Player).Where(o => TemplesOf(o).Count > 0))
        {
            choices.For(to, Tr($"Rozpatruje: {Called(to)}", $"Resolves it: {Called(to)}"), () =>
            {
                Tick(chore);
                Next(chore, to, ChoreKind.ReformPlayer);
            });
        }
    }

    private void ReformPlayerOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        // as with influence, only who has a temple left in the box can take one over
        foreach (var to in OthersRound(player).Where(to => HasPieceLeft(to, CityElement.Temple)))
        {
            choices.For(to, Tr($"Świątynię przejmuje: {Called(to)}", $"Temple goes to: {Called(to)}"), () =>
            {
                Tick(chore);
                if (!IsIbo(to))
                {
                    Next(chore, to, ChoreKind.ReformTemple, next => next.Other = player);
                    return;
                }

                // what a card does to a player is done, by an IBO too: a die says which of the temples it takes
                var temples = TemplesOf(player);
                TakeTemple(chore, to, temples[IboDice.Next(temples.Count)]);
                _drew = true;
            });
        }

        if (choices.Count == 0)
        {
            choices.Add(Tr("Nikt nie ma wolnej świątyni", "No one has a spare temple"), () => Tick(chore));
        }
    }

    private void ReformTempleOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in chore.Other is { } owner ? TemplesOf(owner) : [])
        {
            choices.Add(Tr($"Świątynia: {Place(at)}", $"Temple: {Place(at)}"), () =>
            {
                TakeTemple(chore, player, at);
                Tick(chore);
            }, at);
        }
    }

    private void TakeTemple(Chore chore, PlayerColor player, HexCoord city)
    {
        this[city].MutableCityElements[CityElement.Temple] = player;
        this[city].Version++;
        Write(player, null, new(LogCode.TempleTaken, TitleOf(chore), PlaceTag(city)), []);
    }

    private void PandemicOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var resource in GoodsOf(player))
        {
            choices.Add(Tr($"Oddaj 1 {{{resource}}}", $"Give up 1 {{{resource}}}"), () =>
            {
                var stock = StockOf(player);
                Pay(player, resource);
                Write(player, null, chore.Source, Changes(player, stock));
                Tick(chore);
            }, new Forfeit(Resource: resource));
        }

        foreach (var held in CardsOf(player).Where(c => c.Kind is CardKind.Action or CardKind.Objective))
        {
            var said = Tr($"Odrzuć: {Labels.Of(held.Kind)} *{held.Name}*",
                $"Discard: {Labels.Of(held.Kind)} *{held.Name}*");
            choices.AddNaming(said, () =>
            {
                // an action card goes where the played ones do, so that the mausoleum can reach for it
                if (held.Kind == CardKind.Action)
                {
                    Turn.Played.Add(new PlayedCard(player, held.Id));
                }
                else
                {
                    Cards!.Discard(player, held.Id);
                }

                Write(player, null, new(LogCode.DiscardsKind, TitleOf(chore), held.Kind), []);
                Tick(chore);
                // the hands are kept outside the game, and there is no way back for them
                _drew = true;
                Seal();
            });
        }

        UnitOptions(chore, choices, Tr("Usuń", "Remove"), _ => true, _ => Tick(chore));
    }

    // a region to discover, after which a great explorer may put a city on it
    private void ExploreOptions(Chore chore, Choices choices, bool founding)
    {
        var player = chore.Player;

        foreach (var (found, from) in Unexplored(player))
        {
            var fields = FieldRegions.Where(r => r.Value == found).Select(r => r.Key).ToList();
            var said = Tr($"Obszar {Labels.Of(Way(from, fields))} od miasta {CityName(from)}",
                $"Region {Labels.Of(Way(from, fields))} of {CityName(from)}");
            choices.Add(said, () =>
            {
                var laying = Explore(fields.First(field => this[field].IsHidden));
                Write(player, null,
                    new(LogCode.ExploresRegion, TitleOf(chore), Way(from, fields), StoredCityName(from)), []);
                Tick(chore);
                if (founding)
                {
                    Next(chore, player, ChoreKind.ExploreCity, next =>
                    {
                        next.Fields = fields;
                        next.Target = from;
                    });
                }

                // which way the tile lies is said before a city is put on it
                if (laying.Ways.Count > 1)
                {
                    Next(chore, player, ChoreKind.Lay, next => next.Laying = laying);
                }
            }, [.. fields]);
        }

        // the card only allows it
        if (!founding && choices.Count > 0)
        {
            choices.Add(Tr("Nie odkrywaj", "Do not explore"), () => Turn.Chores.Remove(chore));
        }
    }

    private void ExploreCityOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        var price = Price.Resources(food: 2);
        if (!CanPay(player, price) || !HasPieceLeft(player, CityElement.Settlement))
        {
            return;
        }

        foreach (var at in chore.Fields.Where(f =>
                     this[f] is { IsLand: true, IsBarren: false, Wonders.Count: 0, CityElements.Count: 0 } hex
                     && (hex.Terrain != Terrain.Wasteland || Has(player, CivPower.FloodPlains))
                     && !EnemyAt(hex, player)))
        {
            var spot = $"{Labels.Of(this[at].Terrain)} {Labels.Of(Way(chore.Target!.Value, [at]))}";
            choices.Add(Tr($"Miasto: {spot}", $"City: {spot}"), () =>
            {
                var stock = StockOf(player);
                Pay(player, price);
                var number = NextCityNumber(player);
                var hex = this[at];
                hex.Found(player, number);
                Write(player, null, new(LogCode.CityOfExplorer, TitleOf(chore), StoredCityName(at)),
                    Changes(player, stock));
                Founded(player, at);
                Tick(chore);
            }, at);
        }

        if (choices.Count > 0)
        {
            choices.Add(Tr("Bez miasta", "No city"), () => Tick(chore));
        }
    }

    private void MakeHappyOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        foreach (var at in Cities(player).Where(c => this[c].Mood != Mood.Happy))
        {
            choices.Add(Tr($"Zadowolone: {CityName(at)}", $"Happy: {CityName(at)}"), () =>
            {
                this[at].Mood = Mood.Happy;
                this[at].Version++;
                Write(player, null, new(LogCode.MadeHappy, TitleOf(chore), StoredCityName(at)), []);
                Tick(chore);
            }, at);
        }
    }

    private void RaiseOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        var plagued = Turn.Plague is not null && !Uses(player, Advance.Sanitation);
        foreach (var at in plagued ? [] : Cities(player).Where(c => this[c].Mood != Mood.Angry))
        {
            foreach (var element in Enum.GetValues<CityElement>().Where(e =>
                         e != CityElement.Settlement
                         && (chore.Kind == ChoreKind.RaiseBuilding || e == CityElement.Temple)))
            {
                if (this[at].CityElements.ContainsKey(element)
                    || (element == CityElement.Port && SeasNextTo(at).Count == 0)
                    || CheckToggleCityElement(at, element, player) != CityRefusal.None)
                {
                    continue;
                }

                var price = BuildPrice(at, element);
                if (!CanPay(player, price))
                {
                    continue;
                }

                var cost = price.Total > 0 ? $" ({price.Signs})" : "";
                // a temple comes with a token of one's choice
                foreach (var taken in element == CityElement.Temple
                             ? new[] { Resource.MoodToken, Resource.CultureToken }
                             : [Resource.MoodToken])
                {
                    var gift = element == CityElement.Temple ? $", +1 {{{taken}}}" : "";
                    choices.Add($"{Labels.Of(element)}: {CityName(at)}{gift}{cost}", () =>
                    {
                        RaiseByCard(chore, at, element, taken, price);
                        Tick(chore);
                    }, at);
                }
            }
        }

        if (choices.Count > 0)
        {
            choices.Add(Tr("Rezygnuję", "Decline"), () => Tick(chore));
        }
    }

    private void ExchangeOptions(Chore chore, Choices choices)
    {
        var player = chore.Player;

        // the first exchange says which way they all go
        var ways = new[]
        {
            (From: Resource.CultureToken, To: Resource.MoodToken, Way: 1),
            (From: Resource.MoodToken, To: Resource.CultureToken, Way: 2),
        };
        foreach (var (give, take, way) in ways.Where(w =>
                     (chore.Amount == 0 || chore.Amount == w.Way) && Amount(player, w.From) > 0))
        {
            choices.Add($"{{{give}}} → {{{take}}}", () =>
            {
                var stock = StockOf(player);
                Pay(player, give);
                Gain(player, take, 1);
                chore.Amount = way;
                chore.Done++;
                Write(player, null, chore.Source, Changes(player, stock));
            }, take);
        }

        if (choices.Count > 0)
        {
            choices.Confirm(Tr("Wystarczy", "Enough"), () => Turn.Chores.Remove(chore));
        }
    }

    // a unit of the player's to give up, wherever one stands
    private void UnitOptions(Chore chore, Choices choices, string what, Func<UnitType, bool> which, Action<UnitType> then,
        bool pirates = true)
    {
        var player = chore.Player;
        foreach (var hex in _hexes)
        {
            var room = ShipRoom(player) * (Hulls(hex, player) - 1);
            var cargo = hex.Terrain == Terrain.Water
                ? hex.Units.Where(u => u.Key.Color == player && u.Key.Type != UnitType.Ship).Sum(u => u.Value)
                : 0;
            foreach (var type in hex.Units.Keys.Where(u => u.Color == player && which(u.Type)).Select(u => u.Type))
            {
                // a ship with others aboard stays while they have nowhere else to stand
                if (type == UnitType.Ship && cargo > 0 && cargo > room)
                {
                    continue;
                }

                var field = hex.Coord;
                choices.Add($"{what}: {{{type}}} ({Place(field)})", () =>
                {
                    TakeUnits(this[field], player, type, 1);
                    Write(player, null, new(LogCode.Dies, TitleOf(chore), type), []);
                    if (type == UnitType.Leader)
                    {
                        MournLeader(player);
                    }

                    then(type);
                }, field, player, type);
            }

            // pirates serving the player are units of theirs too
            if (pirates && which(UnitType.Ship) && Followers(hex, player) > 0 && (cargo == 0 || cargo <= room))
            {
                var field = hex.Coord;
                var said = Tr($"{what}: Statek Piratów ({Place(field)})", $"{what}: Pirate ship ({Place(field)})");
                choices.Add(said, () =>
                {
                    TakeUnits(this[field], PlayerColor.Barbarians, UnitType.Ship, 1);
                    Write(player, null, new(LogCode.PirateDies, TitleOf(chore)), []);
                    then(UnitType.Ship);
                }, field, PlayerColor.Barbarians, UnitType.Ship);
            }
        }
    }

    // who has Myths may pay in moods instead, when there is something to be spared from
    private void MythsOption(Chore chore, Choices choices)
    {
        var player = chore.Player;
        if (choices.Count > 0 && Uses(player, Advance.Myths) && Spendable(player, Resource.MoodToken) > 0)
        {
            choices.Add(Tr("Mity: zapłać 1 {MoodToken} zamiast tego", "Myths: pay 1 {MoodToken} instead"), () =>
            {
                var stock = StockOf(player);
                Spend(player, Resource.MoodToken);
                Write(player, null, new(LogCode.Colon, TitleOf(chore), Advance.Myths), Changes(player, stock));
                Tick(chore);
            });
        }
    }
}
