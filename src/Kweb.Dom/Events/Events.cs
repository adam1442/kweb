namespace Kweb.Dom;

/// <summary>A DOM event. Configure it with object-initializer syntax before dispatching.</summary>
public class Event
{
    private bool _canceled;

    /// <summary>Creates an event.</summary>
    /// <param name="type">The type.</param>
    public Event(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    /// <summary>The type.</summary>
    public string Type { get; }

    /// <summary>Whether the event bubbles.</summary>
    public bool Bubbles { get; init; }

    /// <summary>Whether <see cref="PreventDefault"/> has an effect.</summary>
    public bool Cancelable { get; init; }

    /// <summary>The <c>composed</c> flag (no effect without shadow trees).</summary>
    public bool Composed { get; init; }

    /// <summary>Created by the engine for real input, not by application code.</summary>
    public bool IsTrusted { get; internal set; }

    /// <summary>Milliseconds since the document's time origin; stamped on first dispatch unless initialized.</summary>
    public double? TimeStamp { get; set; }

    /// <summary>The target.</summary>
    public EventTarget? Target { get; private set; }

    /// <summary>The target whose listeners are running.</summary>
    public EventTarget? CurrentTarget { get; internal set; }

    /// <summary>The phase.</summary>
    public EventPhase EventPhase { get; internal set; }

    /// <summary>Whether the event was canceled.</summary>
    public bool DefaultPrevented => _canceled;

    internal bool IsDispatching { get; private set; }

    internal bool PropagationStopped { get; private set; }

    internal bool ImmediatePropagationStopped { get; private set; }

    internal bool InPassiveListener { get; set; }

    internal List<EventTarget>? Path { get; set; }

    /// <summary>The event path while dispatching, else empty.</summary>
    /// <returns>Target first.</returns>
    public IReadOnlyList<EventTarget> ComposedPath() => Path?.ToArray() ?? [];

    /// <summary>Stops propagation after the current target.</summary>
    public void StopPropagation() => PropagationStopped = true;

    /// <summary>Stops propagation immediately.</summary>
    public void StopImmediatePropagation()
    {
        PropagationStopped = true;
        ImmediatePropagationStopped = true;
    }

    /// <summary>Cancels the event, unless it is not cancelable or the listener is passive.</summary>
    public void PreventDefault()
    {
        if (Cancelable && !InPassiveListener)
        {
            _canceled = true;
        }
    }

    internal void Begin(EventTarget target, Document? document)
    {
        IsDispatching = true;
        Target = target;
        if (TimeStamp is null && document is not null)
        {
            TimeStamp = document.TimeProvider.GetElapsedTime(document.TimeOrigin).TotalMilliseconds;
        }
    }

    internal void End()
    {
        IsDispatching = false;
        PropagationStopped = false;
        ImmediatePropagationStopped = false;
        CurrentTarget = null;
        EventPhase = EventPhase.None;
        Path = null;
    }
}

/// <summary>A user-interface event.</summary>
/// <param name="type">The event type.</param>
public class UIEvent(string type) : Event(type)
{
    /// <summary>Detail, such as the click count.</summary>
    public int Detail { get; init; }
}

/// <summary>A mouse event.</summary>
/// <param name="type">The event type.</param>
public class MouseEvent(string type) : UIEvent(type)
{
    /// <summary>Viewport X.</summary>
    public double ClientX { get; init; }

    /// <summary>Viewport Y.</summary>
    public double ClientY { get; init; }

    /// <summary>Screen X.</summary>
    public double ScreenX { get; init; }

    /// <summary>Screen Y.</summary>
    public double ScreenY { get; init; }

    /// <summary>Changed button.</summary>
    public short Button { get; init; }

    /// <summary>Buttons held.</summary>
    public ushort Buttons { get; init; }

    /// <summary>Control held.</summary>
    public bool CtrlKey { get; init; }

    /// <summary>Shift held.</summary>
    public bool ShiftKey { get; init; }

    /// <summary>Alt held.</summary>
    public bool AltKey { get; init; }

    /// <summary>Meta held.</summary>
    public bool MetaKey { get; init; }

    /// <summary>Secondary target.</summary>
    public EventTarget? RelatedTarget { get; init; }
}

/// <summary>A pointer event.</summary>
/// <param name="type">The event type.</param>
public sealed class PointerEvent(string type) : MouseEvent(type)
{
    /// <summary>Pointer id.</summary>
    public int PointerId { get; init; }

    /// <summary>Contact width.</summary>
    public double Width { get; init; }

    /// <summary>Contact height.</summary>
    public double Height { get; init; }

    /// <summary>Pressure.</summary>
    public float Pressure { get; init; }

    /// <summary>mouse, pen or touch.</summary>
    public string PointerType { get; init; } = string.Empty;

    /// <summary>Primary pointer.</summary>
    public bool IsPrimary { get; init; }
}

/// <summary>A wheel event.</summary>
/// <param name="type">The event type.</param>
public sealed class WheelEvent(string type) : MouseEvent(type)
{
    /// <summary>Horizontal delta.</summary>
    public double DeltaX { get; init; }

    /// <summary>Vertical delta.</summary>
    public double DeltaY { get; init; }

    /// <summary>Depth delta.</summary>
    public double DeltaZ { get; init; }

    /// <summary>0 pixels, 1 lines, 2 pages.</summary>
    public uint DeltaMode { get; init; }
}

/// <summary>A keyboard event.</summary>
/// <param name="type">The event type.</param>
public sealed class KeyboardEvent(string type) : UIEvent(type)
{
    /// <summary>Key value.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>Physical key code.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Key location.</summary>
    public uint Location { get; init; }

    /// <summary>Auto-repeat.</summary>
    public bool Repeat { get; init; }

    /// <summary>Inside IME composition.</summary>
    public bool IsComposing { get; init; }

    /// <summary>Control held.</summary>
    public bool CtrlKey { get; init; }

    /// <summary>Shift held.</summary>
    public bool ShiftKey { get; init; }

    /// <summary>Alt held.</summary>
    public bool AltKey { get; init; }

    /// <summary>Meta held.</summary>
    public bool MetaKey { get; init; }
}

/// <summary>A focus event.</summary>
/// <param name="type">The event type.</param>
public sealed class FocusEvent(string type) : UIEvent(type)
{
    /// <summary>Secondary target.</summary>
    public EventTarget? RelatedTarget { get; init; }
}

/// <summary>An input event.</summary>
/// <param name="type">The event type.</param>
public sealed class InputEvent(string type) : UIEvent(type)
{
    /// <summary>Inserted data.</summary>
    public string? Data { get; init; }

    /// <summary>Input type.</summary>
    public string InputType { get; init; } = string.Empty;

    /// <summary>Inside IME composition.</summary>
    public bool IsComposing { get; init; }
}

/// <summary>An event with application data.</summary>
/// <param name="type">The event type.</param>
public sealed class CustomEvent(string type) : Event(type)
{
    /// <summary>Payload.</summary>
    public object? Detail { get; init; }
}
