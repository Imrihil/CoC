namespace CoC.Game;

public sealed partial class GameState
{
    /// <summary>
    /// What a building does for the one it belongs to, as the map, the Scale and the buttons tell it: with what the
    /// advances and the civilization of the owner add, and for an IBO as the solo rules have it. Null for a
    /// settlement, which is the city itself, and for what belongs to the barbarians.
    /// </summary>
    public string? BuildingGives(CityElement element, PlayerColor owner) =>
        owner == PlayerColor.Barbarians ? null : IsIbo(owner) ? GivesIbo(element, owner) : Gives(element, owner);

    private string? Gives(CityElement element, PlayerColor owner)
    {
        // what an advance of the owner adds, under its name
        string With(Advance advance, string adds) => Uses(owner, advance) ? $" {Labels.Of(advance)}: {adds}" : "";

        return element switch
        {
            CityElement.Port => Tr("Tu werbuje się Statki, a z morza obok Miasta można zbierać Złoto albo Nastrój.",
                                    "Ships are recruited here, and Gold or Mood can be collected from the sea "
                                    + "by the city.")
                                + (Has(owner, CivPower.CityIndependence)
                                    ? Tr(" Portu nie można przejąć ani Wpływem, ani zdobywając Miasto.",
                                        " The port cannot be taken over, by Influence or by capturing the city.")
                                    : ""),
            CityElement.Academy => Tr($"Po wzniesieniu: +{AcademyIdeas} Idee.", $"When built: +{AcademyIdeas} Ideas.")
                                   + With(Advance.PublicEducation, Tr("+1 Idea przy Zbiorach w tym Mieście, 1×.",
                                       "+1 Idea when this city collects, 1×."))
                                   + (Has(owner, CivPower.Training)
                                       ? Tr(
                                           $" {PowerName(owner, CivPower.Training)}: "
                                           + "+1 Idea przy Werbunku w tym Mieście.",
                                           $" {PowerName(owner, CivPower.Training)}: +1 Idea on Recruit in this city.")
                                       : ""),
            CityElement.Observatory => Tr("Po wzniesieniu: karta akcji.", "When built: an action card."),
            CityElement.Fortress => Tr("Broniąc tego Miasta, w 1. rundzie bitwy lądowej 1 kość więcej i 1 blok.",
                "Defending this city: 1 more die and 1 hit canceled in round 1 of a land battle."),
            CityElement.Temple => Tr("Po wzniesieniu: żeton Nastroju albo Kultury.",
                                      "When built: a Mood or Culture token.")
                                  + With(Advance.Devotion,
                                      Tr("przy Wpływie Kulturowym na to Miasto nie można dopłacać Kulturą.",
                                          "Cultural Influence on this city cannot be boosted with Culture."))
                                  + With(Advance.Fanaticism, Tr("+2 CV w 1. rundzie bitwy o to Miasto.",
                                      "+2 CV in round 1 of a battle for this city.")),
            CityElement.Market => Tr(
                "Tu werbuje się Konnicę i Słonie. Szlak handlowy innego gracza do tego Miasta daje "
                + "właścicielowi 1 Złoto.",
                "Cavalry and Elephants are recruited here. Another player's trade route to this city gives its "
                + "owner 1 Gold."),
            CityElement.Obelisk => Tr("Nie można go przejąć: ani Wpływem Kulturowym, ani zdobywając Miasto.",
                "It cannot be taken over, by Cultural Influence or by capturing the city."),
            _ => null,
        };
    }

    private string? GivesIbo(CityElement element, PlayerColor owner)
    {
        // Go-Toba's academies work as observatories too, and the other way round
        var twin = IboLeader(owner) == Leader.GoToba;
        var gives = element switch
        {
            CityElement.Port => Tr("każdy Werbunek daje też statek.", "every Recruit also gives a ship.")
                                + (IboHas(owner, CivPower.CityIndependence)
                                    ? Tr(" Portu nie można przejąć Wpływem, a jest wart dodatkowe ½ PZ.",
                                        " The port cannot be taken over by Influence, and is worth ½ VP more.")
                                    : ""),
            CityElement.Academy => Tr("przy postawieniu robi Rozwój.", "takes an Advance when placed.")
                                   + (twin
                                       ? Tr(" Dobiera też kartę akcji (Go-Toba).",
                                           " Also draws an action card (Go-Toba).")
                                       : "")
                                   + (IboHas(owner, CivPower.Training)
                                       ? Tr(" Przy Werbunku dostaje 1 Nastrój za każdą Akademię.",
                                           " On Recruit it gets 1 Mood for each academy.")
                                       : ""),
            CityElement.Observatory => Tr("przy postawieniu dobiera kartę akcji.", "draws an action card when placed.")
                                       + (twin
                                           ? Tr(" Robi też Rozwój (Go-Toba).", " Also takes an Advance (Go-Toba).")
                                           : ""),
            CityElement.Fortress => Tr("broniąc tego Miasta, w 1. rundzie bitwy lądowej ma 1 kość więcej i 1 blok.",
                                        "defending this city it has 1 more die and 1 hit canceled in round 1 of a "
                                        + "land battle.")
                                    + (IboLeader(owner) == Leader.Jimmu
                                        ? Tr(" Jimmu dodaje jeszcze +2 CV.", " Jimmu adds +2 CV more.")
                                        : ""),
            CityElement.Temple => Tr("przy postawieniu bierze żeton Kultury.", "takes a Culture token when placed."),
            CityElement.Market => Tr(
                "z Targowiskiem w którymkolwiek Mieście może przy Werbunku dostać Konnicę albo "
                + "Słonia. Gracz z Targowiskiem do 2 pól od jego Miast bierze 1 Złoto na początku "
                + "jego tury.",
                "with a Market in any city, Recruit can give it Cavalry or an Elephant. A player with a Market "
                + "within 2 spaces of its cities takes 1 Gold at the start of its turn."),
            CityElement.Obelisk => Tr("nie można go przejąć Wpływem Kulturowym.",
                "it cannot be taken over by Cultural Influence."),
            _ => null,
        };
        return gives is null ? null : $"IBO: {gives}";
    }
}
