// A file made by the app, handed to the browser to save among the downloads.
window.saveFile = (name, content) => {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob([content], { type: 'application/json' }));
    link.download = name;
    document.body.append(link);
    link.click();
    link.remove();
    // the browser reads the content after the click has returned
    setTimeout(() => URL.revokeObjectURL(link.href), 60000);
};
