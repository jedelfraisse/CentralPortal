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

    return { wrap, lines, block };
})();
