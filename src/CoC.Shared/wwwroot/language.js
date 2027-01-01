// The language of the page, remembered in a cookie, so that a server knows it before it draws anything.
window.cocLanguage = {
    get: () => (document.cookie.match(/(?:^|;\s*)coc\.lang=(en|pl)/) || [])[1] || 'pl',

    // the page is loaded anew: every word on it is picked while it is drawn
    set: code => {
        document.cookie = `coc.lang=${code}; path=/; max-age=31536000; samesite=lax`;
        location.reload();
    },
};

document.documentElement.lang = window.cocLanguage.get();
