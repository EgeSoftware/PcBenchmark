/* Versioned ID-only state, shared by the browser and Node tests. Server validation is still mandatory. */
((root, factory) => {
    const api = factory();
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.PcBuildState = api;
})(globalThis, () => {
    const limits = Object.freeze({ cpu: 1, gpu: 1, ram: 4, ssd: 8, hdd: 8 });
    const singles = ['cpu', 'gpu', 'motherboard', 'psu', 'case', 'cooler'];
    const arrays = ['ram', 'ssd', 'hdd'];
    const keys = ['version', ...singles, ...arrays];
    const id = n => Number.isInteger(n) && n > 0 && n <= 2147483647;
    const empty = () => ({ version: 1, cpu: null, gpu: null, motherboard: null, ram: [], ssd: [], hdd: [], psu: null, case: null, cooler: null });
    function restore(raw) {
        if (!raw || typeof raw !== 'object' || Array.isArray(raw) || raw.version !== 1 || Object.keys(raw).some(k => !keys.includes(k))) return null;
        if (singles.some(k => raw[k] != null && !id(raw[k]))) return null;
        if (arrays.some(k => !Array.isArray(raw[k]) || raw[k].length > limits[k] || !raw[k].every(id))) return null;
        return { ...empty(), ...Object.fromEntries(singles.map(k => [k, raw[k] ?? null])), ...Object.fromEntries(arrays.map(k => [k, [...raw[k]]])) };
    }
    function change(raw, slot, value, index = null) {
        const state = restore(raw);
        if (!state || !Object.hasOwn(limits, slot) || !id(value)) return null;
        if (limits[slot] === 1) state[slot] = value;
        else if (index !== null) {
            if (!Number.isInteger(index) || index < 0 || index >= state[slot].length) return null;
            state[slot][index] = value;
        } else if (state[slot].length < limits[slot]) state[slot].push(value);
        else return null;
        return state;
    }
    function remove(raw, slot, index = 0) {
        const state = restore(raw);
        if (!state || !Object.hasOwn(limits, slot)) return null;
        if (limits[slot] === 1) state[slot] = null;
        else {
            if (!Number.isInteger(index) || index < 0 || index >= state[slot].length) return null;
            state[slot].splice(index, 1);
        }
        return state;
    }
    function share(raw, culture) {
        const state = restore(raw);
        if (!state || !['tr', 'en'].includes(culture) || singles.slice(2).some(k => state[k] != null)) return null;
        const params = new URLSearchParams({ v: '1' });
        for (const k of ['cpu', 'gpu']) if (state[k] != null) params.append(k, state[k]);
        for (const k of arrays) for (const n of state[k]) params.append(k, n);
        const path = `/${culture}/pc-builder?${params}`;
        return path.length <= 2048 ? path : null;
    }
    return Object.freeze({ empty, restore, change, remove, share, limits });
});
