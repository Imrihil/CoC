// The arrows at the foot of the history take it to the newest line or back to the start of the game. Whether there is
// anywhere to go only the page knows, so the arrows are shown and hidden here.
let waiting = false;

// what an arrow moves: the panel, and in the folded history also the lines, which then scroll on their own
const boxes = arrow => [arrow.closest('.field-panel'), arrow.closest('.history.short')?.querySelector('.history-body')]
    .filter(Boolean);

const showArrows = () => {
    waiting = false;
    for (const arrow of document.querySelectorAll('[data-history-jump]')) {
        let scrolls = false;
        let can = false;
        for (const box of boxes(arrow)) {
            const below = box.scrollHeight - box.clientHeight;
            const left = arrow.dataset.historyJump === 'top' ? box.scrollTop : below - box.scrollTop;
            // a fraction of a pixel is left over where the window is zoomed
            scrolls ||= below > 1;
            can ||= left > 1;
        }
        arrow.parentElement.classList.toggle('scrolls', scrolls);
        arrow.classList.toggle('can', can);
    }
};

// a timer, not an animation frame: a page that is not being drawn gets no frames, and the arrows would wait for one
const showSoon = () => {
    if (!waiting) {
        waiting = true;
        setTimeout(showArrows, 50);
    }
};

document.addEventListener('click', event => {
    const arrow = event.target.closest('[data-history-jump]');
    if (arrow) {
        for (const box of boxes(arrow)) {
            box.scrollTo({ top: arrow.dataset.historyJump === 'top' ? 0 : box.scrollHeight, behavior: 'smooth' });
        }
    }
});

// The card an event's name stands for is shown while the name is pointed at, or has the keyboard or a finger. It is a
// popover, so that the panel does not cut it off, and it goes left of the name where there is room, else under or over
// it, never out of the window.
const tipOf = name => document.getElementById(name.dataset.cardTip);

const showCard = name => {
    const tip = tipOf(name);
    if (!tip || tip.matches(':popover-open')) {
        return;
    }
    tip.showPopover();
    const gap = 8;
    const at = name.getBoundingClientRect();
    const { offsetWidth: width, offsetHeight: height } = tip;
    const fits = (value, size, room) => Math.max(gap, Math.min(value, room - size - gap));
    const beside = at.left - width - gap;
    const under = at.bottom + gap + height <= window.innerHeight;
    tip.style.left = `${beside >= gap ? beside : fits(at.left, width, window.innerWidth)}px`;
    tip.style.top = beside >= gap
        ? `${fits(at.top - gap, height, window.innerHeight)}px`
        : `${fits(under ? at.bottom + gap : at.top - height - gap, height, window.innerHeight)}px`;
};

for (const [type, shows] of [['mouseover', true], ['focusin', true], ['mouseout', false], ['focusout', false]]) {
    document.addEventListener(type, event => {
        const name = event.target.closest?.('[data-card-tip]');
        if (!name || name.contains(event.relatedTarget)) {
            return;
        }
        if (shows) {
            showCard(name);
        } else {
            tipOf(name)?.hidePopover();
        }
    });
}

// what a card was shown beside may scroll away from it
document.addEventListener('scroll', event => {
    if (!event.target.closest?.('.card-tip')) {
        document.querySelectorAll('.card-tip:popover-open').forEach(tip => tip.hidePopover());
    }
}, true);

// a new line is what the folded history is there to show: it goes back to the top
new MutationObserver(changes => {
    for (const change of changes) {
        const lines = change.target.closest?.('.history.short .history-body');
        if (lines && [...change.addedNodes].some(node => node.nodeType === Node.ELEMENT_NODE)) {
            lines.scrollTop = 0;
        }
    }
}).observe(document.documentElement, { childList: true, subtree: true });

// scrolling, a window of another size, a new line or a panel folded out: each may change what the arrows can do
document.addEventListener('scroll', showSoon, true);
window.addEventListener('resize', showSoon);
new MutationObserver(showSoon).observe(document.documentElement,
    { childList: true, subtree: true, attributeFilter: ['class', 'hidden', 'style'] });
showSoon();
