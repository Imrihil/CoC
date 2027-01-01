using Microsoft.AspNetCore.Components;

namespace CoC.Components;

/// <summary>
/// Blazor draws the component that handled an event once more, whether anything changed or not. A handler made here
/// does not: it is for events that mostly change nothing, and whoever does change something asks for the render.
/// </summary>
internal static class Quiet
{
    public static Func<T, Task> Handler<T>(Func<T, Task> handle) => new Receiver<T>(handle).Handle;

    private sealed class Receiver<T>(Func<T, Task> handle) : IHandleEvent
    {
        public Task Handle(T args) => handle(args);

        public Task HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);
    }
}
