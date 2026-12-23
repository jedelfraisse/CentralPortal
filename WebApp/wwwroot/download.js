// Saves bytes the server sends (a DotNetStreamReference) as a file, e.g. a
// theme's zip from Global Admin → Branding → Themes.
window.cpDownload = async (fileName, streamRef) => {
    const blob = new Blob([await streamRef.arrayBuffer()]);
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName ?? "";
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
};
