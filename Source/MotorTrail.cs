public sealed class AWMotorTrail : Component
{
    ArcadeCharge rocket;
    ParticleEffect smoke, exhaust;
    PointLight light;
    float age, lastPuff, offset, jetLength;
    bool stopped;
    Vector3 previous;

    public static void Follow(ArcadeCharge source)
    {
        
        var go=new GameObject(true,"AW motor wake");
        go.WorldPosition=source.WorldPosition;
        var trail=go.AddComponent<AWMotorTrail>();
        trail.rocket=source;
        var camera=source.Scene.Camera;
        if(camera.IsValid())
        {
            float volume=.68f*Math.Clamp(1-source.WorldPosition.Distance(camera.WorldPosition)/4600f,0f,1f);
            var sound=SoundFile.Load("awfx/launch.vsnd");
            if(sound.IsValid() && volume>.01f) Sound.PlayFile(sound,volume,source.Speed<90?.82f:1.04f);
        }
        var model=source.GetComponent<Prop>().Model;
        trail.offset=model.IsValid()?Math.Clamp(-model.Bounds.Mins.x,3f,180f):8f;
        trail.previous=source.WorldPosition-source.WorldRotation.Forward*trail.offset;
        trail.smoke=trail.Layer("smoke/smoke_static_b",false,2.1f);
        trail.exhaust=trail.Layer("glow_simple_01",true,source.Burn+.5f);
        trail.jetLength = Math.Clamp(trail.offset*1.35f,22f,82f);
        float width = Math.Clamp(trail.offset*.38f,8f,19f);
        // Only positions change after ignition. The engine retains the rest.
        for(int i=0;i<22;i++)
        {
            var jet = trail.exhaust.Emit(trail.previous);
            if (jet is null) break;
            float t = i/22f;
            jet.Color = new Color(1.7f,.28f+.82f*(1-t),.07f+.56f*(1-t)*(1-t));
            jet.Size = Vector3.One*((1-t)*width+2f);
            jet.Alpha = .63f*(1-t*t);
        }
        trail.light=go.AddComponent<PointLight>();
        trail.light.Shadows=false;
        trail.light.Radius=140;
        trail.light.LightColor=new Color(1f,.42f,.11f)*3;
    }

    ParticleEffect Layer(string name,bool glow,float life)
    {
        var node=new GameObject(true,"Exhaust");
        node.Parent=GameObject;
        node.LocalPosition=Vector3.Zero;
        var fx=node.AddComponent<ParticleEffect>();
        fx.Lifetime=life;
        fx.MaxParticles=glow ? 22 : 230;
        var renderer=node.AddComponent<ParticleSpriteRenderer>();
        renderer.Sprite=Sprite.FromTexture(Texture.Load("textures/particles/"+name+".vtex"));
        renderer.Lighting=false;
        renderer.Additive=glow;
        return fx;
    }

    protected override void OnUpdate()
    {
        age+=Time.Delta;
        if(!smoke.IsValid()) return;
        if(rocket.IsValid() && !rocket.Spent && age<rocket.Burn-.105f)
        {
            var dir=rocket.WorldRotation.Forward;
            var nozzle=rocket.WorldPosition-dir*offset;
            WorldPosition=nozzle;
            var segment=dir*(jetLength*(1f+.08f*MathF.Sin(age*48f))/22f);
            int step=0;
            foreach(var jet in exhaust.Particles)
            {
                jet.Position=nozzle-segment*step++;
            }
            if(age-lastPuff>.015f)
            {
                int count=Math.Clamp((int)(nozzle.Distance(previous)/32f),1,7);
                for(int i=1;i<=count;i++)
                {
                    var p=smoke.Emit(previous+(nozzle-previous)*(i/(float)count));
                    if(p is null) break;
                    p.Velocity=Vector3.Up*25+Vector3.Random*14-dir*28;
                    p.Color=new Color(.65f,.62f,.57f);
                    p.Angles=new Angles(0,0,Game.Random.Float(0,360));
                }
                previous=nozzle;
                lastPuff=age;
            }
        }
        else
        {
            if (!stopped)
            {
                stopped=true;
                light.Enabled=false;
                exhaust.GameObject.Enabled=false;
            }
            if(age-lastPuff>2.25f){GameObject.Destroy();return;}
        }
        foreach(var p in smoke.Particles)
        {
            float t=Math.Clamp(p.Age/2.1f,0f,1f);
            p.Size=Vector3.One*(14f+90f*MathF.Sqrt(t));
            p.Alpha=.61f*(1-t)*(1-t);
        }
    }
}
