/* Run: node PcBenchmark.Tests/JavaScript/comparison-state.test.cjs */
const assert = require('node:assert/strict');
const rules = require('../../PcBenchmark.Web/wwwroot/js/comparison-state.js');
const cpu = { id: 1, slug: 'cpu-one', name: 'CPU one', kind: 'cpu' };
const cpu2 = { id: 2, slug: 'cpu-two', name: 'CPU two', kind: 'cpu' };
const gpu = { id: 3, slug: 'gpu-one', name: 'GPU one', kind: 'gpu' };
const results = [];
function check(name, action) { action(); results.push({ name, passed: true }); }
check('First selection is immutable', () => { const old = []; assert.deepEqual(rules.add(old, cpu).items, [cpu]); assert.equal(old.length, 0); });
check('Duplicate id rejected', () => assert.equal(rules.add([cpu], { ...cpu, slug: 'different' }).error, 'duplicate'));
check('Duplicate slug rejected', () => assert.equal(rules.add([cpu], { ...cpu, id: 99 }).error, 'duplicate'));
check('Mixed hardware rejected', () => assert.equal(rules.add([cpu], gpu).error, 'mixed'));
check('Second selection allowed', () => assert.deepEqual(rules.add([cpu], cpu2).items, [cpu, cpu2]));
check('Maximum two products', () => assert.equal(rules.add([cpu, cpu2], { ...cpu, id: 4, slug: 'cpu-three' }).error, 'full'));
check('Remove allows replacement', () => assert.deepEqual(rules.add(rules.remove([cpu, cpu2], cpu2.id), { ...cpu2, id: 5 }).items.map(x => x.id), [1, 5]));
check('Cannot navigate with one selection', () => assert.equal(rules.url([cpu], 'tr'), null));
check('TR and EN URLs', () => { assert.equal(rules.url([cpu, cpu2], 'tr'), '/tr/compare/cpu/cpu-one/cpu-two'); assert.equal(rules.url([cpu, cpu2], 'en'), '/en/compare/cpu/cpu-one/cpu-two'); });
check('GPU URL', () => assert.equal(rules.url([gpu, { ...gpu, id: 4, slug: 'gpu-two' }], 'en'), '/en/compare/gpu/gpu-one/gpu-two'));
check('Unsafe stored payloads are rejected', () => { assert.deepEqual(rules.restore([null, { ...cpu, slug: '../admin' }]), []); assert.deepEqual(rules.restore({ items: [cpu] }), []); assert.deepEqual(rules.restore([{ ...cpu, id: '1' }]), []); });
check('Mixed or duplicate persisted selections removed', () => { assert.deepEqual(rules.restore([cpu, gpu]), [cpu]); assert.deepEqual(rules.restore([cpu, cpu]), [cpu]); assert.equal(rules.restore([cpu, cpu2, gpu]).length, 2); });
check('Unknown culture and duplicate navigation rejected', () => { assert.equal(rules.url([cpu, cpu2], 'de'), null); assert.equal(rules.url([cpu, cpu], 'tr'), null); });
module.exports = results;
if (require.main === module) console.log(JSON.stringify({ passed: results.length, failed: 0, results }, null, 2));
