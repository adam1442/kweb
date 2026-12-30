#!/usr/bin/env python3
"""Generates tests/conformance/cases/grid/*.case.html (prompt 12) and the grid entries of docs/support-matrix/behaviours.json.

The cases are authored here and compared with Chromium by the conformance workflow; nothing in this file contains an
expected value. Run: python3 tools/gen-grid-cases.py
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "tests/conformance/cases/grid"
FONTS = """    @font-face { font-family: "Noto Sans"; src: url("../../fonts/NotoSans-Regular.ttf") format("truetype"); font-weight: 400; font-style: normal; font-display: block; }
    @font-face { font-family: "Noto Sans"; src: url("../../fonts/NotoSans-Bold.ttf") format("truetype"); font-weight: 700; font-style: normal; font-display: block; }
"""
PALETTE = ["#e57373", "#64b5f6", "#81c784", "#ffd54f", "#ba68c8", "#4db6ac", "#ff8a65", "#a1887f", "#90a4ae", "#f06292", "#aed581", "#7986cb"]
CASES = []


def case(name, feats, container, items, css="", probes=None, styles=(), text=False, outer="", viewport=(600, 400)):
    CASES.append(dict(name=name, feats=feats, container=container, items=items, css=css, probes=probes or (["#c", "#c > *"] if items or outer else ["#c"]),
                      styles=list(styles), text=text, outer=outer, viewport=viewport))


def boxes(n, h=30, w=None):
    return [f"height:{h}px" + (f";width:{w}px" if w else "") for _ in range(n)]


# ---- track sizing functions ----------------------------------------------------------------------------------------------
TRACKS = {
    "fixed": "100px 150px 50px", "percent": "20% 30% 50%", "fr": "1fr 2fr 1fr", "fr-fixed": "80px 1fr 2fr", "fr-fraction": "0.5fr 0.25fr",
    "minmax-fixed-fr": "minmax(100px, 1fr) minmax(50px, 2fr) 60px", "minmax-auto-fr": "minmax(auto, 1fr) 1fr",
    "minmax-min-max": "minmax(min-content, 200px) minmax(80px, max-content)", "fit-content": "fit-content(60px) fit-content(200px) 1fr",
    "auto": "auto auto auto", "min-content": "min-content max-content 1fr", "calc": "calc(50% - 20px) calc(100px + 10%) 1fr",
}
for k, v in TRACKS.items():
    case(f"tracks-{k}", ["css:grid-template-columns#" + ("fr" if "fr" in k else "length")], f"display:grid;width:400px;grid-template-columns:{v}",
         [f"height:30px;width:{w}" for w in ["auto", "90px", "auto", "70px", "auto", "auto"]][:6] if k in ("auto", "min-content", "fit-content", "minmax-min-max") else boxes(6, 20))
case("tracks-rows-fixed-fr", ["css:grid-template-rows#fr"], "display:grid;width:300px;height:300px;grid-template-rows:50px 1fr 2fr;grid-template-columns:100px", boxes(3, 0)[:0] + ["", "", ""])
case("tracks-rows-auto-content", ["css:grid-template-rows#auto"], "display:grid;width:200px;grid-template-rows:auto auto", ["height:40px", "height:25px"])
case("tracks-rows-percent-definite", ["css:grid-template-rows#length"], "display:grid;width:200px;height:200px;grid-template-rows:25% 75%", ["", ""])
case("tracks-rows-percent-indefinite", ["css:grid-template-rows#length"], "display:grid;width:200px;grid-template-rows:25% 75%", ["height:40px", "height:20px"])
case("tracks-line-names", ["css:grid-template-columns#named-lines"], "display:grid;width:400px;grid-template-columns:[a] 100px [b c] 1fr [d]", ["grid-column:b / d;height:20px", "grid-column:a / c;height:20px", "grid-column:c;height:20px"])

# ---- fr distribution with min-content constraints ---------------------------------------------------------------------------
case("fr-min-content-floor", ["css:grid-template-columns#fr"], "display:grid;width:100px;grid-template-columns:1fr 1fr", ["height:20px;width:150px", "height:20px"])
case("fr-min-content-floor-three", ["css:grid-template-columns#fr"], "display:grid;width:300px;grid-template-columns:1fr 1fr 2fr", ["height:20px;width:200px", "height:20px", "height:20px"])
case("fr-less-than-one", ["css:grid-template-columns#fr"], "display:grid;width:400px;grid-template-columns:0.2fr 0.3fr", ["height:20px", "height:20px"])
case("fr-indefinite-width", ["css:grid-template-columns#fr"], "display:inline-grid;grid-template-columns:1fr 2fr", ["height:20px;width:60px", "height:20px;width:50px"], outer='<div id="c" style="display:inline-grid;grid-template-columns:1fr 2fr"><div style="height:20px;width:60px"></div><div style="height:20px;width:50px"></div></div>')
case("fr-minmax-zero", ["css:grid-template-columns#fr"], "display:grid;width:300px;grid-template-columns:minmax(0,1fr) minmax(0,1fr)", ["height:20px;width:500px", "height:20px"])
case("fr-rows-auto-height", ["css:grid-template-rows#fr"], "display:grid;width:200px;grid-template-rows:1fr 2fr", ["height:30px", "height:30px"])
case("fr-rows-definite-height", ["css:grid-template-rows#fr"], "display:grid;width:200px;height:300px;grid-template-rows:1fr 2fr", ["", ""])
case("fr-rows-min-height", ["css:grid-template-rows#fr"], "display:grid;width:200px;min-height:300px;grid-template-rows:1fr 2fr", ["height:30px", "height:30px"])
case("fr-rows-max-height", ["css:grid-template-rows#fr"], "display:grid;width:200px;max-height:50px;grid-template-rows:1fr 1fr", ["height:40px", "height:40px"])
case("fr-spanning-item", ["css:grid-template-columns#fr"], "display:grid;width:300px;grid-template-columns:1fr 1fr", ["height:20px;width:260px;grid-column:1 / 3", "height:20px"])
case("fr-spanning-item-intrinsic", ["css:grid-template-columns#fr"], "display:inline-grid;grid-template-columns:1fr 3fr", [], outer='<div id="c" style="display:inline-grid;grid-template-columns:1fr 3fr"><div style="height:20px;width:200px;grid-column:1 / 3"></div><div style="height:20px"></div></div>')

# ---- repeat() ---------------------------------------------------------------------------------------------------------------------
for w in (250, 400, 430):
    case(f"repeat-auto-fill-{w}", ["css:grid-template-columns#repeat"], f"display:grid;width:{w}px;grid-template-columns:repeat(auto-fill, 100px)", boxes(5, 20))
    case(f"repeat-auto-fit-{w}", ["css:grid-template-columns#repeat"], f"display:grid;width:{w}px;grid-template-columns:repeat(auto-fit, minmax(100px, 1fr))", boxes(3, 20))
    case(f"repeat-auto-fill-minmax-{w}", ["css:grid-template-columns#repeat"], f"display:grid;width:{w}px;column-gap:10px;grid-template-columns:repeat(auto-fill, minmax(80px, 1fr))", boxes(4, 20))
case("repeat-count", ["css:grid-template-columns#repeat"], "display:grid;width:400px;grid-template-columns:repeat(3, 1fr 20px)", boxes(6, 20))
case("repeat-auto-fill-with-fixed", ["css:grid-template-columns#repeat"], "display:grid;width:400px;grid-template-columns:50px repeat(auto-fill, 100px) 30px", boxes(5, 20))
case("repeat-auto-fit-none", ["css:grid-template-columns#repeat"], "display:grid;width:400px;grid-template-columns:repeat(auto-fit, 100px)", [])
case("repeat-auto-fit-gap", ["css:grid-template-columns#repeat"], "display:grid;width:400px;column-gap:20px;grid-template-columns:repeat(auto-fit, 60px)", boxes(2, 20))
case("repeat-auto-fill-max-width", ["css:grid-template-columns#repeat"], "display:inline-grid;max-width:350px;grid-template-columns:repeat(auto-fill, 100px)", [], outer='<div id="c" style="display:inline-grid;max-width:350px;grid-template-columns:repeat(auto-fill, 100px)"><div style="height:20px"></div><div style="height:20px"></div><div style="height:20px"></div><div style="height:20px"></div></div>')
case("repeat-auto-fill-rows", ["css:grid-template-rows#repeat"], "display:grid;width:100px;height:250px;grid-template-rows:repeat(auto-fill, 60px)", boxes(5, 0))
case("repeat-named-lines", ["css:grid-template-columns#named-lines", "css:grid-template-columns#repeat"], "display:grid;width:400px;grid-template-columns:repeat(2, [a] 50px [b]) [end]", ["grid-column:b 2 / end;height:20px", "grid-column:a 2;height:20px", "grid-column:a / span 2;height:20px"])
case("repeat-named-lines-fill", ["css:grid-template-columns#named-lines", "css:grid-template-columns#repeat"], "display:grid;width:350px;grid-template-columns:repeat(auto-fill, [col] 100px)", ["grid-column:col 2;height:20px", "grid-column:col 3 / span 1;height:20px"])

# ---- item placement matrix ----------------------------------------------------------------------------------------------------
GRID4 = "display:grid;width:400px;grid-template-columns:repeat(4, 100px);grid-template-rows:repeat(3, 40px)"
for name, st in [("line", "grid-column:2;grid-row:2"), ("line-range", "grid-column:2 / 4;grid-row:1 / 3"), ("span", "grid-column:2 / span 2;grid-row:span 2"),
                 ("end-only", "grid-column-end:3;grid-row-end:2"), ("negative", "grid-column:-3 / -1;grid-row:-2"), ("span-from-end", "grid-column:span 2 / 4;grid-row:span 2 / 3"),
                 ("reversed", "grid-column:4 / 2;grid-row:3 / 1"), ("same-line", "grid-column:2 / 2;grid-row:1 / 1"), ("beyond-explicit", "grid-column:5;grid-row:4"),
                 ("negative-beyond", "grid-column:-6 / 2;grid-row:-5"), ("span-beyond", "grid-column:4 / span 3;grid-row:3 / span 2")]:
    case(f"place-{name}", ["css:grid-column#line", "css:grid-row#line"], GRID4, [st, "grid-row:1;grid-column:1"])
for name, st in [("start-only", "grid-column-start:3"), ("end-span", "grid-column-end:span 2"), ("area-shorthand", "grid-area:2 / 2 / 3 / 4"),
                 ("area-short", "grid-area:2 / 3"), ("area-span", "grid-area:1 / 1 / span 2 / span 2")]:
    case(f"place-{name}", ["css:grid-area#lines", "css:grid-column#line"], GRID4, [st, ""])
# longhands and the legacy gap aliases (each has its own feature row in the support matrix)
NAMED4 = "display:grid;width:400px;grid-template-columns:[a] 100px [b] 100px [c] 100px [d] 100px [e];grid-template-rows:[r1] 40px [r2] 40px [r3] 40px [r4]"
for name, st, feats in [("start-line", "grid-column-start:2;grid-row-start:2", ["css:grid-column-start#line", "css:grid-row-start#line"]),
                        ("start-span", "grid-column-start:span 2;grid-row-start:span 2", ["css:grid-column-start#span", "css:grid-row-start#span"]),
                        ("start-named", "grid-column-start:c;grid-row-start:r3", ["css:grid-column-start#named", "css:grid-row-start#named"]),
                        ("end-line", "grid-column-end:4;grid-row-end:3", ["css:grid-column-end#line", "css:grid-row-end#line"]),
                        ("end-span", "grid-column-end:span 3;grid-row-end:span 2", ["css:grid-column-end#span", "css:grid-row-end#span"]),
                        ("end-named", "grid-column-end:d;grid-row-end:r2", ["css:grid-column-end#named", "css:grid-row-end#named"]),
                        ("start-end-pair", "grid-column-start:b;grid-column-end:e;grid-row-start:2;grid-row-end:span 2", ["css:grid-column-start#line", "css:grid-column-end#line", "css:grid-row-start#line", "css:grid-row-end#span"])]:
    case(f"longhand-{name}", feats, NAMED4, [st, "grid-row:1;grid-column:1"])
case("legacy-gap-grid-gap", ["css:grid-gap#both"], "display:grid;width:300px;grid-gap:10px 20px;grid-template-columns:repeat(2, 1fr)", boxes(4, 20))
case("legacy-gap-grid-row-gap", ["css:grid-row-gap#length"], "display:grid;width:300px;grid-row-gap:15px;grid-template-columns:repeat(2, 1fr)", boxes(4, 20))
case("legacy-gap-grid-column-gap", ["css:grid-column-gap#length"], "display:grid;width:300px;grid-column-gap:25px;grid-template-columns:repeat(2, 1fr)", boxes(4, 20))
AREAS = "display:grid;width:400px;grid-template-areas:'header header header' 'nav main aside' 'footer footer footer';grid-template-columns:80px 1fr 100px;grid-template-rows:40px 1fr 30px;height:300px"
case("areas-basic", ["css:grid-template-areas#named-areas", "css:grid-area#named"], AREAS, ["grid-area:header", "grid-area:nav", "grid-area:main", "grid-area:aside", "grid-area:footer"])
case("areas-dots", ["css:grid-template-areas#named-areas"], "display:grid;width:300px;grid-template-areas:'a . b' '. c .';grid-template-columns:repeat(3,100px);grid-auto-rows:30px", ["grid-area:a", "grid-area:b", "grid-area:c"])
case("areas-implicit-lines", ["css:grid-template-areas#named-areas", "css:grid-column#named"], AREAS, ["grid-column:main-start / aside-end;grid-row:nav-start / nav-end", "grid-column:nav;grid-row:footer / span 1"])
case("areas-explicit-lines-override", ["css:grid-template-areas#named-areas", "css:grid-template-columns#named-lines"], "display:grid;width:300px;grid-template-areas:'a b';grid-template-columns:[a-start] 100px [b-start] 200px [b-end];grid-auto-rows:30px", ["grid-area:b", "grid-column:a-start / b-start"])
case("areas-more-rows-than-template", ["css:grid-template-areas#named-areas"], "display:grid;width:300px;grid-template-areas:'a' 'b' 'c';grid-template-rows:20px;grid-auto-rows:35px", ["grid-area:a", "grid-area:b", "grid-area:c"])
case("areas-invalid", ["css:grid-template-areas#named-areas"], "display:grid;width:300px;grid-template-areas:'a b' 'a';grid-template-columns:100px 100px;grid-auto-rows:30px", boxes(2, 30))
case("lines-named-span", ["css:grid-column#named"], "display:grid;width:400px;grid-template-columns:[x] 50px [x] 50px [x] 50px [x] 50px", ["grid-column:x 2 / span x 2;height:20px", "grid-column:span x 3 / x -1;height:20px", "grid-column:x 3;height:20px"])
case("lines-unknown-name", ["css:grid-column#named"], "display:grid;width:300px;grid-template-columns:100px 100px;grid-auto-columns:50px", ["grid-column:nope;height:20px", "grid-column:nope 2 / nope 3;height:20px", "grid-column:1 / span nope;height:20px"])
case("lines-negative-named", ["css:grid-column#named"], "display:grid;width:400px;grid-template-columns:[a] 100px [a] 100px [a] 100px", ["grid-column:a -1 / span 1;height:20px", "grid-column:a -2;height:20px"])

# ---- auto placement ---------------------------------------------------------------------------------------------------------------------
SPANS = ["grid-column:span 2", "grid-column:span 2", "", "grid-column:span 3", "", "grid-column:2", "grid-row:2", "grid-column:span 2;grid-row:span 2", "", ""]
for flow in ("row", "column", "row dense", "column dense"):
    tag = flow.replace(" ", "-")
    its = [s + (";" if s else "") + "min-height:20px;min-width:20px" for s in SPANS]
    case(f"auto-flow-{tag}", ["css:grid-auto-flow#" + ("dense" if "dense" in flow else flow)], f"display:grid;grid-template-columns:repeat(4, 60px);grid-template-rows:repeat(3, 30px);grid-auto-flow:{flow};grid-auto-rows:25px;grid-auto-columns:45px", its)
for flow in ("row", "row dense"):
    tag = flow.replace(" ", "-")
    case(f"auto-flow-locked-row-{tag}", ["css:grid-auto-flow#" + ("dense" if "dense" in flow else flow)], f"display:grid;grid-template-columns:repeat(3, 60px);grid-auto-flow:{flow};grid-auto-rows:25px",
         ["grid-row:2", "", "grid-row:2", "", "grid-row:1;grid-column:2", "grid-row:2"])
case("auto-flow-column-locked-col", ["css:grid-auto-flow#column"], "display:grid;grid-template-rows:repeat(2, 30px);grid-auto-flow:column;grid-auto-columns:50px", ["grid-column:2", "", "grid-column:2", "", "grid-column:1"])
case("auto-flow-order", ["css:grid-auto-flow#row", "css:order#grid"], "display:grid;grid-template-columns:repeat(3, 60px)", ["order:3;height:20px", "order:1;height:20px", "height:20px", "order:-1;height:20px"])
case("auto-flow-span-wider-than-grid", ["css:grid-auto-flow#row"], "display:grid;grid-template-columns:50px 50px", ["grid-column:span 3;height:20px", "height:20px"])

# ---- implicit tracks ----------------------------------------------------------------------------------------------------------------------
case("implicit-auto-rows-pattern", ["css:grid-auto-rows#pattern"], "display:grid;width:200px;grid-template-columns:100px 100px;grid-auto-rows:30px 50px", boxes(8, 0)[:0] + ["", "", "", "", "", ""])
case("implicit-auto-columns-pattern", ["css:grid-auto-columns#pattern"], "display:grid;grid-auto-flow:column;grid-template-rows:30px;grid-auto-columns:40px 70px", ["", "", "", ""])
case("implicit-before-explicit", ["css:grid-auto-rows#pattern", "css:grid-row#line"], "display:grid;width:200px;grid-template-columns:100px;grid-template-rows:40px;grid-auto-rows:20px 30px 50px", ["grid-row:-4", "grid-row:1", "grid-row:-6 / -5"])
case("implicit-columns-before", ["css:grid-auto-columns#pattern", "css:grid-column#line"], "display:grid;grid-template-columns:100px;grid-auto-columns:20px 30px;grid-auto-rows:30px", ["grid-column:-3", "grid-column:1", "grid-column:3"])
case("implicit-auto-rows-minmax", ["css:grid-auto-rows#pattern"], "display:grid;width:200px;grid-template-columns:100px;grid-auto-rows:minmax(50px, auto)", ["height:20px", "height:80px", ""])
case("implicit-auto-rows-fr", ["css:grid-auto-rows#pattern"], "display:grid;width:200px;height:300px;grid-template-columns:100px;grid-auto-rows:1fr", ["", "", ""])
case("implicit-content-sized", ["css:grid-auto-rows#pattern"], "display:grid;width:200px;grid-template-columns:100px 100px;grid-auto-rows:auto", ["height:20px", "height:50px", "height:30px"])

# ---- spanning items with intrinsic tracks ------------------------------------------------------------------------------------------------
case("span-intrinsic-two", ["css:grid-template-columns#auto"], "display:grid;width:300px;grid-template-columns:auto auto", ["height:20px;width:80px", "height:20px;width:40px", "height:20px;width:200px;grid-column:1 / 3"])
case("span-intrinsic-three", ["css:grid-template-columns#auto"], "display:inline-grid;grid-template-columns:auto auto auto", [], outer='<div id="c" style="display:inline-grid;grid-template-columns:auto auto auto"><div style="height:20px;width:30px"></div><div style="height:20px;width:50px;grid-column:2 / 4"></div><div style="height:20px;width:200px;grid-column:1 / 4"></div></div>')
case("span-intrinsic-min-max", ["css:grid-template-columns#minmax"], "display:grid;width:400px;grid-template-columns:minmax(40px, auto) minmax(40px, 60px) minmax(10px, max-content)", ["height:20px;width:30px", "height:20px;width:100px", "height:20px;width:150px;grid-column:1 / 4", "height:20px;width:90px;grid-column:2 / 4"])
case("span-intrinsic-min-content-tracks", ["css:grid-template-columns#min-content"], "display:inline-grid;grid-template-columns:min-content min-content", [], outer='<div id="c" style="display:inline-grid;grid-template-columns:min-content min-content"><div style="height:20px;width:40px"></div><div style="height:20px;width:70px"></div><div style="height:20px;width:150px;grid-column:1 / 3"></div></div>')
case("span-intrinsic-max-content-tracks", ["css:grid-template-columns#max-content"], "display:grid;width:500px;grid-template-columns:max-content max-content auto", ["height:20px;width:40px", "height:20px;width:70px", "height:20px;width:20px", "height:20px;width:200px;grid-column:1 / 3"])
case("span-flex-item", ["css:grid-template-columns#fr"], "display:grid;width:400px;grid-template-columns:1fr 1fr auto", ["height:20px;width:300px;grid-column:1 / 3", "height:20px;width:50px;grid-column:3", "height:20px;grid-column:1 / 4;width:100px"])
case("span-rows-intrinsic", ["css:grid-template-rows#auto"], "display:grid;width:200px;grid-template-columns:100px 100px;grid-template-rows:auto auto", ["height:100px;grid-row:1 / 3", "height:30px", "height:20px;grid-column:2"])
case("span-gap-included", ["css:gap#column"], "display:inline-grid;column-gap:20px;grid-template-columns:auto auto", [], outer='<div id="c" style="display:inline-grid;column-gap:20px;grid-template-columns:auto auto"><div style="height:20px;width:30px"></div><div style="height:20px;width:30px"></div><div style="height:20px;width:130px;grid-column:1 / 3"></div></div>')

# ---- gaps ------------------------------------------------------------------------------------------------------------------------------------
case("gap-both", ["css:gap#both", "css:row-gap#length", "css:column-gap#length"], "display:grid;width:300px;gap:10px 20px;grid-template-columns:repeat(3, 1fr)", boxes(6, 25))
case("gap-percent-definite", ["css:gap#percent"], "display:grid;width:400px;height:200px;gap:10% 5%;grid-template-columns:repeat(2, 1fr);grid-template-rows:repeat(2, 1fr)", ["", "", "", ""])
case("gap-percent-indefinite-rows", ["css:gap#percent"], "display:grid;width:400px;gap:10% 5%;grid-template-columns:repeat(2, 1fr)", boxes(4, 25))
case("gap-with-span", ["css:gap#both"], "display:grid;width:300px;gap:10px;grid-template-columns:repeat(3, 1fr)", ["height:20px;grid-column:1 / 3", "height:20px", "height:20px;grid-column:2 / 4", "height:20px"])
case("gap-normal-is-zero", ["css:gap#both"], "display:grid;width:200px;column-gap:normal;row-gap:normal;grid-template-columns:100px 100px", boxes(4, 20))
case("gap-calc", ["css:gap#length"], "display:grid;width:300px;gap:calc(5px + 2%);grid-template-columns:repeat(2, 1fr)", boxes(4, 20))

# ---- alignment ---------------------------------------------------------------------------------------------------------------------------------
CELL = "display:grid;width:400px;height:200px;grid-template-columns:repeat(2, 150px);grid-template-rows:repeat(2, 70px)"
ITEMS_SM = ["width:50px;height:30px", "width:80px;height:20px", "width:30px;height:50px", "width:60px;height:40px"]
for v in ("start", "end", "center", "stretch", "normal", "left", "right", "flex-start", "flex-end", "self-start", "self-end", "safe center", "unsafe end"):
    tag = v.replace(" ", "-")
    its = ITEMS_SM if v != "stretch" and v != "normal" else ["height:30px", "width:80px;height:20px", "width:30px", "height:40px"]
    case(f"justify-items-{tag}", ["css:justify-items#" + v.split()[-1]], CELL + f";justify-items:{v}", its, styles=["justify-items"])
for v in ("start", "end", "center", "stretch", "normal", "flex-start", "flex-end", "self-end", "safe end"):
    tag = v.replace(" ", "-")
    its = ITEMS_SM if v not in ("stretch", "normal") else ["width:50px", "width:80px;height:20px", "width:30px", "width:60px"]
    case(f"align-items-{tag}", ["css:align-items#" + v.split()[-1]], CELL + f";align-items:{v}", its, styles=["align-items"])
case("align-self-override", ["css:align-self#override", "css:justify-self#override"], CELL + ";align-items:end;justify-items:end", [ITEMS_SM[0] + ";align-self:start;justify-self:start", ITEMS_SM[1] + ";align-self:center", ITEMS_SM[2] + ";justify-self:center", ITEMS_SM[3] + ";align-self:auto;justify-self:auto"])
case("place-items", ["css:place-items#both"], CELL + ";place-items:center end", ITEMS_SM, styles=["place-items"])
case("place-self", ["css:place-self#both"], CELL, [ITEMS_SM[0] + ";place-self:end center", ITEMS_SM[1] + ";place-self:center", ITEMS_SM[2], ITEMS_SM[3] + ";place-self:start end"], styles=["place-self"])
for v in ("start", "end", "center", "space-between", "space-around", "space-evenly", "stretch", "normal", "flex-end", "safe center"):
    tag = v.replace(" ", "-")
    case(f"justify-content-{tag}", ["css:justify-content#" + v.split()[-1] + "-grid"], f"display:grid;width:500px;grid-template-columns:100px auto 80px;justify-content:{v}", ["height:20px", "height:20px;width:60px", "height:20px"], styles=["justify-content"])
    case(f"align-content-{tag}", ["css:align-content#" + v.split()[-1] + "-grid"], f"display:grid;width:200px;height:300px;grid-template-rows:40px auto 30px;align-content:{v};grid-template-columns:100px", ["", "height:20px", ""], styles=["align-content"])
case("content-overflow-center", ["css:justify-content#center-grid"], "display:grid;width:150px;grid-template-columns:100px 100px;justify-content:center", boxes(2, 20))
case("content-overflow-space-between", ["css:justify-content#space-between-grid"], "display:grid;width:150px;grid-template-columns:100px 100px;justify-content:space-between", boxes(2, 20))
case("content-overflow-space-around", ["css:justify-content#space-around-grid"], "display:grid;width:150px;grid-template-columns:100px 100px;justify-content:space-around", boxes(2, 20))
case("content-space-between-gap", ["css:justify-content#space-between-grid"], "display:grid;width:500px;column-gap:10px;grid-template-columns:100px 100px 100px;justify-content:space-between", boxes(3, 20))
case("place-content", ["css:place-content#both"], "display:grid;width:400px;height:200px;grid-template-columns:100px 100px;grid-template-rows:50px 50px;place-content:end center", boxes(4, 20), styles=["place-content"])
case("align-content-stretch-multiple-auto", ["css:align-content#stretch-grid"], "display:grid;width:200px;height:250px;grid-template-rows:auto 40px auto;align-content:stretch;grid-template-columns:100px", ["height:20px", "", "height:30px"])
case("align-content-start-no-stretch", ["css:align-content#start-grid"], "display:grid;width:200px;height:250px;grid-template-rows:auto auto;align-content:start;grid-template-columns:100px", ["height:20px", "height:30px"])
case("auto-margins-inline", ["css:justify-self#auto-margins"], CELL, ["width:50px;height:30px;margin-left:auto", "width:50px;height:30px;margin:0 auto", "width:50px;height:30px;margin-right:auto", "width:50px;height:30px;margin-left:auto;margin-right:20px"])
case("auto-margins-block", ["css:align-self#auto-margins"], CELL, ["width:50px;height:30px;margin-top:auto", "width:50px;height:30px;margin:auto", "width:50px;height:30px;margin-bottom:auto", "height:30px;margin-top:auto"])
case("auto-margins-overflow", ["css:justify-self#auto-margins"], "display:grid;width:100px;grid-template-columns:50px", ["width:80px;height:20px;margin-left:auto"])
case("margins-and-stretch", ["css:justify-self#stretch"], CELL, ["margin:5px 10px 15px 20px", "margin:5px", "margin-left:30px;height:30px", "height:30px;margin-right:30px"])
case("percent-margins-padding", ["css:justify-self#stretch"], CELL, ["margin:10%;padding:5%;height:20px", "margin-left:10%;width:40px;height:20px", "padding:10%", ""])
case("stretch-max-size", ["css:justify-self#stretch", "css:align-self#stretch"], CELL, ["max-width:60px;max-height:25px", "max-width:60px;max-height:25px;justify-self:end;align-self:end", "min-height:90px", "min-width:200px"])
case("normal-replaced-like-start", ["css:justify-self#normal", "css:aspect-ratio#grid"], CELL, ["aspect-ratio:2;", "aspect-ratio:1;width:40px", "aspect-ratio:1;justify-self:stretch;align-self:stretch", "aspect-ratio:3;align-self:stretch"])

# ---- baselines -----------------------------------------------------------------------------------------------------------------------------------
BASE = "display:grid;width:400px;grid-template-columns:repeat(3, 100px);align-items:baseline"
case("baseline-first", ["css:align-items#baseline-grid"], BASE, ["font-size:16px", "font-size:32px", "font-size:24px"], text=True)
case("baseline-padding", ["css:align-items#baseline-grid"], BASE, ["font-size:16px;padding-top:10px", "font-size:32px", "font-size:24px;margin-top:5px"], text=True)
case("baseline-last", ["css:align-items#last-baseline-grid"], "display:grid;width:400px;grid-template-columns:repeat(3, 100px);align-items:last baseline;grid-template-rows:80px", ["font-size:16px", "font-size:32px", "font-size:24px"], text=True)
case("baseline-no-text", ["css:align-items#baseline-grid"], BASE, ["height:30px;width:40px", "height:50px;width:40px", "height:20px;width:40px"])
case("baseline-self", ["css:align-self#baseline-grid"], "display:grid;width:400px;grid-template-columns:repeat(3, 100px);grid-template-rows:80px", ["font-size:16px;align-self:baseline", "font-size:32px;align-self:baseline", "font-size:24px"], text=True)

# ---- intrinsic sizing of containers and items -------------------------------------------------------------------------------------------
case("intrinsic-inline-grid", ["css:display#inline-grid"], "", [], outer='<div id="c" style="display:inline-grid;grid-template-columns:50px auto;column-gap:10px"><div style="height:20px"></div><div style="height:20px;width:30px"></div></div>')
case("intrinsic-float", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;float:left;grid-template-columns:50px auto 1fr"><div style="height:20px"></div><div style="height:20px;width:30px"></div><div style="height:20px;width:40px"></div></div>')
case("intrinsic-min-content-width", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:min-content;grid-template-columns:repeat(2, minmax(0, auto))"><div style="height:20px;width:30px"></div><div style="height:20px;width:40px"></div></div>')
case("intrinsic-max-content-width", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:max-content;grid-template-columns:repeat(2, auto);padding:5px;border:2px solid"><div style="height:20px;width:30px"></div><div style="height:20px;width:40px"></div></div>')
case("intrinsic-flex-item", ["css:display#grid"], "", [], outer='<div id="c" style="display:flex;width:400px"><div id="g" style="display:grid;grid-template-columns:auto auto"><div style="height:20px;width:30px"></div><div style="height:20px;width:40px"></div></div><div style="flex:1;height:20px"></div></div>', probes=["#c", "#g", "#g > *", "#c > :nth-child(2)"])
case("intrinsic-fit-content-width", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:fit-content;grid-template-columns:1fr 1fr"><div style="height:20px;width:60px"></div><div style="height:20px;width:30px"></div></div>')
case("intrinsic-nested-grid", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;grid-template-columns:auto 1fr;width:400px"><div id="g" style="display:inline-grid;grid-template-columns:20px 30px"><div style="height:10px"></div><div style="height:10px"></div></div><div style="height:20px"></div></div>', probes=["#c", "#c > *", "#g > *"])
case("grid-height-from-rows", ["css:grid-template-rows#auto"], "display:grid;grid-template-rows:30px auto;padding:10px;border:3px solid", ["", "height:25px"])
case("grid-size-containment", ["css:display#grid"], "display:grid;contain:size;grid-template-columns:50px", ["height:30px"])
case("grid-percent-height-items", ["css:grid-template-rows#auto"], "display:grid;width:200px;grid-template-rows:80px;grid-template-columns:100px", ["height:50%"])
case("grid-percent-width-items", ["css:grid-template-columns#length"], "display:grid;width:300px;grid-template-columns:100px 200px", ["width:50%;height:20px", "width:25%;height:20px"])

# ---- writing modes and directions ---------------------------------------------------------------------------------------------------------
case("rtl-columns", ["css:direction#grid"], "display:grid;direction:rtl;width:300px;grid-template-columns:100px 1fr", ["height:20px", "height:20px", "height:20px;grid-column:1 / 3"])
case("rtl-justify", ["css:direction#grid", "css:justify-items#start"], "display:grid;direction:rtl;width:300px;grid-template-columns:100px 100px;justify-items:start", ["width:30px;height:20px", "width:30px;height:20px;margin-left:10px", "width:30px;height:20px;justify-self:left", "width:30px;height:20px;justify-self:right"])
case("rtl-justify-content", ["css:direction#grid", "css:justify-content#start-grid"], "display:grid;direction:rtl;width:400px;grid-template-columns:100px 100px;justify-content:start", boxes(2, 20))
case("rtl-auto-margins", ["css:direction#grid"], "display:grid;direction:rtl;width:300px;grid-template-columns:100px 100px", ["width:30px;height:20px;margin-left:auto", "width:30px;height:20px;margin-right:auto"])
case("rtl-overflow", ["css:direction#grid"], "display:grid;direction:rtl;width:150px;grid-template-columns:100px 100px", boxes(2, 20))
case("rtl-item-own-direction", ["css:direction#grid", "css:justify-items#self-start"], "display:grid;width:300px;grid-template-columns:150px 150px;justify-items:self-start", ["width:30px;height:20px;direction:rtl", "width:30px;height:20px"])

# ---- overflow, scroll containers, aspect-ratio, min-width ---------------------------------------------------------------------------------------
case("overflow-items-scroll", ["css:grid-template-columns#auto", "css:overflow#grid-item"], "display:grid;width:300px;grid-template-columns:auto auto", ["overflow:auto;height:20px;width:200px", "height:20px;width:50px"])
case("overflow-container-scroll", ["css:overflow#grid-item"], "display:grid;width:150px;height:100px;overflow:auto;grid-template-columns:100px 100px;grid-template-rows:80px 80px", boxes(4, 20))
case("overflow-item-auto-minimum", ["css:overflow#grid-item", "css:grid-template-columns#fr"], "display:grid;width:200px;grid-template-columns:1fr 1fr", ["overflow:hidden;width:400px;height:20px", "height:20px"])
case("overflow-container-hidden-content", ["css:overflow#grid-item"], "display:grid;width:100px;height:50px;overflow:hidden;grid-template-columns:150px;grid-template-rows:70px", ["height:20px"])
case("aspect-ratio-item-auto-row", ["css:aspect-ratio#grid"], "display:grid;width:300px;grid-template-columns:100px 200px", ["aspect-ratio:1", "aspect-ratio:2", "aspect-ratio:1;justify-self:stretch"])
case("aspect-ratio-container", ["css:aspect-ratio#grid"], "display:grid;width:200px;aspect-ratio:2;grid-template-rows:1fr 1fr;grid-template-columns:1fr", ["", ""])
case("min-width-auto-items", ["css:grid-template-columns#auto", "css:min-width#grid-item"], "display:grid;width:200px;grid-template-columns:100px", ["min-width:150px;height:20px", "min-width:0;width:300px;height:20px", "width:300px;height:20px"])
case("min-height-auto-items", ["css:grid-template-rows#auto", "css:min-height#grid-item"], "display:grid;width:100px;grid-template-rows:auto auto", ["min-height:60px", "height:20px"])
case("min-width-auto-clamped-by-fixed-max", ["css:grid-template-columns#auto", "css:min-width#grid-item"], "", [], outer='<div id="c" style="display:grid;width:300px;grid-template-columns:minmax(auto,0px) minmax(auto,40px)"><div style="padding:5px;box-sizing:border-box"><div style="width:100px;height:10px"></div></div><div><div style="width:100px;height:10px"></div></div></div>', probes=["#c", "#c > *"])
case("min-width-auto-clamped-span-gutter", ["css:grid-template-columns#auto", "css:min-width#grid-item"], "", [], outer='<div id="c" style="display:grid;width:300px;grid-template-columns:minmax(auto,10px) minmax(auto,10px);column-gap:5px"><div style="grid-column:1 / 3"><div style="width:100px;height:10px"></div></div></div>', probes=["#c", "#c > *"])
case("min-height-auto-clamped-by-fixed-max", ["css:grid-template-rows#auto", "css:min-height#grid-item"], "", [], outer='<div id="c" style="display:grid;width:100px;grid-template-rows:minmax(auto,0px) minmax(auto,30px)"><div style="padding:3px"><div style="height:50px"></div></div><div><div style="height:50px"></div></div></div>', probes=["#c", "#c > *"])
case("max-width-items-in-tracks", ["css:grid-template-columns#auto", "css:max-width#grid-item"], "display:inline-grid;grid-template-columns:auto auto", [], outer='<div id="c" style="display:inline-grid;grid-template-columns:auto auto"><div style="width:100px;max-width:40px;height:20px"></div><div style="width:50px;height:20px"></div></div>')
case("box-sizing-items", ["css:grid-template-columns#auto", "css:box-sizing#grid-item"], "display:grid;width:300px;grid-template-columns:auto 1fr", ["box-sizing:content-box;width:50px;padding:10px;border:2px solid;height:20px", "box-sizing:border-box;width:50px;padding:10px;border:2px solid;height:20px"])

# ---- absolutely positioned children, nested grids, anonymous items ----------------------------------------------------------------------------------------
case("abspos-static-default", ["css:position#grid-abspos"], "display:grid;width:300px;height:200px;grid-template-columns:100px 100px;padding:10px;border:3px solid", ["height:20px", "position:absolute;width:40px;height:30px"])
case("abspos-ignored-by-grid", ["css:position#grid-abspos"], "display:grid;width:300px;grid-template-columns:100px 100px", ["height:20px", "position:absolute;width:40px;height:30px", "height:20px"])
case("abspos-static-align", ["css:position#grid-abspos", "css:align-self#override"], "display:grid;width:300px;height:200px;grid-template-columns:100px 100px;justify-items:center;align-items:end", ["height:20px", "position:absolute;width:40px;height:30px", "position:absolute;width:40px;height:30px;justify-self:end;align-self:start"])
case("abspos-rtl", ["css:position#grid-abspos", "css:direction#grid"], "display:grid;direction:rtl;width:300px;height:100px;grid-template-columns:100px", ["position:absolute;width:40px;height:30px", "height:20px"])
case("nested-grid", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:400px;grid-template-columns:1fr 2fr;gap:10px"><div id="g" style="display:grid;grid-template-columns:repeat(2, 1fr);gap:5px"><div style="height:20px"></div><div style="height:20px"></div></div><div style="display:grid;grid-template-rows:30px 1fr;height:100px"><div></div><div></div></div></div>', probes=["#c", "#c > *", "#c > * > *"])
case("nested-grid-in-flex", ["css:display#grid"], "", [], outer='<div id="c" style="display:flex;width:400px;height:100px"><div style="display:grid;flex:1;grid-template-rows:1fr 1fr"><div></div><div></div></div><div style="width:50px"></div></div>', probes=["#c", "#c > *", "#c > :first-child > *"])
case("first-line-first-letter-ignored", ["css:display#grid"], "", [], outer='<style>#c { line-height: 20px; } #c::first-line, #d::first-line { line-height: 100px; color: red; } #c::first-letter, #d::first-letter { font-size: 40px; }</style><div id="c" style="display:grid;width:300px;grid-template-columns:100px 100px"><div>The first item.</div><div>The second item.</div></div><div id="d" style="display:grid;width:300px;line-height:20px">Anonymous item.</div>', text=True, probes=["#c", "#c > *", "#d"])
case("anonymous-text-item", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:300px;grid-template-columns:100px 100px">text<div style="height:20px"></div> more text</div>', text=True, probes=["#c", "#c > *"])
case("whitespace-only-ignored", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:300px;grid-template-columns:100px 100px">   <div style="height:20px"></div>   <div style="height:20px"></div>  </div>')
case("inline-children-blockified", ["css:display#grid"], "", [], outer='<div id="c" style="display:grid;width:300px;grid-template-columns:100px 100px"><span style="height:20px">a</span><span style="display:inline-block;width:30px;height:20px"></span></div>', text=True)
case("display-none-and-contents", ["css:display#grid"], "display:grid;width:300px;grid-template-columns:100px 100px", ["height:20px", "display:none", "height:20px"])
case("visibility-hidden-item", ["css:display#grid"], "display:grid;width:300px;grid-template-columns:100px 100px", ["height:20px;visibility:hidden", "height:20px"])

# ---- shorthands ----------------------------------------------------------------------------------------------------------------------------------------------
case("shorthand-grid-template-areas-rows", ["css:grid-template#areas"], "display:grid;width:300px;grid-template:'a a' 40px 'b c' 1fr / 100px 1fr;height:200px", ["grid-area:a", "grid-area:b", "grid-area:c"])
case("shorthand-grid-template-tracks", ["css:grid-template#tracks"], "display:grid;width:300px;grid-template:50px 60px / 1fr 2fr", boxes(4, 0)[:0] + ["", "", "", ""])
case("shorthand-grid-auto-flow-columns", ["css:grid#auto-flow"], "display:grid;grid:50px 60px / auto-flow 40px", ["", "", "", ""])
case("shorthand-grid-auto-flow-rows-dense", ["css:grid#auto-flow"], "display:grid;width:300px;grid:auto-flow dense 30px / repeat(3, 80px)", ["grid-column:span 2", "grid-column:span 2", ""])
case("shorthand-grid-row-column", ["css:grid-row#shorthand", "css:grid-column#shorthand"], GRID4, ["grid-row:2 / span 2;grid-column:1 / 3", "grid-row:3;grid-column:span 2", "grid-column:4 / 1"])
case("shorthand-grid-area-four", ["css:grid-area#lines"], GRID4, ["grid-area:1 / 2 / 3 / 4", "grid-area:2 / 1 / span 1 / span 1", "grid-area:3 / 4"])
case("shorthand-gap-single", ["css:gap#both"], "display:grid;width:300px;gap:15px;grid-template-columns:repeat(2, 1fr)", boxes(4, 20))

# ---- subgrid and masonry (known gaps: not supported) ------------------------------------------------------------------------------------------------------------
case("subgrid-columns", ["css:grid-template-columns#subgrid"], "", [], outer='<div id="c" style="display:grid;width:400px;grid-template-columns:100px 200px 100px;gap:10px"><div id="s" style="display:grid;grid-column:1 / 3;grid-template-columns:subgrid"><div style="height:20px"></div><div style="height:20px"></div></div></div>', probes=["#c", "#s", "#s > *"])

FEATURES_NOTE = None


def render(c):
    meta = {"id": "grid." + c["name"], "title": c["name"], "kind": "layout", "features": c["feats"], "probes": c["probes"],
            "styles": c["styles"], "wpt": None, "viewport": {"w": c["viewport"][0], "h": c["viewport"][1], "dpr": 1}}
    if c["outer"]:
        body = c["outer"]
    else:
        inner = "".join(f'<div id="i{i+1}" style="{s}"></div>' for i, s in enumerate(c["items"]))
        body = f'<div id="c" style="{c["container"]}">{inner}</div>'
    colors = "".join(f"    #c > :nth-child({i + 1}) {{ background: {col}; }}\n" for i, col in enumerate(PALETTE))
    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{meta['id']}</title>
<script type="application/json" id="kweb-case">
{json.dumps(meta, indent=2)}
</script>
<style>
{FONTS if c['text'] else ''}    body {{ margin: 0; {"font-family: 'Noto Sans'; line-height: normal;" if c['text'] else ''} }}
    #c {{ background: #eee; }}
{colors}    {c['css']}
</style>
</head>
<body>
{body}
</body>
</html>
"""


OUT.mkdir(parents=True, exist_ok=True)
for f in OUT.glob("*.case.html"):
    f.unlink()
seen = set()
for c in CASES:
    assert c["name"] not in seen, c["name"]
    seen.add(c["name"])
    (OUT / f"{c['name']}.case.html").write_text(render(c), encoding="utf-8")

beh = {}
for c in CASES:
    for f in c["feats"]:
        if "#" in f:
            k, b = f.split("#")
            beh.setdefault(k, set()).add(b)
path = ROOT / "docs/support-matrix/behaviours.json"
data = json.loads(path.read_text(encoding="utf-8"))
for k, v in beh.items():
    data["behaviours"][k] = sorted(v)
data["behaviours"] = dict(sorted(data["behaviours"].items()))
path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
print(len(CASES), "cases;", len(beh), "features with behaviours")
