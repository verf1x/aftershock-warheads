internal static class AWBlastCover
{
    public sealed class AWBlastExposure { public Player Player; public float Health; public float Armour; public float Loss; public float Weight; public AWBlastExposure(Player Player, float Health, float Armour, float Loss, float Weight){this.Player=Player;this.Health=Health;this.Armour=Armour;this.Loss=Loss;this.Weight=Weight;}}

    static int Layers(Scene scene, Vector3 start, Vector3 finish, GameObject source, GameObject target)
    {
        var trace = scene.Trace.Ray(start,finish).WithoutTags("trigger","debris","player","npc")
            .IgnoreGameObjectHierarchy(source).IgnoreGameObjectHierarchy(target);
        HashSet<GameObject> seen = null;
        foreach(var hit in trace.RunAll())
        {
            if(!hit.Hit && !hit.StartedSolid) continue;
            if (seen == null) seen = new HashSet<GameObject>();
            seen.Add(hit.GameObject);
            if(seen.Count>=4) break;
        }
        return seen?.Count ?? 0;
    }

    // Game balance values. Partial cover lets more pressure through than a closed room.
    static float Leakage(int count) => count switch
    {
        0 => 1f, 1 => .38f, 2 => .14f, 3 => .05f, _ => .018f
    };

    internal static List<AWBlastExposure> Measure(ArcadeCharge source, Vector3 origin, float radius, float damage)
    {
        var result = new List<AWBlastExposure>();
        if(!Networking.IsHost || damage<=0 || radius<=0) return result;
        float baseLoss=damage<=150?damage:150+100*MathF.Log10(damage/150f);
        foreach(var p in source.Scene.GetAllComponents<Player>())
        {
            if(!p.IsValid() || p.Health<=0) continue;
            float fraction = 1f-p.WorldPosition.Distance(origin)/radius;
            if(fraction<=0) continue;
            var center=p.WorldPosition+Vector3.Up*34;
            int mid=Layers(source.Scene,origin,center,source.GameObject,p.GameObject);
            float weight=1;
            if(mid>0)
            {
                var side=Vector3.Cross((center-origin).Normal,Vector3.Up).Normal*12;
                int top=Layers(source.Scene,origin,p.EyeTransform.Position+side,source.GameObject,p.GameObject);
                int low=Layers(source.Scene,origin,p.WorldPosition+Vector3.Up*12-side,source.GameObject,p.GameObject);
                weight=(2*Leakage(mid)+Leakage(top)+Leakage(low))*0.25f;
            }
            // Compress the enormous prop damage values for a 100-health character.
            float loss=mid>0 ? baseLoss*fraction*weight : 0;
            result.Add(new(p,p.Health,p.Armour,loss,weight));
        }
        return result;
    }

    internal static void Apply(List<AWBlastExposure> targets, Vector3 origin, GameObject attacker, GameObject explosion)
    {
        if(!explosion.IsValid()) return;
        foreach(var exposure in targets)
        {
            var p=exposure.Player;
            if(!p.IsValid() || p.GameObject.IsDestroyed || p.Health<=0 || exposure.Loss<=0) continue;
            // Direct hits have already gone through Sandbox. Never bill a hit twice.
            if(p.Health!=exposure.Health || p.Armour!=exposure.Armour) continue;
            var hit=new DamageInfo(exposure.Loss,attacker.IsValid()?attacker:explosion,null)
            {
                Origin=origin, Position=p.WorldPosition+Vector3.Up*34
            };
            hit.Tags.Add("aw_pressure");
            p.OnDamage(hit);
            if(!p.IsValid() || p.Health<=0 || (p.Health==exposure.Health && p.Armour==exposure.Armour)) continue;
            var body=p.Controller?.Body;
            if(body.IsValid() && body.MotionEnabled)
                body.Velocity+=((p.WorldPosition-origin).Normal+Vector3.Up*.22f).Normal*MathF.Min(480,exposure.Loss*4);
        }
    }
}
