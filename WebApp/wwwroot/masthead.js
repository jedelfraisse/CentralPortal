// Site admin → Branding: how many lines of the group's name a masthead
// preview cuts short ("…"), once its logos have loaded (they take room).
window.cpMasthead = {
    cutLines: async function (el) {
        if (!el) return 0;
        await Promise.all([...el.querySelectorAll('img')].map(img =>
            img.complete ? null : new Promise(r => { img.onload = img.onerror = r; })));
        return [...el.querySelectorAll('.unit-site-name-line')]
            .filter(line => line.scrollWidth > line.clientWidth + 1).length;
    }
};
