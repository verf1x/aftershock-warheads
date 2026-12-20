import sbox.surface.v1;

public struct AWVolumeData
{
    public float4 Center : TEXCOORD4;
    public float2 Profile : TEXCOORD5;
}


[Translucent]
public struct AWMist : ISurface
{
    typealias Varyings = AWVolumeData;
    [Feature, Blend(BlendMode.Alpha)] bool UseAlpha = true;
    [Feature, TwoSided] bool BothSides = true;
    [Group("Fog")] bool FogEnabled = false;

    public void Vertex(inout WorldVertexInput v, inout Varyings values)
    {
        // The unrotated dev box supplies culling bounds. Its three half
        // extents encode plume size, normalized age and shape per instance.
        float3 scale = abs((v.Position-v.ObjectOrigin)/v.ObjectPosition);
        values.Center = float4(v.ObjectOrigin, scale.x*6.25);
        values.Profile = float2(saturate((scale.y/scale.x-1)*2),round((scale.z/scale.x-1)*10));
        v.Position = v.Camera + v.ObjectPosition;
    }

    [Attribute("DepthChainDownsample"), Srgb(false)] Texture2D OpaqueDepth;
    [Sampler(Filter.Bilinear, Address.Wrap)] SamplerState NoiseFilter;
    [Srgb(false), Pack(TextureFormat.RGBA8888), Channel(Mask.RGB, Inputs.Color)] Texture2D Color;

    static float4 hash4(float4 x)
    {
        uint4 v=uint4(int4(x))*747796405u+2891336453u;
        uint4 h=((v>>((v>>28u)+4u))^v)*277803737u;
        return float4((h>>22u)^h)*(1.0/4294967296.0);
    }

    static float exactNoise(float3 x)
    {
        float3 p=floor(x);
        float3 q=frac(x);
        q=q*q*(3.0-2.0*q);
        float4 u=dot(p,float3(1,157,113))+float4(0,1,157,158);
        float4 h=lerp(hash4(u),hash4(u+113),q.z);
        float2 k=lerp(h.xy,h.zw,q.y);
        return lerp(k.x,k.y,q.x);
    }

    // Fold the shared lattice index onto 157-column rows. R and G store
    // adjacent Z slices. The extra column keeps bilinear reads continuous.
    float noise3(float3 x, bool ready)
    {
        if(!ready) return exactNoise(x);
        float3 p=floor(x);
        float3 q=frac(x);
        q=q*q*(3.0-2.0*q);
        float index=dot(p,float3(1,157,113));
        float row=floor((index+.5)/157.0);
        float2 uv=(float2(index-row*157.0,row+256.0)+q.xy+.5)/float2(256,1024);
        float2 k=Color.SampleLevel(NoiseFilter,uv,0).rg;
        return lerp(k.x,k.y,q.z);
    }

    // Curl the noise around the rim, then advect finer wisps upwards.
    float field(float3 p,float time,float rise,float spread,float wind,float kind, bool ready, out float gap)
    {
        float height=3.24*rise;
        // The volume itself travels downwind. Upper layers outrun the
        // base and the trailing edge breaks up into thinner wisps.
        float phase = time/(kind<.5 ? 30.0 : 7.0);
        float tear = smoothstep(.16,1.0,phase);
        float shear = saturate(p.z/max(.6,height+.35));
        p.x -= wind*(shear-.5);
        p.y -= tear*.23*sin(p.z*3.1-time*.84+p.x*1.35);
        p.x /= 1+tear*(kind<.5?.52:1.04);
        p.z += tear*.16*sin(4*p.y+time*.91+p.x*1.7);
        float radial=length(p.xy);
        float z=p.z-height;
        float d;
        if(kind<.5)
        {
            float cap=length(float2(radial*.45,z-.13*spread))-.83*spread;
            float rim=length(float2(radial-1.16*spread,z+.04*spread))-.64*spread;
            float stem=max(abs(p.z-height*.5)-height*.51,radial-(.32+.30*pow(saturate(abs(p.z/max(height,.1)*2-1)),2))*spread);
            d=min(stem,min(cap,rim));
        }
        else
        {
            // A rolling puff without the cap or stem. Pressure bursts and
            // gas spread sideways, while hot smoke rises in a taller column.
            float aspect = kind==2 ? .56 : kind==4 ? .46 : kind==3 ? .85 : 1;
            float vertical = kind==2 || kind==4 ? 1.65 : kind==3 ? .79 : 1;
            d=length(float2(radial*aspect,z*vertical))-.81*spread;
        }
        d += tear*(kind<.5?.48:.45);
        // The maximum sum of noise weights is one. Outside these
        // thresholds density is constant, independent of all four octaves.
        float bound=.528+.195*tear;
        gap = d-bound;
        if(d>bound || p.z<-.15) return 0;
        if(d<-.684-.164*tear) return smoothstep(-.15,.10,p.z);
        float3 v=p;
        v.y+=tear*.23*sin(4.5*p.x+time*.56+3*p.z);
        float a=time*.63+radial*1.6;
        float roll=smoothstep(-1.0,0.0,z);
        v.xy+=p.xy*(.22*cos(a)*roll/max(.25,radial));
        v.z+=.24*sin(a)*roll-time*.14;
        v.x-=phase*(.62+shear*.82);
        v.z*=1+tear*.64;
        v=float3(.8*v.x+.6*v.z,v.y,.8*v.z-.6*v.x)*3.1+float3(14,32,7);
        float f=noise3(v,ready)*.52+noise3(v.yzx*2.08+time*.13,ready)*.27+
            noise3(v.zxy*4.29,ready)*.14+noise3(v*9.13-time*.31,ready)*.07;
        return saturate((.54-f)*(3.6+tear*1.35)-d*3.8+.06)*smoothstep(-.15,.10,p.z);
    }

    public void Evaluate(SurfaceInput<Varyings> i, inout SurfaceOutput o)
    {
        float s=i.Varyings.Center.w;
        float phase=i.Varyings.Profile.x;
        float kind=round(i.Varyings.Profile.y);
        bool nuclear=kind<.5;
        float3 eye=(i.Camera-i.Varyings.Center.xyz)/s+float3(0,0,2);
        float3 ray=normalize(i.PositionFromOrigin);
        float time=phase*(nuclear?30.0:7.0);
        float rise=1-exp(-time*.22667);
        float spread=.28*(1-exp(-time*2.7))+.72*rise;
        float wind=phase*(1.15+1.6*phase);
        float fade=smoothstep(.15,1.35,time)*(1-smoothstep(16,30,time));
        if(!nuclear)
        {
            float growth=1-exp(-time*2.7);
            float lift=kind==2 || kind==4 ? .28 : kind==3 ? 1.72 : .96;
            rise=(growth*.31+lift*phase)/3.24;
            spread=growth*(.64+.54*phase);
            wind=phase*(1.24+phase*.75);
            fade=smoothstep(.01,.12,phase)*(1-smoothstep(.37,1.,phase));
            if(kind>=5) fade*=.48;
        }
        o.Unlit=true;
        o.Albedo=0;
        o.Opacity=0;

        float radius=spread*1.83+.61;
        float tear=smoothstep(.16,1.0,phase);
        float width=radius*(1+tear*(nuclear?.52:1.04))+wind*.5;
        float3 lo=(float3(-width,-radius-.24*tear,-.15-.16*tear)-eye)/ray;
        float3 hi=(float3(width,radius+.24*tear,3.24*rise+spread+.65+.16*tear)-eye)/ray;
        float3 nearT=min(lo,hi),farT=max(lo,hi);
        float enter=max(0,max(nearT.x,max(nearT.y,nearT.z)));
        float leave=min(farT.x,min(farT.y,farT.z));
        // Match the engine depth chain's reversed Z and viewport range.
        // Reconstruct from the actual opaque pixel, even inside the volume.
        float depth=OpaqueDepth.Load(int3(i.ScreenPosition.xy,0)).r;
        if(depth>.99) depth=lerp(i.DepthRange.x,i.DepthRange.y,saturate((depth-.99)*100));
        depth=saturate((depth-i.DepthRange.x)/(i.DepthRange.y-i.DepthRange.x));
        if(depth>0)
        {
            float4 view=mul(i.ProjectionToView,float4(i.ScreenUv*float2(2,-2)+float2(-1,1),depth,1));
            float sceneT=-view.z/(max(1e-8,view.w)*max(.001,dot(ray,i.CameraDirection)));
            leave=min(leave,sceneT/s);
        }
        if(leave<=enter || fade<=0) return;

        int steps=nuclear?88:52;
        // During streaming, lower mips average the noise into a solid ball.
        // Two adjacent samples from the generated table distinguish mip zero.
        float2 at=float2(.5,256.5)/float2(256,1024);
        bool ready=Color.SampleLevel(NoiseFilter,at,0).r<.10 &&
            Color.SampleLevel(NoiseFilter,at+float2(1./256,0),0).r>.55;
        float dt=max(.012,(leave-enter)/steps);
        float jitter=frac(52.982*frac(dot(floor(i.ScreenPosition.xy),float2(.06711056,.00583715))));
        float tr=1;
        float3 sum=0;
        float3 sun=normalize(float3(-.48,-.38,.79));
        float heat=nuclear ? exp(-time*.53) : kind>=4 ? 0 : exp(-time*(kind==3?.88:2.55));
        [loop] for(int j=0;j<steps;j++)
        {
            float t=enter+(j+.24+.52*jitter)*dt;
            if(t>=leave || tr<.012) break;
            float3 p=eye+ray*t;
            float gap;
            float rho=field(p,time,rise,spread,wind,kind,ready,gap);
            // Skip only guaranteed empty samples, staying on the original
            // jittered grid. Leave a margin for the wind deformation.
            if(gap>5*dt) { j+=int(gap/(5*dt)); continue; }
            if(rho<.002) continue;
            float cover=field(p+sun*.21,time,rise,spread,wind,kind,ready,gap);
            float light=saturate(.47+(.5-cover)*.57+clamp(p.z-3.24*rise,-1.,1.)*.18);
            light*=.77+.34*noise3(p*2.7-float3(0,0,time*.53),ready);
            float3 col=lerp(float3(.058,.052,.049),float3(1.05,.94,.82),light*light);
            if(kind==4) col*=float3(.88,1.10,.42);
            if(kind==3) col*=.59;
            if(kind>=5) col+=.24;
            col+=float3(4.3,1.07,.15)*heat*exp(-abs(p.z-2.85*rise)*1.95);
            float alpha=1-exp(-rho*dt*4.8*fade);
            sum+=tr*alpha*col;
            tr*=1-alpha;
        }
        o.Opacity=1-tr;
        o.Albedo=sum/max(.001,1-tr);
    }
}
