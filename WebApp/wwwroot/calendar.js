// The Calendar page (OrganizationPages/Calendar.razor): remembers the last view, the
// weekends switch and the calendars turned off on this device, and gives Google Calendar's keys. A key clicks the
// page's link marked data-cal-key, so Blazor's own navigation does the rest.
window.cpCalendar = {
    load: function () {
        let saved = {};
        try { saved = JSON.parse(localStorage.getItem('cp-calendar') || '{}') || {}; } catch { }
        let hidden = [];
        try { hidden = JSON.parse(localStorage.getItem('cp-calendar-hidden') || '[]') || []; } catch { }
        return {
            view: typeof saved.view === 'string' ? saved.view : null,
            weekends: typeof saved.weekends === 'boolean' ? saved.weekends : null,
            wide: window.matchMedia('(min-width: 768px)').matches,
            hidden: Array.isArray(hidden) ? hidden.filter(function (h) { return typeof h === 'string'; }) : []
        };
    },

    save: function (view, weekends) {
        try { localStorage.setItem('cp-calendar', JSON.stringify({ view: view, weekends: weekends })); } catch { }
    },

    // The calendars this visitor turned off in the view menu.
    saveHidden: function (ids) {
        try { localStorage.setItem('cp-calendar-hidden', JSON.stringify(ids || [])); } catch { }
    },

    listen: function () {
        const keys = { t: 't', l: 'l', w: 'w', m: 'm', ArrowLeft: 'ArrowLeft', ArrowRight: 'ArrowRight' };
        const onKey = function (e) {
            if (e.ctrlKey || e.metaKey || e.altKey || e.defaultPrevented) return;
            const target = e.target;
            if (target && (target.isContentEditable || /^(input|textarea|select)$/i.test(target.tagName))) return;
            if (document.querySelector('.modal.show')) return;   // a pop-up is open
            const key = keys[e.key.length === 1 ? e.key.toLowerCase() : e.key];
            if (!key) return;
            const link = document.querySelector('[data-cal-key="' + key + '"]');
            if (!link) return;
            e.preventDefault();
            link.click();
        };
        document.addEventListener('keydown', onKey);
        return { dispose: function () { document.removeEventListener('keydown', onKey); } };
    }
};
