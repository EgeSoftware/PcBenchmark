/* Small DOM-free selection rules; browser and Node tests use the same implementation. */
((root, factory) => {
    const state = factory();
    if (typeof module === 'object' && module.exports) module.exports = state;
    else root.PcComparisonState = state;
})(globalThis, () => {
    const valid = item => item && Number.isSafeInteger(item.id) && item.id > 0
        && ['cpu', 'gpu', 'ram', 'ssd', 'hdd', 'usb'].includes(item.kind) && typeof item.slug === 'string'
        && item.slug.length <= 180 && /^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(item.slug)
        && typeof item.name === 'string' && item.name.trim().length > 0 && item.name.length <= 300;
    const clean = item => ({ id: item.id, slug: item.slug, name: item.name, kind: item.kind });
    function restore(value) {
        const items = [];
        if (!Array.isArray(value)) return items;
        for (const item of value.slice(0, 2)) {
            if (!valid(item) || (items[0] && items[0].kind !== item.kind)
                || items.some(x => x.id === item.id || x.slug === item.slug)) continue;
            items.push(clean(item));
        }
        return items;
    }
    function add(items, item) {
        if (!valid(item)) return { items, error: 'invalid' };
        if (items.some(x => x.id === item.id || x.slug === item.slug)) return { items, error: 'duplicate' };
        if (items.length && items[0].kind !== item.kind) return { items, error: 'mixed' };
        if (items.length >= 2) return { items, error: 'full' };
        return { items: [...items, clean(item)], error: null };
    }
    function url(items, culture) {
        if (items.length !== 2 || !['tr', 'en'].includes(culture) || restore(items).length !== 2) return null;
        return `/${culture}/compare/${items[0].kind}/${items[0].slug}/${items[1].slug}`;
    }
    return Object.freeze({ restore, add, remove: (items, id) => items.filter(x => x.id !== id), url });
});
