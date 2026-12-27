// Runs INSIDE the page (serialised by Playwright's page.evaluate). It must stay self-contained:
// no imports, no references to outer variables. Output format: tests/conformance/schema/result.schema.json.
export function extractInPage(meta) {
  const r4 = (v) => Math.round(v * 10000) / 10000;
  const rect = (r) => ({ x: r4(r.x), y: r4(r.y), w: r4(r.width), h: r4(r.height) });
  const isSpace = (ch) => /\s/u.test(ch);

  // Per-line text fragments: one Range per code point; fragments split when the vertical position
  // moves by more than half a glyph box. Whitespace-only rects are not part of the fragment rect, and the
  // fragment text is trimmed, so collapsed/trailing white space cannot create engine-specific noise.
  function textFragments(root) {
    const fragments = [];
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    const range = document.createRange();
    let nodeIndex = 0;
    for (let node = walker.nextNode(); node; node = walker.nextNode(), nodeIndex++) {
      const data = node.data;
      let cur = null;
      const flush = () => {
        if (cur && cur.visible) {
          fragments.push({ node: cur.node, text: cur.text.trim(), rect: rect({ x: cur.l, y: cur.t, width: cur.r - cur.l, height: cur.b - cur.t }) });
        }
        cur = null;
      };
      for (let i = 0; i < data.length; ) {
        const cp = data.codePointAt(i);
        const len = cp > 0xffff ? 2 : 1;
        const ch = data.slice(i, i + len);
        range.setStart(node, i);
        range.setEnd(node, i + len);
        const rects = range.getClientRects();
        i += len;
        if (rects.length === 0) continue; // collapsed white space generates no box
        const q = rects[0];
        if (cur && Math.abs(q.top - cur.t0) > q.height / 2) flush();
        if (!cur) cur = { node: nodeIndex, text: '', l: 0, t: 0, r: 0, b: 0, t0: q.top, visible: false };
        cur.text += ch;
        if (!isSpace(ch) && q.width > 0) {
          if (!cur.visible) { cur.l = q.left; cur.t = q.top; cur.r = q.right; cur.b = q.bottom; cur.visible = true; }
          else { cur.l = Math.min(cur.l, q.left); cur.t = Math.min(cur.t, q.top); cur.r = Math.max(cur.r, q.right); cur.b = Math.max(cur.b, q.bottom); }
        }
      }
      flush();
    }
    return fragments;
  }

  const probes = meta.probes.map((selector) => {
    const nodes = Array.from(document.querySelectorAll(selector));
    const elements = nodes.map((el, index) => {
      const cs = getComputedStyle(el);
      const styles = {};
      for (const p of meta.styles) styles[p] = cs.getPropertyValue(p);
      const clientRects = Array.from(el.getClientRects()).map(rect);
      const html = el instanceof HTMLElement ? el : null;
      return {
        index,
        tag: el.localName,
        hasBox: clientRects.length > 0,
        rect: rect(el.getBoundingClientRect()),
        clientRects,
        offset: html ? { width: html.offsetWidth, height: html.offsetHeight, left: html.offsetLeft, top: html.offsetTop } : null,
        client: { width: el.clientWidth, height: el.clientHeight, left: el.clientLeft, top: el.clientTop },
        scroll: { width: el.scrollWidth, height: el.scrollHeight, left: r4(el.scrollLeft), top: r4(el.scrollTop) },
        styles,
        textFragments: textFragments(el),
      };
    });
    return { selector, elements };
  });
  const de = document.documentElement;
  return { document: { scrollWidth: de.scrollWidth, scrollHeight: de.scrollHeight }, probes };
}
