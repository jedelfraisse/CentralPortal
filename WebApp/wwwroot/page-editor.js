// The page editor's toolbar (Site admin → Menu & pages → a page): puts simple
// formatting into the text box at the cursor, around what's selected, then
// fires change so Blazor's @bind picks the new text up.
window.pageEditor = (function () {
    function box(id) { return document.getElementById(id); }

    function done(el, start, end) {
        el.focus();
        el.setSelectionRange(start, end);
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
    }

    // Around the selection: **bold**, [text](link). "sample" fills an empty selection.
    function wrap(id, before, after, sample) {
        const el = box(id);
        if (!el) return;
        const s = el.selectionStart, e = el.selectionEnd;
        const text = el.value.slice(s, e) || sample;
        el.value = el.value.slice(0, s) + before + text + after + el.value.slice(e);
        done(el, s + before.length, s + before.length + text.length);
    }

    // At the start of each selected line: "# " for a heading, "- " for a list.
    function lines(id, prefix, sample) {
        const el = box(id);
        if (!el) return;
        let s = el.selectionStart, e = el.selectionEnd;
        s = el.value.lastIndexOf('\n', s - 1) + 1;
        const chosen = el.value.slice(s, e).trim() ? el.value.slice(s, e) : sample;
        const text = chosen.split('\n').map(l => l.startsWith(prefix) ? l : prefix + l).join('\n');
        el.value = el.value.slice(0, s) + text + el.value.slice(Math.max(e, s));
        // A new line selects just its sample, so typing replaces "Heading", not "# ".
        if (chosen === sample) done(el, s + prefix.length, s + text.length);
        else done(el, s, s + text.length);
    }

    // A block on its own lines at the cursor: a picture, or a button (a link alone on its line).
    function block(id, text) {
        const el = box(id);
        if (!el) return;
        const s = el.selectionEnd;
        const before = el.value.slice(0, s), after = el.value.slice(s);
        const lead = before === '' || before.endsWith('\n\n') ? '' : (before.endsWith('\n') ? '\n' : '\n\n');
        const tail = after.startsWith('\n\n') ? '' : (after.startsWith('\n') ? '\n' : '\n\n');
        el.value = before + lead + text + tail + after;
        const at = before.length + lead.length;
        done(el, at, at + text.length);
    }

    // Indent (or outdent) the selected lines by two spaces: a list item
    // indented under another becomes its sub-item.
    function indent(id, outdent) {
        const el = box(id);
        if (!el) return;
        const v = el.value;
        const s0 = el.selectionStart, e0 = el.selectionEnd;
        const s = v.lastIndexOf('\n', s0 - 1) + 1;
        let e = v.indexOf('\n', e0 > s0 && v[e0 - 1] === '\n' ? e0 - 1 : e0);
        if (e < 0) e = v.length;
        const many = v.slice(s, e).includes('\n');
        let first = 0, total = 0;
        const text = v.slice(s, e).split('\n').map((l, i) => {
            let change;
            if (outdent) {
                const cut = l.startsWith('\t') ? 1 : (l.match(/^ {1,2}/) || [''])[0].length;
                change = -cut;
                l = l.slice(cut);
            } else if (many && l.trim() === '') {
                change = 0;
            } else {
                change = 2;
                l = '  ' + l;
            }
            if (i === 0) first = change;
            total += change;
            return l;
        }).join('\n');
        el.value = v.slice(0, s) + text + v.slice(e);
        if (s0 === e0) {
            const at = Math.max(s, s0 + first);
            done(el, at, at);
        } else {
            done(el, Math.max(s, s0 + first), e0 + total);
        }
    }

    // In the text box, Tab indents and Shift+Tab outdents instead of leaving
    // it. Esc, then Tab, leaves as usual, so keyboard users never get stuck.
    let released = false;
    document.addEventListener('keydown', ev => {
        const el = ev.target;
        if (!el || el.tagName !== 'TEXTAREA' || !el.hasAttribute('data-tab-indents')) return;
        if (ev.key === 'Escape') { released = true; return; }
        if (ev.key !== 'Tab' || released || ev.ctrlKey || ev.altKey || ev.metaKey) { released = false; return; }
        ev.preventDefault();
        indent(el.id, ev.shiftKey);
    });

    return { wrap, lines, block, indent };
})();
