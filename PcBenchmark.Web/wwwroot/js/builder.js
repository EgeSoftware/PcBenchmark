(() => {
    'use strict';
    const root = document.getElementById('pc-builder');
    if (!root) return;
    const initial = JSON.parse(document.getElementById('build-initial').textContent);
    const S = globalThis.PcBuildState;
    const culture = root.dataset.culture;
    const prefix = `/${culture}/pc-builder`;
    const key = 'pcbenchmark.build.v1';
    const t = name => initial.messages[name] || name;
    const el = id => document.getElementById(id);
    const warning = message => { el('build-warning').textContent = message; el('build-warning').hidden = !message; };
    const notice = message => { el('build-notice').textContent = message; };
    const status = value => t(['BuildStatusNotEvaluated', 'BuildStatusUnknown', 'BuildStatusCompatible', 'BuildStatusIncompatible'][value]);
    const token = document.querySelector('#builder-token input').value;
    let state = initial.result.state;
    let retryCandidate = state, retrySave = false, localWarning = initial.result.issues.map(i => t(i.key)).join(' ');
    let pending = false, valid = false, validating, generation = 0;
    let activeSlot, activeIndex = null, searchController, searchGeneration = 0, timer;
    let storageFailure = false;
    const modalElement = el('build-picker');
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    function persist() {
        try { localStorage.setItem(key, JSON.stringify(state)); }
        catch { storageFailure = true; warning(t('BuildStorageError')); }
    }
    function button(text, action, css = 'btn-outline-secondary') {
        const b = document.createElement('button'); b.type = 'button'; b.className = `btn btn-sm ${css}`;
        b.textContent = text; b.addEventListener('click', action); return b;
    }
    function setPending(value) {
        pending = value;
        root.querySelectorAll('button:not(#build-retry)').forEach(b => { b.disabled = value; });
        el('build-share').disabled = value || !valid;
        if (!value) root.querySelectorAll('.build-add').forEach(b => {
            const slot = b.dataset.slot;
            b.disabled = Array.isArray(state[slot]) && state[slot].length >= S.limits[slot];
        });
    }
    function render(result) {
        state = result.state;
        for (const slot of Object.keys(S.limits)) {
            const list = root.querySelector(`[data-items="${slot}"]`);
            list.replaceChildren();
            const items = result.items.filter(i => i.slot === slot);
            items.forEach((item, index) => {
                const li = document.createElement('li');
                const a = document.createElement('a'); a.textContent = item.name;
                if (new RegExp(`^hardware/${slot}/[a-z0-9-]+$`).test(item.detailPath)) a.href = `/${culture}/${item.detailPath}`;
                li.append(a, button(t('BuildChange'), () => openPicker(slot, index)),
                    button(t('BuildRemove'), () => apply(S.remove(state, slot, index))));
                list.append(li);
            });
            const add = root.querySelector(`.build-add[data-slot="${slot}"]`);
            add.textContent = items.length && S.limits[slot] === 1 ? t('BuildChange') : t('BuildAdd');
        }
        el('build-summary-items').replaceChildren();
        result.items.forEach(i => {
            const li = document.createElement('li'); li.textContent = `${t(i.slot)}: ${i.name}`; el('build-summary-items').append(li);
        });
        el('build-count').textContent = result.items.length;
        el('build-status').textContent = status(result.assessment.status);
        el('build-missing').replaceChildren();
        result.missingSlots.forEach(slot => { const li = document.createElement('li'); li.textContent = t(slot); el('build-missing').append(li); });
        el('build-checks').replaceChildren();
        (result.assessment.checks || []).forEach(check => {
            const li = document.createElement('li'); li.className = 'mb-2'; li.textContent = `${t(check.key)}: ${status(check.status)}`;
            el('build-checks').append(li);
        });
        el('build-link').hidden = true; el('build-link').value = '';
        warning([...new Set([...result.issues.map(i => t(i.key)), localWarning,
            storageFailure ? t('BuildStorageError') : ''].filter(Boolean))].join(' '));
    }
    async function validate(candidate, save) {
        const cleaned = S.restore(candidate);
        if (!cleaned) { warning(t('BuildInvalidSaved')); return; }
        retryCandidate = cleaned; retrySave = save;
        validating?.abort(); validating = new AbortController();
        const current = ++generation; valid = false; setPending(true); notice(t('BuildValidating')); el('build-retry').hidden = true;
        try {
            const response = await fetch(`${prefix}/validate`, { method: 'POST', credentials: 'same-origin',
                headers: { 'Content-Type': 'application/json', RequestVerificationToken: token }, body: JSON.stringify(cleaned), signal: validating.signal });
            if (!response.ok) throw new Error('validate');
            const result = await response.json();
            if (current !== generation) return;
            if (!S.restore(result.state)) throw new Error('state');
            render(result); valid = true; if (save) persist(); notice('');
        } catch (e) {
            if (e.name === 'AbortError' || current !== generation) return;
            warning(t('BuildError')); notice(''); el('build-retry').hidden = false;
            // Keep the last server-confirmed state; failed requests are never persisted or shared.
        } finally { if (current === generation) setPending(false); }
    }
    function apply(candidate) {
        if (!candidate) { warning(t('BuildLimit')); return; }
        localWarning = '';
        return validate(candidate, true);
    }
    async function search() {
        searchController?.abort(); searchController = new AbortController();
        const current = ++searchGeneration, slot = activeSlot;
        el('build-results').replaceChildren(); el('build-search-status').textContent = t('BuildLoading');
        try {
            const params = new URLSearchParams({ kind: slot, q: el('build-search').value.slice(0, 100) });
            const response = await fetch(`${prefix}/search?${params}`, { signal: searchController.signal, credentials: 'same-origin' });
            if (!response.ok) throw new Error('search');
            const data = await response.json();
            if (current !== searchGeneration) return;
            if (data.availability !== 'Available') throw new Error('unavailable');
            const items = data.items.slice(0, 15).filter(i => i.kind === slot);
            el('build-search-status').textContent = items.length ? '' : t('BuildEmpty');
            items.forEach(item => {
                const b = button(item.name, () => {
                    if (pending) return;
                    const next = S.change(state, slot, item.id, activeIndex);
                    modal.hide(); apply(next);
                }, 'btn-outline-primary');
                el('build-results').append(b);
            });
        } catch (e) {
            if (e.name !== 'AbortError' && current === searchGeneration) el('build-search-status').textContent = t('BuildError');
        }
    }
    function openPicker(slot, index = null) {
        if (pending) return;
        activeSlot = slot; activeIndex = S.limits[slot] === 1 ? null : index;
        el('build-picker-title').textContent = t(slot); el('build-search').value = '';
        modal.show(); search();
    }
    root.querySelectorAll('.build-add').forEach(b => b.addEventListener('click', () => openPicker(b.dataset.slot)));
    modalElement.addEventListener('shown.bs.modal', () => el('build-search').focus());
    modalElement.addEventListener('hide.bs.modal', () => { clearTimeout(timer); searchController?.abort(); ++searchGeneration; });
    el('build-search').addEventListener('input', () => {
        clearTimeout(timer); searchController?.abort(); ++searchGeneration;
        el('build-results').replaceChildren(); el('build-search-status').textContent = t('BuildLoading');
        timer = setTimeout(search, 300);
    });
    el('build-search').addEventListener('keydown', e => { if (e.key === 'ArrowDown') { e.preventDefault(); el('build-results').querySelector('button')?.focus(); } });
    el('build-reset').addEventListener('click', () => { if (window.confirm(t('BuildResetConfirm'))) apply(S.empty()); });
    el('build-retry').addEventListener('click', () => validate(retryCandidate, retrySave));
    el('build-share').addEventListener('click', async () => {
        if (!valid || pending) return;
        const path = S.share(state, culture); if (!path) return;
        const url = new URL(path, location.origin).href;
        el('build-link').value = url; el('build-link').hidden = false;
        try { await navigator.clipboard.writeText(url); notice(t('BuildCopied')); }
        catch { notice(t('BuildCopyFallback')); el('build-link').focus(); el('build-link').select(); }
    });
    // A shared URL wins over local storage; a validated detail-page addition merges into the saved build.
    let candidate = state;
    if (!initial.sharedSelection) {
        try {
            const raw = localStorage.getItem(key);
            if (raw) { const restored = raw.length <= 4096 ? S.restore(JSON.parse(raw)) : null;
                if (restored) candidate = restored; else localWarning = t('BuildInvalidSaved'); }
        } catch { localWarning = t('BuildInvalidSaved'); }
        if (initial.addition) {
            if (initial.result.issues.length) localWarning = initial.result.issues.map(i => t(i.key)).join(' ');
            for (const item of initial.result.items) {
                const next = S.change(candidate, item.slot, item.id);
                if (next) candidate = next; else localWarning = t('BuildLimit');
            }
        }
    }
    render(initial.result);
    // Every restored ID goes back to the visibility-aware server before use.
    validate(candidate, !initial.sharedSelection);
})();
