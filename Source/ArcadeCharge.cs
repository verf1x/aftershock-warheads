public sealed class ArcadeCharge : Component, Component.IPressable
{
    [Property] public string Mode { get; set; } = "blast";

    [Property] public float Radius { get; set; } = 250f;
    [Property] public float Power { get; set; } = 90f;
    [Property] public float Push { get; set; } = 1f;
    [Property] public int Pulses { get; set; } = 1;
    [Property] public float Interval { get; set; } = 0.3f;
    [Property] public float Burn { get; set; }
    [Property] public float Shock { get; set; }
    [Property] public float WaveKick { get; set; }
    [Property] public float WaveStep { get; set; }
    [Property] public float Speed { get; set; }
    [Property] public bool ManualOnly { get; set; }
    [Property] public bool Rocket { get; set; }
    [Property] public float ArmDelay { get; set; }
    [Property] public float Timer { get; set; } = -1;
    [Property] public float MaxDelay { get; set; }
    [Property] public float Life { get; set; } = 25f;
    [Property] public float Impact { get; set; }
    [Property] public float Ignition { get; set; }
    [Sync( SyncFlags.FromHost )] public bool Armed { get; private set; }
    [Sync( SyncFlags.FromHost )] public bool Arming { get; private set; }
    [Sync( SyncFlags.FromHost )] public bool Spent { get; private set; }
    TimeSince elapsed;
    GameObject owner;
    float deadline = float.MaxValue;
    int index;
    Vector3 center;
    bool launched;
    TimeSince launchAge;
    bool powered;
    float nose;
    Vector3 contact;
    bool struck;
    bool unweld = true;
    float drag;
    Rigidbody body;
    AWRocketHints hints;

    protected override void OnStart()
    {
        // Prefab identity stays stable when a player renames the object.
        var key = GameObject.PrefabInstanceSource ?? GameObject.Name;
        if ( key.StartsWith("entity/") ) key = key.Substring(7);
        if ( key.EndsWith(".prefab") ) key = key.Substring(0,key.Length-7);
        var prop = GetComponent<Prop>();
        var model = prop.Model;
        // Saved or duplicated objects can lose the prefab path.
        const string folder = "entity/airframes/";
        if (model.IsValid() && model.Name.StartsWith(folder) && model.Name.EndsWith(".vmdl"))
            key = "aw_" + model.Name.Substring(folder.Length,model.Name.Length-folder.Length-5);
        if ( AWBlastProfile.All.TryGetValue(key, out var profile) )
        {
            Radius = profile.Radius;
            Power = profile.Damage;
            Push = profile.Push;
            unweld = profile.Unweld;
            AWBlastWave.PrepareSmoke();
            if (key == "aw_dirtybomb") Mode = "radiological";
            WaveStep = 1000f;
            WaveKick = Push * 135f;
            Shock = Math.Clamp(Radius/3400f, .12f, 9f);
        }
        Pulses = Mode == "cluster" ? 16 : Mode == "sparks" ? 4 : 1;
        if (Push>0 && Mode!="cloud") AWBlastWave.PrepareMeshes();
        if (Mode == "wave" || Mode == "fallout") AWBlastWave.Prepare();
        if (Rocket)
        {
            hints = Scene.GetAllComponents<AWRocketHints>().FirstOrDefault()
                ?? new GameObject(true,"AW input").AddComponent<AWRocketHints>();
            hints.Rockets++;
        }
        if(Rocket && model.IsValid())
        {
            nose = MathF.Max(1f, model.Bounds.Maxs.x);
            drag = Speed==25 ? (nose>165?.000185f:.000045f) : Speed==185?.000006f:.000009f;
        }
        if ( model.IsValid() && (model.Physics == null || model.Physics.Parts.Count() == 0) )
        {
            var box = GetOrAddComponent<BoxCollider>();
            box.Center = model.Bounds.Center;
            box.Scale = model.Bounds.Size;
        }
        body = GetOrAddComponent<Rigidbody>();
        body.CollisionEventsEnabled = true;
        if ( !Networking.IsHost ) return;
        prop.Health = 100000f;
        prop.OnPropTakeDamage = Hit;
        if ( Impact > 0 && !ManualOnly && !Rocket )
            GetOrAddComponent<Sandbox.ActionGraphs.CollisionActionComponent>().CollisionStart =
                collision => OnBombContact();
    }

    protected override void OnDestroy()
    {
        if (hints.IsValid()) hints.Rockets--;
    }

    bool Held(IPressable.Event e) => e.Source?.GetComponent<PlayerInventory>()?.GetWeapon<Physgun>()?.IsGrabbing(GameObject.Root)==true;

    public IPressable.Tooltip? GetTooltip(IPressable.Event e)
    {
        if ( !Rocket || Spent ) return null;
        return new IPressable.Tooltip( Held(e) ? "Release the physics gun" :
            launched ? "Launching" : "Launch rocket", "rocket_launch", null );
    }

    public bool CanPress( IPressable.Event e ) => !ManualOnly && !Spent && (Rocket ? !launched && !Held(e) : !Armed && !Arming);
    public bool Press( IPressable.Event e )
    {
        if ( !CanPress( e ) ) return false;
        Activate( e.Source.GameObject );
        return true;
    }

    [Rpc.Host]
    void Activate( GameObject user )
    {
        if ( ManualOnly || Spent || !user.IsValid() ) return;
        if(Rpc.Caller!=null && Rpc.Caller!=user.Network.Owner && !Rpc.Caller.IsHost)return;
        var eye=user.GetComponent<Player>()?.EyeTransform.Position ?? user.WorldPosition;
        var closest=GetComponent<Collider>()?.FindClosestPoint(eye) ?? WorldPosition;
        if ( eye.Distance(closest) > (Rocket ? AWRocketHints.RocketReach + 12f : 300f) ) return;
        if ( Rocket )
        {
            if ( launched ) return;
            launched = true;
            launchAge = 0;
            owner = user;
            return;
        }
        BeginArm( user );
    }

    void BeginArm( GameObject user )
    {
        if ( Spent || Armed || Arming || ManualOnly ) return;
        owner = user;
        if ( deadline < float.MaxValue ) deadline = MathF.Max( 0, deadline - elapsed );
        elapsed = 0;
        Arming = true;
        Sound.Play( "ui.weapon.select", WorldPosition );
    }

    public void Remote( GameObject user, float delay )
    {
        if ( !Networking.IsHost || Spent ) return;
        owner = user;
        deadline = MathF.Min( deadline, elapsed + delay );
    }

    void Hit( DamageInfo hit )
    {
        if ( !Networking.IsHost || Spent || Life <= 0 || hit.Damage <= 0 ) return;
        if ( hit.Tags.Contains( DamageTags.Impact ) || hit.Tags.Contains( DamageTags.Crush ) ) return;
        if ( !Armed && !ManualOnly )
        {
            BeginArm( hit.Attacker );
            return;
        }
        Life -= hit.Damage;
        if ( Life <= 0 ) Remote( hit.Attacker, Game.Random.Float( 0, MaxDelay ) );
    }

    float lastSpeed;
    void OnBombContact()
    {
        // CSX exposes the start of contact but not Collision.Contact. Use the
        // speed just before the physics step, even if the hull bounces or spins.
        if ( !Networking.IsHost || Spent || Life <= 0 || lastSpeed <= Impact ) return;
        // Let the next fixed update run the explosion outside the physics callback.
        Remote( owner, 0 );
    }

    void SampleSpeed()
    {
        if ( Spent || Life <= 0 || Impact <= 0 ) return;
        if (!body.IsValid()) body = GetComponent<Rigidbody>();
        if (!body.IsValid()) return;
        var current = body.Velocity.Length;
        var loss = lastSpeed - current;
        lastSpeed = current;
        // Rockets still require arming and also trace their nose in Fly().
        if ( !Rocket || loss <= Impact ) return;
        if ( Armed ) Remote( owner, 0 );
        else if ( loss > 5 * Impact ) BeginArm( null );
    }

    protected override void OnFixedUpdate()
    {
        if ( !Networking.IsHost || GameObject.IsDestroyed ) return;
        SampleSpeed();
        if ( !Spent && Arming && elapsed >= ArmDelay )
        {
            Armed = true;
            Arming = false;
            Sound.Play( "ui.spawn", WorldPosition );
            if ( Timer >= 0 ) Remote( owner, Timer + Game.Random.Float( 0, MaxDelay ) );
        }
        if ( !Spent && launched && elapsed < deadline ) Fly();
        if ( elapsed < deadline ) return;

        if ( !Spent )
        {
            Spent = true;
            var renderer = GetComponent<ModelRenderer>();
            center = struck ? contact : renderer.IsValid() ? renderer.Bounds.Center : WorldPosition;
            if ( renderer.IsValid() ) renderer.Enabled = false;
            var box = GetComponent<BoxCollider>();
            if ( box.IsValid() ) box.Enabled = false;
            var collider = GetComponent<ModelCollider>();
            if ( collider.IsValid() ) collider.Enabled = false;
        }
        deadline=float.MaxValue;
        Pulse();
        index++;
        if(index>=Pulses)GameObject.Destroy();else deadline=elapsed+Interval;
    }

    // The original adds a velocity increment every 15 ms. Integrate in game time
    // so the thrust is independent of the client's frame and physics rates.
    void Fly()
    {
        if(!body.IsValid() || !body.PhysicsBody.IsValid()) return;
        float age = launchAge;
        if(age < .05f) return;
        if(!powered)
        {
            body.MotionEnabled = true;
            body.EnhancedCcd = true;
            body.Sleeping = false;
            body.GravityScale = .75f;
            powered = true;
        }
        float t = age - Ignition - (Ignition>0?.094f:.105f);
        if(t < 0) return;
        if(!ignited)
        {
            ignited = true;
            BeginArm(owner);
            AWMotorTrail.Follow(this);
        }
        float dt = Time.Delta;
        var axis = WorldRotation.Forward;
        if(age-Ignition < Burn)
        {
            float power = MathF.Min(1.5f,.8f+t*(.0005f/.015f));
            var v = body.Velocity + axis * (Speed*power*dt/.015f);
            body.Velocity = (v*(1f-MathF.Min(.25f,drag*v.Length*dt))).ClampLength(4960f);
        }
        else if(Speed==185) body.Velocity *= MathF.Exp(-(Burn<1f?.1f:.067f)*dt);
        // Trace the nose as well as enabling CCD. A thin surface can fit
        // entirely between consecutive physics poses.
        var velocity=body.Velocity;
        if(!Armed || velocity.Length < Impact) return;
        var start=WorldPosition;
        var end=start+axis*nose+velocity*dt;
        var hit=Scene.Trace.Ray(start,end).WithoutTags("trigger").IgnoreGameObjectHierarchy(GameObject).Run();
        if(!hit.Hit) return;
        contact=hit.EndPosition+hit.Normal*2;
        struck=true;
        Remote(owner,0);
    }
    bool ignited;

    void Pulse()
    {
        var pos = center;
        if (Mode == "practice" || Mode == "sparks")
        {
            AWBlastWave.Marker(pos, Mode == "practice");
            return;
        }
        if ( index > 0 )
        {
            float angle = index * 2.4f;
            float spread = Mode=="cluster" ? MathF.Sqrt(index)*125f : index*46f;
            pos += new Vector3( MathF.Cos( angle ), MathF.Sin( angle ), 0.1f ) * spread;
        }
        bool bomblet = Mode == "cluster" && index > 0;
        float radius = bomblet ? 300f : Radius;
        float damage = bomblet ? 100f : Power;
        var players = AWBlastCover.Measure(this,pos,radius,damage);
        var blast = Explosion.Spawn( new ExplosionEvent
        {
            Source = GameObject, Attacker = owner, Position = pos, Rotation = Rotation.Identity,
            Radius = radius, Damage = damage,
            ForceScale = MathF.Min( Push, 1.8f )
        } );
        if ( !blast.IsValid() ) return;
        AWBlastCover.Apply(players,pos,owner,blast);
        if ( index == 0 ) AWBlastWave.StartAt(this,center,unweld,players.Count==0 ? 1f : players[0].Weight);
    }
}
