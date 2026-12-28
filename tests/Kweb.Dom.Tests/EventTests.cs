namespace Kweb.Dom.Tests;

// Ordering follows the dispatch algorithm of DOM Standard §2.9 and the listener rules of §2.7.
public sealed class EventTests
{
    private readonly List<string> _log = [];

    private (Document Document, Element Outer, Element Inner, EventTarget Window) Tree()
    {
        var window = new EventTarget();
        var d = new Document { EventParent = window };
        Element outer = d.AppendChild(d.CreateElement("div"));
        Element inner = outer.AppendChild(d.CreateElement("b"));
        foreach ((EventTarget target, string name) in new (EventTarget, string)[] { (window, "w"), (d, "d"), (outer, "o"), (inner, "i") })
        {
            target.AddEventListener<Event>("x", e => _log.Add($"{name}-bubble-{e.EventPhase}"));
            target.AddEventListener<Event>("x", e => _log.Add($"{name}-capture-{e.EventPhase}"), new EventListenerOptions(Capture: true));
        }

        return (d, outer, inner, window);
    }

    [Fact]
    public void Capture_then_target_then_bubble()
    {
        var (_, _, inner, _) = Tree();
        inner.DispatchEvent(new Event("x") { Bubbles = true });
        Assert.Equal(
            ["w-capture-Capturing", "d-capture-Capturing", "o-capture-Capturing", "i-capture-AtTarget", "i-bubble-AtTarget", "o-bubble-Bubbling", "d-bubble-Bubbling", "w-bubble-Bubbling"],
            _log);
    }

    [Fact]
    public void Non_bubbling_events_still_capture()
    {
        var (_, _, inner, _) = Tree();
        inner.DispatchEvent(new Event("x"));
        Assert.Equal(["w-capture-Capturing", "d-capture-Capturing", "o-capture-Capturing", "i-capture-AtTarget", "i-bubble-AtTarget"], _log);
    }

    [Fact]
    public void Load_does_not_reach_the_window()
    {
        var (d, _, inner, window) = Tree();
        window.AddEventListener<Event>("load", _ => _log.Add("window"), new EventListenerOptions(Capture: true));
        d.AddEventListener<Event>("load", _ => _log.Add("document"), new EventListenerOptions(Capture: true));
        inner.DispatchEvent(new Event("load"));
        Assert.Equal(["document"], _log);
    }

    [Fact]
    public void Stop_propagation_lets_the_current_target_finish()
    {
        var (_, outer, inner, _) = Tree();
        outer.AddEventListener<Event>("x", e => e.StopPropagation(), new EventListenerOptions(Capture: true));
        outer.AddEventListener<Event>("x", _ => _log.Add("still"), new EventListenerOptions(Capture: true));
        inner.DispatchEvent(new Event("x") { Bubbles = true });
        Assert.Equal(["w-capture-Capturing", "d-capture-Capturing", "o-capture-Capturing", "still"], _log);
    }

    [Fact]
    public void Stop_immediate_propagation_stops_the_remaining_listeners()
    {
        var target = new EventTarget();
        target.AddEventListener<Event>("x", e => e.StopImmediatePropagation());
        target.AddEventListener<Event>("x", _ => _log.Add("never"));
        var e = new Event("x");
        target.DispatchEvent(e);
        Assert.Empty(_log);

        // The stop flags are cleared after dispatch, so the event can be dispatched again.
        var other = new EventTarget();
        other.AddEventListener<Event>("x", _ => _log.Add("again"));
        other.DispatchEvent(e);
        Assert.Equal(["again"], _log);
    }

    [Fact]
    public void Listeners_added_during_dispatch_wait_and_removed_ones_are_skipped()
    {
        var target = new EventTarget();
        Action<Event> second = _ => _log.Add("second");
        Action<Event> late = _ => _log.Add("late");
        target.AddEventListener<Event>("x", _ =>
        {
            _log.Add("first");
            target.RemoveEventListener("x", second);
            target.AddEventListener("x", late);
        });
        target.AddEventListener("x", second);
        target.DispatchEvent(new Event("x"));
        Assert.Equal(["first"], _log);
        target.DispatchEvent(new Event("x"));
        Assert.Equal(["first", "first", "late"], _log);
    }

    [Fact]
    public void Once_duplicates_and_capture_identity()
    {
        var target = new EventTarget();
        Action<Event> once = _ => _log.Add("once");
        Action<Event> twice = _ => _log.Add("twice");
        target.AddEventListener("x", once, new EventListenerOptions(Once: true));
        target.AddEventListener("x", twice);
        target.AddEventListener("x", twice);
        target.DispatchEvent(new Event("x"));
        target.DispatchEvent(new Event("x"));
        Assert.Equal(["once", "twice", "twice"], _log);
        target.RemoveEventListener("x", twice, capture: true);
        target.AddEventListener("x", twice, new EventListenerOptions(Capture: true));
        _log.Clear();
        target.DispatchEvent(new Event("x"));
        Assert.Equal(["twice", "twice"], _log);
    }

    [Fact]
    public void Prevent_default_respects_cancelable_and_passive()
    {
        var target = new EventTarget();
        target.AddEventListener<Event>("x", e => e.PreventDefault());
        Assert.False(target.DispatchEvent(new Event("x") { Cancelable = true }));
        Assert.True(target.DispatchEvent(new Event("x")));
        target.AddEventListener<Event>("y", e => e.PreventDefault(), new EventListenerOptions(Passive: true));
        Assert.True(target.DispatchEvent(new Event("y") { Cancelable = true }));
        var d = new Document();
        d.AddEventListener<WheelEvent>("wheel", e => e.PreventDefault());
        Assert.True(d.DispatchEvent(new WheelEvent("wheel") { Cancelable = true }));
    }

    [Fact]
    public void Composed_path_target_and_redispatch_rules()
    {
        var (d, outer, inner, window) = Tree();
        var e = new Event("x") { Bubbles = true };
        outer.AddEventListener<Event>("x", ev =>
        {
            Assert.Equal(new EventTarget[] { inner, outer, d, window }, ev.ComposedPath());
            Assert.Same(inner, ev.Target);
            Assert.Same(outer, ev.CurrentTarget);
            Assert.Equal("InvalidStateError", Assert.Throws<DomException>(() => inner.DispatchEvent(ev)).Name);
            _log.Add("checked");
        });
        inner.DispatchEvent(e);
        Assert.Contains("checked", _log);
        Assert.Empty(e.ComposedPath());
        Assert.Null(e.CurrentTarget);
        Assert.Equal(EventPhase.None, e.EventPhase);
    }

    [Fact]
    public void A_throwing_listener_is_reported_and_the_rest_run()
    {
        var (d, _, inner, _) = Tree();
        var errors = new List<string>();
        d.ListenerError += (_, args) => errors.Add(args.Exception.Message);
        inner.AddEventListener<Event>("y", _ => throw new InvalidOperationException("boom"));
        inner.AddEventListener<Event>("y", _ => _log.Add("after"));
        inner.DispatchEvent(new Event("y"));
        Assert.Equal(["boom"], errors);
        Assert.Equal(["after"], _log);
    }

    [Fact]
    public async Task Async_handlers_are_awaited_and_their_errors_reported()
    {
        var d = new Document();
        var gate = new TaskCompletionSource();
        var errors = new List<string>();
        d.ListenerError += (_, args) => errors.Add(args.Exception.Message);
        d.AddEventListener<Event>("x", async _ =>
        {
            await gate.Task;
            throw new InvalidOperationException("late");
        });
        d.AddEventListener<Event>("x", _ => _log.Add("sync"));
        ValueTask<bool> pending = d.DispatchEventAsync(new Event("x"));
        Assert.Equal(["sync"], _log);
        Assert.False(pending.IsCompleted);
        gate.SetResult();
        Assert.True(await pending);
        Assert.Equal(["late"], errors);
    }

    [Fact]
    public void Default_actions_and_activation_behaviour()
    {
        var (d, outer, inner, _) = Tree();
        d.DefaultActions = new Actions(_log);
        outer.ActivationBehavior = new Actions(_log);
        inner.DispatchEvent(new MouseEvent("click") { Bubbles = true, Cancelable = true });
        Assert.Equal(["pre", "activate", "default"], _log);
        _log.Clear();
        inner.AddEventListener<MouseEvent>("click", e => e.PreventDefault());
        inner.DispatchEvent(new MouseEvent("click") { Bubbles = true, Cancelable = true });
        Assert.Equal(["pre", "cancel"], _log);
    }

    [Fact]
    public void Time_stamps_come_from_the_injected_clock()
    {
        var clock = new Clock();
        var d = new Document(clock);
        clock.Ticks = 25;
        var e = new Event("x");
        d.DispatchEvent(e);
        Assert.Equal(25, e.TimeStamp);
    }

    [Fact]
    public void Typed_listeners_ignore_other_event_types()
    {
        var target = new EventTarget();
        target.AddEventListener<KeyboardEvent>("k", e => _log.Add(e.Key));
        target.DispatchEvent(new Event("k"));
        target.DispatchEvent(new KeyboardEvent("k") { Key = "Enter" });
        Assert.Equal(["Enter"], _log);
    }

    private sealed class Clock : TimeProvider
    {
        public long Ticks { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Ticks;
    }

    private sealed class Actions(List<string> log) : IActivationBehavior, IDefaultActionHandler
    {
        public void PreActivate(EventTarget target) => log.Add("pre");

        public void Cancel(EventTarget target) => log.Add("cancel");

        public void Activate(EventTarget target, Event e) => log.Add("activate");

        public void Handle(Event e) => log.Add("default");
    }
}
