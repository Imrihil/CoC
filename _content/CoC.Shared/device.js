// What the device asks for beyond the page itself: the zoom it was left at, no reload by a slip, and tooltips for a
// finger, which has no pointer to hover with.
window.cocZoom = {
    // none kept, or no room to keep any, is 0
    get: () => {
        try {
            return Number(localStorage.getItem('coc.zoom')) || 0;
        } catch {
            return 0;
        }
    },
    set: percent => {
        try {
            localStorage.setItem('coc.zoom', percent);
        } catch {
            // the zoom is then forgotten with the page
        }
    },
};

// F5 and Ctrl+R would throw away an action half put together; with Shift, a reload that is meant still works. A pull
// down on a phone is stopped by overscroll-behavior in base.css
document.addEventListener('keydown', event => {
    const reloads = event.key === 'F5' && !event.ctrlKey && !event.shiftKey
        || (event.ctrlKey || event.metaKey) && !event.shiftKey && event.key.toLowerCase() === 'r';
    if (reloads) {
        event.preventDefault();
    }
}, true);

// A finger held on something with a tooltip shows it, and letting go then presses nothing. The bubble stays until the
// next touch, so that it can be read with the finger out of the way.
(() => {
    // a moment before the browser makes a long press of it
    const hold = 450;
    // a finger that has gone further than this is scrolling, not holding
    const slop = 10;
    let timer;
    let from;
    // whether the finger down now is on something with a tooltip, and whether the tooltip has been shown to it
    let armed = false;
    let held = false;
    let bubble;

    // the title of what is pointed at, or of what it stands in, as a hovering pointer would show it: the attribute, or in
    // a drawing the title element. An empty one says there is none
    const textOf = target => {
        for (let at = target; at && at !== document.body; at = at.parentElement) {
            if (at.matches('input, textarea, select')) {
                return null;
            }
            if (at.hasAttribute('title')) {
                return at.getAttribute('title');
            }
            const title = at instanceof SVGElement && [...at.children].find(child => child.tagName === 'title');
            if (title) {
                return title.textContent;
            }
        }
        return null;
    };

    const show = (text, x, y) => {
        if (!bubble) {
            bubble = document.createElement('div');
            bubble.className = 'touch-tip';
            bubble.popover = 'manual';
            bubble.setAttribute('role', 'tooltip');
            document.body.append(bubble);
        }
        bubble.textContent = text.trim();
        bubble.showPopover();
        const gap = 8;
        const { offsetWidth: width, offsetHeight: height } = bubble;
        // within what is in sight: a phone narrower than the page shows a part of it
        const seen = window.visualViewport
            ?? { offsetLeft: 0, offsetTop: 0, width: window.innerWidth, height: window.innerHeight };
        const fits = (value, size, start, room) => Math.max(start + gap, Math.min(value, start + room - size - gap));
        // over the finger where there is room, else under it
        const over = y - height - 40;
        bubble.style.left = `${fits(x - width / 2, width, seen.offsetLeft, seen.width)}px`;
        bubble.style.top =
            `${over >= seen.offsetTop + gap ? over : fits(y + 40, height, seen.offsetTop, seen.height)}px`;
    };

    const hide = () => {
        if (bubble?.matches(':popover-open')) {
            bubble.hidePopover();
        }
    };

    const stop = () => {
        clearTimeout(timer);
        timer = undefined;
    };

    document.addEventListener('touchstart', event => {
        hide();
        stop();
        armed = held = false;
        if (event.touches.length !== 1) {
            return;
        }
        const { clientX: x, clientY: y } = event.touches[0];
        // by the place, not the event's target: a disabled button says in its tooltip why it is
        const text = textOf(document.elementFromPoint(x, y));
        if (!text) {
            return;
        }
        armed = true;
        from = { x, y };
        timer = setTimeout(() => {
            held = true;
            show(text, x, y);
        }, hold);
    }, { capture: true, passive: true });

    document.addEventListener('touchmove', event => {
        const at = event.touches[0];
        if (!held && armed && Math.hypot(at.clientX - from.x, at.clientY - from.y) > slop) {
            stop();
            armed = false;
        }
    }, { capture: true, passive: true });

    // cancelled, the end of a touch brings no mouse events and no click after it
    document.addEventListener('touchend', event => {
        stop();
        if (held && event.cancelable) {
            event.preventDefault();
        }
        armed = false;
    }, { capture: true, passive: false });

    document.addEventListener('touchcancel', () => {
        stop();
        armed = false;
    }, true);

    // the menu a long press would bring up stays away; the right button of a mouse keeps it
    document.addEventListener('contextmenu', event => {
        if (armed) {
            event.preventDefault();
        }
    }, true);

    // a mouse or a pen at a touch screen puts it away as well
    document.addEventListener('pointerdown', hide, true);

    document.addEventListener('scroll', () => {
        stop();
        hide();
    }, true);
})();
