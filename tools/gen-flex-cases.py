#!/usr/bin/env python3
"""Generates tests/conformance/cases/flex/*.case.html (prompt 11) and the flex entries of docs/support-matrix/behaviours.json.

The cases are authored here and compared with Chromium by the conformance workflow; nothing in this file contains an
expected value. Run: python3 tools/gen-flex-cases.py
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "tests/conformance/cases/flex"
FONTS = """    @font-face { font-family: "Noto Sans"; src: url("../../fonts/NotoSans-Regular.ttf") format("truetype"); font-weight: 400; font-style: normal; font-display: block; }
    @font-face { font-family: "Noto Sans"; src: url("../../fonts/NotoSans-Bold.ttf") format("truetype"); font-weight: 700; font-style: normal; font-display: block; }
"""
PALETTE = ["#e57373", "#64b5f6", "#81c784", "#ffd54f", "#ba68c8", "#4db6ac", "#ff8a65", "#a1887f"]
CASES = []


def case(name, feats, container, items, css="", probes=None, styles=(), text=False, outer="", title=None, viewport=(600, 400)):
    CASES.append(dict(name=name, feats=feats, container=container, items=items, css=css, probes=probes or ["#c", "#c > *"],
                      styles=list(styles), text=text, outer=outer, title=title or name, viewport=viewport))


def items5(widths=(60, 90, 40, 110, 70), heights=(30, 50, 20, 40, 60)):
    return [f"width:{w}px;height:{h}px" for w, h in zip(widths, heights)]


# ---- direction x wrap x justify x align matrix (12 cases) --------------------------------------------------------------
J = ["flex-start", "center", "space-between", "flex-end", "space-around", "space-evenly"]
A = ["stretch", "center", "flex-end", "flex-start"]
n = 0
for d in ["row", "row-reverse", "column", "column-reverse"]:
    for w in ["nowrap", "wrap", "wrap-reverse"]:
        j, a = J[n % len(J)], A[n % len(A)]
        size = "width:300px;height:220px" if d.startswith("row") else "width:260px;height:300px"
        its = items5() if d.startswith("row") else items5((60, 90, 40, 110, 70), (50, 60, 70, 80, 90))
        if w == "nowrap" and d.startswith("row"):
            its = [x.replace("height:", "height:") for x in its[:4]]
        case(f"matrix-{d}-{w}", [f"css:flex-direction#{d}", f"css:flex-wrap#{w}"],
             f"display:flex;{size};flex-direction:{d};flex-wrap:{w};justify-content:{j};align-items:{a};align-content:{A[(n+1) % len(A)] if w != 'nowrap' else 'normal'}", its)
        n += 1

# ---- justify-content ---------------------------------------------------------------------------------------------------
for j in ["flex-start", "flex-end", "center", "space-between", "space-around", "space-evenly"]:
    case(f"justify-{j}", [f"css:justify-content#{j}"], f"display:flex;width:420px;height:60px;justify-content:{j}", items5()[:3], styles=["justify-content"])
for j, b in [("stretch", "stretch"), ("normal", "stretch"), ("left", "left-right"), ("right", "left-right"), ("start", "stretch"), ("end", "stretch")]:
    case(f"justify-{j}-row", [f"css:justify-content#{b}"], f"display:flex;width:420px;height:60px;justify-content:{j}", items5()[:3], styles=["justify-content"])
case("justify-left-column", ["css:justify-content#left-right"], "display:flex;flex-direction:column;width:200px;height:300px;justify-content:left", items5()[:3])
case("justify-left-rtl-reverse", ["css:justify-content#left-right", "css:flex-direction#rtl"], "display:flex;direction:rtl;flex-direction:row-reverse;width:420px;height:60px;justify-content:left", items5()[:3])
for j in ["center", "flex-end", "space-around"]:
    case(f"justify-safe-{j}", ["css:justify-content#safe"], f"display:flex;width:150px;height:60px;justify-content:safe {j}", items5()[:3])
    case(f"justify-unsafe-{j}", ["css:justify-content#safe"], f"display:flex;width:150px;height:60px;justify-content:unsafe {j}", items5()[:3])
case("justify-between-single", ["css:justify-content#space-between"], "display:flex;width:300px;height:60px;justify-content:space-between", items5()[:1])
case("justify-around-overflow", ["css:justify-content#space-around"], "display:flex;width:150px;height:60px;justify-content:space-around", [x + ";flex-shrink:0" for x in items5()[:3]])
case("justify-evenly-overflow", ["css:justify-content#space-evenly"], "display:flex;width:150px;height:60px;justify-content:space-evenly", [x + ";flex-shrink:0" for x in items5()[:3]])

# ---- align-items / align-self -----------------------------------------------------------------------------------------
for a in ["stretch", "flex-start", "flex-end", "center", "normal", "start", "end", "self-start", "self-end"]:
    b = a if a in ("stretch", "flex-start", "flex-end", "center") else "stretch" if a == "normal" else "flex-start"
    case(f"align-items-{a}-row", [f"css:align-items#{b}"], f"display:flex;width:420px;height:120px;align-items:{a}", ["width:60px", "width:90px;height:30px", "width:40px;height:50px"], styles=["align-items"])
for a in ["stretch", "flex-start", "flex-end", "center"]:
    case(f"align-items-{a}-column", [f"css:align-items#{a}"], f"display:flex;flex-direction:column;width:240px;height:200px;align-items:{a}", ["height:30px", "height:30px;width:100px", "height:30px;width:60px"])
case("align-items-safe-center", ["css:align-items#center"], "display:flex;width:300px;height:30px;align-items:safe center", ["width:60px;height:50px", "width:60px;height:20px"])
case("align-items-unsafe-center", ["css:align-items#center"], "display:flex;width:300px;height:30px;align-items:unsafe center", ["width:60px;height:50px", "width:60px;height:20px"])
case("align-self-override", ["css:align-self#override"], "display:flex;width:420px;height:120px;align-items:flex-start",
     ["width:60px;height:20px;align-self:flex-end", "width:60px;height:20px;align-self:center", "width:60px;align-self:stretch", "width:60px;height:20px;align-self:auto", "width:60px;height:20px"], styles=["align-self"])
case("align-self-wrap-reverse", ["css:align-self#override"], "display:flex;flex-wrap:wrap-reverse;width:300px;height:140px;align-items:flex-start;align-content:flex-start",
     ["width:140px;height:30px", "width:140px;height:30px;align-self:flex-end", "width:140px;height:50px;align-self:center"])

# ---- baseline ---------------------------------------------------------------------------------------------------------
def text_item(size, w=None, extra=""):
    return f"font-size:{size}px;line-height:{int(size*1.25)}px;{('width:' + str(w) + 'px;') if w else ''}{extra}"

for a, b in [("baseline", "baseline"), ("first baseline", "baseline"), ("last baseline", "last-baseline")]:
    case(f"baseline-{a.replace(' ', '-')}", [f"css:align-items#{b}"], f"display:flex;width:400px;height:100px;align-items:{a};font-family:'Noto Sans'",
         [text_item(14, 60, "padding-top:20px"), text_item(30, 80), text_item(18, 70, "padding-top:6px")], text=True)
case("baseline-multiline-wrap", ["css:align-items#baseline"], "display:flex;flex-wrap:wrap;width:200px;align-items:baseline;font-family:'Noto Sans'",
     [text_item(14, 90), text_item(28, 90), text_item(20, 90), text_item(12, 90, "padding-top:10px")], text=True)
case("baseline-self", ["css:align-self#override"], "display:flex;width:400px;height:100px;align-items:flex-start;font-family:'Noto Sans'",
     [text_item(14, 60, "align-self:baseline"), text_item(30, 80, "align-self:baseline"), text_item(18, 70)], text=True)
case("baseline-column-is-start", ["css:align-items#baseline"], "display:flex;flex-direction:column;width:200px;height:200px;align-items:baseline;font-family:'Noto Sans'",
     [text_item(14, 60), text_item(30, 80)], text=True)
case("baseline-synthesized", ["css:align-items#baseline"], "display:flex;width:400px;height:100px;align-items:baseline;font-family:'Noto Sans'",
     ["width:60px;height:40px", text_item(20, 80), "width:60px;height:20px;margin-top:10px"], text=True)
case("baseline-inline-flex", ["css:align-items#baseline"], "font-family:'Noto Sans';font-size:16px;line-height:20px;width:400px",
     [], text=True, outer="""<div id="c" style="font-family:'Noto Sans';font-size:16px;line-height:20px;width:400px">text <span id="f" style="display:inline-flex;align-items:flex-end;height:60px"><span style="width:30px;height:10px"></span><span style="width:30px;height:20px;line-height:20px">xy</span></span> more</div>""",
     probes=["#c", "#f", "#f > *"])

# ---- align-content ---------------------------------------------------------------------------------------------------
for a in ["stretch", "flex-start", "flex-end", "center", "space-between", "space-around", "space-evenly", "normal"]:
    b = a if a != "normal" else "stretch"
    case(f"align-content-{a}", [f"css:align-content#{b}"], f"display:flex;flex-wrap:wrap;width:200px;height:240px;align-content:{a}", ["width:90px;height:30px"] * 3 + ["width:90px;height:50px"], styles=["align-content"])
case("align-content-ignored-nowrap", ["css:align-content#center"], "display:flex;width:300px;height:100px;align-content:center", ["width:60px;height:20px", "width:60px"])
case("align-content-overflow-center", ["css:align-content#center"], "display:flex;flex-wrap:wrap;width:100px;height:50px;align-content:center", ["width:90px;height:40px"] * 3)
case("align-content-safe", ["css:align-content#center"], "display:flex;flex-wrap:wrap;width:100px;height:50px;align-content:safe center", ["width:90px;height:40px"] * 3)
case("align-content-between-overflow", ["css:align-content#space-between"], "display:flex;flex-wrap:wrap;width:100px;height:50px;align-content:space-between", ["width:90px;height:40px"] * 3)
case("align-content-wrap-reverse", ["css:align-content#flex-end"], "display:flex;flex-wrap:wrap-reverse;width:200px;height:240px;align-content:flex-end", ["width:90px;height:30px"] * 3)

# ---- grow / shrink / basis / flex shorthand ------------------------------------------------------------------------------
case("grow-distribute", ["css:flex-grow#distribute"], "display:flex;width:400px;height:40px", ["width:50px;flex-grow:1", "width:50px;flex-grow:2", "width:50px;flex-grow:3"], styles=["flex-grow"])
case("grow-fractional", ["css:flex-grow#fractional"], "display:flex;width:400px;height:40px", ["width:50px;flex-grow:0.2", "width:50px;flex-grow:0.3"], styles=["flex-grow"])
case("grow-max-width-freeze", ["css:flex-grow#distribute"], "display:flex;width:400px;height:40px", ["width:50px;flex-grow:1;max-width:80px", "width:50px;flex-grow:1", "width:50px;flex-grow:1"])
case("grow-min-width-freeze", ["css:flex-grow#distribute"], "display:flex;width:300px;height:40px", ["flex:1 1 0;min-width:150px", "flex:1 1 0", "flex:1 1 0"])
case("shrink-weighted", ["css:flex-shrink#weighted"], "display:flex;width:300px;height:40px", ["width:200px", "width:150px", "width:100px"], styles=["flex-shrink"])
case("shrink-factors", ["css:flex-shrink#weighted"], "display:flex;width:300px;height:40px", ["width:200px;flex-shrink:3", "width:200px;flex-shrink:1", "width:200px;flex-shrink:0.5"])
case("shrink-zero", ["css:flex-shrink#zero"], "display:flex;width:300px;height:40px", ["width:200px;flex-shrink:0", "width:200px", "width:200px"])
case("shrink-min-width-freeze", ["css:flex-shrink#weighted"], "display:flex;width:300px;height:40px", ["width:200px", "width:200px;min-width:150px", "width:200px"])
case("shrink-padding-border", ["css:flex-shrink#weighted"], "display:flex;width:300px;height:40px", ["width:200px;padding:0 20px;border:5px solid #333", "width:200px", "width:200px;box-sizing:content-box;padding:0 10px"], css="#c > div{box-sizing:content-box}")
case("shrink-content-floor", ["css:flex-shrink#min-content-floor"], "display:flex;width:100px;height:60px", ["flex:0 1 auto"],
     outer='<div id="c" style="display:flex;width:100px;height:60px"><div id="a" style="background:#e57373"><div style="width:140px;height:20px;background:#444"></div></div><div id="b" style="background:#64b5f6;width:60px"></div></div>', probes=["#c", "#a", "#b"])
case("shrink-scroll-container-zero-min", ["css:flex-shrink#min-content-floor"], "display:flex;width:100px;height:60px", [],
     outer='<div id="c" style="display:flex;width:100px;height:60px"><div id="a" style="overflow:hidden;background:#e57373"><div style="width:140px;height:20px;background:#444"></div></div><div id="b" style="background:#64b5f6;width:60px"></div></div>', probes=["#c", "#a", "#b"])
for i, (b, name) in enumerate([("100px", "length"), ("25%", "percent"), ("auto", "auto"), ("content", "content"), ("0", "length"), ("max-content", "keywords"), ("min-content", "keywords"), ("fit-content", "keywords")]):
    case(f"basis-{b.replace('%', 'pct')}", [f"css:flex-basis#{name}"], "display:flex;width:400px;height:40px;font-family:'Noto Sans'", [f"flex-basis:{b};width:150px", f"flex-basis:{b}", "width:30px"], styles=["flex-basis"], text=False)
case("basis-overrides-width", ["css:flex-basis#length"], "display:flex;width:400px;height:40px", ["flex-basis:80px;width:200px", "flex-basis:auto;width:60px"])
case("basis-percent-indefinite-column", ["css:flex-basis#percent"], "display:flex;flex-direction:column;width:200px", ["flex-basis:50%;height:40px", "height:30px"])
case("basis-percent-column-definite", ["css:flex-basis#percent"], "display:flex;flex-direction:column;width:200px;height:300px", ["flex-basis:50%", "flex-basis:25%"])
case("basis-box-sizing", ["css:flex-basis#length"], "display:flex;width:400px;height:40px", ["flex-basis:100px;padding:0 10px;border:3px solid #333;box-sizing:content-box", "flex-basis:100px;padding:0 10px;border:3px solid #333;box-sizing:border-box"], css="#c > div{flex-shrink:0}")
for fl in ["none", "auto", "initial", "1", "2 1", "1 1 0", "0 0 120px", "1 0", "0 2 50px", "10px", "3 30%"]:
    case(f"flex-{fl.replace(' ', '_').replace('%', 'pct')}", ["css:flex#keywords" if fl in ("none", "auto", "initial") else "css:flex#numbers"], "display:flex;width:400px;height:40px", [f"flex:{fl};width:80px", "flex:1;width:60px", "width:50px"], styles=["flex-grow", "flex-shrink", "flex-basis"])
case("flex-one-value-basis", ["css:flex#one-value-basis"], "display:flex;width:400px;height:40px", ["flex:100px", "flex:1 100px", "flex:0 30%"], styles=["flex-grow", "flex-shrink", "flex-basis"])
for fl in ["row nowrap", "column wrap", "wrap-reverse row-reverse", "column-reverse"]:
    case(f"flex-flow-{fl.replace(' ', '_')}", ["css:flex-flow#direction-wrap"], f"display:flex;flex-flow:{fl};width:240px;height:180px", items5(), styles=["flex-direction", "flex-wrap"])

# ---- order ---------------------------------------------------------------------------------------------------------------
case("order-reorder", ["css:order#reorder"], "display:flex;width:400px;height:40px", ["width:50px;order:3", "width:60px;order:1", "width:70px;order:2", "width:80px"], styles=["order"])
case("order-negative", ["css:order#negative"], "display:flex;width:400px;height:40px", ["width:50px;order:-1", "width:60px", "width:70px;order:-2", "width:80px;order:-1"])
case("order-column-reverse", ["css:order#reorder"], "display:flex;flex-direction:column-reverse;width:200px;height:300px", ["height:30px;order:2", "height:40px;order:1", "height:50px"])
case("order-wrap", ["css:order#reorder"], "display:flex;flex-wrap:wrap;width:200px", ["width:90px;height:20px;order:2", "width:90px;height:20px;order:1", "width:90px;height:30px;order:0"])

# ---- gap -----------------------------------------------------------------------------------------------------------------
case("gap-row-main", ["css:column-gap#items", "css:gap#shorthand"], "display:flex;width:400px;height:40px;column-gap:20px", items5()[:3], styles=["column-gap", "row-gap"])
case("gap-shorthand-wrap", ["css:gap#shorthand", "css:row-gap#lines"], "display:flex;flex-wrap:wrap;width:250px;gap:10px 25px", ["width:100px;height:30px"] * 5, styles=["row-gap", "column-gap"])
case("gap-column-main", ["css:row-gap#column-axis"], "display:flex;flex-direction:column;width:200px;height:300px;row-gap:15px", ["height:30px", "height:40px", "height:20px"])
case("gap-percent", ["css:column-gap#items"], "display:flex;width:400px;height:40px;column-gap:10%", items5()[:3])
case("gap-with-justify-between", ["css:column-gap#items"], "display:flex;width:400px;height:40px;column-gap:20px;justify-content:space-between", ["width:60px"] * 3)
case("gap-with-grow", ["css:column-gap#items"], "display:flex;width:400px;height:40px;column-gap:20px", ["flex:1", "flex:2", "flex:1"])
case("gap-wrap-reverse-align", ["css:row-gap#lines"], "display:flex;flex-wrap:wrap-reverse;width:200px;height:200px;gap:12px;align-content:flex-start", ["width:90px;height:30px"] * 4)
case("gap-space-around", ["css:column-gap#items"], "display:flex;width:400px;height:40px;column-gap:30px;justify-content:space-around", ["width:60px"] * 3)

# ---- place-* ---------------------------------------------------------------------------------------------------------------
case("place-content-shorthand", ["css:place-content#shorthand"], "display:flex;flex-wrap:wrap;width:300px;height:200px;place-content:center space-between", ["width:90px;height:30px"] * 4, styles=["align-content", "justify-content"])
case("place-items-shorthand", ["css:place-items#shorthand"], "display:flex;width:300px;height:100px;place-items:center", ["width:60px;height:30px", "width:60px;height:50px"], styles=["align-items", "justify-items"])
case("place-self-shorthand", ["css:place-self#shorthand"], "display:flex;width:300px;height:100px", ["width:60px;height:30px;place-self:flex-end", "width:60px;height:30px;place-self:center"], styles=["align-self", "justify-self"])
case("place-content-single", ["css:place-content#shorthand"], "display:flex;width:300px;height:100px;place-content:flex-end", ["width:60px;height:30px", "width:60px;height:30px"], styles=["align-content", "justify-content"])

# ---- auto margins / abspos / collapse / aspect-ratio / min auto / percent ----------------------------------------------------
case("margin-auto-main", ["css:justify-content#auto-margins"], "display:flex;width:400px;height:60px;justify-content:center", ["width:60px;margin-left:auto", "width:60px", "width:60px;margin-right:auto"])
case("margin-auto-both", ["css:justify-content#auto-margins"], "display:flex;width:400px;height:60px", ["width:60px;height:20px;margin:auto"])
case("margin-auto-cross-column", ["css:align-items#center"], "display:flex;flex-direction:column;width:300px;height:200px", ["width:60px;height:30px;margin:auto", "width:80px;height:30px;margin-left:auto"])
case("margin-auto-negative-free", ["css:justify-content#auto-margins"], "display:flex;width:100px;height:60px", ["width:80px;flex-shrink:0;margin-left:auto", "width:80px;flex-shrink:0"])
case("margin-auto-row-reverse", ["css:justify-content#auto-margins"], "display:flex;flex-direction:row-reverse;width:400px;height:60px", ["width:60px;margin-right:auto", "width:60px"])
case("margin-percent", ["css:flex-basis#auto"], "display:flex;width:400px;height:60px", ["width:60px;margin:0 10%", "width:60px;padding:5%"])
case("abspos-static-default", ["css:justify-content#flex-start"], "display:flex;width:300px;height:100px;position:relative", [], outer='<div id="c" style="display:flex;width:300px;height:100px"><div style="width:50px;height:20px;background:#64b5f6"></div><div id="o" style="position:absolute;width:40px;height:30px;background:#e57373"></div></div>', probes=["#c", "#c > *"])
for j, a in [("center", "center"), ("flex-end", "flex-end"), ("space-between", "stretch")]:
    case(f"abspos-static-{j}-{a}", [f"css:justify-content#{j}" if j != "space-between" else "css:justify-content#space-between"], f"display:flex;width:300px;height:100px;justify-content:{j};align-items:{a}", [],
         outer=f'<div id="c" style="display:flex;width:300px;height:100px;justify-content:{j};align-items:{a}"><div id="o" style="position:absolute;width:40px;height:30px;background:#e57373"></div></div>', probes=["#c", "#o"])
case("abspos-static-column-reverse", ["css:flex-direction#column-reverse"], "", [], outer='<div id="c" style="display:flex;flex-direction:column-reverse;width:300px;height:100px;justify-content:flex-start;align-items:flex-end"><div id="o" style="position:absolute;width:40px;height:30px;background:#e57373"></div></div>', probes=["#c", "#o"])
case("abspos-ignored-by-flex", ["css:flex-grow#distribute"], "display:flex;width:300px;height:60px", [], outer='<div id="c" style="display:flex;width:300px;height:60px"><div style="flex:1;background:#64b5f6"></div><div style="position:absolute;width:20px;height:20px;background:#e57373"></div><div style="flex:1;background:#81c784"></div></div>', probes=["#c", "#c > *"])
case("collapse-single-line", ["css:flex-wrap#nowrap"], "display:flex;width:300px", ["width:60px;height:30px", "width:60px;height:50px;visibility:collapse", "width:60px;height:20px"])
case("collapse-multi-line", ["css:flex-wrap#wrap"], "display:flex;flex-wrap:wrap;width:200px", ["width:90px;height:30px", "width:90px;height:50px;visibility:collapse", "width:90px;height:20px", "width:90px;height:20px"], probes=["#c", "#c > :not([style*=collapse])"])
case("collapse-column", ["css:flex-direction#column"], "display:flex;flex-direction:column;width:200px", ["height:30px", "height:50px;visibility:collapse", "height:20px"], probes=["#c", "#c > :not([style*=collapse])"])
case("aspect-ratio-item-stretch", ["css:flex-basis#auto"], "display:flex;width:400px;height:100px;align-items:flex-start", ["aspect-ratio:2/1;height:60px", "aspect-ratio:1;width:40px"])
case("aspect-ratio-column", ["css:flex-basis#auto"], "display:flex;flex-direction:column;width:200px;height:300px;align-items:flex-start", ["aspect-ratio:2/1;width:100px", "aspect-ratio:1;width:50px;flex-shrink:0"])
case("aspect-ratio-stretch-cross", ["css:align-items#stretch"], "display:flex;width:400px;height:100px", ["aspect-ratio:2/1"])
case("min-height-column-content", ["css:flex-shrink#min-content-floor"], "display:flex;flex-direction:column;width:200px;height:50px", [],
     outer='<div id="c" style="display:flex;flex-direction:column;width:200px;height:50px"><div id="a" style="background:#e57373"><div style="height:40px"></div></div><div id="b" style="background:#64b5f6;height:40px"></div></div>', probes=["#c", "#a", "#b"])
case("min-height-column-specified", ["css:flex-shrink#min-content-floor"], "display:flex;flex-direction:column;width:200px;height:50px", ["height:40px", "height:40px"])
case("max-width-main", ["css:flex-grow#distribute"], "display:flex;width:400px;height:40px", ["flex:1;max-width:60px", "flex:1"])
case("percent-height-definite", ["css:align-items#stretch"], "display:flex;width:300px;height:200px", [], outer='<div id="c" style="display:flex;width:300px;height:200px"><div id="a" style="width:100px;height:50%;background:#e57373"></div><div id="b" style="width:100px;background:#64b5f6"><div id="d" style="height:50%;background:#444"></div></div></div>', probes=["#c", "#a", "#b", "#d"])
case("percent-height-indefinite", ["css:align-items#stretch"], "display:flex;width:300px", [], outer='<div id="c" style="display:flex;width:300px"><div id="a" style="width:100px;height:50%;min-height:20px;background:#e57373"></div><div id="b" style="width:100px;height:60px;background:#64b5f6"><div id="d" style="height:50%;background:#444"></div></div></div>', probes=["#c", "#a", "#b", "#d"])
case("stretch-child-percent", ["css:align-items#stretch"], "display:flex;width:300px;height:120px", [], outer='<div id="c" style="display:flex;width:300px;height:120px"><div id="a" style="width:100px;background:#e57373"><div id="d" style="height:50%;background:#444"></div></div></div>', probes=["#c", "#a", "#d"])
case("min-max-height-cross", ["css:align-items#stretch"], "display:flex;width:300px;height:100px", ["width:60px;max-height:40px", "width:60px;min-height:130px", "width:60px"])
case("container-min-height-grow", ["css:flex-grow#distribute"], "display:flex;flex-direction:column;width:200px;min-height:200px", ["flex:1;height:20px", "height:30px"])
case("container-max-height-column-wrap", ["css:flex-wrap#wrap"], "display:flex;flex-direction:column;flex-wrap:wrap;width:300px;max-height:100px", ["height:40px;width:60px", "height:40px;width:80px", "height:40px;width:50px", "height:40px;width:70px"])
case("container-padding-border", ["css:flex-direction#row"], "display:flex;width:300px;padding:10px 20px;border:4px solid #333;box-sizing:border-box;height:100px", ["flex:1", "width:50px"])
case("container-auto-height-row", ["css:align-items#stretch"], "display:flex;width:300px;padding:10px", ["width:60px;height:30px", "width:60px;height:50px"])
case("container-column-auto-grow-ignored", ["css:flex-grow#distribute"], "display:flex;flex-direction:column;width:200px", ["flex:1;height:30px", "flex:2;height:40px"])

# ---- nested, inline-flex, overflow, scroll, intrinsic ---------------------------------------------------------------------
case("nested-row-in-column", ["css:flex-direction#column"], "", [], outer='<div id="c" style="display:flex;flex-direction:column;width:300px;height:200px"><div id="a" style="display:flex;flex:1"><div style="flex:1;background:#64b5f6"></div><div style="width:50px;background:#81c784"></div></div><div id="b" style="height:50px;background:#e57373"></div></div>', probes=["#c", "#a", "#a > *", "#b"])
case("nested-column-in-row", ["css:flex-direction#row"], "", [], outer='<div id="c" style="display:flex;width:300px;height:200px"><div id="a" style="display:flex;flex-direction:column;width:100px"><div style="flex:1;background:#64b5f6"></div><div style="height:40px;background:#81c784"></div></div><div id="b" style="flex:1;background:#e57373"></div></div>', probes=["#c", "#a", "#a > *", "#b"])
case("nested-shrink-to-fit-item", ["css:flex-basis#auto"], "", [], outer='<div id="c" style="display:flex;width:400px;height:100px"><div id="a" style="display:flex;background:#eee"><div style="width:50px;height:20px;background:#64b5f6"></div><div style="width:70px;height:20px;background:#81c784"></div></div><div id="b" style="flex:1;background:#e57373"></div></div>', probes=["#c", "#a", "#a > *", "#b"])
case("nested-three-levels", ["css:flex-grow#distribute"], "", [], outer='<div id="c" style="display:flex;width:400px;height:200px"><div id="a" style="display:flex;flex-direction:column;flex:1"><div id="b" style="display:flex;flex:1"><div style="flex:1;background:#64b5f6"></div><div style="flex:2;background:#81c784"></div></div><div style="height:30px;background:#e57373"></div></div><div style="width:60px;background:#ffd54f"></div></div>', probes=["#c", "#a", "#b", "#b > *"])
case("nested-wrap-intrinsic", ["css:flex-wrap#wrap"], "", [], outer='<div id="c" style="display:flex;width:300px"><div id="a" style="display:flex;flex-wrap:wrap;background:#eee"><div style="width:100px;height:20px;background:#64b5f6"></div><div style="width:120px;height:20px;background:#81c784"></div></div></div>', probes=["#c", "#a", "#a > *"])
case("inline-flex-width", ["css:flex-direction#row"], "", [], outer='<div id="c" style="width:400px"><div id="f" style="display:inline-flex;background:#eee"><div style="width:50px;height:20px;background:#64b5f6"></div><div style="width:70px;height:30px;background:#81c784"></div></div><div id="g" style="display:inline-flex;flex-direction:column;background:#eee"><div style="width:50px;height:20px;background:#64b5f6"></div><div style="width:70px;height:30px;background:#81c784"></div></div></div>', probes=["#c", "#f", "#f > *", "#g", "#g > *"])
case("float-flex-container", ["css:flex-direction#row"], "", [], outer='<div id="c"><div id="f" style="float:left;display:flex;background:#eee"><div style="width:50px;height:20px;background:#64b5f6"></div><div style="width:70px;height:30px;background:#81c784"></div></div></div>', probes=["#c", "#f", "#f > *"])
case("block-flex-margin-collapse", ["css:flex-direction#row"], "", [], outer='<div id="c"><div id="a" style="height:20px;margin-bottom:30px;background:#e57373"></div><div id="f" style="display:flex;margin-top:10px"><div style="margin-top:50px;width:50px;height:20px;background:#64b5f6"></div></div></div>', probes=["#a", "#f", "#f > *"])
case("overflow-scroll-item", ["css:flex-shrink#min-content-floor"], "display:flex;width:200px;height:100px", [], outer='<div id="c" style="display:flex;width:200px;height:100px"><div id="a" style="overflow:auto;flex:1;background:#e57373"><div style="width:400px;height:300px;background:#444"></div></div><div id="b" style="width:50px;background:#64b5f6"></div></div>', probes=["#c", "#a", "#b"])
case("overflow-container-hidden", ["css:flex-wrap#nowrap"], "display:flex;width:150px;height:60px;overflow:hidden", [x + ";flex-shrink:0" for x in items5()[:4]])
case("overflow-container-auto-padding", ["css:flex-wrap#nowrap"], "display:flex;width:150px;height:60px;overflow:auto;padding:10px", [x + ";flex-shrink:0" for x in items5()[:4]])
case("text-items-anonymous", ["css:flex-direction#row"], "", [], outer="""<div id="c" style="display:flex;width:300px;height:60px;font-family:'Noto Sans';font-size:16px;line-height:20px">loose text<div id="a" style="width:60px;background:#64b5f6"></div>more <span id="s">span</span> text</div>""", probes=["#c", "#c > *"], text=True)
case("text-item-max-content-width", ["css:flex-basis#auto"], "", [], outer="""<div id="c" style="display:flex;width:400px;font-family:'Noto Sans';font-size:16px;line-height:20px"><div id="a" style="background:#e57373">Some words here</div><div id="b" style="background:#64b5f6">Other</div></div>""", probes=["#c", "#a", "#b"], text=True)
case("text-item-shrink-wrap", ["css:flex-shrink#min-content-floor"], "", [], outer="""<div id="c" style="display:flex;width:120px;font-family:'Noto Sans';font-size:16px;line-height:20px"><div id="a" style="background:#e57373">Some words here to wrap</div><div id="b" style="background:#64b5f6">Other words</div></div>""", probes=["#c", "#a", "#b"], text=True)
case("text-column-item-height", ["css:flex-direction#column"], "", [], outer="""<div id="c" style="display:flex;flex-direction:column;width:100px;font-family:'Noto Sans';font-size:16px;line-height:20px"><div id="a" style="background:#e57373">Some words here to wrap around</div><div id="b" style="background:#64b5f6;height:30px"></div></div>""", probes=["#c", "#a", "#b"], text=True)
case("rtl-row", ["css:flex-direction#rtl"], "display:flex;direction:rtl;width:300px;height:60px;justify-content:flex-start", items5()[:3])
case("rtl-row-reverse", ["css:flex-direction#rtl"], "display:flex;direction:rtl;flex-direction:row-reverse;width:300px;height:60px", items5()[:3])
case("rtl-column", ["css:flex-direction#rtl"], "display:flex;direction:rtl;flex-direction:column;width:300px;height:200px;align-items:flex-start", ["height:30px;width:60px", "height:30px;width:90px"])
case("rtl-wrap-reverse-column", ["css:flex-direction#rtl"], "display:flex;direction:rtl;flex-direction:column;flex-wrap:wrap-reverse;width:300px;height:100px;align-content:flex-start", ["height:40px;width:60px", "height:40px;width:90px", "height:40px;width:50px"])
case("rtl-justify-end", ["css:flex-direction#rtl"], "display:flex;direction:rtl;width:300px;height:60px;justify-content:end", items5()[:2])
case("replaced-canvas-stretch", ["css:align-items#stretch"], "", [], outer='<div id="c" style="display:flex;width:300px;height:100px"><canvas id="a" width="40" height="20" style="background:#e57373"></canvas><div id="b" style="flex:1;background:#64b5f6"></div></div>', probes=["#c", "#a", "#b"])
case("replaced-canvas-column", ["css:align-items#stretch"], "", [], outer='<div id="c" style="display:flex;flex-direction:column;width:200px"><canvas id="a" width="40" height="20" style="background:#e57373"></canvas><div id="b" style="height:30px;background:#64b5f6"></div></div>', probes=["#c", "#a", "#b"])
case("display-contents-child", ["css:flex-direction#row"], "", [], outer='<div id="c" style="display:flex;width:300px;height:60px"><div style="display:contents"><div style="width:60px;background:#e57373"></div><div style="width:80px;background:#64b5f6"></div></div><div style="flex:1;background:#81c784"></div></div>', probes=["#c", "#c div"])
case("float-ignored-on-item", ["css:flex-direction#row"], "display:flex;width:300px;height:60px", ["float:right;width:60px", "width:80px"])
case("inline-block-item-blockified", ["css:flex-direction#row"], "display:flex;width:300px", ["display:inline-block;width:60px;height:30px", "display:inline;width:80px;height:20px"])
case("flex-item-margins-border", ["css:flex-grow#distribute"], "display:flex;width:400px;height:100px", ["flex:1;margin:10px 5px;border:3px solid #333", "flex:2;margin-left:20px;padding:6px"])


# ---- prompt 11, second session: items are formatting contexts, column-wrap intrinsic width, border-box ratios -----------------
case("item-contains-child-margins", ["css:flex-basis#auto"], "", [], probes=["#c", "#c > *", "#c p"],
     outer='<div id="c" style="display:flex;width:300px"><div style="width:100px;background:#64b5f6"><p style="margin:10px 0;height:20px;background:#ffd54f"></p></div><div style="width:80px;background:#81c784"><p style="margin:5px;height:10px;background:#ffd54f"></p><p style="margin:15px 0 0;height:10px;background:#ffd54f"></p></div></div>')
case("column-wrap-float-intrinsic", ["css:flex-wrap#wrap"], "float:left;display:flex;flex-flow:column wrap;height:100px",
     ["width:40px;height:60px", "width:70px;height:60px", "width:30px;height:30px"])
case("column-wrap-inline-flex-gap", ["css:flex-wrap#wrap"], "display:inline-flex;flex-flow:column wrap;height:100px;column-gap:10px;row-gap:5px",
     ["width:40px;height:45px", "width:70px;height:45px", "width:30px;height:45px", "width:50px;height:45px"])
case("column-wrap-max-height", ["css:flex-wrap#wrap"], "float:left;display:flex;flex-flow:column wrap;max-height:100px",
     ["width:35px;height:40px", "width:25px;height:40px", "width:45px;height:40px", "width:20px;height:40px", "width:60px;height:40px"])
case("column-wrap-margins-min-content", ["css:flex-wrap#wrap"], "float:left;display:flex;flex-flow:column wrap;height:120px",
     ["width:50px;height:70px;margin:0 10px", "width:30px;height:70px;margin-left:5px", "width:20px;height:20px"])
case("aspect-ratio-border-box-row", ["css:flex-basis#auto"], "display:flex;align-items:flex-start;width:200px",
     ["box-sizing:border-box;border-left:50px solid #64b5f6;border-right:50px solid #64b5f6;height:40px;aspect-ratio:1/1;flex:1 0 auto", "flex:1 0 0px;height:20px"])
case("aspect-ratio-border-box-column", ["css:flex-basis#auto"], "display:flex;flex-direction:column;align-items:flex-start;width:100px;height:200px",
     ["box-sizing:border-box;border-top:50px solid #64b5f6;border-bottom:50px solid #64b5f6;width:40px;aspect-ratio:1/1;flex:1 0 auto", "flex:1 0 0px;width:20px"])
case("aspect-ratio-column-min-height-zero", ["css:flex-basis#auto"], "", [], probes=["#c", "#c > *"],
     outer='<div id="c" style="display:flex;flex-direction:column;align-items:flex-start;width:100px;height:200px"><div style="width:10px;aspect-ratio:1/5;flex:0 0 auto;min-height:0;background:#64b5f6"><div style="height:300px"></div></div><div style="width:30px;height:20px;background:#81c784"></div></div>')


# ---- baseline alignment in the cross (inline) axis of column containers: the baselines are synthesized from the border edges --
COL_BASE = ["width:40px;height:30px;margin-left:30px", "width:90px;height:30px;margin-right:25px", "width:60px;height:30px;margin-left:10px;margin-right:10px"]
for a, b in [("baseline", "baseline"), ("last baseline", "last-baseline")]:
    n = a.replace(" ", "-")
    case(f"baseline-column-margins-{n}", [f"css:align-items#{b}"], f"display:flex;flex-direction:column;width:300px;height:200px;align-items:{a}", COL_BASE)
    case(f"baseline-column-wrap-reverse-{n}", [f"css:align-items#{b}", "css:flex-wrap#wrap-reverse"], f"display:flex;flex-flow:column wrap-reverse;width:300px;height:200px;align-items:{a}", COL_BASE)
    case(f"baseline-column-rtl-{n}", [f"css:align-items#{b}"], f"display:flex;flex-direction:column;direction:rtl;width:300px;height:200px;align-items:{a}", COL_BASE)
    case(f"baseline-column-wrap-intrinsic-{n}", [f"css:align-items#{b}"], f"display:flex;flex-flow:column wrap;width:max-content;height:100px;align-items:{a}",
         ["width:10px;height:40px;margin-left:20px", "width:10px;height:40px;margin-right:20px", "width:25px;height:100px"])
case("baseline-column-self", ["css:align-self#override"], "display:flex;flex-direction:column;width:300px;height:200px;align-items:flex-start",
     ["width:40px;height:30px;margin-left:30px;align-self:baseline", "width:90px;height:30px;margin-right:25px;align-self:baseline", "width:60px;height:30px;margin-left:10px"])
case("baseline-column-auto-margin", ["css:align-items#baseline"], "display:flex;flex-direction:column;width:300px;height:200px;align-items:baseline",
     ["width:40px;height:30px;margin-left:30px", "width:90px;height:30px;margin-left:auto", "width:60px;height:30px;margin-right:20px"])


# ---- percentages in column containers (margins and padding resolve against the width of the container as in block layout) ----
case("percent-margin-column", ["css:flex-basis#auto"], "display:flex;flex-direction:column;width:400px;height:300px", ["width:60px;height:40px;margin:5% 10%", "height:40px;padding:2% 5%"])
case("percent-margin-column-auto-height", ["css:flex-basis#auto"], "display:flex;flex-direction:column;width:400px", ["width:60px;height:40px;margin:5% 10%", "height:40px;padding:2% 5%"])
case("percent-margin-column-wrap", ["css:flex-basis#auto"], "display:flex;flex-flow:column wrap;width:400px;height:100px", ["width:60px;height:40px;margin:2% 5%", "width:60px;height:40px;margin:2% 5%", "width:60px;height:40px;margin:2% 5%"])
case("percent-margin-column-auto-margin", ["css:flex-basis#auto"], "display:flex;flex-direction:column;width:400px;height:300px", ["width:60px;height:40px;margin:3% auto", "width:60px;height:40px;margin-top:auto;margin-left:7%"])
case("percent-min-max-column", ["css:flex-shrink#min-content-floor"], "display:flex;flex-direction:column;width:400px;height:300px", ["flex:1;min-height:50%", "flex:1;max-height:10%", "flex:1;min-width:50%;max-width:80%"])
case("percent-min-max-row", ["css:flex-shrink#min-content-floor"], "display:flex;width:400px;height:300px", ["flex:1;min-width:50%", "flex:1;max-width:10%", "flex:1;min-height:50%;max-height:80%"])


def render(c):
    probes = c["probes"]
    meta = {"id": "flex." + c["name"], "title": c["title"], "kind": "layout", "features": c["feats"] + (["html:div"] if False else []), "probes": probes,
            "styles": c["styles"], "wpt": None, "viewport": {"w": c["viewport"][0], "h": c["viewport"][1], "dpr": 1}}
    if c["outer"]:
        body = c["outer"]
    else:
        inner = "".join(f'<div id="i{i+1}" style="{s}"></div>' if not s.startswith("<") else s for i, s in enumerate(c["items"]))
        if c["text"]:
            inner = "".join(f'<div id="i{i+1}" style="{s}">{["Hello", "Big text", "Medium"][i % 3]}</div>' for i, s in enumerate(c["items"]))
        body = f'<div id="c" style="{c["container"]}">{inner}</div>'
    colors = "".join(f"    #c > :nth-child({i + 1}) {{ background: {col}; }}\n" for i, col in enumerate(PALETTE))
    html = f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{meta['id']}</title>
<script type="application/json" id="kweb-case">
{json.dumps(meta, indent=2)}
</script>
<style>
{FONTS if c['text'] else ''}    body {{ margin: 0; }}
    #c {{ background: #eee; }}
{colors}    {c['css']}
</style>
</head>
<body>
{body}
</body>
</html>
"""
    return html


OUT.mkdir(parents=True, exist_ok=True)
for f in OUT.glob("*.case.html"):
    f.unlink()
seen = set()
for c in CASES:
    assert c["name"] not in seen, c["name"]
    seen.add(c["name"])
    (OUT / f"{c['name']}.case.html").write_text(render(c), encoding="utf-8")

# behaviours of the flex features: every behaviour needs a passing case before the feature is 'supported'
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
