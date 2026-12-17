// Tabs in page text (PageMarkdown's "::::tabs" blocks): the page's HTML has every tab's
// name as a heading over its text, which reads fine without script; this turns each
// group into WAI-ARIA tabs. Left/Right/Home/End move between tabs, Tab moves into the
// panel. The tab last opened on a page is remembered on this device, and a link to
// something inside a tab opens that tab. Pages are drawn by Blazor, so new groups are
// picked up as they appear.
(function () {
    const KEY = 'cp-tabs';

    function remembered() {
        try { return JSON.parse(localStorage.getItem(KEY) || '{}') || {}; } catch { return {}; }
    }

    function remember(group, panel) {
        try {
            const all = remembered();
            all[location.pathname + '#' + group.id] = panel.id;
            localStorage.setItem(KEY, JSON.stringify(all));
        } catch { }
    }

    function select(group, index, focus, save) {
        const tabs = group._tabs, panels = group._panels;
        tabs.forEach((tab, i) => {
            const on = i === index;
            tab.setAttribute('aria-selected', on ? 'true' : 'false');
            tab.tabIndex = on ? 0 : -1;
            panels[i].hidden = !on;
        });
        if (focus) tabs[index].focus();
        if (save) remember(group, panels[index]);
    }

    function enhance(group) {
        const panels = Array.from(group.children).filter(el => el.classList.contains('page-tab'));
        group.dataset.ready = '1';
        if (panels.length === 0) return;

        const list = document.createElement('div');
        list.className = 'page-tablist';
        list.setAttribute('role', 'tablist');
        const tabs = panels.map(panel => {
            const title = panel.querySelector(':scope > .page-tab-title');
            const tab = document.createElement('button');
            tab.type = 'button';
            tab.className = 'page-tab-btn';
            tab.id = panel.id + '-tab';
            tab.setAttribute('role', 'tab');
            tab.setAttribute('aria-controls', panel.id);
            tab.textContent = title ? title.textContent : '';
            if (title) title.hidden = true;
            panel.setAttribute('role', 'tabpanel');
            panel.setAttribute('aria-labelledby', tab.id);
            panel.tabIndex = 0;
            list.appendChild(tab);
            return tab;
        });
        group.insertBefore(list, panels[0]);
        group._tabs = tabs;
        group._panels = panels;

        list.addEventListener('click', e => {
            const i = tabs.indexOf(e.target.closest('[role=tab]'));
            if (i >= 0) select(group, i, false, true);
        });
        list.addEventListener('keydown', e => {
            const at = tabs.indexOf(document.activeElement);
            if (at < 0) return;
            const to = { ArrowRight: at + 1, ArrowLeft: at - 1, Home: 0, End: tabs.length - 1 }[e.key];
            if (to === undefined) return;
            e.preventDefault();
            select(group, (to + tabs.length) % tabs.length, true, true);
        });

        // A link to something inside a tab wins; else the tab opened last time; else the first.
        let start = panels.findIndex(p => location.hash.length > 1 && p.querySelector(':scope ' + safeHash()) || p.id === location.hash.slice(1));
        if (start < 0) start = panels.findIndex(p => p.id === remembered()[location.pathname + '#' + group.id]);
        select(group, Math.max(0, start), false, false);
    }

    function safeHash() {
        try { return location.hash.length > 1 ? '#' + CSS.escape(decodeURIComponent(location.hash.slice(1))) : ':not(*)'; }
        catch { return ':not(*)'; }
    }

    function scan() {
        document.querySelectorAll('.page-tabs:not([data-ready])').forEach(enhance);
    }

    // Following a link to something inside a closed tab opens it.
    window.addEventListener('hashchange', () => {
        document.querySelectorAll('.page-tabs[data-ready]').forEach(group => {
            if (!group._panels) return;
            const i = group._panels.findIndex(p => p.id === location.hash.slice(1) || p.querySelector(':scope ' + safeHash()));
            if (i >= 0) select(group, i, false, false);
        });
    });

    new MutationObserver(scan).observe(document.documentElement, { childList: true, subtree: true });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', scan);
    else scan();
})();
