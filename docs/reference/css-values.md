# CSS values, cascade and computed style (`Kweb.Style`)

```csharp
var engine = new StyleEngine(document);          // collects <style> elements
engine.Add("p { margin: 1em; }");                 // host sheets; CssOrigin.UserAgent/User/Author
engine.Recalc();                                  // incremental after DOM mutations and state changes
ComputedStyle? s = engine.GetComputedStyle(element);
string v = engine.GetResolvedValue(element, "margin");   // getComputedStyle().getPropertyValue
element.Style.SetProperty("color", "red", "important");  // extension methods in Kweb.Style
CssStyleSheet sheet = engine.Add("");
sheet.InsertRule("a { color: blue }");  sheet.DeleteRule(0);
engine.Register(new CustomPropertyRegistration("--x", "<length>", Inherits: false, "0px"));
```

`StyleEngineOptions` supplies viewport/container sizes and font metrics (`LengthContext`), `env()` values and the `@media`
evaluator. `IUsedValueProvider` lets layout answer resolved values such as used `width`.

## Properties

All webref properties are registered (`PropertyRegistry.All`). Those in `tools/gen-properties/supported.txt` are validated,
cascaded and computed; the others are ignored with `KWEB2101`, unknown names with `KWEB2100`.

## Values

`CssKeyword`, `CssIdent`, `CssString`, `CssNumber`, `CssInteger`, `CssPercentage`, `CssLength`, `CssAngle`, `CssTime`,
`CssResolution`, `CssFlex`, `CssColorValue`/`CssColorKeyword`/`CssColorFunction`, `CssUrl`, `CssGradient`, `CssCalc`,
`CssFunctionValue` (transforms, grid and other functions), `CssList`, `CssLineNames`, `CssTrackList`, `CssFontFamily`,
`CssShadow`, `CssUnparsed` (custom properties).

## Colour

Named, system, `transparent`, `currentcolor`, hex 3/4/6/8, `rgb() hsl() hwb() lab() lch() oklab() oklch() color()`,
`color-mix()`, relative colour syntax, `light-dark()` (light branch only).

## Math

`calc min max clamp round mod rem abs sign sin cos tan asin acos atan atan2 pow sqrt hypot log exp`, constants `e pi infinity NaN`.
Multiplying or dividing two dimensions (typed arithmetic) is rejected.

## Units

Absolute; `em rem ex rex ch rch cap rcap ic ric lh rlh`; `vw vh vi vb vmin vmax` and `sv* lv* dv*`; `cqw cqh cqi cqb cqmin cqmax`
(container size from the options; the viewport without one).

## Cascade

Origins, `!important`, the `style` attribute, `@layer` (nested, anonymous, reversed for important), specificity, order,
nesting, `@supports`, `all`, `initial inherit unset revert revert-layer`, `var()`, `env()`, `@property`.

## Not implemented

`@media` (prompt 07), `@import`, `@scope`, `@container`, `@starting-style`, UA style sheet and pseudo-element styles (07),
animations and transitions (15), `attr()`, `if()`, custom functions, `calc-size()` evaluation, system fonts in `font`,
`@namespace`-qualified matching beyond what Kweb.Dom does, typed arithmetic.
