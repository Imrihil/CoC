// A card icon of the supply bar unfolds the cards with their row brought to the ones of its kind: the first of them at
// the left edge, or as near to it as the row can be scrolled.
window.showCards = (row, kind) => {
    if (!row) {
        return;
    }

    // the kinds in the order they lie in the row; what an event has left in front of the player goes with the events,
    // whatever kind of card it is itself
    const kinds = ['Action', 'Objective', 'Wonder', 'Event'];
    const first = of => row.querySelector(of === 'Event'
        ? '[data-kind="Event"], [data-event]'
        : `[data-kind="${of}"]:not([data-event])`);

    // a kind with no card there is looked for where it would lie: before the cards of the later kinds, or at the end
    const card = kinds.slice(kinds.indexOf(kind)).map(first).find(found => found);
    row.scrollLeft = card
        ? row.scrollLeft + card.getBoundingClientRect().left - row.getBoundingClientRect().left
        : row.scrollWidth;
};

// The card panel is one row scrolled sideways, and a mouse wheel turns up and down only: turned anywhere over the panel
// it moves the row. A card's text too long for its card keeps the wheel for its own scrolling.
document.addEventListener('wheel', event => {
    const panel = event.target.closest?.('.hand-cards');
    const row = panel?.querySelector('.card-row');
    // Ctrl is the zoom of the page, and a wheel or a pad already turned sideways needs no help; with every card in
    // sight there is nothing to move
    if (!row || event.ctrlKey || Math.abs(event.deltaX) > Math.abs(event.deltaY) || row.scrollWidth <= row.clientWidth) {
        return;
    }

    for (let box = event.target; box && box !== row && box !== panel; box = box.parentElement) {
        if (box.scrollHeight > box.clientHeight + 1 && /auto|scroll/.test(getComputedStyle(box).overflowY)) {
            return;
        }
    }

    // a wheel may count in lines or in pages instead of pixels
    const unit = event.deltaMode === 1 ? 40 : event.deltaMode === 2 ? row.clientWidth : 1;
    row.scrollLeft += event.deltaY * unit;
    event.preventDefault();
}, { passive: false });
