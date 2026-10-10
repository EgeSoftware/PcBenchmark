const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const rules = require('../../PcBenchmark.Web/wwwroot/js/comparison-state.js');
class Element {
    constructor() { this.events = {}; this.children = []; this.attributes = {}; this.value = ''; this.hidden = true; this.dataset = {}; this.options = []; }
    addEventListener(name, fn) { this.events[name] = fn; }
    setAttribute(name, value) { this.attributes[name] = value; }
    removeAttribute(name) { delete this.attributes[name]; }
    setCustomValidity(value) { this.validityMessage = value; }
    replaceChildren() { this.children = []; }
    append(...elements) { this.children.push(...elements); }
    add(option) { this.options.push(option); }
    contains(element) { return element === this || this.children.some(child => child.contains?.(element)); }
    click() { this.events.click?.(); }
    scrollIntoView() {}
}
function createPicker() {
    const picker = new Element();
    picker.dataset = { kind: 'cpu', endpoint: '/en/hardware/cpu/search', loading: 'loading', empty: 'empty', error: 'error', hint: 'hint' };
    const fields = Object.fromEntries(['search', 'choice', 'results', 'status'].map(name => [name, new Element()]));
    picker.children = Object.values(fields);
    picker.querySelector = selector => fields[selector.match(/data-hardware-(\w+)/)[1]];
    return { picker, ...fields };
}
async function run() {
    const first = createPicker(), second = createPicker(), submit = new Element(), form = new Element();
    form.querySelectorAll = () => [first.picker, second.picker]; form.querySelector = () => submit;
    form.parentElement = { querySelectorAll: () => [] }; form.classList = { remove() {} };
    const tray = new Element(); tray.dataset.culture = 'en';
    const trayFields = Object.fromEntries(['count', 'message', 'items', 'go'].map(name => [name, new Element()]));
    tray.querySelector = selector => trayFields[selector.match(/data-compare-(\w+)/)[1]];
    tray.getBoundingClientRect = () => ({ height: 0 });
    const document = { querySelector: selector => selector === '[data-compare-tray]' ? tray : form,
        querySelectorAll: () => [], createElement: () => new Element(), addEventListener() {},
        body: { classList: { toggle() {} } }, documentElement: { style: { setProperty() {} } } };
    const requests = [];
    const fetch = (url, options) => new Promise(resolve => requests.push({ url, options, resolve }));
    const window = { PcComparisonState: rules, addEventListener() {}, location: { assign() {} } };
    const Option = function(text, value) { this.text = text; this.value = value; };
    vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../../PcBenchmark.Web/wwwroot/js/comparison.js'), 'utf8'),
        { window, document, localStorage: { getItem: () => null }, fetch, URLSearchParams, AbortController, Option, setTimeout, clearTimeout });
    const wait = () => new Promise(resolve => setTimeout(resolve, 300));
    const flush = () => new Promise(resolve => setImmediate(resolve));
    const type = (picker, value) => { picker.search.value = value; picker.search.events.input(); };
    const response = data => ({ ok: true, json: async () => data });
    const product = (id, name = `CPU ${id}`) => ({ id, slug: `cpu-${id}`, name, kind: 'cpu' });
    const results = [];
    assert.equal(first.search.hidden, false); assert.equal(first.choice.hidden, true); assert.equal(submit.disabled, true);
    type(first, 'a'); await wait(); assert.equal(requests.length, 0); assert.equal(first.status.textContent, 'hint');
    type(first, 'x'.repeat(101)); await wait(); assert.equal(requests.length, 0);
    results.push('Minimum and maximum query lengths enforced');
    type(first, 'al'); type(first, 'alpha'); await wait(); assert.equal(requests.length, 1);
    assert.equal(requests[0].url, '/en/hardware/cpu/search?q=alpha');
    results.push('Debounce sends only the final query');
    type(first, 'beta'); assert.equal(requests[0].options.signal.aborted, true); await wait(); assert.equal(requests.length, 2);
    requests[1].resolve(response(Array.from({ length: 20 }, (_, i) => product(i + 1)))); await flush();
    assert.equal(first.results.children.length, 15); assert.equal(first.search.attributes['aria-expanded'], 'true');
    requests[0].resolve(response([product(99, 'Stale response')])); await flush(); assert.equal(first.results.children.length, 15);
    results.push('AbortController and sequence checks discard stale responses');
    results.push('Result display is limited to 15 products');
    let prevented = false;
    first.search.events.keydown({ key: 'ArrowDown', preventDefault() { prevented = true; } });
    assert.equal(prevented, true); assert.equal(first.search.attributes['aria-activedescendant'], 'picker-0-option-0');
    first.search.events.keydown({ key: 'Enter', preventDefault() {} });
    assert.equal(first.choice.value, 'cpu-1'); assert.equal(first.search.value, 'CPU 1'); assert.equal(first.results.hidden, true);
    results.push('Keyboard selection fills the submitted slug');
    type(second, 'alpha'); await wait(); requests[2].resolve(response([product(1), product(2)])); await flush();
    second.results.children[0].click(); assert.equal(submit.disabled, true);
    type(second, 'alpha'); await wait(); requests[3].resolve(response([product(2)])); await flush(); second.results.children[0].click(); assert.equal(submit.disabled, false);
    results.push('Form requires two distinct selections');
    type(first, 'gpu'); await wait(); requests[4].resolve(response([{ ...product(3), kind: 'gpu' }])); await flush();
    assert.equal(first.results.children.length, 0); assert.equal(submit.disabled, true);
    results.push('Wrong-kind JSON results are ignored and editing clears the previous choice');
    type(first, 'broken'); await wait(); requests[5].resolve({ ok: false }); await flush();
    assert.equal(first.status.textContent, 'error'); assert.equal(first.picker.attributes['aria-busy'], undefined);
    results.push('Failed search reports an accessible error and clears loading state');
    type(first, 'escape'); await wait(); first.search.events.keydown({ key: 'Escape' });
    assert.equal(requests[6].options.signal.aborted, true); assert.equal(first.results.hidden, true);
    requests[6].resolve(response([product(1)])); await flush(); assert.equal(first.results.hidden, true);
    results.push('Escape cancels and closes the result list');
    return { passed: results.length, failed: 0, results };
}
module.exports = run;
if (require.main === module) run().then(report => console.log(JSON.stringify(report, null, 2))).catch(error => { console.error(error); process.exitCode = 1; });
