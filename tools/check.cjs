const fs = require('node:fs');
const assert = require('node:assert/strict');
const read = path => fs.readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
const json = path => JSON.parse(read(path));
const version = read('VERSION').trim();
assert.match(version, /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/);
assert(read('releases/'+version+'.md').trim());
const project = json('aftershock_warheads.sbproj');
assert.equal(project.Metadata.WorkshopId, 3857899629);
assert.equal(project.Metadata.ParentPackage, 'facepunch.sandbox');
assert.equal(project.Type, 'addon');
const root = 'Assets/entity/';
const files = fs.readdirSync(root);
const items = files.filter(x => x.endsWith('.sent'));
assert.equal(items.length, 73);
assert.equal(files.filter(x => x.endsWith('.prefab')).length, items.length);
const profiles = new Map();
const src = read('Source/BlastProfile.cs');
for (const [,r,d,p,names] of src.matchAll(/Group\(t, ([\d.]+)f?, ([\d.]+)f?, ([\d.]+)f?, "([^"]+)"\);/g)) {
    for (const id of names.split(' ')) profiles.set(id, [+r,+d,+p]);
}
assert.equal(profiles.size, items.length);
const guids = new Set();
for (const file of items) {
    const item = json(root+file);
    assert(!item.RequiredMount && !item.Developer, file);
    assert(item.Category.startsWith('Aftershock Warheads/'), file);
    assert.equal(item.Prefab.Path, 'entity/'+file.replace(/\.sent$/, '.prefab'));
    const path = 'Assets/'+item.Prefab.Path;
    assert.equal(item.Prefab.Id, json(path+'.meta').guid, path);
    assert(!guids.has(item.Prefab.Id), path);
    guids.add(item.Prefab.Id);
    const components = json(path).RootObject.Components.filter(c => c.__enabled);
    assert.equal(components.filter(c => c.__type === 'ArcadeCharge').length, 1, path);
    const model = 'Assets/'+components.find(c => c.__type === 'Sandbox.Prop').Model;
    const mesh = read(model).match(/filename = "([^"]+\.obj)"/);
    assert(mesh && fs.statSync('Assets/'+mesh[1]).size > 0, model);
}
// Mirror the ordering and equivalent variants tested in the live Sandbox session.
const balance = read('check-balance.txt');
for (const [kind,rows] of [['row',8],['pair',5]]) {
    const line = balance.split('\n').find(l => l.includes(' '+kind+' in new[]'));
    const cases = [...line.matchAll(/"([^"]+)"/g)];
    assert.equal(cases.length, rows);
    for (const [,list] of cases) {
        const ids = list.split(' ');
        for (let i=1;i<ids.length;i++) {
            const a = profiles.get(ids[i-1]), b = profiles.get(ids[i]);
            assert(a && b && a.every((v,k) => kind==='pair' ? v===b[k] : v<b[k]), list);
        }
    }
}
for (const path of ['aw_plume.shader','aw_plume.shader_c','aw_plume.vmat','aw_density.png'])
    assert(fs.statSync(root+'airframes/'+path).size, path);
console.log('Passed: '+items.length+' entities, models, balance, smoke assets and v'+version);
