// Right arrow in an empty text box fills in its example (the placeholder),
// so "VA", "2026-2027" or "(757) 555-0123" can be accepted with one key.
// Only real examples are filled: placeholders that are instructions
// ("Leave blank to…", "Search by…", sentences ending in ".") or unfinished
// ("https://...") are skipped, as are search and password boxes. "e.g. X"
// fills just X. A box can opt out with data-no-fill. Fires input and change
// so Blazor's @bind picks the value up either way.
(function () {
    const skipTypes = new Set(['search', 'password', 'hidden', 'checkbox', 'radio', 'file', 'color', 'range', 'date', 'time', 'datetime-local', 'month', 'week']);

    function exampleFrom(placeholder) {
        let text = (placeholder || '').trim();
        if (!text) return null;
        const eg = text.match(/\be\.g\.\s*(.+)$/i);
        if (eg) return eg[1].trim() || null;
        if (/^(\((optional|required)|leave blank|optional|search|how |shown |enter |type )/i.test(text)) return null;
        if (/(\.\.\.|…)$/.test(text)) return null;
        if (/[.!?]$/.test(text)) return null;
        return text;
    }

    document.addEventListener('keydown', function (e) {
        if (e.key !== 'ArrowRight' || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;
        const el = e.target;
        const isInput = el instanceof HTMLInputElement;
        if (!isInput && !(el instanceof HTMLTextAreaElement)) return;
        if (el.readOnly || el.disabled || el.value !== '' || el.dataset.noFill !== undefined) return;
        if (isInput && skipTypes.has((el.type || 'text').toLowerCase())) return;

        const example = exampleFrom(el.placeholder);
        if (example === null) return;

        e.preventDefault();
        el.value = example;
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
        try { el.setSelectionRange(el.value.length, el.value.length); } catch { /* number/email boxes don't support it */ }
    }, true);
})();
