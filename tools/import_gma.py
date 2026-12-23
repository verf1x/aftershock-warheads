"""Read the two supplied GMod archives without installing or running Lua."""
import os, re, struct, json, io
from pathlib import Path
from srctools.vtf import VTF
from PIL import Image
def unpack(b,o,f='i'): return struct.unpack_from('<'+f,b,o)
def I(b,o): return unpack(b,o)[0]
def string(b,o):return b[o:b.index(b'\0',o)].decode('latin1')
def norm(s):return s.lower().replace('\\','/').replace('//','/')
class GMA:
    def __init__(self,path):
        self.f=open(path,'rb')
        b=self.f.read(4000000)
        assert b[:4]==b'GMAD'
        i=21
        for _ in range(4): i=b.index(b'\0',i)+1
        i+=4
        self.files={}
        pos=0
        while I(b,i):
            p=string(b,i+4)
            i+=5+len(p)
            size=unpack(b,i,'Q')[0]
            self.files[norm(p)]=(pos,size)
            pos+=size
            i+=12
        self.start=i+4
    def get(self,p):
        o,n=self.files[norm(p)]
        self.f.seek(self.start+o)
        return self.f.read(n)
gw=GMA(os.environ['GW'])
gb=GMA(os.environ['GMA'])
sources={}
for name in json.loads(Path('profiles.json').read_text()):
    lua='lua/entities/gw_'+name+'.lua'
    if lua in gw.files:
        sources[name]=(gw,norm(re.search(r'ENT\.Model\s*=\s*"([^"]+)',gw.get(lua).decode('latin1'))[1]))
for name,base in zip('gp250 gp500 gp1000 gbu38 sc100 sc250 sc500 sc1000 hydra nebel rp3 v1'.split(),'250lbgp 500lb 1000lbgp bomb_jdam sc100 sc250 sc500 sc1000 rocket01 nebelwerfer_rocket ty_missile v1'.split()):
    sources[name]=(gb,next(p for p in gb.files if p.endswith('/'+base+'.mdl')))
assert len(sources)==85
def materials(g,b):
    dirs=[string(b,I(b,I(b,216)+k*4)) for k in range(I(b,212))]
    for k in range(I(b,204)):
        t=I(b,208)+64*k
        name=string(b,t+I(b,t))
        for d in dirs:
            vmt=norm('materials/'+d+'/'+name+'.vmt')
            if vmt not in g.files:continue
            hit=re.search(r'\$basetexture"?\s+"?([^"\r\n]+)',g.get(vmt).decode('latin1'),re.I)
            if hit:
                path=norm('materials/'+hit[1].strip().removesuffix('.vmt')+'.vtf')
                if path in g.files:break
        else:path='?'+name
        yield path

import hashlib,sys
out=Path(sys.argv[1])
dest=out/'entity/airframes'
paint=out/'awpaint'
for folder in [dest,paint]:folder.mkdir(exist_ok=True,parents=True)
base=Path('Assets/entity/airframes')
vmat=(base/'enamel.vmat').read_text()
vmdl=(base/'barrel.vmdl').read_text()
sizes=dict(re.findall(r'(\w+):([.\d]+):[.\d]+:\w+',Path('models.cjs').read_text()))
textures={}
def material(g,path):
    if (g,path) in textures:return textures[g,path]
    if path.startswith('?'):
        assert path in ('?eyeglass','?no_material'),path
        img=Image.new('RGB',(16,16),'#25313a')
    else:
        with io.BytesIO(g.get(path)) as stream:
            img=VTF.read(stream).get().to_PIL().convert('RGB')
        img.thumbnail((512,512),Image.Resampling.LANCZOS)
    key='aw_'+hashlib.sha256(str(img.size).encode()+img.tobytes()).hexdigest()[:14]
    img.save(paint/(key+'.png'),optimize=True)
    (paint/(key+'.vmat')).write_text(vmat.replace('entity/airframes/enamel.png','awpaint/'+key+'.png'))
    textures[g,path]=key
    return key

# Source studio model, highest detail, first selection of each body group.
def extract(g,p):
    b=g.get(p)
    v=g.get(p[:-4]+'.vvd')
    x=g.get(p[:-4]+'.dx90.vtx')
    assert b[:4]==b'IDST' and I(v,8)==I(b,8)==I(x,16)
    mats=list(materials(g,b))
    verts=[unpack(v,I(v,56)+48*k+16,'8f') for k in range(I(v,16))]
    if I(v,48):
        fixed=[]
        for k in range(I(v,48)):
            lod,start,count=unpack(v,I(v,52)+k*12,'iii')
            fixed.extend(verts[start:start+count])
        assert len(fixed)==len(verts)
        verts=fixed
    faces=[]
    offset=0
    for part in range(I(b,232)):
        body=I(b,236)+part*16
        model=body+I(b,body+12)
        top=I(x,32)+part*8
        sub=top+I(x,top+4)
        lod=sub+I(x,sub+4)
        assert I(x,lod)==I(b,model+72)
        for k in range(I(x,lod)):
            mesh=model+I(b,model+76)+116*k
            first=offset+I(b,mesh+12)
            mat=material(g,mats[unpack(b,I(b,228)+2*I(b,mesh),'H')[0]])
            xm=lod+I(x,lod+4)+9*k
            for z in range(I(x,xm)):
                group=xm+I(x,xm+4)+25*z
                indices=unpack(x,group+I(x,group+12),str(I(x,group+8))+'H')
                ids=[first+unpack(x,group+I(x,group+4)+j*9+4,'H')[0] for j in indices]
                for n in range(I(x,group+16)):
                    strip=group+I(x,group+20)+27*n
                    count,start=unpack(x,strip,'ii')
                    assert x[strip+18]&1 and count%3==0
                    for j in range(start,start+count,3):
                        faces.append((mat,ids[j:j+3]))
        offset+=sum(I(b,model+148*n+80) for n in range(I(b,body+4)))
    return verts,faces

def fmt(a):return ' '.join(str(round(x,6)) for x in a)
def convert(name,g,p):
    verts,faces=extract(g,p)
    used=sorted({i for mat,tri in faces for i in tri})
    remap={i:j+1 for j,i in enumerate(used)}
    bounds=[(min(q),max(q)) for q in list(zip(*(verts[i] for i in used)))[:3]]
    center=[(a+b)/2 for a,b in bounds]
    axis=max(range(3),key=lambda j:bounds[j][1]-bounds[j][0])
    length=bounds[axis][1]-bounds[axis][0]
    # Original meshes use +X, -X, +Y, -Y or +Z as forward. OBJ +Z imports as +X.
    sign=-1 if name in 'b61 blockbuster blu82 moab mop shell_he shell_in shell_mustard t12'.split() or (axis==1 and name not in ('gbu28','gadget','w48','grandslam','m388','dirtybomb')) else 1
    def rotate(q):
        x,y,z=q
        return [(sign*y,z,sign*x),(-sign*x,z,sign*y),(x,y,z)][axis]
    lines=['o shell']
    for i in used:
        v=verts[i]
        lines.extend(['v '+fmt(rotate([v[k]-center[k] for k in range(3)])),'vt '+fmt([v[6],1-v[7]]),'vn '+fmt(rotate(v[3:6]))])
    prev=None
    for mat,tri in faces:
        if mat!=prev:lines.append('usemtl '+mat);prev=mat
        lines.append('f '+' '.join('/'.join([str(remap[i])]*3) for i in reversed(tri)))
    return '\n'.join(lines)+'\n',sorted({m for m,t in faces}),length

manifest={}
meshes={}
for name,(g,p) in sources.items():
    if p not in g.files:continue
    data,mats,length=convert(name,g,p)
    key=meshes.setdefault(hashlib.sha256(data.encode()).hexdigest(),name)
    (dest/(key+'.obj')).write_text(data)
    mapping=', '.join('{ from = "'+m+'.vmat" to = "awpaint/'+m+'.vmat" }' for m in mats)
    rule='remaps = ['+mapping+'] use_global_default = false'
    if len(mats)==1:rule='remaps = [] use_global_default = true global_default_material = "awpaint/'+mats[0]+'.vmat"'
    doc=re.sub(r'remaps = .*?enamel.vmat"',rule,vmdl)
    scale=round(float(sizes[name])/length,7)
    doc=doc.replace('barrel.obj',key+'.obj').replace('import_scale = 1.0','import_scale = '+str(scale))
    (dest/(name+'.vmdl')).write_text(doc)
    manifest[name]=dict(source=p,mesh=key,materials=mats)
assert len(manifest)==78
(out/'imported.json').write_text(json.dumps(manifest,indent=2)+'\n')
print(len(manifest),'models',len(meshes),'meshes',len(set(textures.values())),'materials')
