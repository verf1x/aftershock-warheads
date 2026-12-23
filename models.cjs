const fs=require('fs'),{execFileSync}=require('child_process');
const folder='Assets/entity/airframes/';
fs.mkdirSync(folder,{recursive:true});
const save=(name,data)=>{if(!fs.existsSync(folder+name)||fs.readFileSync(folder+name,'utf8')!==data)fs.writeFileSync(folder+name,data)};
const paint={ink:'171b20',steel:'646d73',silver:'b3b9b9',chalk:'e4e6dc',yellow:'f4b51c',olive:'505538',pine:'303e32',rust:'90402c',orange:'e85520',red:'b4281c',blue:'4389b5',green:'21633b',navy:'364451',brass:'b89551',sand:'bfab7a',gray:'979e96'};
const colors=Object.keys(paint), W=1024, rgb=Buffer.alloc(W*W*3);
let seed=9;function rand(){return (seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296}
for(let j=0;j<16;j++){
 let base=paint[colors[j]].match(/../g).map(x=>parseInt(x,16));
 for(let y=0;y<256;y++)for(let x=0;x<256;x++){
 let v=(rand()-.5)*15+Math.sin(y*.08+x*.05)*2+Math.cos(x*.015)*3+Math.sin(y*.17+Math.sin(x*.06))*2;
 if(rand()<.004)v+=rand()*50;
 let i=3*((y+(j>>2)*256)*W+x+(j%4)*256);
 for(let c=0;c<3;c++)rgb[i+c]=Math.min(255,Math.max(0,base[c]+v));
 }}
execFileSync('ffmpeg',['-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1024x1024','-i','-','-frames:v','1',folder+'enamel.png'],{input:rgb});
save('enamel.vmat',`Layer0
{
 shader "standard.vfx"
 g_flMetalness "0.24"
 g_flModelTintAmount "1.0"
 TextureColor "entity/airframes/enamel.png"
 TextureNormal "materials/default/default_normal.tga"
 TextureRoughness "materials/default/default_rough.tga"
 TextureAmbientOcclusion "materials/default/default_ao.tga"
}`);
const fmt=n=>+n.toFixed(5),unit=v=>v.map(x=>x/(Math.hypot(...v)||1)),cross=([x,y,z],[a,b,c])=>[y*c-z*b,z*a-x*c,x*b-y*a],sub=(a,b)=>a.map((x,i)=>x-b[i]);
function mesh(id,L,R,vertical=false){
 let lines=['o '+id,'usemtl enamel'],count=0;
 function face(col,pts,ns,uv=[[0,0],[1,0],[1,1],[0,1]]){
 let j=colors.indexOf(col==="sage"?"gray":col);if(j<0)throw Error(col+' '+id);
 let N=unit(cross(sub(pts[1],pts[0]),sub(pts[2],pts[0])));
 let f=['f'];
 for(let i=0;i<pts.length;i++){
 let [x,y,z]=pts[i], [a,b,c]=ns?ns[i]:N,[u,v]=uv[i];
 lines.push('v '+(vertical?[y,x,-z]:[y,z,x]).map(fmt).join(' '),'vt '+fmt((j%4+.075+.85*u)/4)+' '+fmt(1-((j>>2)+.075+.85*v)/4),'vn '+(vertical?[b,a,-c]:[b,c,a]).map(fmt).join(' '));
 count++;f.push([count,count,count].join('/'));
 }
 lines.push(f.join(' '));
 }
 const pi=Math.PI, cs=Math.cos,sn=Math.sin;
 function turn(col,profile,n=36,dy=0,dz=0){
 for(let q=1;q<profile.length;q++){
 let [x,r]=profile[q-1],[X,R2,override]=profile[q];
 for(let i=0;i<n;i++){
 let a=2*pi*i/n,b=2*pi*(i+1)/n;
 let p=(x,r,t)=>[x,dy+cs(t)*r,dz+sn(t)*r],normal=t=>unit([r-R2,cs(t)*(X-x),sn(t)*(X-x)]);
 // Blend normals along the curved body but keep the sharp machined edges.
 let slope=k=>{let [a,b]=profile[k-1],[u,v]=profile[k];return unit([b-v,u-a])};
 let smooth=(k,t)=>{let [u,v]=slope(q);if(k>0&&k<profile.length){
 let [a,b]=slope(k);if(u*a+v*b>.78){u+=a;v+=b}}
 return unit([u,cs(t)*v,sn(t)*v])};
 let pts=[p(x,r,a),p(x,r,b),p(X,R2,b),p(X,R2,a)],ns=[smooth(q-1,a),smooth(q-1,b),smooth(q+1,b),smooth(q+1,a)],u=(x/L+.5),v=X/L+.5,uv=[[u,i/n],[u,(i+1)/n],[v,(i+1)/n],[v,i/n]];
 if(!r||!R2){let k=!r?0:3;pts.splice(k,1);ns.splice(k,1);uv.splice(k,1)}
 face(override||col,pts,ns,uv);
 }
 }}
 function slab(col,poly,w,rot=0,offset=0){
 let pts=z=>poly.map(([x,y])=>[x,y*cs(rot)-z*sn(rot),y*sn(rot)+z*cs(rot)]),lo=pts(offset-w/2),hi=pts(offset+w/2);
 face(col,hi);face(col,[...lo].reverse());
 for(let i=0;i<lo.length;i++){let j=(i+1)%lo.length;face(col,[lo[i],lo[j],hi[j],hi[i]])}
 }
 function box(col,x,y,z,l,h,w,a=0){slab(col,[[x-l/2,y-h/2],[x+l/2,y-h/2],[x+l/2,y+h/2],[x-l/2,y+h/2]],w,a,z)}
 function band(c,x,w,r=R){turn(c,[[x-w/2,r*.985],[x-w/2,r*1.013],[x+w/2,r*1.013],[x+w/2,r*.985]])}
 function finish(){
 save(id+'.obj',lines.join('\n')+'\n');
 let path='entity/airframes/'+id+'.obj';
 save(id+'.vmdl',`<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:modeldoc29:version{3cec427c-1b0e-4d48-a90a-0436f33a6041} -->
{ rootNode = { _class = "RootNode" children = [
 { _class = "MaterialGroupList" children = [ { _class = "DefaultMaterialGroup" remaps = [] use_global_default = true global_default_material = "entity/airframes/enamel.vmat" } ] },
 { _class = "RenderMeshList" children = [ { _class = "RenderMeshFile" name = "shell" filename = "${path}" import_scale = 1.0 } ] },
 { _class = "PhysicsShapeList" children = [ { _class = "PhysicsHullFile" name = "hull" filename = "${path}" surface_prop = "metal" import_scale = 1.0 } ] }
 ] } }`);
 }
 return {box,turn,slab,finish,band,face};
}
// Relative proportions tuned for readable Sandbox props. X points toward the nose.
const imported=require('./tools/imported.json');
const groups={
 missile:'v1:185:11:gray rp3:76:3:pine nebel:44:4:pine hydra:64:2:olive aim:114:3:chalk sparrow:139:4:chalk falcon:87:3.7:chalk hvar:68:2.8:silver tim:116:6:silver type4:58:4:pine harpoon:151:7:gray tomahawk:211:10:silver sm2:181:7:chalk r17:310:14:pine taepodong:360:15:chalk',
 egg:'fatman_norm:128:30:yellow fatman:128:30:yellow rds1:132:30:olive gadget:58:28:steel mk5:126:24:steel mk5_dirt:126:24:steel',
 boxfin:'gp1000:80:8:pine gp500:62:6:pine gp250:48:5:pine littleboy:120:14:pine littleboy_fizzle:120:14:pine thin_man:191:13:navy castle:151:28:steel t12:182:23:olive blockbuster:90:15:pine m64:56:7:olive m65:67:9:olive m118:92:12:olive no25:61:6:pine no50:78:8:pine no80:103:9:pine',
 heavy:'tsar:274:40:chalk moab:290:20:green blu82:142:26:olive foab:211:21:gray mop:220:15:olive gbu28:202:8:olive mark77:92:9:olive fae:100:9:gray cbu:86:8:olive',
 general:'sc1000:111:11:steel sc500:83:9:steel sc250:69:7:steel sc100:49:5:steel grandslam:254:23:pine tallboy:194:18:olive sc1800:142:13:steel fab50:42:4:gray fab100:52:5:steel fab250:72:6:gray fab500:88:8:gray fab5000:190:21:gray',
 slick:'gbu38:93:6:gray agm62:131:9:chalk agm62nuke:131:9:chalk b61:140:7:silver bolt:127:7:olive gp100:74:5:olive gp1000lb:133:6:olive jdam:116:9:olive mk82:88:6:olive mk83:116:8:olive mk84:148:9:olive',
 shell:'shell_he:28:3.6:olive shell_in:28:3.6:rust shell_mustard:28:3.6:yellow w48:34:3.6:ink w88:62:12:navy m388:32:6:olive m390:32:6:blue',
 special:'gas_canister:32:6:rust barrel:35:12:rust tannerite:9:4:chalk trash:35:13:steel dirtybomb:29:10:olive balls:11:5:brass fart:14:5:blue tnt:12:4:red c4:12:4:sand m61:6:1.9:olive'
};
for(let [family,list] of Object.entries(groups))for(let item of list.split(' ')){
 let [id,l,r,c]=item.split(':'),L=+l,R=+r;
 if(imported[id])continue;
 let {turn,slab,box,band,finish,face}=mesh(id,L,R,family==='special'&&!['c4','tnt'].includes(id));
 let is=(...ids)=>ids.includes(id);
 const PI=Math.PI;
 function shell(path,n=40){turn(c,path.map(([u,v,m])=>[(u-.5)*L,v*R,m]),n)}
 function stripe(x,w,col='ink',s=1){band(col,(x-.5)*L,w*L,R*s)}
 function fins(x,y,tip0,tip1,h,col,thick=.055,m=4,base=.7,off=PI/4){
 for(let f=0;f<m;f++)slab(col,[[x,base],[y,base],[tip1,h],[tip0,h]].map(([u,v])=>[(u-.5)*L,v*R]),R*thick,off+2*f*PI/m)
 }
 function cage(x,y,H,col){for(let i=0;i<4;i++)box(col,((x+y)/2-.5)*L,H*R,0,L*(y-x),.044*R,2*H*R,i*PI/2)}
 function fasteners(x,r,n=18){for(let i=0;i<n;i++)box('steel',(x-.5)*L,R*r,0,.048*R,.031*R,.052*R,2*i*PI/n)}
 function rail(x,y,col='steel',rot=PI/2){box(col,(x-.5)*L,R,0,y*L,R*.09,R*.13,rot)}
 if(family==='missile'){
 let short=is('hydra','nebel','rp3','hvar','type4','tim'),big=is('r17','taepodong'),w=is('v1','tomahawk','harpoon');
 let tip=short?'olive':is('aim')?'ink':big?'ink':'chalk';
 shell([[.018,0],[.018,.57,'ink'],[0,.73,'steel'],[0,.92,'steel'],[.014,.99,'steel'],[.055,1],[.68,1],[.75,1,big?'sage':c],[.82,1,is('aim')?'steel':short?'pine':c],[.89,w?.97:.82,tip],[.96,w?.7:.4,tip],[.994,w?.32:.12,tip],[1,0,'ink']]);
 stripe(.065,.015,'steel');stripe(.25,.006,'steel');stripe(.685,.015,big?'chalk':'yellow');stripe(.697,.004);stripe(.81,.009,'steel');
 if(short){fins(.009,.17,0,.105,3.35,'steel',.09);stripe(.61,.07,id==='tim'?'navy':'pine');stripe(.755,.025,'yellow');}
 else if(big){fins(.01,.16,0,.055,2,c);stripe(.055,.027,'ink');stripe(.56,.02,'ink');rail(.42,.54)}
 else {
 fins(.015,.185,.002,.081,is('aim')?3.9:2.9,is('aim','sparrow')?'steel':c,.09);
 if(is('sparrow','falcon','harpoon','sm2'))fins(.30,.59,.33,.396,is('sparrow')?4.7:2.25,c,.087);
 if(is('aim','falcon')){fins(.714,.811,.7,.726,2.77,'steel',.1);stripe(.79,.055,'steel')}
 if(id==='v1'){
   fins(.37,.54,.39,.51,5.1,'pine',.12,2,.75,0);
   box('steel',-.28*L,0,1.3*R,.13*L,.16*R,1.1*R);
   turn('steel',[[-.52*L,0],[-.52*L,.3*R],[-.21*L,.47*R],[-.13*L,.47*R],[-.13*L,0]],24,0,1.86*R);
 }
 if(id==='tomahawk'){fins(.348,.483,.305,.412,5.3,'gray',.105,2,.75,0);box('steel',-.24*L,0,-R,.17*L,.83*R,.52*R)}
 stripe(.41,.016,'rust'); stripe(.605,.004,'ink');rail(.485,.35,'gray');rail(.37,.2,'steel',-PI/2)
 }
 }else if(family==='egg'){
 if(id==='gadget'){
 shell(Array.from({length:25},(_,i)=>[.5-.5*Math.cos(i*PI/24),Math.sin(i*PI/24)]));stripe(.5,.05,'ink');fasteners(.5,1.02,30);
 for(let j=0;j<12;j++)box('silver',0,.995*R,0,.31*R,.1*R,.24*R,PI*j/6)
 }else if(id.startsWith('mk5')){
 shell([[0,0],[0,.49],[.15,.54],[.54,.9],[.7,1],[.85,.99],[.965,.88],[1,.74],[1,0,'ink']]);fins(0,.27,.005,.14,1.03,c,.045,4,.43);stripe(.73,.014);fasteners(.73,1.014)
 }else{
 shell([[.18,0],[.18,.27],[.26,.43],[.38,.69],[.51,.91],[.59,.98],[.66,1],[.73,.982],[.805,.913],[.88,.762],[.931,.602],[.963,.445,'ink'],[.987,.281,'ink'],[1,.07,'ink'],[1,0,'ink']],56);
 stripe(.651,.024,'ink');stripe(.659,.007,'steel',1.012);stripe(.523,.019,'ink',.925);fasteners(.651,1.021,32);
 fins(.008,.483,0,.186,1.165,c,.031,4,.21);
 cage(.005,.147,.827,c);cage(.142,.153,.847,'ink');
 for(let i=0;i<4;i++){let a=PI*.5*i;box('ink',.075*L,.974*R,0,.123*L,.041*R,.058*R,a);box('steel',.146*L,R,0,R*.24,R*.09,R*.125,a)}
 }
 }else if(family==='special'){
 if(id==='c4'||id==='tnt'){
 if(id==='c4')box(c,0,0,0,L,R*2,R*1.35);
 else for(let j=-1;j<2;j++)for(let k of [-1,1])turn(c,[[-L/2,0],[-L/2,R*.31],[L/2,R*.31],[L/2,0,'sand']],16,j*R*.63,k*R*.32);
 for(let k of [-1,1])box('ink',k*L*.31,0,0,L*.115,R*2.05,R*1.42);
 box('steel',0,0,R*.82,.375*L,1.3*R,.34*R);box('ink',0,0,R,.28*L,R,.07*R);box('red',0,0,1.04*R,L*.22,.29*R,.02*R)
 }else if(is('balls','m61')){
 shell([[0,0],[.04,.47],[.16,.81],[.35,1],[.51,.98],[.64,.85],[.77,.5],[.78,.32],[.93,.32,'steel'],[.93,0,'steel']]);box('ink',L*.46,0,.3*R,.1*L,.41*R,1.55*R);box('ink',L*.21,0,R,.55*L,.37*R,.13*R)
 }else{
 shell([[0,0],[0,1],[.81,1],[.94,id==='gas_canister'?.48:1],[.96,id==='gas_canister'?.23:1,'steel'],[.96,0,'steel']]);
 for(let x of [.02,.29,.68,.807])stripe(x,.034,'steel',1.024);
 if(id==='gas_canister')box('red',L*.48,0,0,.09*L,R*.22,R*.83);else stripe(.55,.17,is('barrel','dirtybomb')?'yellow':'navy')
 }
 }else if(family==='shell'){
 if(is('m388','m390')){shell([[0,0],[0,.33],[.4,.33],[.52,.83],[.67,1],[.8,1],[.92,.81],[.985,.5],[1,0]]);fins(0,.22,0,.14,.95,c,.07,4,.2);stripe(.72,.04,'yellow')}
 else{shell([[0,0],[0,1],[.24,1],[.55,id==='w88'?.55:1],[.75,.65],[.985,.09,'steel'],[1,0]]);stripe(.065,.044,'brass');stripe(.21,.036,'yellow')}
 }else if(family==='boxfin'){
 let little=id.startsWith('littleboy')||id==='thin_man';
 shell([[.13,0],[.13,.45],[.26,.64],[.36,1],[.82,1],[.92,.965],[.966,.88],[.99,.64],[1,.3],[1,0,'steel']]);
 fins(0,.36,0,.2,1.38,c,.044,4,.35);cage(.002,little?.228:.144,.983,c);
 stripe(.382,.028,'ink');stripe(.805,.014,little?'ink':'yellow');fasteners(.38,1.022);rail(.55,.12);
 if(little){stripe(.46,.018,'steel');stripe(.77,.023);stripe(.898,.023,'ink',.98)}
 }else if(family==='heavy'){
 let tsar=id==='tsar',moab=id==='moab',stub=is('blu82','mop','mark77','cbu','fae');
 shell([[0,0],[0,stub?.69:.52],[.08,.72],[.215,1],[.79,1],[.9,stub?.98:.89],[.97,stub?.94:.58,tsar?'ink':c],[.99,.39,tsar?'ink':'steel'],[1,.15,tsar?'ink':'steel'],[1,0]]);
 fins(.01,.259,.004,.112,tsar?1.52:1.35,moab?'silver':tsar?'steel':c,.064,4,.45);
 if(tsar){cage(.008,.066,1.076,'steel');stripe(.275,.008,'steel');stripe(.72,.009,'steel');stripe(.59,.005,'gray');fasteners(.276,1.01,32)}
 else if(moab){stripe(.31,.045,'chalk');for(let j=0;j<4;j++)rail(.57,.4,'sage',j*PI/2+PI/4)}
 else {stripe(.746,.023,'yellow');stripe(.3,.015,'ink');stripe(.24,.006,'silver')}
 rail(.56,.14);
 }else{
 let classic=family==='general',pan=is('agm62','agm62nuke'),guide=is('gbu38','gp1000lb','bolt','jdam');
 shell([[0,0],[0,.38],[.13,.52],[.28,.86],[.425,1],[.635,1],[.76,classic?.99:.924],[.87,classic?.87:.71],[.944,pan?.76:.44],[.986,pan?.55:.23,'steel'],[1,pan?.33:.1,pan?'ink':'steel'],[1,0,'ink']]);
 fins(0,.24,.015,.135,classic?1.25:1.61,classic?c:'sage',.06,4,.31);
 if(id.startsWith('fab')||id.startsWith('sc'))turn(c,[[-L/2,R*1.21],[-L/2,R*1.26],[-L*.382,R*1.26],[-L*.382,R*1.21],[-L/2,R*1.21]]);
 if(pan)fins(.25,.77,.19,.41,2.4,'chalk',.066);
 if(guide){fins(.812,.924,.805,.85,1.57,'steel');rail(.53,.43)}
 stripe(.604,.017,id==='b61'?'steel':'yellow');stripe(.42,.006,'steel');stripe(.233,.009,'ink',.766);rail(.5,.102,c)
 }
 // Paint compact stencil glyphs directly on the curved skin.
 const font={A:'25755',B:'65656',C:'34443',D:'65556',E:'74647',F:'74644',G:'34553',H:'55755',I:'72227',J:'11152',K:'55655',L:'44447',M:'57755',N:'57775',O:'25552',P:'65644',Q:'25573',R:'65655',S:'74217',T:'72222',U:'55557',V:'55552',W:'55775',X:'55255',Y:'55222',Z:'71247','-':'00700',0:'75557',1:'26227',2:'71247',3:'71317',4:'55711',5:'74617',6:'74757',7:'71122',8:'75757',9:'75717'};
 function print(label,center,radius,px,color){
 for(let side of [-1,1])for(let n=0;n<label.length;n++)for(let row=0;row<5;row++)for(let b=0;b<3;b++){
 if(!((font[label[n]]?.[row]||0)&(4>>b)))continue;
 let x=(center-.5)*L-side*px*(n*4+b-2*label.length+1),z=px*(2-row);
 let corner=(i,j)=>{let h=z+j*px*.51;return [x-side*i*.51*px,side*Math.sqrt((radius+.016)**2-h*h),h]};
 face(color,[corner(-1,-1),corner(1,-1),corner(1,1),corner(-1,1)]);
 }}
 let codes={aim:'AIM-9',sparrow:'AIM-7',hvar:'HVAR',harpoon:'AGM-84',r17:'R-17',falcon:'AIM-26',sm2:'SM-2',tomahawk:'BGM-109',tim:'TIM',type4:'T-4',taepodong:'TD-1',b61:'B61',mk82:'MK82',mk83:'MK83',mk84:'MK84',moab:'MOAB',littleboy:'L-11',littleboy_fizzle:'L-12',castle:'MK21',tsar:'220',barrel:'OIL'};
 let label=codes[id]||id.toUpperCase().replace(/_/g,'-').slice(0,7);
 if(family==='missile')print(label,.52,R,.099*R,['chalk','silver','gray'].includes(c)?'ink':'chalk');
 if(family==='heavy')print(label,.51,R,Math.min(.25*L/(label.length*4),R*(id==='moab'?.184:.065)),c==='chalk'?'ink':'chalk');
 if(family==='boxfin')print(label,.59,R,Math.min(.2*L/(4*label.length),R*.065),'sand');
 if(family==='slick'||family==='general')print(label,.513,R,Math.min(.136*L/(label.length*4),R*.075),c==='olive'?'sand':'ink');
 if(id.startsWith('fatman')||id==='rds1'){
 let code=id==='fatman_norm'?'F31':id==='fatman'?'F32':'RDS';
 print(code,.697,R,.018*R,id==='rds1'?'chalk':'ink');
 for(let sign of [-1,1]){
 box('ink',-.422*L,sign*.84*R,0,.097*L,.012*R,.063*R);
 box('steel',-.422*L,sign*.84*R,R*.226,.048*L,.023*R,.07*R);
 }
 }
 if(id.endsWith('_dirt')||id==='fatman'||id.endsWith('fizzle'))stripe(id==='fatman'?.65:id==='mk5_dirt'?.742:.59,.02,'orange',1.026);
 if(id==='agm62nuke')stripe(.55,.029,'orange');
 finish();
}
