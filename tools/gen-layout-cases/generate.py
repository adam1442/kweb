#!/usr/bin/env python3
"""Generates tests/conformance/cases/layout-block/*.html (block layout without text). Expectations come from Chromium."""
import json
import pathlib

OUT = pathlib.Path(__file__).resolve().parents[2] / "tests/conformance/cases/layout-block"
BASE = "html,body{margin:0;padding:0}div{background:rgb(0 0 0 / 10%)}"


def case(name, title, features, css, body, probes=None, styles=("width", "height", "margin-top", "margin-left")):
    ids = []
    for part in body.split('id="')[1:]:
        ids.append("#" + part.split('"')[0])
    meta = {"id": f"layout-block.{name}", "title": title, "kind": "layout", "features": features + ["html:div"],
            "probes": probes or ids, "styles": list(styles), "wpt": None, "viewport": {"w": 400, "h": 300, "dpr": 1}}
    (OUT / f"{name}.html").write_text(
        f'<!doctype html>\n<html lang="en">\n<head>\n<meta charset="utf-8">\n<title>{meta["id"]}</title>\n'
        f'<script type="application/json" id="kweb-case">\n{json.dumps(meta, indent=2)}\n</script>\n'
        f"<style>\n{BASE}\n{css}\n</style>\n</head>\n<body>\n{body}\n</body>\n</html>\n", encoding="utf-8")


def d(ident, style="", inner=""):
    return f'<div id="{ident}" style="{style}">{inner}</div>'


# Margin collapsing matrix: 4 adjoining relations x 6 sign combinations = 24 cases.
PAIRS = {"pos-pos": (20, 30), "pos-neg": (30, -10), "neg-pos": (-10, 30), "neg-neg": (-10, -20), "pos-zero": (25, 0), "equal": (15, 15)}
for key, (a, b) in PAIRS.items():
    top = d("s", "height:40px")
    end = d("n", "height:10px")
    bodies = {
        "sibling": top + d("a", f"height:10px;margin-bottom:{a}px") + d("b", f"height:10px;margin-top:{b}px") + end,
        "first-child": top + d("p", f"margin-top:{a}px", d("c", f"height:10px;margin-top:{b}px")) + end,
        "last-child": top + d("p", f"margin-bottom:{a}px", d("c", f"height:10px;margin-bottom:{b}px")) + end,
        "empty": top + d("e", f"margin-top:{a}px;margin-bottom:{b}px") + end,
    }
    for relation, body in bodies.items():
        case(f"margin-{relation}-{key}", f"Margin collapsing: {relation}, {a}px and {b}px", ["css:margin"], "", body)

LEFT = "float:left;width:60px;height:40px"
RIGHT = "float:right;width:80px;height:60px"
case("float-line-up", "Left and right floats stack towards their sides", ["css:float"], "",
     d("a", LEFT) + d("b", LEFT) + d("x", RIGHT) + d("y", RIGHT))
case("float-wrap-down", "A float that does not fit moves down", ["css:float"], "#c{width:200px}",
     d("c", "", d("a", "float:left;width:120px;height:50px") + d("b", "float:right;width:60px;height:20px") + d("x", "float:left;width:70px;height:20px")))
case("float-margins", "Float margins do not collapse", ["css:float", "css:margin"], "",
     d("s", "height:10px;margin-bottom:10px") + d("a", "float:left;width:30px;height:20px;margin:7px") + d("n", "height:5px;margin-top:4px"))
case("float-clear", "clear:left, right and both", ["css:clear", "css:float"], "",
     d("a", LEFT) + d("x", RIGHT) + d("l", "clear:left;height:5px") + d("r", "clear:right;height:5px") + d("b", "clear:both;height:5px"))
case("float-clearance-margin", "Clearance and a large top margin", ["css:clear", "css:margin"], "",
     d("a", LEFT) + d("s", "height:10px") + d("c", "clear:left;margin-top:10px;height:10px") + d("e", "margin-top:60px;height:10px"))
case("float-clearance-parent", "Clearance separates a child margin from its parent", ["css:clear", "css:margin"], "",
     d("a", LEFT) + d("p", "", d("c", "clear:left;margin-top:20px;height:10px")))
case("float-clearance-empty", "A cleared empty block", ["css:clear", "css:margin"], "",
     d("a", LEFT) + d("p", "", d("e", "clear:left;margin:10px 0 20px")) + d("n", "height:10px;margin-top:5px"))
case("float-shrink-to-fit", "Auto width floats shrink to fit", ["css:float", "css:width"], "",
     d("f", "float:left;padding:3px", d("a", "width:70px;height:5px") + d("b", "float:left;width:40px;height:5px") + d("c", "float:left;width:45px;height:5px")))
case("bfc-flow-root", "flow-root contains floats", ["css:display", "css:float"], "",
     d("r", "display:flow-root;padding:2px", d("a", LEFT)) + d("p", "", d("b", LEFT)) + d("n", "height:5px;clear:both"))
case("bfc-overflow-hidden", "overflow:hidden contains floats and child margins", ["css:overflow", "css:float"], "",
     d("r", "overflow:hidden", d("m", "height:5px;margin:10px 0") + d("a", LEFT)) + d("n", "height:5px"))
case("bfc-beside-float", "Formatting context roots avoid floats", ["css:overflow", "css:float", "css:display"], "",
     d("a", LEFT) + d("b", "overflow:hidden;height:10px") + d("c", "display:flow-root;width:200px;height:10px;margin-left:10px") + d("w", "overflow:hidden;width:380px;height:10px"))
case("width-percent", "Percentage width, margin and padding use the inline size", ["css:width", "css:padding", "css:margin"], "#o{width:240px;height:200px}",
     d("o", "", d("a", "width:50%;margin-left:10%;padding-top:10%;height:10px") + d("b", "width:33.3333%;height:10px;margin-top:5%")),
     styles=("width", "height", "margin-top", "margin-left", "padding-top"))
case("height-percent", "Percentage heights of definite and indefinite blocks", ["css:height"], "#o{height:120px}#u{}",
     d("o", "", d("a", "height:50%") + d("b", "height:25%;min-height:40px")) + d("u", "", d("c", "height:50%")))
case("auto-margins", "Auto margins centre and push", ["css:margin", "css:width"], "div{height:10px}",
     d("a", "width:100px;margin:0 auto") + d("b", "width:100px;margin-left:auto") + d("c", "width:500px;margin:0 auto") + d("m", "max-width:150px;margin:0 auto"))
case("min-max-width", "min-width and max-width", ["css:min-width", "css:max-width"], "div{height:10px}",
     d("a", "max-width:100px") + d("b", "width:10px;min-width:50%") + d("c", "width:100px;min-width:200px;max-width:50px"))
case("min-max-height", "min-height and max-height", ["css:min-height", "css:max-height"], "",
     d("a", "min-height:30px") + d("b", "height:100px;max-height:20px") + d("c", "max-height:15px", d("k", "height:40px")) + d("n", "height:5px"))
case("box-sizing", "box-sizing with padding and border", ["css:box-sizing", "css:padding", "css:border-width"], "div{border:3px solid;padding:7px;width:100px;height:40px}",
     d("a") + d("b", "box-sizing:border-box") + d("c", "box-sizing:border-box;width:5px;height:5px"))
case("aspect-ratio", "aspect-ratio from width and height", ["css:aspect-ratio"], "",
     d("a", "width:100px;aspect-ratio:2/1") + d("b", "height:40px;aspect-ratio:3") + d("c", "width:90px;aspect-ratio:1;padding:5px;box-sizing:border-box") + d("e", "width:90px;aspect-ratio:auto 3/1;padding:5px"))
case("aspect-ratio-content", "aspect-ratio automatic minimum size", ["css:aspect-ratio", "css:overflow"], "div div{height:80px}",
     '<div id="a" style="width:100px;aspect-ratio:2"><div></div></div><div id="b" style="width:100px;aspect-ratio:2;overflow:hidden"><div></div></div>')
ITEMS = '<div style="float:left;width:60px;height:10px"></div><div style="float:left;width:90px;height:10px"></div>'
case("intrinsic-keywords", "min-content, max-content, fit-content and stretch", ["css:width"], "",
     d("a", "width:min-content;overflow:hidden", ITEMS) + d("b", "width:max-content;overflow:hidden", ITEMS)
     + d("c", "width:fit-content;overflow:hidden", ITEMS) + d("e", "width:stretch;margin:0 10px;height:5px"))
case("intrinsic-constraints", "Intrinsic keywords in min-width and max-width", ["css:min-width", "css:max-width"], "",
     d("a", "max-width:max-content;overflow:hidden", ITEMS) + d("b", "width:10px;min-width:min-content;overflow:hidden", ITEMS))
case("overflow-nested", "Nested scroll containers", ["css:overflow"], "",
     d("o", "width:100px;height:80px;overflow:auto;padding:5px", d("i", "height:60px;overflow:hidden", d("c", "height:90px;width:200px")) + d("t", "height:70px")))
case("overflow-scroll", "overflow:scroll reserves scrollbars", ["css:overflow"], "",
     d("o", "width:120px;height:90px;overflow:scroll", d("c", "height:20px")))
case("overflow-visible", "Visible overflow enlarges the scrollable area", ["css:overflow"], "",
     d("o", "width:100px;height:30px", d("c", "width:150px;height:60px")))
case("overflow-viewport", "A tall document gets a viewport scrollbar", ["css:overflow"], "", d("a", "height:500px"))
case("direction-rtl", "Over-constrained and floated blocks in rtl", ["css:direction", "css:float"], "#o{direction:rtl;width:300px}",
     d("o", "", d("a", "width:100px;height:10px") + d("b", "width:100px;height:10px;margin-right:20px") + d("f", "float:inline-start;width:30px;height:10px")))
case("display-contents", "display:contents and none", ["css:display"], "",
     d("o", "padding:4px", '<div style="display:contents">' + d("a", "height:10px") + "</div>" + d("h", "display:none;height:10px") + d("b", "height:10px")))
case("generated-blocks", "Generated block boxes", ["css:content", "css:display"],
     '#a::before,#a::after{content:"";display:block;height:9px;margin:4px 0}', d("a", "border-top:1px solid") + d("n", "height:5px"))
print(len(list(OUT.glob("*.html"))), "cases")
