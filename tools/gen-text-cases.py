#!/usr/bin/env python3
"""Generates the text and inline conformance cases (prompt 10). Expected results come from Chromium in CI, never from here."""
import json, pathlib

root = pathlib.Path(__file__).resolve().parent.parent / "tests/conformance/cases"
FACES = "\n".join(
    f'    @font-face {{ font-family: "{f}"; src: url("../../fonts/{n}.ttf") format("truetype"); font-weight: {w}; font-style: {s}; font-display: block; }}'
    for f, n, w, s in [("Noto Sans", "NotoSans-Regular", 400, "normal"), ("Noto Sans", "NotoSans-Bold", 700, "normal"),
                       ("Noto Sans", "NotoSans-Italic", 400, "italic"), ("Noto Sans Mono", "NotoSansMono-Regular", 400, "normal")])
P = "The quick brown fox jumps over the lazy dog, and the five boxing wizards jump quickly."
count = 0

def case(group, name, body, css="", probes=None, features=(), width=400):
    global count
    cid = f"{group}.{name.replace('_', '.')}"
    meta = {"id": cid, "title": cid, "kind": "mixed", "features": list(features), "probes": probes or ["#p", "#p span"],
            "styles": ["font-size", "line-height"], "wpt": None, "viewport": {"w": width, "h": 300, "dpr": 1}}
    (root / group).mkdir(parents=True, exist_ok=True)
    (root / group / f"{name.replace('_', '-')}.case.html").write_text(f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>{cid}</title>
<script type="application/json" id="kweb-case">
{json.dumps(meta, indent=2)}
</script>
<style>
{FACES}
    body {{ margin: 8px; font-family: "Noto Sans"; font-size: 16px; line-height: 24px; color: #111; }}
    p {{ margin: 0 0 8px; }}
    {css}
</style>
</head>
<body>
{body}
</body>
</html>
""")
    count += 1

def para(text, css="", width=180):
    return f'<p id="p" style="width:{width}px;{css}">{text}</p>'

T = lambda name, body, features, **kw: case("text", name, body, features=features, **kw)
I = lambda name, body, features, **kw: case("inline", name, body, features=features, **kw)

# wrapping at every white-space value
WS = "  Alpha   beta\n   gamma\tdelta    epsilon zeta eta theta iota kappa  \n lambda  "
for v in ["normal", "nowrap", "pre", "pre-wrap", "pre-line", "break-spaces"]:
    T(f"white-space_{v}", para(f"<span>{WS}</span>", f"white-space:{v}"), [f"css:white-space#{v}"])
T("white-space_across-elements", para("<span>one </span> <span> two </span>\n<span> three</span> "), ["css:white-space#normal"])
T("white-space_tab-size", para("<span>a\tbb\tccc\tdddddddd\te</span>", "white-space:pre;tab-size:4", 300), ["css:tab-size#integer"])
T("white-space_trailing-hang", para("<span>aaaaaaaa          bbbbbbbb</span>", "white-space:pre-wrap;text-align:right", 100), ["css:white-space#pre-wrap"])
# line breaking
LONG = "Supercalifragilisticexpialidocious antidisestablishmentarianism"
for prop, v in [("word-break", "normal"), ("word-break", "break-all"), ("word-break", "keep-all"), ("overflow-wrap", "break-word"), ("overflow-wrap", "anywhere"), ("line-break", "anywhere")]:
    T(f"{prop}_{v}", para(f"<span>{LONG} short words</span>", f"{prop}:{v}", 120), [f"css:{prop}#{v}"])
T("break_hyphen-and-punctuation", para("<span>well-known state-of-the-art items (see also: a/b, 10-20, $1,000.50) e.g. yes?no!</span>", width=90), ["css:line-break#auto"])
T("break_soft-hyphen", para("<span>extra\u00adordinary hyphen\u00adation exam\u00adple</span>", width=90), ["css:hyphens#manual"])
T("break_hyphens-none", para("<span>extra\u00adordinary hyphen\u00adation</span>", "hyphens:none", 90), ["css:hyphens#none"])
T("break_br-wbr", para("<span>first<br>second<br><br>fourth verylong<wbr>joinedword</span>", width=100), ["html:br", "html:wbr"])
T("break_nbsp", para("<span>one&nbsp;two&nbsp;three four&nbsp;five six</span>", width=100), ["html:p"])
T("wrap_nowrap", para(f"<span>{P}</span>", "text-wrap:nowrap"), ["css:text-wrap#nowrap"])
T("wrap_balance", para("<span>Balanced headlines look much nicer than ragged ones do</span>", "text-wrap:balance", 240), ["css:text-wrap#balance"])
# alignment
for v in ["left", "right", "center", "justify", "start", "end"]:
    T(f"align_{v}", para(f"<span>{P}</span>", f"text-align:{v}"), [f"css:text-align#{v}"])
T("align_last-center", para(f"<span>{P}</span>", "text-align:justify;text-align-last:center"), ["css:text-align-last#center"])
T("indent_length", para(f"<span>{P}</span>", "text-indent:32px"), ["css:text-indent#length"])
T("indent_percent", para(f"<span>{P}</span>", "text-indent:25%"), ["css:text-indent#percentage"])
T("indent_hanging", para(f"<span>{P}</span>", "text-indent:24px hanging"), ["css:text-indent#hanging"])
T("indent_each-line", para("<span>first line of text here<br>second paragraph line wraps too</span>", "text-indent:24px each-line"), ["css:text-indent#each-line"])
# spacing and transforms
T("spacing_letter", para(f"<span>{P}</span>", "letter-spacing:2px"), ["css:letter-spacing#length"])
T("spacing_word", para(f"<span>{P}</span>", "word-spacing:6px"), ["css:word-spacing#length"])
for v in ["uppercase", "lowercase", "capitalize"]:
    T(f"transform_{v}", para("<span>hELLO wORLD (quoted) straße istanbul</span>", f"text-transform:{v}", 200), [f"css:text-transform#{v}"])
T("transform_turkish", '<p id="p" lang="tr" style="text-transform:uppercase"><span>istanbul diyarbakır</span></p>', ["css:text-transform#uppercase"])
# decoration and painting
for v in ["underline", "overline", "line-through"]:
    T(f"decoration_{v}", para("<span>Decorated jumping glyphs</span>", f"text-decoration:{v};width:220px", 220), [f"css:text-decoration-line#{v}"])
for v in ["double", "dotted", "dashed", "wavy"]:
    T(f"decoration_style-{v}", para("<span>Decorated text</span>", f"text-decoration:underline {v} #c00"), [f"css:text-decoration-style#{v}"])
T("decoration_thickness-offset", para("<span>Thick underline</span>", "text-decoration:underline;text-decoration-thickness:4px;text-underline-offset:4px"), ["css:text-decoration-thickness#length", "css:text-underline-offset#length"])
T("shadow_basic", para("<span>Shadowed text</span>", "text-shadow:2px 2px 0 #f80;font-size:24px"), ["css:text-shadow#offset"])
T("stroke_basic", para("<span>Stroked</span>", "-webkit-text-stroke:1px #06c;font-size:32px;line-height:40px"), ["css:-webkit-text-stroke#width"])
T("overflow_ellipsis", para(f"<span>{P}</span>", "white-space:nowrap;overflow:hidden;text-overflow:ellipsis"), ["css:text-overflow#ellipsis"])
T("overflow_clip", para(f"<span>{P}</span>", "white-space:nowrap;overflow:hidden;text-overflow:clip"), ["css:text-overflow#clip"])
T("overflow_line-clamp", para(f"<span>{P}</span>", "display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden", 160), ["css:-webkit-line-clamp#integer"], probes=["#p"])
# fonts and metrics
for size in [10, 13, 16, 19, 24, 33, 48]:
    T(f"metrics_normal-{size}", para(f"<span>Hgxp {size}</span>", f"font-size:{size}px;line-height:normal", 300), ["css:line-height#normal"])
T("metrics_mono-normal", para("<span>mono Hgxp</span>", "font-family:'Noto Sans Mono';line-height:normal", 300), ["css:line-height#normal"])
for v in ["1", "1.5", "200%", "10px"]:
    T(f"line-height_{v.replace('.', '-').replace('%', 'pc')}", para(f"<span>{P}</span>", f"line-height:{v}"), ["css:line-height#number"])
T("font_weight-style", para("<span>regular</span> <span style='font-weight:bold'>bold</span> <span style='font-style:italic'>italic</span>", width=300), ["css:font-weight#keyword", "css:font-style#italic"])
T("font_mixed-families", para("<span>sans <span style=\"font-family:'Noto Sans Mono'\">mono()</span> sans again and more text</span>"), ["css:font-family#family-list"])
T("font_synthetic", para("<span style=\"font-family:'Noto Sans Mono';font-weight:bold;font-style:italic\">synthetic styles</span>", width=300), ["css:font-weight#keyword"])
T("font_kerning-none", para("<span>AVATAR To Wa</span>", "font-kerning:none;font-size:32px;line-height:40px", 300), ["css:font-kerning#none"])

# line-height: normal measures ascent + descent + lineGap of every other bundled face in both engines
for name, fam, extra, file in [("vazirmatn", "Vazir Test", "", "Vazirmatn-Regular"), ("bold", "Noto Sans", "font-weight:bold", None),
                               ("italic", "Noto Sans", "font-style:italic", None), ("liberation", "Lib Test", "", "LiberationSerif-Regular")]:
    face = f'@font-face {{ font-family: "{fam}"; src: url("../../fonts/{file}.ttf"); }}' if file else ""
    case("text", f"metrics_face-{name}", "".join(f'<p id="p{s}" style="font-size:{s}px;line-height:normal"><span>Hgxp fi {s}</span></p>' for s in [11, 16, 27]),
         css=face + f' p {{ font-family: "{fam}"; {extra} }}', probes=["#p11 span", "#p16 span", "#p27 span"], features=["css:line-height#normal"])

# inline boxes
BOX = "span { border: 2px solid #06c; padding: 1px 6px; margin: 0 3px; background: #def; }"
I("box_edges", para("before <span>inline box with edges</span> after", width=300), ["css:padding#length"], css=BOX)
I("box_split-slice", para("before <span>inline box which is long enough to wrap across several lines</span> after"), ["css:box-decoration-break#slice"], css=BOX)
I("box_split-clone", para("before <span>inline box which is long enough to wrap across several lines</span> after"), ["css:box-decoration-break#clone"], css=BOX + " span { -webkit-box-decoration-break: clone; box-decoration-break: clone; }")
I("box_nested", para("a <span>outer <span style='font-size:24px'>inner larger</span> tail</span> end", width=260), ["html:span"], css=BOX)
I("box_empty", para("a<span></span>b <span style='padding:0 10px'></span> c"), ["html:span"], css="span { border: 1px solid red; }")
I("box_mixed-sizes", para("small <span style='font-size:32px'>BIG</span> small <span style='font-size:10px'>tiny</span> text", "line-height:normal", 300), ["css:font-size#length"])
I("box_line-height", para("x <span style='line-height:60px'>tall</span> y<br>next line", width=300), ["css:line-height#length"])
# vertical-align matrix
VA = "span { background: #def; }"
for v in ["baseline", "sub", "super", "text-top", "text-bottom", "middle", "top", "bottom", "6px", "-6px", "50%"]:
    name = v.replace("%", "pc").replace("-6px", "minus").replace("text-", "text")
    I(f"valign_{name}", para(f"Hgx <span style='vertical-align:{v};font-size:12px;line-height:18px'>aligned</span> <span style='font-size:28px;line-height:40px'>Big</span>", width=300), [f"css:vertical-align#{'percentage' if '%' in v else 'length' if 'px' in v else v}"], css=VA)
    I(f"valign_box-{name}", para(f"Hgx <span id='b' style='display:inline-block;width:20px;height:14px;background:#c60;vertical-align:{v}'></span> <span style='font-size:28px;line-height:40px'>Big</span>", width=300), [f"css:vertical-align#{'percentage' if '%' in v else 'length' if 'px' in v else v}"], css=VA, probes=["#p", "#p span"])
I("sub-sup", para("H<sub>2</sub>O and x<sup>2</sup> done", width=300), ["html:sub", "html:sup"], probes=["#p", "#p sub", "#p sup"])
# inline-block
IB = ".b { display: inline-block; border: 1px solid #333; padding: 2px; }"
I("block_shrink", para("text <span class='b'>shrink to fit</span> text", width=300), ["css:display#inline-block"], css=IB)
I("block_wraps-inside", para("t <span class='b'>this inline block has much text that wraps inside it</span> u"), ["css:display#inline-block"], css=IB)
I("block_baseline-last-line", para("base <span class='b' style='width:60px'>one two three</span> base", width=300), ["css:display#inline-block"], css=IB)
I("block_baseline-overflow", para("base <span class='b' style='overflow:hidden'>clip</span> base", width=300), ["css:display#inline-block"], css=IB)
I("block_empty", para("base <span class='b' style='width:30px;height:30px;margin:4px'></span> base", width=300), ["css:display#inline-block"], css=IB)
I("block_min-max-content", "<div id='p' style='width:min-content;background:#eee'><span>several words of varying length</span></div><div id='q' style='width:max-content;background:#ddd'><span>several words of varying length</span></div>", ["css:width#min-content", "css:width#max-content"], probes=["#p", "#q"])
I("block_line-of-many", para("".join(f"<span class='b'>item {i}</span> " for i in range(8)), width=200), ["css:display#inline-block"], css=IB)
# floats
F = ".f { float: left; width: 60px; height: 40px; background: #c60; margin: 2px; } .r { float: right; }"
I("float_left", para(f"<span class='f'></span><span>{P} {P}</span>", width=260), ["css:float#left"], css=F, probes=["#p", "#p span"])
I("float_right", para(f"<span class='f r'></span><span>{P}</span>", width=260), ["css:float#right"], css=F)
I("float_mid-line", para(f"<span>some words first </span><span class='f'></span><span>{P}</span>", width=260), ["css:float#left"], css=F)
# lists, quotes, pseudo
L = "ul, ol { margin: 0; padding-left: 40px; }"
for t in ["disc", "circle", "square", "decimal", "lower-roman"]:
    I(f"list_{t}", f"<ul id='p' style='list-style-type:{t}'><li>first item</li><li>second item</li></ul>", [f"css:list-style-type#{t}"], css=L, probes=["#p", "#p li"])
I("list_inside", "<ul id='p' style='list-style-position:inside'><li>first item wraps onto another line when narrow</li></ul>", ["css:list-style-position#inside"], css=L + " ul { width: 120px; }", probes=["#p", "#p li"])
I("quotes_q", para("He said <q>hello <q>nested</q> there</q>.", width=300), ["html:q"], probes=["#p", "#p q"])
I("decor_propagation", para("under <span style='color:red;font-size:24px'>bigger child</span> line", "text-decoration:underline", 300), ["css:text-decoration-line#underline"])
# ::first-letter, font-size-adjust, locale casing, sub and sup
FL = "p::first-letter { font-size: 32px; color: #c00; }"
I("first-letter_plain", para(f"<span>{P}</span>", width=220), ["css-pseudo-element:first-letter"], css=FL)
I("first-letter_punctuation", para("<span>\u201cQuoted\u201d opening words of a paragraph that wraps.</span>", width=200), ["css-pseudo-element:first-letter"], css=FL)
I("first-letter_float", para(f"<span>{P}</span>", width=220), ["css-pseudo-element:first-letter"], css="p::first-letter { float: left; font-size: 48px; line-height: 48px; margin-right: 4px; }")
I("first-letter_nested", "<div id='p' style='width:200px'><p><span>Nested block text that wraps onto lines.</span></p></div>", ["css-pseudo-element:first-letter"], css="#p::first-letter { font-size: 28px; }")
T("adjust_ex-height", para("<span>Adjusted x-height text</span> and normal text", "font-size-adjust:0.7", 320), ["css:font-size-adjust"])
T("transform_lithuanian", "<p id='p' lang='lt' style='text-transform:lowercase'><span>I\u0300 J\u0303 \u00cc \u00cd \u0128 IX</span></p><p id='q' lang='lt' style='text-transform:uppercase'><span>i\u0307\u0301 j\u0307</span></p>", ["css:text-transform#lowercase"], probes=["#p", "#p span", "#q span"])
I("valign_sub-sup", para("x<sub><span>2</span></sub> + y<sup><span>10</span></sup> = z<sup><sup>3</sup></sup> and water H<sub>2</sub>O", width=160), ["html:sub", "html:sup"])
# text-emphasis: the marks make room for themselves (css-text-decor-4 3.4)
E = "p { text-emphasis: filled circle #c00; }"
THREE = "<span>Emphasised words that wrap onto several lines of text</span>"
T("emphasis_over", para(THREE), ["css:text-emphasis-style"], css=E)
T("emphasis_normal-height", para(THREE, "line-height:normal"), ["css:text-emphasis-style"], css=E)
T("emphasis_under", para(THREE, "text-emphasis-position:under right"), ["css:text-emphasis-position"], css=E)
T("emphasis_roomy", para(THREE, "line-height:40px"), ["css:text-emphasis-style"], css=E)
T("emphasis_partial-line", para("plain words first and then <span style='text-emphasis:filled circle'>marked words</span> and plain words again after them", "line-height:20px"), ["css:text-emphasis-style"])
T("decoration_position-under", para("<span>Underlined gypsy quay</span>", "text-decoration:underline;text-underline-position:under"), ["css:text-underline-position"])
T("decoration_thick", para("<span>Thick decoration line</span>", "text-decoration:underline double #06c;text-decoration-thickness:4px"), ["css:text-decoration-thickness"])
T("decoration_combined", para("<span style='text-decoration:line-through #c00'>both lines here</span>", "text-decoration:underline overline #06c"), ["css:text-decoration-line#overline"])
# block alignment of <center> and text-align: -webkit-*, empty inlines, default summary, styled markers
C = ".b { width: 100px; height: 20px; background: #9cf; }"
I("center_element", "<center id='p'><div class='b'></div><div class='b' style='margin-left:10px'></div>text</center>", ["html:center"], css=C, probes=["#p", "#p div"])
I("center_webkit-right", "<div id='p' style='text-align:-webkit-right;width:300px'><div class='b'></div><div class='b' style='width:400px'></div><div class='b' style='margin-right:auto'></div></div>", ["css:text-align"], css=C, probes=["#p", "#p div"])
I("empty_only", "<div id='p'><span></span></div><div id='q'>next <span></span> line</div>", ["css:display"], probes=["#p", "#p span", "#q span"])
I("details_default-summary", "<details id='p'><p>hidden</p></details><details id='q' open><p>shown</p></details>", ["html:details"], probes=["#p", "#q", "#q p"])
L2 = "ul { margin: 0 0 8px; padding-left: 40px; } li::marker { color: #c00; font-size: 24px; }"
I("marker_styled", "<ul id='p' style='list-style-type:decimal'><li>first item</li><li>second item</li></ul>", ["css-pseudo-element:marker"], css=L2, probes=["#p", "#p li"])
print(count, "cases")
