// The app shows no scrollbar: a small triangle at an edge says something is hidden past that edge. The triangles lie in
// a layer of their own over the page, so they take no room and change nothing in the boxes they tell about.
(() => {
    const boxes = '.map, .sidebar, .field-panel, .advance-board, .advance-scroll, .leader-face, .hand-cards, ' +
        '.card-row, .card-half, .hand-cards .card > .card-face:not(.two-part), .history.short .history-body, ' +
        '.games-menu';
    // the parts pinned to the top and to the foot of a box, which the triangles there stand clear of
    const pinned = [
        ['.sidebar', '.turn-title.keep, section:has(> .field-title)', 'section.actions'],
        ['.field-panel', '.history h2, .history h3', '.history-foot'],
        ['.card-half, .card-face, .leader-face', 'h3, .leader-head', null],
    ];

    // what a triangle says, in the language of the page
    const names = {
        pl: { up: 'Przewiń w górę', down: 'Przewiń w dół', left: 'Przewiń w lewo', right: 'Przewiń w prawo' },
        en: { up: 'Scroll up', down: 'Scroll down', left: 'Scroll left', right: 'Scroll right' },
    };
    const steps = { up: [0, -1], down: [0, 1], left: [-1, 0], right: [1, 0] };

    const layer = document.createElement('div');
    layer.className = 'more-layer';

    // how far the parts stuck to an edge of the box reach into it
    const reach = (box, at, selector, top) => {
        let most = 0;
        for (const part of selector ? box.querySelectorAll(selector) : []) {
            const style = getComputedStyle(part);
            const rect = part.getBoundingClientRect();
            if (style.position !== 'sticky' || !rect.height) {
                continue;
            }

            const gap = top ? rect.top - at.top : at.bottom - rect.bottom;
            const depth = top ? rect.bottom - at.top : at.bottom - rect.top;
            if (gap <= parseFloat(top ? style.top : style.bottom) + 1) {
                most = Math.max(most, depth);
            }
        }

        return most;
    };

    // the triangles a box calls for, where nothing lies over the spot
    const marksOf = (box, marks) => {
        const page = box === document.scrollingElement;
        const below = box.scrollHeight - box.clientHeight;
        const beside = box.scrollWidth - box.clientWidth;
        if ((below <= 1 && beside <= 1) || !box.clientHeight || !box.clientWidth) {
            return;
        }

        const style = getComputedStyle(box);
        const scrollsY = page || /auto|scroll/.test(style.overflowY);
        const scrollsX = page || /auto|scroll/.test(style.overflowX);
        const ways = {
            up: scrollsY && below > 1 && box.scrollTop > 1,
            down: scrollsY && below > 1 && box.scrollTop < below - 1,
            left: scrollsX && beside > 1 && box.scrollLeft > 1,
            right: scrollsX && beside > 1 && box.scrollLeft < beside - 1,
        };
        if (!Object.values(ways).some(can => can)) {
            return;
        }

        const rect = page ? { left: 0, top: 0 } : box.getBoundingClientRect();
        const left = rect.left + box.clientLeft;
        const top = rect.top + box.clientTop;
        const at = { top, bottom: top + box.clientHeight };
        const [, head, foot] = pinned.find(([selector]) => !page && box.matches(selector)) ?? [];
        // an advance's tile is low: its triangles are smaller, at its right end
        const small = !page && box.matches('.advance-scroll');
        const [wide, high] = small ? [10, 6] : [16, 9];
        const middle = small ? left + box.clientWidth - wide : left + (box.clientWidth - wide) / 2;
        const spots = {
            up: () => [middle, top + reach(box, at, head, true), wide, high],
            down: () => [middle, at.bottom - high - reach(box, at, foot, false), wide, high],
            left: () => [left, top + (box.clientHeight - wide) / 2, high, wide],
            right: () => [left + box.clientWidth - high, top + (box.clientHeight - wide) / 2, high, wide],
        };

        for (const [way, can] of Object.entries(ways)) {
            if (!can) {
                continue;
            }

            const [x, y, width, height] = spots[way]();
            const hit = document.elementsFromPoint(x + width / 2, y + height / 2)
                .find(element => !layer.contains(element));
            if (hit && (page || box.contains(hit))) {
                marks.push({ box, way, x, y, small });
            }
        }
    };

    let queued = false;
    const draw = () => {
        queued = false;
        if (!layer.isConnected) {
            document.body.append(layer);
        }

        const marks = [];
        for (const box of [document.scrollingElement, ...document.querySelectorAll(boxes)]) {
            marksOf(box, marks);
        }

        while (layer.children.length > marks.length) {
            layer.lastChild.remove();
        }

        marks.forEach(({ box, way, x, y, small }, index) => {
            const mark = layer.children[index] ?? layer.appendChild(document.createElement('i'));
            mark.className = `more-mark ${way}${small ? ' small' : ''}`;
            mark.title = (document.documentElement.lang === 'en' ? names.en : names.pl)[way];
            mark.style.left = `${x}px`;
            mark.style.top = `${y}px`;
            mark.box = box;
            mark.way = way;
        });
    };

    const soon = () => {
        if (!queued) {
            queued = true;
            requestAnimationFrame(draw);
        }
    };

    // a press goes on by a quarter of the box, and by a line at least
    layer.addEventListener('click', event => {
        const { box, way } = event.target;
        if (box) {
            const style = getComputedStyle(box);
            const line = parseFloat(style.lineHeight) || parseFloat(style.fontSize) * 1.35;
            const [x, y] = steps[way];
            box.scrollBy({
                left: x * Math.max(box.clientWidth / 4, line),
                top: y * Math.max(box.clientHeight / 4, line),
                behavior: 'smooth',
            });
        }
    });

    // the focus stays where it was: what it is on may take its scrolling back once left (advances.js)
    layer.addEventListener('mousedown', event => event.preventDefault());

    // the wheel over a triangle goes to its box; to a box with nothing more above or below it goes sideways
    layer.addEventListener('wheel', event => {
        const { box } = event.target;
        if (box && !event.ctrlKey) {
            const sideways = box.scrollHeight <= box.clientHeight + 1;
            const unit = event.deltaMode === 1 ? 40 : event.deltaMode === 2 ? box.clientWidth : 1;
            box.scrollBy((event.deltaX + (sideways ? event.deltaY : 0)) * unit, sideways ? 0 : event.deltaY * unit);
        }
    }, { passive: true });

    for (const type of ['scroll', 'load', 'toggle', 'transitionend', 'animationend']) {
        document.addEventListener(type, soon, { capture: true, passive: true });
    }

    window.addEventListener('resize', soon);
    document.fonts.ready.then(soon);
    // the panels are drawn and redrawn by the server; what this script does to its own layer does not count
    new MutationObserver(changes => changes.some(change => !layer.contains(change.target)) && soon())
        .observe(document.documentElement, {
            childList: true,
            subtree: true,
            characterData: true,
            attributeFilter: ['class', 'hidden', 'style', 'open'],
        });
    soon();
})();
