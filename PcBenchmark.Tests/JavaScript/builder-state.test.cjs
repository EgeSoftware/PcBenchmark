const { test } = require('node:test');
const assert = require('node:assert/strict');
const S = require('../../PcBenchmark.Web/wwwroot/js/builder-state.js');
test('versioned ID-only storage round trip', () => {
    const state = S.change(S.empty(), 'cpu', 123);
    assert.deepEqual(S.restore(JSON.parse(JSON.stringify(state))), state);
    assert.equal(S.restore({ ...state, name: '<script>' }), null);
});
for (const bad of [null, [], 'text', { version: 0 }, { ...S.empty(), ram: null },
    { ...S.empty(), cpu: -1 }, { ...S.empty(), cpu: '1' }, { ...S.empty(), gpu: 2147483648 },
    { ...S.empty(), ssd: [NaN] }, { ...S.empty(), ram: [1, 2, 3, 4, 5] }])
    test(`reject invalid persisted state ${JSON.stringify(bad)}`, () => assert.equal(S.restore(bad), null));
for (const slot of ['cpu', 'gpu', 'ram', 'ssd', 'hdd']) test(`add replace remove ${slot}`, () => {
    let state = S.change(S.empty(), slot, 12);
    state = S.change(state, slot, 34, S.limits[slot] > 1 ? 0 : null);
    assert.equal(Array.isArray(state[slot]) ? state[slot][0] : state[slot], 34);
    state = S.remove(state, slot);
    assert.deepEqual(state[slot], S.limits[slot] === 1 ? null : []);
});
test('multiple physical devices retain duplicate IDs and independent positions', () => {
    let state = S.change(S.empty(), 'ssd', 1);
    state = S.change(state, 'ssd', 1);
    state = S.change(state, 'hdd', 2);
    state = S.change(state, 'ram', 3);
    state = S.change(state, 'ram', 3);
    assert.deepEqual(state.ssd, [1, 1]); assert.deepEqual(state.ram, [3, 3]);
    assert.deepEqual(S.remove(state, 'ssd', 0).ssd, [1]);
    assert.deepEqual(S.change(state, 'ssd', 4, 1).ssd, [1, 4]);
});
test('category and list bounds cannot be bypassed', () => {
    assert.equal(S.change(S.empty(), 'usb', 1), null);
    assert.equal(S.change(S.empty(), 'psu', 1), null);
    assert.equal(S.change(S.empty(), 'ssd', 1, -1), null);
    assert.equal(S.change({ ...S.empty(), ssd: Array(8).fill(1) }, 'ssd', 2), null);
    assert.equal(S.remove(S.empty(), 'ssd', 2), null);
});
test('bounded share URL contains only version and component IDs', () => {
    const state = { ...S.empty(), cpu: 123, gpu: 456, ram: [3, 3], ssd: [4, 5], hdd: [6] };
    assert.equal(S.share(state, 'tr'), '/tr/pc-builder?v=1&cpu=123&gpu=456&ram=3&ram=3&ssd=4&ssd=5&hdd=6');
    assert.equal(S.share(state, 'invalid'), null);
    assert.equal(S.share({ ...state, psu: 7 }, 'en'), null);
    assert.ok(S.share({ ...state, ram: Array(4).fill(2147483647), ssd: Array(8).fill(2147483647), hdd: Array(8).fill(2147483647) }, 'en').length < 2048);
});
