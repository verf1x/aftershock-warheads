public sealed class AWBlastWave : Component, Local.IPlayerEvents
{
    public sealed class AWHitBody {public Rigidbody body; public float distance;} readonly List<AWHitBody> targets = new();
    float age, reach, speed, energy, size, duration;
    int next;
    bool airborne;
    float floorZ;
    bool release, mushroom, ground, incendiary, gas, salted;
    PointLight flash;
    ParticleEffect dust, flame, embers, billows, burst;
    int total, emitted, phase, stride = 1;
    float checkLoad;
    readonly int[] oldCount = new int[15];
    float transmission, step, impulse, shock, shakeStart, shakeAmount, shakeDuration;
    readonly List<AWHitBody> pushed = new();
    float nextPass;
    int cursor;
    public int ShakeFrames { get; private set; }

    public void OnCameraPostSetup(CameraComponent camera)
    {
        float t=age-shakeStart;
        if(t<0 || t>=shakeDuration || shakeAmount<=0) return;
        ShakeFrames++;
        float decay=1-t/shakeDuration;
        float gain=shakeAmount*decay*decay*(.38f+.62f*MathF.Exp(-3*t));
        float w=t*(mushroom?32f:58f);
        float pitch=MathF.Cos(w)*.77f+MathF.Sin(2.17f*w)*.23f;
        float yaw=MathF.Sin(w*1.29f)*.51f;
        float roll=MathF.Sin(.71f*w)*.63f;
        camera.WorldRotation *= Rotation.From(new Angles(pitch*gain,yaw*gain,roll*gain));
        camera.WorldPosition += (Vector3.Up*pitch+camera.WorldRotation.Right*yaw)*(gain*.63f);
    }
    bool arrived;
    public sealed class AWCloudPuff
    {
        public Particle p;
        public float a, r, h, k, spin, turn, tilt, wind, bias;
        public Color tint;
        public Vector3 lastPosition;
        public float lastTime;
    }
    readonly List<AWCloudPuff>[] bands = new List<AWCloudPuff>[15];
    static readonly Dictionary<string, Sprite> sprites = new();
    static readonly SoundFile[] sounds = new SoundFile[4];
    static readonly Model[] meshes = new Model[2];

    internal static void PrepareMeshes()
    {
        if (!meshes[0].IsValid()) meshes[0] = Model.Load("entity/airframes/aw_shard.vmdl");
        if (!meshes[1].IsValid()) meshes[1] = Model.Load("entity/airframes/aw_billow.vmdl");
    }

    internal static SoundFile SoundAt(int i)
    {
        if (!sounds[i].IsValid())
            sounds[i] = SoundFile.Load(i == 3 ? "awfx/roll.vsnd" : $"awfx/tick{i}.vsnd");
        return sounds[i];
    }

    // Load the small shared set when a charge is placed. No per-charge
    // particle systems, invisible lights or scene references are kept here.
    static Sprite GetSprite(string texture)
    {
        if (sprites.TryGetValue(texture, out var sprite) && sprite.IsValid()) return sprite;
        var path = texture=="glow_simple_01" ? "textures/particles/"+texture+".vtex" : "awfx/"+texture+".png";
        sprite = Sprite.FromTexture(Texture.Load(path));
        sprites[texture] = sprite;
        return sprite;
    }

    internal static void Prepare()
    {
        GetSprite("plume0");
        GetSprite("plume1");
        GetSprite("explosion03");
        GetSprite("flash01");
        GetSprite("glow_simple_01");
        for (int i=0; i<sounds.Length; i++) SoundAt(i);
    }

    public static void StartAt(ArcadeCharge source, Vector3 pos, bool unweld, float transmission)
    {
        var go = new GameObject(true,"AW blast front");
        go.WorldPosition = pos;
        var wave = go.AddComponent<AWBlastWave>();
        wave.transmission = transmission;
        wave.Init(source, unweld);
    }

    // Training and novelty rounds should never spawn Sandbox radius damage.
    public static void Marker(Vector3 pos, bool practice)
    {
        var go = new GameObject(true,"AW marker");
        go.WorldPosition = pos;
        var wave = go.AddComponent<AWBlastWave>();
        wave.duration = 1.4f;
        wave.size = practice ? 55f : 24f;
        wave.StartSmoke(5);
        var fx = wave.Layer(practice?"plume0":"glow_simple_01",!practice);
        fx.Lifetime = 1.1f;
        for(int i=0;i<14;i++)
        {
            var p=fx.Emit(pos);
            if(p is null) break;
            p.Size = Vector3.One*(practice?32f:6f);
            p.Velocity = new Vector3(MathF.Cos(i*2.4f),MathF.Sin(i*2.4f),Game.Random.Float(.3f,1.8f))*(practice?42:145);
            p.Color = practice ? new Color(.8f,.8f,.78f) : new Color(4,1.2f,.2f);
        }
    }

    void Init(ArcadeCharge source, bool unweld)
    {
        reach = source.Radius;
        energy = source.Push;
        release = unweld;
        salted = source.Mode == "fallout";
        mushroom = source.Mode == "wave" || salted;
        ground = source.Mode == "quake" || source.Mode == "pressure";
        incendiary = source.Mode == "fire";
        gas = source.Mode == "cloud";
        step = MathF.Max(source.WaveStep,1000f);
        impulse = source.WaveKick;
        shock = source.Shock;
        speed = step*10f;
        size = mushroom ? 3100f + (reach-13200f)*.096f : MathF.Pow(reach,.74f)*2.85f;
        size = Math.Clamp(size,65f,13200f);
        duration = mushroom ? 30f : (incendiary || gas ? 8f : ground ? 8f : 5f);
        if (Networking.IsHost && energy>0)
        {
            var origin = WorldPosition;
            float radiusSquared = reach*reach;
            foreach(var body in Scene.GetAllComponents<Rigidbody>())
            {
                if (!body.IsValid() || body.GameObject==source.GameObject) continue;
                float d2 = (body.WorldPosition-origin).LengthSquared;
                if (d2 > radiusSquared || !body.PhysicsBody.IsValid()) continue;
                if (body.GameObject.Tags.Has("world") || IsCharacter(body.GameObject)) continue;
                targets.Add(new AWHitBody {body=body,distance=MathF.Sqrt(d2)});
            }
            targets.Sort((a,b)=>a.distance.CompareTo(b.distance));
        }
        
        // Anchor dust to the landscape. Airbursts have a suspended cloud.
        var down=Scene.Trace.Ray(WorldPosition+Vector3.Up*3,WorldPosition-Vector3.Up*Math.Clamp(size*.72f,80f,4600f))
            .WithoutTags("trigger").IgnoreGameObjectHierarchy(source.GameObject).Run();
        airborne=!down.Hit;
        floorZ=down.Hit ? down.EndPosition.z-WorldPosition.z : 0;
        if(mushroom || source.Mode == "radiological") AWFalloutSystem.Get(Scene)?.Add(WorldPosition,reach,true);
        flash = GameObject.AddComponent<PointLight>();
        flash.Shadows = false;
        flash.Radius = MathF.Min(15000f, size*3.2f);
        flash.LightColor = new Color(1f,0.58f,0.17f)*5;
        dust = Layer("plume0",false);
        flame = Layer("explosion03",true);
        billows = Layer("plume1",false);
        burst = Layer("flash01",true);
        if(!gas && energy>0) embers=Layer("glow_simple_01",true);
        // Keep overlapping explosions within the particle budget.
        int active = Scene.GetAllComponents<AWBlastWave>().Count();
        StartSmoke(mushroom ? 0 : gas ? 4 : incendiary ? 3 : ground ? 2 : 1);
        int divisor = Math.Clamp(active/3,1,6);
        total = Math.Max(3,(mushroom?52:ground?38:Math.Clamp((int)(reach/130)+9,9,32))/divisor);
        if(!gas && energy>0) EmitMeshes(active);
        if (mushroom)
        {
            // The light and shock wave start immediately. Build the plume over
            // successive frames so multiple detonations don't share one large allocation.
            return;
        }
        EmitColumns(total);
        Animate();
    }

    ParticleEffect core;
    float coreLife;

    ParticleEffect Models(string name, int count, float life)
    {
        var model = meshes[name == "shard" ? 0 : 1];
        if (!model.IsValid() || model.IsError) return null;
        var child = new GameObject(true,"AW "+name);
        child.Parent = GameObject;
        child.LocalPosition = Vector3.Zero;
        var fx = child.AddComponent<ParticleEffect>();
        fx.Lifetime = life;
        fx.MaxParticles = count;
        var renderer = child.AddComponent<ParticleModelRenderer>();
        renderer.CastShadows = false;
        renderer.Choices = new List<ParticleModelRenderer.ModelEntry> { new ParticleModelRenderer.ModelEntry { Model = model } };
        return fx;
    }

    // Native model particles have no network objects or damage callbacks.
    void EmitMeshes(int active)
    {
        if (active > 12) return;
        int divisor = Math.Clamp(active,1,6);
        int pieces = Math.Max(5,Math.Clamp((int)(energy*17),9,64)/divisor);
        var shards = Models("shard",pieces,2.4f);
        if (shards.IsValid())
        {
            shards.Force = true;
            shards.ForceDirection = Vector3.Down;
            shards.ForceScale = 950f;
            shards.AngularVelocity = new Vector3(380,225,120);
            shards.Collision = active <= 2;
            shards.Bounce = .28f;
            shards.Friction = .55f;
            shards.PushStrength = 0;
            float velocity = Math.Clamp(size*2.7f,360f,5300f);
            for (int i=0;i<pieces;i++)
            {
                float a=i*2.399963f;
                var dir = new Vector3(MathF.Cos(a),MathF.Sin(a),Game.Random.Float(airborne?-.9f:.15f,1.35f)).Normal;
                var p = shards.Emit(WorldPosition+dir*6);
                if (p is null) break;
                p.Velocity = dir*(velocity*Game.Random.Float(.48f,1.15f));
                p.Angles = new Angles(a*60, i*37, i*81);
                p.Size = Vector3.One*(Math.Clamp(size*.022f,3,44)*Game.Random.Float(.5f,1.65f));
                p.Color = i%4==0 ? new Color(1,.19f,.025f) : new Color(.095f,.07f,.055f);
            }
        }
        if (smokeVolume.IsValid()) return;
        int count = Math.Max(4,(mushroom?14:10)/divisor);
        coreLife = mushroom ? 2.45f : incendiary ? 1.65f : .84f;
        core = Models("billow",count,coreLife+.15f);
        if (!core.IsValid()) return;
        for(int i=0;i<count;i++) core.Emit(WorldPosition);
        RollCore();
    }

    // Expand and roll irregular solid lobes behind the translucent flame.
    void RollCore()
    {
        float t = age/coreLife;
        if(t>=1) { core.GameObject.Destroy(); core=null; return; }
        float grow = .08f+.92f*(1-MathF.Exp(-7*t));
        float cool = (1-t)*(1-t);
        float extent = size*grow;
        int i=0;
        foreach(var p in core.Particles)
        {
            float a = i*2.399963f;
            float h = (i%4)*.24f;
            float r = extent*(.56f-h*.49f)*(incendiary?1.9f:1f);
            float z = extent*(.12f+h*.73f+t*.32f-(airborne?.33f:0));
            p.Position = WorldPosition+new Vector3(MathF.Cos(a)*r,MathF.Sin(a)*r,z);
            p.Angles = new Angles(85*t+i*61,a*57,110*t);
            p.Size = Vector3.One*(extent*(.33f+.07f*(i%3))*(1-t*t));
            p.Color = new Color(5f*cool,1.9f*cool*cool,.68f*cool*cool*cool);
            i++;
        }
    }

    // Load the density lookup when placing a charge, before the flash.
    static readonly Material[] smokeMaterials = new Material[1];
    internal static Material PrepareSmoke()
    {
        const string path = "entity/airframes/aw_plume.vmat";
        if (!smokeMaterials[0].IsValid() || smokeMaterials[0].IsError || smokeMaterials[0].Name != path)
            smokeMaterials[0] = Material.Load(path);
        return smokeMaterials[0];
    }

    ModelRenderer smokeVolume;
    int smokeKind;
    Vector3 SmokeScale()
    {
        // The shader reads the size, normalized age and shape from this box.
        return new Vector3(1,1+.5f*Math.Clamp(age/duration,0,1),1+.1f*smokeKind)*(size*.16f);
    }

    float Downwind(float phase)
    {
        // Keep the initial flash centered. Rising smoke continues to drift
        // even after the shock front has passed.
        return size*phase*(.48f+phase*(mushroom ? 1.7f : 2.15f));
    }

    void StartSmoke(int kind)
    {
        // Keep sprite layers as a fallback for overlapping salvos.
        int volumes = 0;
        foreach (var other in Scene.GetAllComponents<AWBlastWave>())
            if (other.smokeVolume.IsValid() && ++volumes >= 4) return;
        var mat = PrepareSmoke();
        var box = Model.Load("models/dev/box.vmdl");
        if (!mat.IsValid() || mat.IsError || !box.IsValid() || box.IsError) return;
        smokeKind = kind;
        var go = new GameObject(true,"AW smoke volume");
        go.Parent = GameObject;
        go.LocalPosition = Vector3.Up*(size*2);
        go.LocalScale = SmokeScale();
        smokeVolume = go.AddComponent<ModelRenderer>();
        smokeVolume.RenderType = ModelRenderer.ShadowRenderType.Off;
        smokeVolume.MaterialOverride = mat;
        smokeVolume.Model = box;
    }

    void EmitColumns(int end)
    {
        for(int i=emitted;i<end;i++)
        {
            float a = i * 2.399963f;
            float r = Game.Random.Float(0.35f,1f);
            float h = Game.Random.Float(0f,1f);
            if(!airborne) Add(dust,0,a,r,h);
            if(!airborne && (mushroom || ground))
            {
                Add(dust,0,a+0.039f,h,r);
                Add(dust,0,a-0.045f,1-h,1-r);
            }
            Add(flame,1,a,r,h);
            if(embers.IsValid()) Add(embers,5,a,r,h);
            Add(billows,2,a,r,h);
            if(!mushroom && !gas)
            {
                if(i<3) Add(burst,9,a,r,h);
                if(!airborne) Add(dust,8,a,r,h);
                if(i<10) for(int j=0;j<5;j++) Add(billows,10+j,a,r,h);
            }
            if(mushroom)
            {
                Add(billows,3,a,r,h);
                Add(flame,4,a,r,h);
                Add(billows,6,a,r,h);
                Add(billows,7,a,r,h);
                Add(billows,8,a,r,h);
                if(i<6) Add(burst,9,a,r,h);
            }
        }
        emitted = end;
    }

    ParticleEffect Layer(string texture, bool glow)
    {
        var go = new GameObject(true,glow?"Hot gases":"Smoke");
        go.Parent = GameObject;
        go.LocalPosition = Vector3.Zero;
        var fx = go.AddComponent<ParticleEffect>();
        fx.Lifetime = duration+2f;
        fx.MaxParticles = glow ? 192 : 480;
        var renderer = go.AddComponent<ParticleSpriteRenderer>();
        renderer.Sprite = GetSprite(texture);
        renderer.Additive = glow;
        renderer.Lighting = false;
        renderer.DepthFeather = Math.Clamp(size*.38f,8f,3200f);
        renderer.FogStrength = 0.18f;
        return fx;
    }

    void Add(ParticleEffect fx, int layer, float a, float r, float h)
    {
        var p = fx.Emit(WorldPosition);
        if (p is null) return;
        float k = Game.Random.Float(.6f,1.3f);
        var point = new AWCloudPuff
        {
            p=p, a=a, r=r, h=h, k=k, wind=h*.42f, tilt=(h-.5f)*58,
            turn=k*12f, spin=(layer>=10 ? 1f : k)*.65f
        };
        // Bake the random coefficients once, without changing the order of the draws.
        switch (layer)
        {
            case 0:
                point.r = .47f+.53f*r;
                point.h = .018f+.21f*h;
                point.bias = .18f+.13f*h;
                p.Color = new Color(.57f,.46f,.32f);
                break;
            case 1:
                point.h = .08f+h*(ground ? .22f : .63f)-(airborne ? .34f : 0);
                break;
            case 2:
                point.r = size*r*(gas ? 4 : 1);
                point.h = .12f+h*(mushroom ? 2.95f : ground ? .64f : 1.55f);
                point.bias = mushroom ? .33f*MathF.Pow(h,5) : 0;
                point.tint = new Color(.21f+h*.13f,.18f+h*.12f,.14f+h*.1f);
                if (gas) p.Color = new Color(.56f,.61f,.18f);
                break;
            case 3: case 4:
                point.r = .52f+.54f*r;
                point.bias = layer==4 ? -.24f : .12f;
                point.tint = new Color(.56f+h*.38f,.46f+h*.31f,.41f+h*.30f);
                if (layer==4) p.Color = new Color(2.65f,.88f,.09f);
                break;
            case 5:
                point.r = size*(1.15f+r);
                point.h = .6f+1.6f*h;
                point.bias = size*(.2f+h)*3f;
                point.k = size*(mushroom ? .011f : .025f)*k;
                break;
            case 7:
                point.r = .82f+.5f*h;
                point.h = .85f+.14f*r;
                p.Color = new Color(.95f,.91f,.84f);
                break;
            case 8:
                point.r = 1;
                point.h = .05f+.14f*h;
                point.bias = .18f+.13f*h;
                p.Color = new Color(.91f,.85f,.74f);
                break;
            case 9:
                point.h = 1;
                p.Color = new Color(5,4.7f,3.8f);
                break;
            default:
                if (layer >= 10)
                {
                    point.r = size*(.28f+r);
                    point.h = .29f+1.15f*h;
                    point.bias = size*(h-.5f)*2f*((layer-9)*.22f);
                }
                break;
        }
        if (bands[layer] == null) bands[layer] = new List<AWCloudPuff>();
        bands[layer].Add(point);
    }

    // A death creates a local ModelPhysics hierarchy without a Player component.
    // Its joints are the skeleton, never construction welds.
    static bool IsCharacter(GameObject go)
    {
        for(var obj=go; obj.IsValid() && obj is not Sandbox.Scene; obj=obj.Parent)
            if(obj.Tags.Has("player") || obj.Tags.Has("ragdoll") || obj.Tags.Has("npc")
                || obj.GetComponent<ModelPhysics>(true).IsValid() || obj.GetComponent<Player>(true).IsValid())
                return true;
        return false;
    }

    protected override void OnFixedUpdate()
    {
        if (next >= targets.Count && (pushed.Count == 0 || nextPass*speed >= reach)) return;
        float front = step+age*speed;
        // Repeat the expansion force on props still inside the sphere.
        // Keep a per-tick budget for large builds and chained blasts.
        if(age>=nextPass && pushed.Count>0 && nextPass*speed<reach)
        {
            int remaining=96;
            float limit = MathF.Min(reach, front);
            var origin = WorldPosition;
            while(cursor<pushed.Count && remaining-->0)
            {
                var old=pushed[cursor++];
                var rb=old.body;
                if(!rb.IsValid() || !rb.PhysicsBody.IsValid() || !rb.MotionEnabled ||
                    rb.GameObject.IsDestroyed) continue;
                var delta=rb.WorldPosition-origin;
                if(delta.LengthSquared>limit*limit || IsCharacter(rb.GameObject)) continue;
                var push=(delta.Normal+Vector3.Up*.14f).Normal*impulse;
                rb.Velocity=(rb.Velocity+push).ClampLength(5000f);
            }
            if(cursor>=pushed.Count){cursor=0;nextPass=age+.1f;}
        }
        int budget=128;
        while(next<targets.Count && targets[next].distance<=front && budget-->0)
        {
            var entry=targets[next++];var body=entry.body;float distance=entry.distance;
            if(!body.IsValid() || !body.PhysicsBody.IsValid() || body.GameObject.IsDestroyed || IsCharacter(body.GameObject)) continue;
            float strength = 1f-distance/reach;
            if(strength<=0) continue;
            var prop = body.GetComponent<Prop>();
            if(release && energy>0 && prop?.IsStatic!=true)
            {
                foreach(var joint in body.Joints.ToArray())
                    if(joint.IsValid() && !joint.IsBroken && !IsCharacter(joint.GameObject) && !IsCharacter(joint.Body))
                        joint.Destroy();
                body.MotionEnabled=true;
            }
            if(!body.MotionEnabled) continue;
            // Pressure can break surviving, sheltered construction props on arrival.
            if(release && prop.IsValid() && !prop.IsStatic && prop.Health>0
                && !body.GetComponent<ArcadeCharge>().IsValid() && strength>.05f)
            {
                var hit=new DamageInfo(energy*(mushroom?180:72)*strength,GameObject,null)
                    {Origin=WorldPosition,Position=body.WorldPosition};
                hit.Tags.Add("aw_pressure");
                prop.OnDamage(hit);
                if(!body.IsValid() || body.GameObject.IsDestroyed || !body.PhysicsBody.IsValid()) continue;
            }
            var dir=(body.WorldPosition-WorldPosition).Normal;
            var lift=ground?0.68f:mushroom?.58f:0.29f;
            var kick=(dir+Vector3.Up*lift).Normal * (MathF.Max(impulse,energy*(mushroom?840f:590f)*MathF.Sqrt(strength)));
            if(reach>step && release) {pushed.Add(entry);if(nextPass==0)nextPass=.1f;}
            body.Sleeping=false;
            body.Velocity=(body.Velocity+kick).ClampLength(4800f);
            body.AngularVelocity+=Vector3.Cross(dir,Vector3.Up)*(strength*energy*2f);
        }
        if (next >= targets.Count)
        {
            targets.Clear();
            next = 0;
            if (nextPass*speed >= reach) pushed.Clear();
        }
    }

    protected override void OnUpdate()
    {
        age+=Time.Delta;
        if(age>=duration && next>=targets.Count) { GameObject.Destroy(); return; }
        if (smokeVolume.IsValid())
        {
            smokeVolume.GameObject.LocalScale = SmokeScale();
            smokeVolume.GameObject.LocalPosition = new Vector3(Downwind(age/duration),0,size*2);
        }
        if(flash.IsValid())
        {
            if(!arrived && energy>0 && Scene.Camera.IsValid()) Feedback(Scene.Camera);
            if (mushroom)
            {
                if (age >= checkLoad)
                {
                    int clouds = 0;
                    foreach (var other in Scene.GetAllComponents<AWBlastWave>())
                        if (other.mushroom) clouds++;
                    stride = clouds <= 1 ? 1 : Math.Clamp(clouds+2, 3, 12);
                    checkLoad = age + .2f;
                }
                if (emitted < total)
                {
                    for (int i=0; i<bands.Length; i++) oldCount[i] = bands[i]?.Count ?? 0;
                    int batch = stride == 1 ? 10 : Math.Max(2, 20 / stride);
                    EmitColumns(Math.Min(total, emitted+batch));
                }
                else if (oldCount[0] >= 0)
                {
                    for (int i=0; i<bands.Length; i++) oldCount[i] = -1;
                }
                phase++;
            }
            if (core.IsValid()) RollCore();
            Animate();
        }
    }

    void Feedback(CameraComponent camera)
    {
        var offset=WorldPosition-camera.WorldPosition;
        if(offset.Length>age*speed) return;
        arrived=true;
        float range=MathF.Max(reach*2.6f,2000f);
        float strength=Math.Clamp(1-offset.Length/range,0,1)*energy*MathF.Sqrt(transmission);
        if(strength<.04f) return;
        shakeStart=age;
        shakeAmount=MathF.Min(7.5f, strength*(mushroom?2.5f:2.1f));
        shakeDuration=Math.Clamp(.35f+shock*.75f+(mushroom?2.5f:0),.35f,9f);
        if(energy<.8f) return;
        var rumble = SoundAt(3);
        if(rumble.IsValid()) Sound.PlayFile(rumble,Math.Clamp(strength*.29f,.07f,.84f),mushroom?.78f:ground?.96f:1.31f);
        var echo=Sound.Play("explosion_small",camera.WorldPosition+offset.Normal*48);
        if(echo.IsValid)
        {
            echo.Pitch= Math.Clamp(.89f-energy*.07f-(1-transmission)*.19f,.4f,.9f);
            echo.Volume=Math.Clamp(strength*.17f,.04f,.68f);
        }
    }

    // Each band has one animation curve. Evaluate it once per frame, then
    // transform only its living particles. Emission order stays unchanged.
    void Animate()
    {
        float seconds = age;
        float t = Math.Clamp(seconds / duration, 0, 1);
        bool nuclear = mushroom;
        float s = size;
        var origin = WorldPosition;
        float rise = 1 - MathF.Exp(-(nuclear ? 6.8f : 4f) * t);
        float bloom = .28f * (1 - MathF.Exp(-seconds * 2.7f)) + .72f * rise;
        float fade = 1 - Math.Clamp((t - .53f) / .47f, 0, 1);
        float expand = 1 - MathF.Exp(-seconds * (nuclear ? 2.8f : 11f));
        float hot = MathF.Exp(-seconds * (nuclear ? 1.15f : incendiary ? .75f : 3.3f));
        if (flash.Enabled)
        {
            if (hot > .005f)
                flash.LightColor = new Color(1, .51f + .38f*hot, .13f + .44f*hot) * (hot * (nuclear ? 18 : 6));
            else flash.Enabled = false;
        }

        float front = seconds * speed;
        float drift = s * t;
        float travelX = Downwind(t);
        float floor = floorZ;
        bool inAir = airborne;
        for (int layer = 0; layer < bands.Length; layer++)
        {
            var band = bands[layer];
            if (band == null || band.Count == 0) continue;
            // Keep the entire rise and fade, including frames at zero during ignition.
            if ((layer == 0 && t >= .5f) || (layer == 7 && seconds >= 6f)
                || (layer == 8 && front >= reach) || (layer >= 10 && seconds >= 2.1f))
            {
                foreach (var point in band)
                {
                    point.p.Alpha = 0;
                    point.p.Kill();
                }
                band.Clear();
                continue;
            }

            float radius = 0, height = 0, width = 0, alpha = 0, aux = 0;
            bool surface = layer == 0 || layer == 8;
            bool roll = nuclear && layer is 0 or 2 or 3 or 6 or 7 or 8;
            bool cap = nuclear && layer is 3 or 4 or 6;
            bool varyColor = false;
            Color color = Color.White;
            switch (layer)
            {
                case 0: // ground dust
                    radius = MathF.Min(front, s * (ground ? 3.4f : 2.15f)) + s*t*3.6f;
                    height = s * (expand+2*t);
                    width = s * (.08f + .61f*expand + .64f*rise + .58f*t);
                    alpha = .71f * (1 - 2*t) * .92f;
                    break;
                case 1: // incandescent core
                    radius = s * expand * (incendiary ? 1.8f : .52f);
                    height = s * expand;
                    width = s * (.12f + 1.02f*expand);
                    alpha = hot * (gas ? .05f : .86f);
                    color = new Color(2.56f,.74f+hot*.85f,.055f+hot*hot);
                    varyColor = true;
                    break;
                case 2: // turbulent column
                    radius = .09f + .25f*rise;
                    height = s*rise;
                    width = s * (.22f + .58f*rise + .22f*expand);
                    alpha = .78f * (nuclear ? fade : 1-t) * expand;
                    color = new Color(hot,hot*.19f,0,0);
                    varyColor = !gas;
                    break;
                case 3: case 4: // cap and underside
                    radius = s*bloom;
                    height = 3.1f*rise;
                    width = s * (.22f + bloom*1.15f);
                    alpha = layer == 4 ? .58f*MathF.Exp(-seconds*.32f) : .94f*fade*expand;
                    aux = MathF.Exp(-seconds*.36f);
                    color = salted ? new Color(.39f+aux,.35f,.24f) : new Color(aux*1.7f,aux*.56f,0,0);
                    varyColor = layer == 3;
                    break;
                case 5: // sparks
                    varyColor = true;
                    break;
                case 6: // lobes
                    radius = s*bloom;
                    height = 3.28f*rise;
                    width = s * (.18f + 1.3f*bloom);
                    alpha = .93f*expand*fade;
                    aux = MathF.Exp(-seconds*.255f);
                    varyColor = true;
                    break;
                case 7: // condensation
                    radius = .75f*rise;
                    height = s*bloom;
                    width = s*.52f*expand;
                    alpha = .58f*expand*(1-seconds/6f);
                    break;
                case 8: // ground front
                    radius = front;
                    height = s*expand;
                    width = s*.34f+front*.095f;
                    alpha = .73f*(1-front/reach)*expand*.92f;
                    break;
                case 9: // flash
                    radius = s*.13f*expand;
                    height = s*.43f*expand;
                    width = s*(.28f+2.25f*expand);
                    alpha = MathF.Exp(-seconds*(nuclear ? 3.1f : 14f));
                    break;
                default: // ejecta
                    float part = (layer-9)*.2f;
                    float travel = 1-MathF.Exp(-seconds*4.2f)+seconds*.35f;
                    radius = travel*part;
                    height = .23f*seconds*seconds;
                    width = s*(.21f+.26f*(1-part)+.2f*seconds);
                    alpha = (.86f-.46f*part)*travel*(1-seconds/2.1f);
                    color = new Color(.27f+hot*.8f,.218f+hot*.23f,.16f+hot*.04f);
                    varyColor = true;
                    break;
            }
            // New sprites need their first pose immediately. Existing ones
            // move every frame in the native particle simulation and take
            // turns sampling the analytic curves to correct position and speed.
            int stepSize = nuclear && layer != 9 ? stride : 1;
            int split = nuclear && oldCount[layer] >= 0 ? oldCount[layer] : band.Count;
            // Anchor the rotation at index zero. Growing the band must not
            // repeatedly skip the same particles while emitting a column.
            int last = split - 1 - (split + phase + layer) % stepSize;
            int index = split < band.Count ? band.Count - 1 : last;
            while (index >= 0)
            {
                int i = index;
                index = i > split ? i-1 : i == split ? last : i-stepSize;
                var point = band[i];
                var p = point.p;
                float r = point.r, h = point.h;
                float rad = radius*r, z = height*h, w = width*point.k;
                switch (layer)
                {
                    case 2:
                        rad = r*(radius+point.bias);
                        if (varyColor) p.Color = point.tint + color;
                        break;
                    case 3: case 4:
                        float phase = h*6.28f+rise*4;
                        rad = radius*(1.39f+.42f*MathF.Cos(phase))*r;
                        z = s*(height+bloom*(.46f*MathF.Sin(phase)+point.bias));
                        if (varyColor) p.Color = salted ? color : point.tint + color;
                        break;
                    case 5:
                        float flight = seconds/h;
                        if (flight >= 1)
                        {
                            p.Alpha = 0;
                            p.Kill();
                            band.RemoveAt(i);
                            continue;
                        }
                        rad = r*flight;
                        z = point.bias*flight*(1-flight);
                        w = point.k;
                        alpha = 1-flight;
                        color = new Color(4f,1.8f*alpha,.12f);
                        break;
                    case 6:
                        float angle = point.a*5+rise*5;
                        float sin = MathF.Sin(angle);
                        rad = radius*(.4f+1.12f*r+.22f*MathF.Cos(angle));
                        z = s*(height+bloom*(.54f+.34f*sin-.32f*r));
                        float light = .82f+.36f*h+.13f*sin;
                        color = new Color(light+aux*1.6f,light*.88f+aux*.58f,light*.77f);
                        break;
                    case 7:
                        rad = s*(r+radius)*expand;
                        break;
                    default:
                        if (layer >= 10) z = inAir ? point.bias*expand : s*MathF.Max(0,h*radius-height);
                        break;
                }
                if (surface) z += floor+w*point.bias;
                float a = point.a;
                float theta = a+t*point.spin;
                float advect = drift*point.wind;
                if(cap || layer==2 || layer==0 || layer>=10)
                {
                    float lift = Math.Clamp(z/(s*(nuclear?3.2f:1.4f)),0,1);
                    advect = travelX*(.48f+point.wind+lift*.83f);
                    rad *= 1+t*(.24f+.42f*point.wind);
                }
                var position = origin + new Vector3(MathF.Cos(theta)*rad + advect, MathF.Sin(theta)*rad, z);
                if (stepSize > 1)
                {
                    float dt = seconds-point.lastTime;
                    if (point.lastTime > 0 && dt > .0001f)
                        p.Velocity = (position-point.lastPosition)/dt;
                    else if (layer == 0 || layer == 8 || layer == 5)
                        p.Velocity = new Vector3(MathF.Cos(theta)*rad,MathF.Sin(theta)*rad,layer==5 ? z : 0)/MathF.Max(seconds,.001f);
                    point.lastPosition = position;
                    point.lastTime = seconds;
                }
                else if (point.lastTime > 0)
                {
                    point.lastTime = 0;
                    p.Velocity = Vector3.Zero;
                }
                p.Position = position;
                p.Size = new Vector3(w,w,w);
                if (varyColor && layer != 2 && layer != 3) p.Color = color;
                p.Alpha = smokeVolume.IsValid() && (layer==3 || layer==6 || layer==2)
                    ? alpha*(mushroom ? .085f : .28f) : alpha;
                p.Angles = new Angles(0,0,roll ? point.tilt+MathF.Sin(seconds*.6f+a)*13 : a*57.3f+seconds*point.turn);
            }
        }
    }
}
