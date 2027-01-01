// The question a button asks stands until something else is pressed: a click anywhere but on the question or on the
// button that asked it answers "no". The capturing listener answers before the click reaches what was pressed.
document.addEventListener('click', event => {
    if (!event.target.closest('.confirm, .asking, .advance.pending')) {
        document.querySelectorAll('.confirm [data-no]').forEach(no => no.click());
    }
}, true);

// a question that turns up out of sight, under the edge of a panel or of the window, is brought into view
new MutationObserver(changes => {
    for (const change of changes) {
        for (const node of change.addedNodes) {
            if (node.nodeType === Node.ELEMENT_NODE && node.matches('.confirm')) {
                node.scrollIntoView({ block: 'nearest' });
            }
        }
    }
}).observe(document.documentElement, { childList: true, subtree: true });
