// The files of the games, kept in the browser's database so that they outlast the page. The database is named after
// the game, as other pages on the same address (every project site of one GitHub user) share the browser's storage.
(() => {
    const name = 'clash-of-cultures';
    const store = 'files';
    let database;
    let app;

    const open = () => new Promise((resolve, reject) => {
        const request = indexedDB.open(name, 1);
        request.onupgradeneeded = () => request.result.createObjectStore(store);
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });

    const result = request => new Promise((resolve, reject) => {
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });

    // every tab of the app tells the others which files it has written
    const tabs = new BroadcastChannel(name);
    const waiting = new Set();

    // the files told of are read together a moment later: a save is followed at once by what goes with it
    const takeOver = async () => {
        const paths = [...waiting];
        waiting.clear();
        const files = database.transaction(store).objectStore(store);
        const changed = await Promise.all(paths.map(async path =>
            ({ path, data: await result(files.get(path)) ?? null })));
        await app.invokeMethodAsync('TakeOver', changed);
    };

    tabs.onmessage = event => {
        if (database && app) {
            if (!waiting.size) {
                setTimeout(takeOver, 100);
            }

            waiting.add(event.data);
        }
    };

    window.cocStorage = {
        // all that is kept, as the app starts
        async load(host) {
            app = host;
            database = await open();
            const files = database.transaction(store).objectStore(store);
            const [paths, data] = await Promise.all([result(files.getAllKeys()), result(files.getAll())]);
            return paths.map((path, i) => ({ path, data: data[i] }));
        },

        // one file written, or removed when it has no content; the call does not wait for the database
        put(path, data) {
            if (!database) {
                return;
            }

            const transaction = database.transaction(store, 'readwrite');
            const files = transaction.objectStore(store);
            // a copy of its own: the bytes handed over may be a window on to the whole memory of the app
            data ? files.put(data.slice(), path) : files.delete(path);
            transaction.oncomplete = () => tabs.postMessage(path);
            transaction.onabort = () => app.invokeMethodAsync('WriteFailed', String(transaction.error));
            // without waiting for the next free moment, which a bot that is thinking may put off
            transaction.commit?.();
        },
    };
})();
