/* DOM event integration without installing a UI framework. Run with Node. */
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const rules = require('../../PcBenchmark.Web/wwwroot/js/comparison-state.js');
const script = fs.readFileSync(path.join(__dirname, '../../PcBenchmark.Web/wwwroot/js/comparison.js'), 'utf8');
class Element {
    constructor() { this.children = []; this.events = {}; this.attributes = {}; this.dataset = {}; this.hidden = true; this.disabled = false; }
    addEventListener(name, fn) { this.events[name] = fn; }
    click() { this.events.click?.(); }
    append(...elements) { this.children.push(...elements); }
    replaceChildren() { this.children = []; }
    setAttribute(name, value) { this.attributes[name] = value; }
    getBoundingClientRect() { return { height: 180 }; }
}
function harness(storage, fetch) {
    const fields = Object.fromEntries(['count', 'message', 'items', 'go'].map(x => [x, new Element()]));
    const tray = new Element(); tray.dataset = { culture: 'tr', duplicate: 'duplicate', mixed: 'mixed', full: 'full', remove: 'remove', added: 'added', removed: 'removed' };
    tray.querySelector = selector => fields[selector.match(/data-compare-(\w+)/)[1]];
    const data = [{ id: '1', slug: 'cpu-one', name: '<img src=x onerror=alert(1)>', kind: 'cpu' },
        { id: '2', slug: 'cpu-two', name: 'CPU two', kind: 'cpu' }, { id: '3', slug: 'gpu-one', name: 'GPU one', kind: 'gpu' },
        { id: '4', slug: 'cpu-three', name: 'CPU three', kind: 'cpu' }];
    const buttons = data.map(dataset => Object.assign(new Element(), { dataset }));
    const state = { reserved: null, navigation: null, hasTray: false };
    const document = { querySelector: selector => selector === '[data-compare-tray]' ? tray : null,
        querySelectorAll: () => buttons, createElement: () => new Element(),
        body: { classList: { toggle: (_, value) => state.hasTray = value } },
        documentElement: { style: { setProperty: (_, value) => state.reserved = value } } };
    const window = { PcComparisonState: rules, addEventListener() {}, location: { assign: url => state.navigation = url } };
    vm.runInNewContext(script, { window, document, localStorage: storage, fetch, URLSearchParams, console });
    return { tray, fields, buttons, state };
}
async function run() {
    const results = [];
    const blocked = { getItem() { throw new Error('Storage blocked'); }, setItem() { throw new Error('Storage blocked'); } };
    const h = harness(blocked, () => { throw new Error('Unexpected request'); });
    assert.equal(h.tray.hidden, true); h.buttons[0].click();
    assert.equal(h.fields.count.textContent, '1 / 2'); assert.equal(h.fields.go.disabled, true);
    assert.equal(h.state.reserved, '180px'); assert.equal(h.state.hasTray, true);
    results.push('Storage exceptions preserve in-memory selection and reserve content space');
    assert.equal(h.fields.items.children[0].children[1].textContent, '<img src=x onerror=alert(1)>');
    results.push('Names use textContent instead of HTML');
    h.buttons[2].click(); assert.equal(h.fields.message.textContent, 'mixed'); assert.equal(h.fields.count.textContent, '1 / 2');
    h.buttons[0].click(); assert.equal(h.fields.message.textContent, 'duplicate');
    results.push('Actual button events reject mixed and duplicate selections');
    h.buttons[1].click(); assert.equal(h.fields.go.disabled, false); h.buttons[3].click(); assert.equal(h.fields.message.textContent, 'full');
    h.fields.go.click(); assert.equal(h.state.navigation, '/tr/compare/cpu/cpu-one/cpu-two');
    results.push('Two products enable navigation; third is rejected');
    h.fields.items.children[1].children[2].click(); assert.equal(h.fields.count.textContent, '1 / 2'); assert.equal(h.fields.go.disabled, true);
    h.fields.items.children[0].children[2].click(); assert.equal(h.tray.hidden, true); assert.equal(h.state.reserved, '0px');
    results.push('Removal disables navigation and releases tray space');
    const stored = [{ id: 1, slug: 'cpu-one', name: 'Stale private name', kind: 'cpu' }];
    let requested = '', persisted;
    const restored = harness({ getItem: () => JSON.stringify(stored), setItem: (_, value) => persisted = value }, async url => { requested = url; return { ok: false }; });
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(requested, '/tr/hardware/cpu/selection?slugs=cpu-one'); assert.equal(restored.tray.hidden, true); assert.equal(persisted, '[]');
    results.push('Hidden server selections are not restored from browser storage');
    return { passed: results.length, failed: 0, results };
}
module.exports = run;
if (require.main === module) run().then(report => console.log(JSON.stringify(report, null, 2))).catch(error => { console.error(error); process.exitCode = 1; });
