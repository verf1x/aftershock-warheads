const fs=require('fs');
const parts=['ArcadeCharge','RocketHints','BlastProfile','BlastCover','MotorTrail','WarheadWave','FalloutSystem','WarheadsRemote'];
const script=parts.map(name=>fs.readFileSync('Source/'+name+'.cs','utf8').trim()).join('\n\n')+'\n';
// Breen registers nested types by short name across addons. ArcadeCharge is
// the existing component name stored in all 73 prefabs and saved builds.
for (const [,name] of script.matchAll(/^\s*(?:(?:public|internal|private|protected|sealed|static|abstract|readonly|partial)\s+)*(?:class|struct|interface|enum|record)\s+(\w+)/gm)) {
    if (name !== 'ArcadeCharge' && !/^AW[A-Z]/.test(name))
        throw Error('Use an AW prefix for shared script type: '+name);
}
if(/mount:\/\/|RequiredMount/.test(script))throw Error('External asset mount');
fs.writeFileSync('Assets/entity/ArcadeCharge.csx',script);
