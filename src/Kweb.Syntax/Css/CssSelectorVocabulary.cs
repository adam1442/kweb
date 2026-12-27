using System.Collections.Frozen;

namespace Kweb.Syntax.Css;

/// <summary>Names of pseudo-classes and pseudo-elements the selector parser accepts. Unknown names make a selector invalid (Selectors 4 §3.5).</summary>
internal static class CssSelectorVocabulary
{
    public static readonly FrozenSet<string> PseudoClasses = Set(
        "active", "any-link", "autofill", "blank", "buffering", "checked", "current", "default", "defined", "disabled", "empty", "enabled",
        "first", "first-child", "first-of-type", "focus", "focus-visible", "focus-within", "fullscreen", "future", "host", "hover",
        "in-range", "indeterminate", "invalid", "last-child", "last-of-type", "left", "link", "local-link", "modal", "muted", "only-child",
        "only-of-type", "open", "optional", "out-of-range", "past", "paused", "picture-in-picture", "placeholder-shown", "playing",
        "popover-open", "read-only", "read-write", "required", "right", "root", "scope", "seeking", "stalled", "target", "target-within",
        "user-invalid", "user-valid", "valid", "visited", "volume-locked", "xr-overlay", "defined", "-webkit-autofill", "-webkit-any-link",
        "-webkit-full-screen", "corner-present", "decrement", "double-button", "end", "horizontal", "increment", "no-button", "single-button",
        "start", "vertical", "window-inactive");

    public static readonly FrozenSet<string> LegacyPseudoElements = Set("before", "after", "first-line", "first-letter");

    public static readonly FrozenSet<string> PseudoElements = Set(
        "before", "after", "first-line", "first-letter", "selection", "marker", "placeholder", "backdrop", "file-selector-button",
        "spelling-error", "grammar-error", "target-text", "details-content", "view-transition", "checkmark", "picker-icon", "cue",
        "-webkit-scrollbar", "-webkit-scrollbar-button", "-webkit-scrollbar-thumb", "-webkit-scrollbar-track", "-webkit-scrollbar-track-piece",
        "-webkit-scrollbar-corner", "-webkit-resizer", "-webkit-input-placeholder", "-webkit-slider-thumb", "-webkit-slider-runnable-track",
        "-webkit-search-cancel-button", "-webkit-search-decoration", "-webkit-search-results-button", "-webkit-search-results-decoration",
        "-webkit-inner-spin-button", "-webkit-outer-spin-button", "-webkit-calendar-picker-indicator", "-webkit-details-marker",
        "-webkit-file-upload-button", "-webkit-progress-bar", "-webkit-progress-value", "-webkit-meter-bar",
        "-webkit-meter-optimum-value", "-webkit-meter-suboptimum-value", "-webkit-meter-even-less-good-value");

    public static readonly FrozenSet<string> FunctionalPseudoElements = Set(
        "part", "slotted", "highlight", "cue", "cue-region", "view-transition-group", "view-transition-image-pair", "view-transition-old",
        "view-transition-new", "picker");

    /// <summary>Pseudo-classes that may follow a pseudo-element (user action pseudo-classes, Selectors 4 §3.6.1 and Chromium).</summary>
    public static readonly FrozenSet<string> AllowedAfterPseudoElement = Set(
        "hover", "active", "focus", "focus-visible", "focus-within", "window-inactive", "corner-present", "decrement", "double-button", "end",
        "horizontal", "increment", "no-button", "single-button", "start", "vertical");

    private static FrozenSet<string> Set(params string[] names) => names.ToFrozenSet(StringComparer.Ordinal);
}
