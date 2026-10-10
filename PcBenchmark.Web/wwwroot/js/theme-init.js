(() => {
    try {
        const saved = localStorage.getItem('pcb-theme');
        const theme = saved === 'light' || saved === 'dark' ? saved : 'dark';
        document.documentElement.dataset.bsTheme = theme;
    } catch { /* Storage restrictions keep the default theme. */ }
})();
