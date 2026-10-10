(() => {
    'use strict';
    const rules = window.PcComparisonState;
    const tray = document.querySelector('[data-compare-tray]');
    if (!tray || !rules) return;
    const storageKey = 'pcb-compare-v1';
    const culture = tray.dataset.culture;
    const count = tray.querySelector('[data-compare-count]');
    const message = tray.querySelector('[data-compare-message]');
    const list = tray.querySelector('[data-compare-items]');
    const go = tray.querySelector('[data-compare-go]');
    let items = [];
    let validating = false;
    let revision = 0;
    let restoreRevision = 0;
    const persist = () => { try { localStorage.setItem(storageKey, JSON.stringify(items)); } catch { /* In-memory selection remains usable. */ } };
    function reserveSpace() {
        document.documentElement.style.setProperty('--compare-tray-height', tray.hidden ? '0px' : `${tray.getBoundingClientRect().height}px`);
    }
    function render(text = '') {
        tray.hidden = items.length === 0 && text === '';
        document.body.classList.toggle('has-compare-tray', !tray.hidden);
        count.textContent = `${items.length} / 2`;
        message.textContent = text;
        go.disabled = validating || rules.url(items, culture) === null;
        list.replaceChildren();
        for (const item of items) {
            const li = document.createElement('li');
            const title = document.createElement('span'); title.textContent = item.name;
            const kind = document.createElement('small'); kind.textContent = item.kind.toUpperCase();
            const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'icon-button';
            remove.textContent = '×'; remove.setAttribute('aria-label', `${tray.dataset.remove}: ${item.name}`);
            remove.addEventListener('click', () => { items = rules.remove(items, item.id); revision++; persist(); render(items.length ? tray.dataset.removed : ''); });
            li.append(kind, title, remove); list.append(li);
        }
        document.querySelectorAll('[data-compare-add]').forEach(button => {
            const selected = items.some(x => x.id === Number(button.dataset.id));
            button.setAttribute('aria-pressed', String(selected)); button.disabled = selected;
        });
        reserveSpace();
    }
    document.querySelectorAll('[data-compare-add]').forEach(button => button.addEventListener('click', () => {
        const result = rules.add(items, { id: Number(button.dataset.id), slug: button.dataset.slug, name: button.dataset.name, kind: button.dataset.kind });
        if (!result.error) { items = result.items; revision++; persist(); }
        render(result.error ? tray.dataset[result.error] || tray.dataset.full : tray.dataset.added);
    }));
    go.addEventListener('click', () => { const target = rules.url(items, culture); if (target && !validating) window.location.assign(target); });
    if ('ResizeObserver' in window) new ResizeObserver(reserveSpace).observe(tray);
    window.addEventListener('resize', reserveSpace);
    // Persisted names are never trusted as current catalog data: revalidate with the server's environment policy.
    async function restoreSelection() {
        const requestRevision = ++restoreRevision;
        let saved; try { saved = rules.restore(JSON.parse(localStorage.getItem(storageKey))); } catch { saved = []; }
        if (!saved.length) { items = []; render(); return; }
        const currentRevision = revision;
        validating = true;
        try {
            const params = new URLSearchParams(); saved.forEach(x => params.append('slugs', x.slug));
            const response = await fetch(`/${culture}/hardware/${saved[0].kind}/selection?${params}`, { cache: 'no-store' });
            const restored = response.ok ? rules.restore(await response.json()) : [];
            if (revision === currentRevision && requestRevision === restoreRevision) { items = restored; persist(); }
        } catch { if (revision === currentRevision && requestRevision === restoreRevision) items = []; }
        finally { if (requestRevision === restoreRevision) { validating = false; render(); } }
    }
    restoreSelection();
    window.addEventListener('storage', event => { if (event.key === storageKey) restoreSelection(); });

    const form = document.querySelector('.comparison-selector');
    if (!form) return;
    const pickers = [...form.querySelectorAll('[data-hardware-picker]')];
    const submit = form.querySelector('button[type="submit"]');
    function ready() {
        const values = pickers.map(p => p.querySelector('[data-hardware-choice]').value);
        submit.disabled = values.length !== 2 || !values[0] || !values[1] || values[0] === values[1];
    }
    pickers.forEach((picker, slot) => {
        const input = picker.querySelector('[data-hardware-search]');
        const choice = picker.querySelector('[data-hardware-choice]');
        const results = picker.querySelector('[data-hardware-results]');
        const status = picker.querySelector('[data-hardware-status]');
        let timer, controller, sequence = 0, active = -1;
        input.hidden = false; input.required = true; choice.hidden = true; choice.required = false;
        function close() { results.hidden = true; input.setAttribute('aria-expanded', 'false'); input.removeAttribute('aria-activedescendant'); active = -1; }
        function select(item) {
            if (!rules.restore([item]).length) return;
            if (![...choice.options].some(o => o.value === item.slug)) choice.add(new Option(item.name, item.slug));
            choice.value = item.slug; input.value = item.name; input.setCustomValidity(''); close(); status.textContent = item.name; ready();
        }
        input.addEventListener('input', () => {
            clearTimeout(timer); controller?.abort(); sequence++; picker.removeAttribute('aria-busy'); choice.value = ''; input.setCustomValidity(''); ready(); close(); results.replaceChildren();
            const query = input.value.trim();
            if (query.length < 2 || query.length > 100) { status.textContent = picker.dataset.hint; return; }
            const requestedSequence = sequence;
            timer = setTimeout(async () => {
                controller = new AbortController(); picker.setAttribute('aria-busy', 'true'); status.textContent = picker.dataset.loading;
                try {
                    const response = await fetch(`${picker.dataset.endpoint}?q=${encodeURIComponent(query)}`, { signal: controller.signal, cache: 'no-store' });
                    if (!response.ok) throw new Error('Search unavailable');
                    const data = await response.json();
                    if (requestedSequence !== sequence) return;
                    const options = Array.isArray(data) ? data.slice(0, 15).filter(x => x?.kind === picker.dataset.kind && rules.restore([x]).length) : [];
                    results.replaceChildren();
                    options.forEach((item, index) => {
                        const button = document.createElement('button'); button.type = 'button'; button.className = 'hardware-search-option';
                        button.id = `picker-${slot}-option-${index}`; button.setAttribute('role', 'option'); button.setAttribute('aria-selected', 'false');
                        button.textContent = item.name; button.addEventListener('click', () => select(item)); results.append(button);
                    });
                    status.textContent = options.length ? '' : picker.dataset.empty;
                    results.hidden = options.length === 0; input.setAttribute('aria-expanded', String(options.length > 0));
                } catch (error) { if (error.name !== 'AbortError' && requestedSequence === sequence) status.textContent = picker.dataset.error; }
                finally { if (requestedSequence === sequence) picker.removeAttribute('aria-busy'); }
            }, 250);
        });
        input.addEventListener('keydown', event => {
            const options = [...results.children];
            if (event.key === 'Escape') { controller?.abort(); clearTimeout(timer); sequence++; close(); picker.removeAttribute('aria-busy'); return; }
            if (results.hidden || !options.length) return;
            if (['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) {
                event.preventDefault();
                active = event.key === 'Home' ? 0 : event.key === 'End' ? options.length - 1
                    : (active + (event.key === 'ArrowDown' ? 1 : -1) + options.length) % options.length;
                options.forEach((option, index) => option.setAttribute('aria-selected', String(index === active)));
                input.setAttribute('aria-activedescendant', options[active].id); options[active].scrollIntoView({ block: 'nearest' });
            } else if (event.key === 'Enter' && active >= 0) { event.preventDefault(); options[active].click(); }
        });
        document.addEventListener('click', event => { if (!picker.contains(event.target)) close(); });
        input.addEventListener('blur', event => { if (!choice.value) input.setCustomValidity(picker.dataset.hint); if (!picker.contains(event.relatedTarget)) close(); });
        form.parentElement.querySelectorAll('[data-change-hardware]')[slot]?.addEventListener('click', event => { event.preventDefault(); input.focus(); input.select(); });
    });
    form.addEventListener('submit', event => {
        if (submit.disabled) { event.preventDefault(); form.classList.remove('is-loading'); form.removeAttribute('aria-busy'); }
    });
    ready();
})();
