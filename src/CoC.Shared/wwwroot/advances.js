// An icon under the board stands for a part of it: the board is scrolled to that part, within itself only.
window.cocAdvances = {
    show(part) {
        const board = document.getElementById('advance-board');
        const target = board?.querySelector(part);
        if (target) {
            // down to it in a low window, and sideways to it in a narrow one
            const to = target.getBoundingClientRect();
            const from = board.getBoundingClientRect();
            board.scrollBy(to.left - from.left, to.top - from.top);
        }
    }
};

// An advance's tile scrolls to show the rest of what it does. Once the pointer or the focus leaves it, it is back at
// its name. Listened for on the list item too, as a button that is disabled may stay silent. A triangle over a tile
// (edges.js) counts as the tile it tells about, though it lies elsewhere.
for (const left of ['pointerout', 'focusout']) {
    document.addEventListener(left, event => {
        const of = element => element?.box ?? element;
        const item = of(event.target).closest?.('.advance-board li, .ibo-overlay li');
        if (item && !item.contains(of(event.relatedTarget))) {
            const scroll = item.querySelector('.advance-scroll');
            if (scroll) {
                scroll.scrollTop = 0;
            }
        }
    });
}
