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
assert.equal(items.length, 85);
assert.equal(files.filter(x => x.endsWith('.prefab')).length, items.length);
const profiles = new Map();
const src = read('Source/BlastProfile.cs');
for (const [,r,d,p,names] of src.matchAll(/Group\(t, ([\d.]+)f?, ([\d.]+)f?, ([\d.]+)f?, "([^"]+)"\);/g)) {
    for (const id of names.split(' ')) profiles.set(id, [+r,+d,+p]);
}
assert.equal(profiles.size, items.length);
const imported = Object.values(json('tools/gredwitch.json'));
assert.equal(imported.length, 19);
assert.equal(new Set(imported).size, imported.length);
for (const id of imported) assert(profiles.has(id), id);
const originals = json('tools/imported.json');
assert.equal(Object.keys(originals).length, 78);
const titles = new Set(), meshes = new Map(), guids = new Set();
const models = new Set();
for (const file of items) {
    const item = json(root+file);
    const title = item.Title.toLowerCase().replace(/[^a-z0-9а-я]/g, '');
    assert(title && !titles.has(title), item.Title);
    titles.add(title);
    assert(!item.RequiredMount && !item.Developer, file);
    assert(item.Category.startsWith('Aftershock Warheads/'), file);
    assert.equal(item.Prefab.Path, 'entity/'+file.replace(/\.sent$/, '.prefab'));
    const path = 'Assets/'+item.Prefab.Path;
    assert.equal(item.Prefab.Id, json(path+'.meta').guid, path);
    const obj = json(path).RootObject;
    for (const guid of [item.Prefab.Id, json(root+file+'.meta').guid, obj.__guid, ...obj.Components.map(c=>c.__guid)]) {
        assert(guid && !guids.has(guid), file);
        guids.add(guid);
    }
    const components = obj.Components.filter(c => c.__enabled);
    assert.equal(components.filter(c => c.__type === 'ArcadeCharge').length, 1, path);
    const model = 'Assets/'+components.find(c => c.__type === 'Sandbox.Prop').Model;
    const mesh = read(model).match(/filename = "([^"]+\.obj)"/);
    assert(mesh && fs.statSync('Assets/'+mesh[1]).size > 0, model);
    const hash = require('node:crypto').createHash('sha256').update(read('Assets/'+mesh[1])).digest('hex');
    assert(!models.has(model), model);
    models.add(model);
    const id = file.slice(3,-5);
    const original = originals[id];
    assert.equal(mesh[1], 'entity/airframes/'+(original?.mesh ?? id)+'.obj');
    // Variants may point to one shared OBJ. Separate copies are forbidden.
    if (meshes.has(hash)) assert.equal(meshes.get(hash), mesh[1], model);
    meshes.set(hash, mesh[1]);
    for (const mat of original?.materials ?? []) {
        assert(read(model).includes('awpaint/'+mat+'.vmat'), model);
        assert(read('Assets/awpaint/'+mat+'.vmat').includes('awpaint/'+mat+'.png'));
        assert(fs.statSync('Assets/awpaint/'+mat+'.png').size);
    }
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
