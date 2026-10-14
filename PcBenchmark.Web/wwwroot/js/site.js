(() => {
    const toggle = document.getElementById('theme-toggle');
    function reflectTheme() {
        const dark = document.documentElement.dataset.bsTheme === 'dark';
        toggle?.setAttribute('aria-pressed', String(dark));
        const icon = toggle?.querySelector('i');
        if (icon) icon.className = dark ? 'bi bi-moon-stars' : 'bi bi-sun';
    }
    toggle?.addEventListener('click', () => {
        const theme = document.documentElement.dataset.bsTheme === 'dark' ? 'light' : 'dark';
        document.documentElement.dataset.bsTheme = theme;
        try { localStorage.setItem('pcb-theme', theme); } catch { }
        reflectTheme();
    });
    reflectTheme();
    const path = window.location.pathname;
    document.querySelectorAll('.navbar-nav .nav-link').forEach(link => {
        if (path === link.pathname || path.startsWith(link.pathname + '/')) {
            link.classList.add('active');
            link.setAttribute('aria-current', 'page');
        }
    });
    document.querySelectorAll('[data-loading-form]').forEach(form => {
        form.addEventListener('submit', event => {
            if (event.defaultPrevented || !form.checkValidity()) return;
            form.setAttribute('aria-busy', 'true');
            // Keep successful form controls enabled so the browser submits selected values.
            form.classList.add('is-loading');
        });
    });
    window.addEventListener('pageshow', () => document.querySelectorAll('.is-loading').forEach(form => {
        form.classList.remove('is-loading');
        form.removeAttribute('aria-busy');
    }));
    document.querySelectorAll('[data-auto-submit]').forEach(control => {
    control.addEventListener('change', () => {
        control.form?.requestSubmit();
    });
});
})();
