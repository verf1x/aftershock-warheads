const fs=require('fs');
const parts=['ArcadeCharge','RocketHints','BlastProfile','BlastCover','MotorTrail','WarheadWave','FalloutSystem','WarheadsRemote'];
const script=parts.map(name=>fs.readFileSync('Source/'+name+'.cs','utf8').trim()).join('\n\n')+'\n';
if(/mount:\/\/|RequiredMount/.test(script))throw Error('External asset mount');
fs.writeFileSync('Assets/entity/ArcadeCharge.csx',script);
