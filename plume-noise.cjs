// Build the same lattice as the original procedural plume. Store paired
// Z slices so the GPU can interpolate all eight corners in one sample.
const {execFileSync}=require('node:child_process');
const width=256, height=1024;
const pixels=Buffer.alloc(width*height*3);
function sample(n) {
    const v=(Math.imul(n,747796405)+2891336453)>>>0;
    const h=Math.imul((v>>>((v>>>28)+4))^v,277803737);
    return Math.round((((h>>>22)^h)>>>0)*255/4294967296);
}
for(let y=0;y<height;y++) for(let x=0;x<width;x++) {
    const n=x+157*(y-256), i=3*(y*width+x);
    pixels[i]=sample(n);
    pixels[i+1]=sample(n+113);
}
execFileSync('ffmpeg',['-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',width+'x'+height,'-i','-','-frames:v','1','Assets/entity/airframes/aw_density.png'],{input:pixels});
