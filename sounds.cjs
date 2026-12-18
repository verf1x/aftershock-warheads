// Original game audio, rendered at build time. Banded noise and a decaying pitch sweep.
const {execFileSync}=require('child_process');
let seed=63773;
function noise(){return (seed=(Math.imul(seed,1664525)+1013904223)>>>0)/2147483648-1}
for(let [name,duration] of [['roll',5.9],['launch',1.45]]){
 let sr=24000,len=duration*sr,a=Buffer.alloc(len*2),phase=0,lo=0,mid=0,hi=0,env=0;
 for(let i=0;i<len;i++){
 let t=i/sr,n=noise();
 lo+=(n-lo)*.021;mid+=(n-mid)*.091;hi+=(n-hi)*.41;env+=(noise()-env)*.002;
 let y;
 if(name==='roll'){
 phase+=2*Math.PI*(34+51*Math.exp(-t*9))/sr;
 let pulse=Math.exp(-t*6)+.49*Math.exp(-Math.abs(t-.234)*15)+.25*Math.exp(-Math.abs(t-.57)*10);
 y=(lo*7+(mid-lo)*1.1+(hi-mid)*.2)*Math.exp(-t*.58)*(.68+env*5)+pulse*(Math.sin(phase)*.72+(mid-lo)*1.5+hi*.33)+n*.61*Math.exp(-30*t);
 }else{
 phase+=2*Math.PI*(220-165*Math.exp(-5*t))/sr;
 y=((mid-lo)*1.8+lo*3+hi*.59+n*.2+.083*Math.sin(phase))*Math.exp(-2*t);
 }
 y=Math.tanh(y)*.89*Math.min(1,t*900,(duration-t)*2.8);
 a.writeInt16LE(Math.round(32767*y),2*i);
 }
 execFileSync('ffmpeg',['-y','-loglevel','error','-f','s16le','-ar',String(sr),'-ac','1','-i','-','Assets/awfx/'+name+'.wav'],{input:a});
}
