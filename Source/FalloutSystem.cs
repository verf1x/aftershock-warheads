public sealed class AWFalloutSystem : Component
{
    const float Duration = 60f;
    const float GrainDuration = 30f;
    const float GrainPeak = .18f;

    public sealed class AWFalloutZone
    {
        public Vector3 Center;
        public float Start, RangeSquared, CoreSquared;
        public AWFalloutZone(Vector3 center, float radius, float start, bool radioactive)
        {
            Center = center;
            Start = start;
            float range = MathF.Min(radius*.56f,48000f);
            float core = radioactive ? MathF.Min(range*.6f,Math.Clamp(range*.08f,700f,2400f)) : 0f;
            RangeSquared = range*range;
            CoreSquared = core*core;
        }
    }

    readonly List<AWFalloutZone> zones = new();
    readonly SoundFile[] ticks = new SoundFile[3];
    float clock, nextTick, nextDamage = 1f;
    FilmGrain grain;
    Vignette shade;
    public float Intensity { get; private set; }
    public int ActiveZones => zones.Count;
    public int Clicks { get; private set; }

    public static AWFalloutSystem Get(Scene scene) =>
        scene.GetAllComponents<AWFalloutSystem>().FirstOrDefault() ??
        new GameObject(true,"AW fallout").AddComponent<AWFalloutSystem>();

    public void Add(Vector3 center, float radius, bool radioactive)
    {
        zones.Add(new AWFalloutZone(center,radius,clock,radioactive));
        if (zones.Count != 1) return;
        for (int i=0; i<ticks.Length; i++)
            ticks[i] = AWBlastWave.SoundAt(i);
    }

    // Only the host deals damage. A respawn creates a new Player, so look up
    // living players on each one-second pulse and never retain the dead pawn.
    void DamagePlayers()
    {
        foreach (var player in Scene.GetAllComponents<Player>().ToArray())
        {
            if (!player.IsValid() || player.Health < 1 || player.GameObject.IsDestroyed) continue;
            var pos = player.WorldPosition;
            float damage = 0;
            Vector3 origin = Vector3.Zero;
            foreach (var zone in zones)
            {
                float age = clock-zone.Start;
                if (age < 1 || age >= Duration || zone.CoreSquared <= 0) continue;
                float d2 = (pos-zone.Center).LengthSquared;
                if (d2 >= zone.CoreSquared) continue;
                float dose = 12f*(1-d2/zone.CoreSquared)*(1-.5f*age/Duration);
                if (dose <= damage) continue;
                damage = dose;
                origin = zone.Center;
            }
            // Overlapping zones use the strongest dose. Sandbox enforces
            // armour, spawn protection, god mode and the usual death events.
            if (damage <= 0) continue;
            var hit = new DamageInfo(damage, GameObject, null) { Origin=origin, Position=pos };
            hit.Tags.Add("aw_fallout");
            player.OnDamage(hit);
        }
    }

    protected override void OnUpdate()
    {
        if (zones.Count == 0 || Scene != Game.ActiveScene) return;
        clock += Time.Delta;
        if (Networking.IsHost && clock >= nextDamage)
        {
            nextDamage += 1f;
            DamagePlayers();
        }
        var camera = Scene.Camera;
        var player = Player.FindLocalPlayer();
        bool alive = camera.IsValid() && player.IsValid() && player.Health > 0;
        var position = alive ? player.WorldPosition : Vector3.Zero;
        float level = 0, noise = 0;
        for (int i=zones.Count-1; i>=0; i--)
        {
            var zone = zones[i];
            float age = clock-zone.Start;
            if (age >= Duration) { zones.RemoveAt(i); continue; }
            if (!alive) continue;
            float d2 = (position-zone.Center).LengthSquared;
            if (d2 >= zone.RangeSquared) continue;
            float exposure = (1-d2/zone.RangeSquared)*MathF.Min(age/2,1);
            level = MathF.Max(level,exposure*MathF.Pow(1-age/Duration,.72f));
            if (age < GrainDuration)
                noise = MathF.Max(noise,exposure*(1-age/GrainDuration));
        }
        Intensity = level;
        if (level <= 0)
        {
            ClearFx();
            nextTick = 0;
            if (zones.Count == 0) GameObject.Destroy();
            return;
        }

        nextTick -= Time.Delta;
        if (nextTick <= 0)
        {
            var sound = ticks[Game.Random.Int(0,2)];
            if (sound.IsValid())
            {
                var handle = Sound.PlayFile(sound,(.13f+.42f*level)*Game.Random.Float(.74f,1f),Game.Random.Float(.94f,1.06f));
                if (handle.IsValid) Clicks++;
            }
            nextTick = .012f-MathF.Log(Game.Random.Float(.001f,.999f))/(1.1f+38*level*level);
        }
        if (shade.IsValid() && shade.GameObject != camera.GameObject) ClearFx();
        if (!shade.IsValid()) shade = camera.GameObject.AddComponent<Vignette>();
        shade.Intensity = level*.32f;
        if (noise > 0)
        {
            if (!grain.IsValid()) grain = camera.GameObject.AddComponent<FilmGrain>();
            grain.Intensity = noise*GrainPeak;
        }
        else if (grain.IsValid()) grain.Destroy();
    }

    void ClearFx()
    {
        if (grain.IsValid()) grain.Destroy();
        if (shade.IsValid()) shade.Destroy();
    }
    protected override void OnDestroy() { ClearFx(); }
}
