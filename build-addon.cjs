const fs=require('fs');
const parts=['ArcadeCharge','RocketHints','BlastProfile','BlastCover','MotorTrail','WarheadWave','FalloutSystem','WarheadsRemote'];
const script=parts.map(name=>fs.readFileSync('Source/'+name+'.cs','utf8').trim()).join('\n\n')+'\n';
// Every spawnable item must have exactly one gameplay profile.
const ids=new Set(fs.readdirSync('Assets/entity').filter(f=>/^aw_.*\.sent$/.test(f)).map(f=>f.slice(3,-5)));
for(const [,group] of script.matchAll(/Group\(t,.*?"([a-z0-9_ ]+)"\);/g)) {
    for(const id of group.split(' ')) if(!ids.delete(id)) throw Error('Duplicate or unknown profile: '+id);
}
if(ids.size)throw Error('Missing blast profiles: '+[...ids].join(', '));
// Breen registers nested types by short name across addons. ArcadeCharge is
// the existing component name stored in all 73 prefabs and saved builds.
for (const [,name] of script.matchAll(/^\s*(?:(?:public|internal|private|protected|sealed|static|abstract|readonly|partial)\s+)*(?:class|struct|interface|enum|record)\s+(\w+)/gm)) {
    if (name !== 'ArcadeCharge' && !/^AW[A-Z]/.test(name))
        throw Error('Use an AW prefix for shared script type: '+name);
}
if(/mount:\/\/|RequiredMount/.test(script))throw Error('External asset mount');
const version = fs.readFileSync('VERSION','utf8').trim();
if (!/^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$/.test(version)) throw Error('Expected MAJOR.MINOR.PATCH');
const repo = 'https://github.com/verf1x/sbox-aftershock-warheads';
const header = `[url=${repo}/releases/tag/v${version}]v${version}[/url] · [url=${repo}]GitHub[/url] · [url=${repo}/issues/new/choose]Report a bug[/url]`;
const body = fs.readFileSync('Workshop-EN.txt','utf8').replace(/\r\n/g,'\n')
    .split('\n').filter(line => !line.includes(']Report a bug[/url]')).join('\n').replace(/\n{3,}/g,'\n\n').trim();
fs.writeFileSync('Workshop-EN.txt',header+'\n\n'+body+'\n');
fs.writeFileSync('Assets/entity/ArcadeCharge.csx',script.replace(/\r\n/g,'\n'));
