using CoC.Game;
using Microsoft.AspNetCore.Components;

namespace CoC.Components.Panels;

// a code file of its own, or the Razor compiler does not take the panels deriving from this for components
public partial class FlowPanel : ComponentBase
{
    [Parameter, EditorRequired] public ActionFlow Flow { get; set; } = null!;
    [Parameter] public EventCallback OnChanged { get; set; }

    protected GameState Game => Flow.Game;

    protected PlayerColor Player => Flow.Game.CurrentPlayer;

    protected Task Do(Action change)
    {
        change();
        return OnChanged.InvokeAsync();
    }

    // the name and the size out of the biggest it may grow to
    protected string SizeOf(HexCoord city) => $"{Game[city].CitySize}/{Game.CitySizeLimit(Player)}";

    // as a tooltip, which takes words only
    protected string CityTitle(HexCoord city) =>
        $"{Game.CityName(city)} · {SizeOf(city)} · {Labels.Of(Game[city].Mood)}";
}
