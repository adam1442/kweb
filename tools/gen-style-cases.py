#!/usr/bin/env python3
"""Writes the style-only conformance cases. Probes live in a display:none container so that getComputedStyle
returns computed (not layout-dependent) values."""
import json, pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "tests/conformance/cases/style"


def case(cid, title, props, rows, css="", body=None):
    features = sorted({"css:" + p for p in props if not p.startswith("--")})
    meta = {"id": cid, "title": title, "kind": "style", "features": features, "probes": ["[data-p]"],
            "styles": props, "wpt": None, "animations": True, "viewport": {"w": 400, "h": 300, "dpr": 1}}
    if body is None:
        body = "\n".join('<div data-p style="%s"></div>' % r.replace("&", "&amp;").replace('"', "&quot;") for r in rows)
    html = f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{cid}</title>
<script type="application/json" id="kweb-case">
{json.dumps(meta, indent=2)}
</script>
<style>
    div, p {{ display: block; unicode-bidi: normal; }}
{css}</style>
</head>
<body>
<div id="root" style="display: none">
{body}
</div>
</body>
</html>
"""
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / (cid.split(".", 1)[1] + ".html")).write_text(html, encoding="utf-8", newline="\n")


colors = ["red", "RebeccaPurple", "transparent", "#f00", "#0f08", "#00ff0080", "#12345678", "rgb(100%, 0%, 50%)", "rgba(1, 2, 3, 0.4)",
          "rgba(1, 2, 3, 0.333)", "rgb(1 2 3 / 50%)", "rgb(none 2 3)", "rgb(300 -5 0)", "rgb(1.6 2.4 3.5)", "hsl(120 100% 25%)",
          "hsl(120 50 50)", "hsla(240deg, 100%, 50%, .25)", "hwb(90 60% 60%)", "hwb(200 10% 20%)", "lab(50% 40 -20)", "lab(29.2345 39.3825 20.0664)",
          "lch(52.2345% 72.2 56.2 / .5)", "oklab(40.101% 0.1147 0.0453)", "oklch(70% 0.15 200)", "oklch(0.5 none 0)", "color(display-p3 1 0.5 0)",
          "color(srgb 50% 0 0 / 0.25)", "color(xyz 0.1 0.2 0.3)", "color-mix(in srgb, red, blue)", "color-mix(in srgb, red 25%, blue)",
          "color-mix(in srgb, red 20%, blue 20%)", "color-mix(in oklab, red, blue)", "color-mix(in hsl, red, lime)",
          "color-mix(in oklch longer hue, oklch(0.5 0.1 350), oklch(0.5 0.1 30))", "color-mix(in lab, white, black)",
          "rgb(from red 0 g r)", "oklch(from oklch(0.5 0.1 100) calc(l + 0.1) c h)", "canvastext", "linktext", "buttonface", "graytext", "currentcolor"]
case("style.color", "colour parsing and computed serialization", ["color", "background-color", "border-top-color", "outline-color"],
     [f"color: {c}; background-color: {c}" for c in colors])

math = ["calc(1px + 2px)", "calc(2 * (3px + 4px))", "calc(1in)", "calc(50% - 10px)", "calc(10px + 50%)", "calc(2 * (50% + 1px))", "calc(1px - 5px)",
        "calc(1em + 10%)", "min(10px, 5px)", "max(10px, 5px)", "min(10%, 20px)", "max(1em, 50%)", "clamp(10px, 50px, 20px)", "clamp(1px, 50%, 20px)",
        "round(17px, 5px)", "round(up, 17px, 5px)", "mod(18px, 5px)", "calc(10px + rem(-18px, 5px))", "abs(-3px)", "calc(sign(-3px) * -5px)",
        "calc(sin(90deg) * 10px)", "calc(pow(2, 3) * 1px)", "calc(sqrt(16) * 1px)", "hypot(3px, 4px)", "calc(log(8, 2) * 1px)", "calc(exp(0) * 1px)",
        "calc(pi * 100px)", "calc(10px / 3)", "2em", "2rem", "2ex", "10vw", "10vh", "10vmin", "10vmax", "10vi", "10vb", "10svw", "10lvh", "10dvmax",
        "1cm", "4q", "12pt", "1pc", "3mm", "0", "33.3333333px", "calc(100% / 3)"]
case("style.math-units", "math functions and units as computed values", ["width", "margin-left", "text-indent", "font-size"],
     [f"font-size: 20px; width: {m}; margin-left: {m}; text-indent: {m}" for m in math])

shorthands = ["margin: 1px 2px 3px", "padding: 1px 2px", "border: 1px solid red", "border: solid", "border-top: red dotted 4px",
              "border-width: 1px 2px; border-style: solid", "border-radius: 1px 2px / 3px", "outline: 2px dashed blue", "flex: 1", "flex: 2 3",
              "flex: auto", "flex: none", "flex: 10px", "flex-flow: column wrap", "gap: 1px 2px", "place-items: center start", "place-content: center",
              "overflow: hidden scroll", "text-decoration: underline overline wavy red", "list-style: none", "list-style: square inside",
              "columns: 3 100px", "white-space: pre-wrap", "white-space: nowrap", "transition: opacity 1s ease-in 2s, color 200ms",
              "animation: 3s infinite alternate slide", "grid-area: main", "grid-row: 1 / 3", "grid-template: 10px 20px / 1fr 2fr",
              "grid: auto-flow dense 10px / 1fr", "margin-inline: 1px 2px", "direction: rtl; margin-inline: 1px 2px", "inset: 1px 2px; position: absolute",
              "font: italic bold 20px/1.5 serif", "font: 12px monospace", "background: radial-gradient(red, blue) no-repeat left top / cover, linear-gradient(red, blue) #fff"]
case("style.shorthands", "shorthand expansion and serialization",
     ["margin", "margin-left", "margin-right", "padding", "border", "border-top-width", "border-top-style", "border-top-color", "border-width",
      "border-radius", "outline", "flex", "flex-flow", "gap", "place-items", "place-content", "overflow", "text-decoration", "list-style",
      "columns", "white-space", "transition", "animation", "grid-area", "grid-row", "grid-template-columns", "grid-auto-flow", "inset",
      "font", "line-height", "font-family", "background-image", "background-position", "background-repeat", "background-size", "background-color"],
     shorthands)

computed = ["position: absolute; display: inline; float: left", "float: left; display: inline-flex", "overflow-x: hidden", "overflow-x: clip",
            "font-weight: bold", "font-weight: bolder", "font-weight: lighter", "font-size: x-large", "font-size: smaller", "font-size: 150%",
            "line-height: 1.5", "line-height: 150%", "line-height: 2em", "opacity: 50%", "opacity: 7", "z-index: calc(1.6); position: relative",
            "transition-duration: 500ms", "rotate: 0.5turn", "background-position: right top", "background-position: center", "border-top-width: thick",
            "border: 0.5px solid", "border: 2.7px solid", "outline-width: 5px", "outline: 2.7px solid", "font-stretch: condensed", "word-spacing: normal",
            "letter-spacing: 0.1em", "vertical-align: 10%", "box-shadow: 1px 2px 3px red inset", "box-shadow: 1em 0 black, 0 0 2px",
            "text-shadow: 1px 1px red", "transform: translate(1em, 50%) rotate(90deg)", "background-image: linear-gradient(to right, red 0%, blue 100%)",
            "background-image: linear-gradient(45deg, red, 30%, blue)", "grid-template-columns: [a] 1fr repeat(2, minmax(10px, 1em)) [b]",
            "font-family: Arial, 'Noto Sans', sans-serif", "content: 'a'", "aspect-ratio: 16/9", "width: fit-content(10em)", "order: 3",
            "text-align: center", "cursor: pointer", "border-spacing: 2px", "tab-size: 4", "transform-origin: left top", "counter-reset: a 1"]
computed_props = ["display", "float", "overflow-x", "overflow-y", "font-weight", "font-size", "line-height", "opacity", "z-index", "transition-duration",
                  "rotate", "background-position", "border-top-width", "outline-width", "font-stretch", "word-spacing", "letter-spacing", "vertical-align",
                  "box-shadow", "text-shadow", "transform", "background-image", "grid-template-columns", "font-family", "content", "aspect-ratio", "width",
                  "order", "text-align", "cursor", "border-spacing", "tab-size", "transform-origin", "counter-reset"]
case("style.computed", "computed value adjustments", computed_props, computed)

case("style.variables", "custom properties and @property", ["--a", "--b", "--len", "width", "height", "color"],
     ["--a: 10px; width: var(--a)", "width: var(--none, 7px)", "--a: 2; width: calc(var(--a) * 5px)", "--a: var(--b); --b: var(--a); width: var(--a, 4px)",
      "--a: 20; width: var(--a)px", "--a: red; width: 5px; width: var(--a)", "--a:   foo  bar ", "--a: initial; width: var(--a, 3px)",
      "--len: 2em; font-size: 10px; height: var(--len)", "--len: red", "--a: green; color: var(--a)", "width: env(unknown-thing, 5px)"],
     css="    @property --len { syntax: '<length>'; inherits: false; initial-value: 5px }\n")

cascade_css = """    @layer one, two;
    @layer two { #c2 { color: red } .c1 { color: green } }
    @layer one { #c1 { color: red } }
    .c2 { color: green }
    @layer one { .c3 { color: green !important } }
    @layer two { #c3 { color: red !important } }
    #c3 { color: blue !important }
    @layer one { .c4 { color: green } }
    @layer two { #c4 { color: blue; color: revert-layer } }
    .c5 { color: green }
    #c5 { color: red; color: revert-layer }
    #c6 { color: red; color: revert }
    #parent { color: green }
    #c7 { color: red; color: unset }
    #c8 { & + #c9 { color: green } }
    @supports (display: grid) { #c10 { color: green } }
    @supports not (display: grid) { #c10 { color: red } }
    div#c11.x { color: green } #c11 { color: red }
    @layer three { @layer inner { #c12 { color: red } } .c12 { color: green } }
"""
ids = ["c%d" % i for i in range(1, 13)]
case("style.cascade", "layers, importance, revert, specificity", ["color"], None, css=cascade_css,
     body='<div id="parent">\n' + "\n".join(f'<div data-p id="{i}" class="{i}{" x" if i == "c11" else ""}"></div>' for i in ids) + "\n</div>")

sup = []
for line in (ROOT / "tools/gen-properties/supported.txt").read_text().splitlines():
    if not line.startswith("#"):
        sup += line.split()
gen = (ROOT / "src/Kweb.Style/Generated/PropertyRegistry.g.cs").read_text()
longhands = sorted(p for p in sup if any(l.strip().startswith(f'new("{p}",') and ", true, null, " in l for l in gen.splitlines()))
case("style.initial-values", "initial values of every supported longhand", longhands, [""])
print("cases written")
