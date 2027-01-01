namespace CoC.Game;

/// <summary>What an IBO would do to a field not its own, were its attack to come up now.</summary>
public enum ThreatKind
{
    /// <summary>It has the units to attack it.</summary>
    Attack,

    /// <summary>Within reach, but held by too many, by negotiations or by a pact it cannot pay to break.</summary>
    Safe,

    /// <summary>Settlers with no army and no city by them, whom its attack takes off first.</summary>
    Settlers,
}

/// <summary>A field within an IBO's reach with something its attack could be after: a player's, the barbarians', the
/// pirates' or another IBO's.</summary>
/// <param name="From">The city the attack would come from; null for a fleet and for settlers.</param>
public sealed record ThreatenedField(HexCoord Field, ThreatKind Kind, HexCoord? From, int Attackers, int Defenders);

/// <summary>The reach of an IBO's attack as the board stands: by land, by sea, and what of the others' is there.</summary>
public sealed record IboThreat(
    PlayerColor Ibo, IReadOnlySet<HexCoord> Land, IReadOnlySet<HexCoord> Sea, IReadOnlyList<ThreatenedField> Targets);

public partial class GameState
{
    /// <summary>
    /// Where an IBO's attack can get to with all it has, or from one field of its: the land an army of a happy city
    /// reaches, the sea its fleets sail to, and what stands there of anyone else's. It is worked out as the attack
    /// itself is, and draws no lot.
    /// </summary>
    public IboThreat ThreatOf(PlayerColor ibo, HexCoord? only = null)
    {
        var land = new HashSet<HexCoord>();
        var sea = new HashSet<HexCoord>();
        var found = new Dictionary<HexCoord, ThreatenedField>();
        if (!IsIbo(ibo))
        {
            return new(ibo, land, sea, []);
        }

        void Note(ThreatenedField threat)
        {
            // of several ways to a field, the worst for the one who holds it
            if (!found.TryGetValue(threat.Field, out var known)
                || (threat.Kind == ThreatKind.Attack && known.Kind != ThreatKind.Attack)
                || (threat.Kind == known.Kind && threat.Attackers > known.Attackers))
            {
                found[threat.Field] = threat;
            }
        }

        foreach (var city in Musters(ibo).Where(city => only is null || city == only))
        {
            land.UnionWith(IboReach(ibo, city).Keys.Where(field => this[field].IsLand));
            foreach (var (to, own, defence, _, held) in Strikes(ibo, city))
            {
                var kind = !held && own >= defence ? ThreatKind.Attack : ThreatKind.Safe;
                Note(new(to, kind, city, own, defence));
            }
        }

        foreach (var (from, reach) in FleetReach(ibo).Where(fleet => only is null || fleet.Key == only))
        {
            sea.UnionWith(reach.Keys);
        }

        foreach (var (to, from, own, foe, held) in SeaStrikes(ibo))
        {
            if (only is null || from.Contains(only.Value))
            {
                Note(new(to, !held && own >= foe ? ThreatKind.Attack : ThreatKind.Safe, null, own, foe));
            }
        }

        var near = only is { } field ? IboReach(ibo, field) : null;
        foreach (var settlers in LoneSettlers(ibo).Where(at => near?.ContainsKey(at) != false))
        {
            Note(new(settlers, ThreatKind.Settlers, null, 0, 0));
        }

        return new(ibo, land, sea, [.. found.Values]);
    }
}
