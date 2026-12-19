// Render-only meshes. Scale is set by the particle renderer in game.
const fs = require('fs');
const folder = 'Assets/entity/airframes/';
const save = (name, data) => fs.writeFileSync(folder + name, data + '\n');
const {sin,cos,PI} = Math;
function mesh(name, slices, rings, shape) {
    const lines = ['o ' + name, 'usemtl char', 's 1'];
    for(let i=0;i<=rings;i++) {
        const a = PI*(i/rings-.5);
        for(let j=0;j<slices;j++) {
            const b = 2*PI*j/slices;
            const p = shape(cos(a)*cos(b),sin(a),cos(a)*sin(b));
            lines.push('v '+p.map(n=>n.toFixed(5)).join(' '),'vt '+j/slices+' '+i/rings);
        }
    }
    const face = (...ids)=>lines.push('f '+ids.map(k=>k+'/'+k).join(' '));
    for(let i=0;i<rings;i++) for(let j=0;j<slices;j++) {
        const a=i*slices+j+1, b=i*slices+(j+1)%slices+1;
        if(i>0) face(a,a+slices,b);
        if(i<rings-1) face(b,a+slices,b+slices);
    }
    save(name+'.obj',lines.join('\n'));
    const header=fs.readFileSync(folder+'fab100.vmdl','utf8').split(/\r?\n/)[0];
    save(name+'.vmdl',header+`
{ rootNode = { _class = "RootNode" children = [
 { _class = "MaterialGroupList" children = [ { _class = "DefaultMaterialGroup" remaps = [] use_global_default = true global_default_material = "entity/airframes/${name==='aw_shard'?'aw_char':'aw_flame'}.vmat" } ] },
 { _class = "RenderMeshList" children = [ { _class = "RenderMeshFile" name = "effect" filename = "entity/airframes/${name}.obj" import_scale = 1.0 } ] }
 ] } }`);
}
save('aw_char.vmat',`Layer0
{
 shader "standard.vfx"
 g_flModelTintAmount "1.0"
 TextureColor "materials/default/default_color.tga"
 TextureNormal "materials/default/default_normal.tga"
 TextureRoughness "materials/default/default_rough.tga"
 TextureAmbientOcclusion "materials/default/default_ao.tga"
}`);
// Tileable turbulent mask for the incandescent lobes.
const width=256, pixels=Buffer.alloc(width*width);
let seed=728;
const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
const grid=Array.from({length:width*width},random);
function noise(u,v,n) {
    const x=Math.floor(u*n), y=Math.floor(v*n);
    const sample=(i,j)=>grid[(i&(n-1))+width*(j&(n-1))];
    const mix=(a,b,t)=>a+(b-a)*t*t*(3-2*t);
    return mix(mix(sample(x,y),sample(x+1,y),u*n-x),mix(sample(x,y+1),sample(x+1,y+1),u*n-x),v*n-y);
}
for(let i=0;i<pixels.length;i++){
    const u=i%width/width,v=Math.floor(i/width)/width;
    const x=u+.09*noise(u,v,8),y=v+.09*noise(v,u,8);
    let s=0;
    for(let n=8;n<=256;n*=2) s+=(noise(x,y,n)-.5)*Math.pow(8/n,.53);
    pixels[i]=255*Math.max(0,Math.min(1,.38+s*1.14));
}
require('child_process').execFileSync('ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pix_fmt','gray','-s','256x256','-i','-','-frames:v','1',folder+'aw_noise.png'],{input:pixels});
save('aw_flame.vmat',`Layer0
{
 shader "standard.vfx"
 F_UNLIT 1
 F_TRANSLUCENT 1
 F_ADDITIVE_BLEND 1
 g_flModelTintAmount "1.0"
 TextureTranslucency "entity/airframes/aw_noise.png"
 TextureColor "entity/airframes/aw_noise.png"
 TextureNormal "materials/default/default_normal.tga"
 TextureRoughness "materials/default/default_rough.tga"
 TextureAmbientOcclusion "materials/default/default_ao.tga"
}`);
mesh('aw_shard',5,4,(x,y,z)=>[x*.38+y*y*.22,y+.14*x,z*.095+.16*y*y-.1*x*y]);
mesh('aw_billow',32,20,(x,y,z)=>{
    let r=1;
    for(const f of [4,8,16]) r+=.72/f*(sin(x*f+2*z)*cos(y*f)+sin(z*f-3*y)*cos(f*x));
    return [x*r,y*r,z*r];
});
