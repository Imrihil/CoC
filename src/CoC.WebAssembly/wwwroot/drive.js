// Google's side of a game shared over a Drive: the keys kept in this browser, the sign-in, the picker and the
// invitation in the address. Nothing of Google's is fetched until it is asked for, and it is asked for only where
// there are keys.
(() => {
    const kept = 'coc.drive.keys';
    const scope = 'https://www.googleapis.com/auth/drive.file';

    // A stand-in for Google, for trying the screens on one's own machine: the address of tools/FakeDrive, set by hand
    // in the console. Nowhere but on a page of this machine.
    const fake = () => ['localhost', '127.0.0.1'].includes(location.hostname)
        ? localStorage.getItem('coc.drive.fake')
        : null;

    const scripts = new Map();
    const script = source => {
        if (!scripts.has(source)) {
            scripts.set(source, new Promise((resolve, reject) => {
                const tag = document.createElement('script');
                tag.src = source;
                tag.onload = resolve;
                tag.onerror = () => {
                    // to be fetched again another time
                    scripts.delete(source);
                    tag.remove();
                    reject(new Error(`Could not fetch ${source}`));
                };
                document.head.append(tag);
            }));
        }

        return scripts.get(source);
    };

    const ready = () => Boolean(window.google?.accounts?.oauth2 && window.google?.picker);

    const prepare = async () => {
        if (fake() || ready()) {
            return;
        }

        await Promise.all([script('https://accounts.google.com/gsi/client'), script('https://apis.google.com/js/api.js')]);
        await new Promise((resolve, reject) => window.gapi.load('picker', {
            callback: resolve,
            onerror: () => reject(new Error('Could not load the picker')),
            timeout: 15000,
            ontimeout: () => reject(new Error('The picker did not come')),
        }));
    };

    // Google's window has to be asked for while the click still counts, so nothing is waited for where it can be helped
    const ask = clientId => new Promise(resolve => {
        const client = window.google.accounts.oauth2.initTokenClient({
            client_id: clientId,
            scope,
            callback: reply => {
                if (reply.error) {
                    resolve({ problem: 'SignedOut', detail: reply.error });
                } else if (!window.google.accounts.oauth2.hasGrantedAllScopes(reply, scope)) {
                    resolve({ problem: 'SignedOut', detail: 'scope' });
                } else {
                    resolve({ token: reply.access_token, seconds: Number(reply.expires_in) });
                }
            },
            error_callback: error => resolve({ problem: 'SignedOut', detail: error.type }),
        });
        client.requestAccessToken({ prompt: '' });
    });

    const failed = e => ({ problem: 'Offline', detail: String(e?.message ?? e) });

    window.cocDrive = {
        keys() {
            try {
                return JSON.parse(localStorage.getItem(kept));
            } catch {
                return null;
            }
        },

        keep(keys) {
            if (keys) {
                localStorage.setItem(kept, JSON.stringify(keys));
            } else {
                localStorage.removeItem(kept);
            }
        },

        root: fake,

        prepare: () => prepare().then(() => null, failed),

        signIn(clientId) {
            if (fake()) {
                return { token: 'fake', seconds: 3600 };
            }

            return ready() ? ask(clientId) : prepare().then(() => ask(clientId), failed);
        },

        async pick(apiKey, projectNumber, token, fileId, language) {
            if (fake()) {
                return { picked: true };
            }

            try {
                await prepare();
                const picker = window.google.picker;
                return await new Promise(resolve => {
                    const view = new picker.DocsView().setFileIds(fileId).setMode(picker.DocsViewMode.LIST);
                    const box = new picker.PickerBuilder()
                        .addView(view)
                        .setOAuthToken(token)
                        .setDeveloperKey(apiKey)
                        .setAppId(projectNumber)
                        .setLocale(language)
                        .setCallback(data => {
                            const action = data[picker.Response.ACTION];
                            if (action === picker.Action.PICKED) {
                                box.dispose();
                                resolve({ picked: data[picker.Response.DOCUMENTS]
                                    .some(file => file[picker.Document.ID] === fileId) });
                            } else if (action === (picker.Action.CANCEL ?? 'cancel')) {
                                box.dispose();
                                resolve({ picked: false });
                            }
                        })
                        .build();
                    box.setVisible(true);
                });
            } catch (e) {
                return failed(e);
            }
        },

        // the address of the app itself, wherever on the site it is served from
        address: () => document.baseURI,

        // the address the page was opened with, if it held an invitation; the keys in it do not stay in the address
        // bar or in the history
        invitation() {
            if (!location.hash.startsWith('#invite=')) {
                return null;
            }

            const address = location.href;
            history.replaceState(history.state, '', location.pathname + location.search);
            return address;
        },

        copy: text => navigator.clipboard.writeText(text),
    };

    // a link pasted into a tab where the game is already open changes only what is after "#", which loads nothing
    window.addEventListener('hashchange', () => {
        if (location.hash.startsWith('#invite=')) {
            location.reload();
        }
    });
})();
