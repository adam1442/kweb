#!/usr/bin/env python3
"""Generates tests/conformance/cases/ua/<element>.case.html: one case per HTML element of docs/support-matrix/features.json.
Each case compares computed values of the element with Chromium (kweb side: Kweb.Style.Tests.UaChromiumReferenceTests)."""
import json, os, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
data = json.load(open(os.path.join(root, 'docs/support-matrix/features.json')))
rows = data['features'] if isinstance(data, dict) else data
elements = sorted(r['name'] for r in rows if r['id'].startswith('html:'))
# Elements that cannot be put into a normal body (the parser would move or drop them): no case, listed in docs/decisions/0025.
SKIP = {'html', 'body', 'head'}  # hand-written cases (probe html/body/head)
CONTEXT = {
    'li': '<ul>{}</ul>', 'dt': '<dl>{}</dl>', 'dd': '<dl>{}</dl>',
    'td': '<table><tbody><tr>{}</tr></tbody></table>', 'th': '<table><tbody><tr>{}</tr></tbody></table>',
    'tr': '<table><tbody>{}</tbody></table>', 'thead': '<table>{}</table>', 'tbody': '<table>{}</table>', 'tfoot': '<table>{}</table>',
    'caption': '<table>{}</table>', 'colgroup': '<table>{}</table>', 'col': '<table><colgroup>{}</colgroup></table>',
    'option': '<select>{}</select>', 'optgroup': '<select>{}</select>', 'legend': '<fieldset>{}</fieldset>', 'summary': '<details>{}</details>',
    'figcaption': '<figure>{}</figure>', 'rt': '<ruby>x{}</ruby>', 'rp': '<ruby>x{}</ruby>', 'rb': '<ruby>{}</ruby>', 'rtc': '<ruby>{}</ruby>',
    'source': '<video>{}</video>', 'track': '<video>{}</video>', 'area': '<map>{}</map>', 'param': '<object>{}</object>',
    'menuitem': '<menu>{}</menu>', 'dialog': '{}',
}
VOID = {'area', 'base', 'basefont', 'bgsound', 'br', 'col', 'embed', 'frame', 'hr', 'img', 'input', 'keygen', 'link', 'meta', 'param', 'source', 'track', 'wbr', 'spacer'}
HEAD = {'base', 'link', 'meta', 'title', 'style', 'script', 'noscript', 'template', 'basefont', 'bgsound', 'noframes'}
STYLES = ['display', 'position', 'float', 'margin-top', 'margin-right', 'margin-bottom', 'margin-left', 'padding-top', 'padding-right', 'padding-bottom', 'padding-left',
          'border-top-width', 'border-top-style', 'border-top-color', 'border-left-width', 'border-left-style', 'font-size', 'font-weight', 'font-style',
          'color', 'background-color', 'text-align', 'text-decoration-line', 'text-transform', 'text-indent', 'vertical-align', 'white-space', 'list-style-type',
          'list-style-position', 'unicode-bidi', 'direction', 'cursor', 'overflow-x', 'overflow-y', 'box-sizing', 'border-collapse', 'border-spacing',
          'counter-reset', 'counter-increment', 'quotes', 'letter-spacing', 'word-spacing', 'outline-style', 'visibility', 'opacity']
os.makedirs(os.path.join(root, 'tests/conformance/cases/ua'), exist_ok=True)
made = []
for el in elements:
    if el in SKIP:
        continue
    attrs = ' data-p' + (' open' if el == 'dialog' else '') + (' controls' if el in ('audio', 'video') else '') + (' href="#x"' if el in ('a', 'area') else '') + (' type="text"' if el == 'input' else '')
    inner = '' if el in VOID else ('x' if el not in ('table', 'select', 'ul', 'ol', 'menu', 'dl', 'details', 'fieldset', 'ruby', 'map', 'object', 'video', 'audio', 'figure', 'colgroup', 'tr', 'thead', 'tbody', 'tfoot', 'dir', 'datalist', 'optgroup', 'noscript', 'iframe', 'noembed', 'noframes', 'template', 'script', 'style', 'title', 'textarea', 'xmp', 'listing', 'plaintext') else '')
    if el in ('script', 'style', 'title', 'textarea', 'xmp', 'listing', 'plaintext', 'iframe', 'noembed', 'noframes'):
        inner = ''
    if el == 'marquee':
        inner = ''  # a marquee scrolls its content by itself, so captures of the text would not be deterministic
    tag = f'<{el}{attrs}>' if el in VOID else f'<{el}{attrs}>{inner}</{el}>'
    if el == 'plaintext':
        tag = f'<{el}{attrs}>'
    fragment = CONTEXT.get(el, '{}').format(tag)
    if el == 'a':
        fragment = tag
    head = fragment if el in HEAD else ''
    body = '' if el in HEAD else fragment
    meta = {'id': f'ua.{el}', 'title': f'UA style of <{el}>', 'kind': 'style', 'features': [f'html:{el}'], 'probes': ['[data-p]'], 'styles': STYLES,
            'wpt': None, 'animations': True, 'viewport': {'w': 400, 'h': 300, 'dpr': 1}}
    doc = ('<!doctype html>\n<html lang="en">\n<head>\n<meta charset="utf-8">\n<title>ua.' + el + '</title>\n<script type="application/json" id="kweb-case">\n'
           + json.dumps(meta, indent=2) + '\n</script>\n' + head + '\n</head>\n<body>\n' + body + '\n</body>\n</html>\n')
    if el in ('frame', 'frameset'):
        # Frames only exist in a frameset document, which has no body element.
        inner_frame = '<frame data-p>' if el == 'frame' else '<frame>'
        attribute = ' data-p' if el == 'frameset' else ''
        doc = doc[:doc.index('<body>')] + f'<frameset{attribute}>{inner_frame}</frameset>\n</html>\n'
    if el == 'noscript':
        doc = doc.replace('<noscript data-p>', '<noscript data-p>')
    open(os.path.join(root, f'tests/conformance/cases/ua/{el}.case.html'), 'w').write(doc)
    made.append(el)
print(len(made), 'cases;', 'skipped:', sorted(SKIP & set(elements)))
