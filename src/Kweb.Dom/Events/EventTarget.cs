namespace Kweb.Dom;

/// <summary>Event phases.</summary>
public enum EventPhase
{
    /// <summary>Not dispatching.</summary>
    None,
    /// <summary>Capture.</summary>
    Capturing,
    /// <summary>At the target.</summary>
    AtTarget,
    /// <summary>Bubble.</summary>
    Bubbling,
}

/// <summary>Options of <c>addEventListener</c>.</summary>
/// <param name="Capture">Listen in the capture phase.</param>
/// <param name="Once">Remove before the first call.</param>
/// <param name="Passive">Forbid <c>preventDefault</c>; null selects the DOM default passive value.</param>
public readonly record struct EventListenerOptions(bool Capture = false, bool Once = false, bool? Passive = null);

/// <summary>Activation behaviour of an element (DOM Standard §2.9).</summary>
public interface IActivationBehavior
{
    /// <summary>Runs before listeners (checkbox toggling).</summary>
    /// <param name="target">The activation target.</param>
    void PreActivate(EventTarget target);

    /// <summary>Undoes <see cref="PreActivate"/> when the click is canceled.</summary>
    /// <param name="target">The activation target.</param>
    void Cancel(EventTarget target);

    /// <summary>The activation behaviour.</summary>
    /// <param name="target">The activation target.</param>
    /// <param name="e">The click event.</param>
    void Activate(EventTarget target, Event e);
}

/// <summary>Host hook for default actions.</summary>
public interface IDefaultActionHandler
{
    /// <summary>Called after dispatch when the event was not canceled.</summary>
    /// <param name="e">The event; <see cref="Event.Target"/> is set.</param>
    void Handle(Event e);
}

/// <summary>Data of <see cref="Document.ListenerError"/>.</summary>
public sealed class ListenerErrorEventArgs : EventArgs
{
    internal ListenerErrorEventArgs(Event e, Exception exception)
    {
        Event = e;
        Exception = exception;
    }

    /// <summary>The event being dispatched.</summary>
    public Event Event { get; }

    /// <summary>The exception.</summary>
    public Exception Exception { get; }
}

/// <summary>A target of events.</summary>
public class EventTarget
{
    private List<Listener>? _listeners;

    /// <summary>Activation behaviour, if this target is activatable.</summary>
    public IActivationBehavior? ActivationBehavior { get; set; }

    /// <summary>Adds a listener with default options.</summary>
    /// <typeparam name="TEvent">Events of other types are not delivered.</typeparam>
    /// <param name="type">The event type.</param>
    /// <param name="handler">The handler.</param>
    public void AddEventListener<TEvent>(string type, Action<TEvent> handler)
        where TEvent : Event => AddEventListener(type, handler, default(EventListenerOptions));

    /// <summary>Adds a synchronous listener. The same type, delegate and capture flag is added once.</summary>
    /// <typeparam name="TEvent">Events of other types are not delivered.</typeparam>
    /// <param name="type">The event type.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="options">Options.</param>
    public void AddEventListener<TEvent>(string type, Action<TEvent> handler, EventListenerOptions options)
        where TEvent : Event
    {
        ArgumentNullException.ThrowIfNull(handler);
        Add(type, handler, options, e =>
        {
            if (e is TEvent typed)
            {
                handler(typed);
            }

            return default;
        });
    }

    /// <summary>Adds a listener with default options.</summary>
    /// <typeparam name="TEvent">Events of other types are not delivered.</typeparam>
    /// <param name="type">The event type.</param>
    /// <param name="handler">The handler.</param>
    public void AddEventListener<TEvent>(string type, Func<TEvent, ValueTask> handler)
        where TEvent : Event => AddEventListener(type, handler, default(EventListenerOptions));

    /// <summary>Adds an asynchronous listener. Only code before the first incomplete await can affect dispatch.</summary>
    /// <typeparam name="TEvent">Events of other types are not delivered.</typeparam>
    /// <param name="type">The event type.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="options">Options.</param>
    public void AddEventListener<TEvent>(string type, Func<TEvent, ValueTask> handler, EventListenerOptions options)
        where TEvent : Event
    {
        ArgumentNullException.ThrowIfNull(handler);
        Add(type, handler, options, e => e is TEvent typed ? handler(typed) : default);
    }

    /// <summary>Removes a listener.</summary>
    /// <param name="type">The type.</param>
    /// <param name="handler">The delegate that was added.</param>
    /// <param name="capture">The capture flag used when adding.</param>
    public void RemoveEventListener(string type, Delegate handler, bool capture = false)
    {
        int i = IndexOf(type, handler, capture);
        if (i >= 0)
        {
            _listeners![i].Removed = true;
            _listeners.RemoveAt(i);
        }
    }

    /// <summary>Dispatches synchronously; asynchronous handlers continue on their own.</summary>
    /// <param name="e">The event.</param>
    /// <returns>False if the event was canceled.</returns>
    public bool DispatchEvent(Event e)
    {
        List<Task>? pending = Dispatch(e);
        if (pending is not null)
        {
            _ = Task.WhenAll(pending);
        }

        return !e.DefaultPrevented;
    }

    /// <summary>Dispatches and completes when every asynchronous handler has completed.</summary>
    /// <param name="e">The event.</param>
    /// <returns>False if the event was canceled.</returns>
    public async ValueTask<bool> DispatchEventAsync(Event e)
    {
        List<Task>? pending = Dispatch(e);
        if (pending is not null)
        {
            await Task.WhenAll(pending).ConfigureAwait(true);
        }

        return !e.DefaultPrevented;
    }

    private protected virtual EventTarget? GetEventParent(Event e) => null;

    private static Document? DocumentOf(EventTarget target) => (target as Node)?.NodeDocument;

    private static async Task Observe(ValueTask task, Event e, Document? document)
    {
#pragma warning disable CA1031 // DOM "report the exception": a failing listener must not stop the others.
        try
        {
            await task.ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            document?.ReportListenerError(e, exception);
        }
#pragma warning restore CA1031
    }

    // DOM Standard §2.9 "dispatch", without shadow trees (no retargeting, no touch targets).
    private List<Task>? Dispatch(Event e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.IsDispatching)
        {
            throw new DomException("InvalidStateError", "The event is already being dispatched.");
        }

        Document? document = DocumentOf(this);
        e.Begin(this, document);
        var path = new List<EventTarget> { this };
        for (EventTarget? p = Next(this, e); p is not null; p = Next(p, e))
        {
            path.Add(p);
        }

        e.Path = path;
        EventTarget? activation = e is MouseEvent && e.Type == "click"
            ? (e.Bubbles ? path.Find(t => t.ActivationBehavior is not null) : ActivationBehavior is null ? null : this)
            : null;
        activation?.ActivationBehavior!.PreActivate(activation);

        List<Task>? pending = null;
        for (int i = path.Count - 1; i >= 0; i--)
        {
            path[i].Invoke(e, i == 0 ? EventPhase.AtTarget : EventPhase.Capturing, capture: true, ref pending);
        }

        for (int i = 0; i < path.Count; i++)
        {
            if (i == 0 || e.Bubbles)
            {
                path[i].Invoke(e, i == 0 ? EventPhase.AtTarget : EventPhase.Bubbling, capture: false, ref pending);
            }
        }

        e.End();
        if (activation is not null)
        {
            if (e.DefaultPrevented)
            {
                activation.ActivationBehavior!.Cancel(activation);
            }
            else
            {
                activation.ActivationBehavior!.Activate(activation, e);
            }
        }

        if (!e.DefaultPrevented)
        {
            document?.DefaultActions?.Handle(e);
        }

        return pending;

        static EventTarget? Next(EventTarget target, Event e) =>
            target is Document d ? (e.Type == "load" ? null : d.EventParent) : target.GetEventParent(e);
    }

    private void Invoke(Event e, EventPhase phase, bool capture, ref List<Task>? pending)
    {
        if (e.PropagationStopped || _listeners is null)
        {
            return;
        }

        e.CurrentTarget = this;
        e.EventPhase = phase;

        // Clone: listeners added during this invocation do not run; removed ones are skipped.
        foreach (Listener listener in _listeners.ToArray())
        {
            if (listener.Removed || listener.Capture != capture || !string.Equals(listener.Type, e.Type, StringComparison.Ordinal))
            {
                continue;
            }

            if (listener.Once)
            {
                listener.Removed = true;
                _listeners.Remove(listener);
            }

            e.InPassiveListener = listener.Passive;
            Document? document = DocumentOf(this) ?? DocumentOf(e.Target!);
#pragma warning disable CA1031 // DOM "report the exception": a failing listener must not stop the others.
            try
            {
                ValueTask result = listener.Callback(e);
                if (result.IsCompletedSuccessfully)
                {
                    result.GetAwaiter().GetResult();
                }
                else
                {
                    (pending ??= []).Add(Observe(result, e, document));
                }
            }
            catch (Exception exception)
            {
                document?.ReportListenerError(e, exception);
            }
#pragma warning restore CA1031
            e.InPassiveListener = false;
            if (e.ImmediatePropagationStopped)
            {
                break;
            }
        }
    }

    private void Add(string type, Delegate handler, EventListenerOptions options, Func<Event, ValueTask> callback)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (IndexOf(type, handler, options.Capture) >= 0)
        {
            return;
        }

        bool passive = options.Passive ?? (type is "touchstart" or "touchmove" or "wheel" or "mousewheel"
            && this is Node n && (n is Document || ReferenceEquals(n, n.NodeDocument.DocumentElement) || ReferenceEquals(n, n.NodeDocument.Body)));
        (_listeners ??= []).Add(new Listener(type, handler, callback, options.Capture, options.Once, passive));
    }

    private int IndexOf(string type, Delegate handler, bool capture) =>
        _listeners?.FindIndex(l => l.Capture == capture && l.Type == type && l.Handler.Equals(handler)) ?? -1;

    private sealed class Listener(string type, Delegate handler, Func<Event, ValueTask> callback, bool capture, bool once, bool passive)
    {
        public string Type { get; } = type;

        public Delegate Handler { get; } = handler;

        public Func<Event, ValueTask> Callback { get; } = callback;

        public bool Capture { get; } = capture;

        public bool Once { get; } = once;

        public bool Passive { get; } = passive;

        public bool Removed { get; set; }
    }
}
