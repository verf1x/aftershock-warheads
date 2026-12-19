public sealed class AWRocketHints : Component
{
    internal const float RocketReach = 4096f;
    internal int Rockets;

    internal void CheckRocket(bool press)
    {
        var player=Player.FindLocalPlayer(); if(!player.IsValid())return; var Controller=player.Controller; var GameObject=player.GameObject; if(player.IsProxy || player.IsSeated || !Controller.IsValid() || !Controller.EnablePressing ||
            Controller.Hovered.IsValid() || Controller.Pressed.IsValid() || player.Health<=0) return;
        var ray=player.EyeTransform.ForwardRay;
        var trace=Scene.Trace.Ray(ray,RocketReach).WithoutTags("trigger").IgnoreGameObjectHierarchy(GameObject);
        var hit=trace.Run();
        ArcadeCharge Target(SceneTraceResult result)
        {
            var obj=result.Collider?.GameObject ?? result.GameObject;
            if(!obj.IsValid()) return null;
            return obj.GetComponent<ArcadeCharge>() ?? obj.GetComponentInParent<ArcadeCharge>();
        }
        var rocket=Target(hit);
        if(!rocket.IsValid())
        {
            // Allow a slight miss on a thin hull, but never reach around a wall.
            float length=hit.Hit?hit.Distance:RocketReach;
            var near=Scene.Trace.Ray(ray,length).Radius(10).WithoutTags("trigger").IgnoreGameObjectHierarchy(GameObject).Run();
            rocket=Target(near);
            if(!rocket.IsValid() || !rocket.Rocket) return;
            var sight=Scene.Trace.Ray(ray.Position,near.EndPosition+ray.Forward*2)
                .WithoutTags("trigger").IgnoreGameObjectHierarchy(GameObject).Run();
            if(sight.Hit && Target(sight)!=rocket) return;
        }
        if(!rocket.Rocket || rocket.Spent) return;
        var ev=new Component.IPressable.Event {Source=Controller,Ray=ray};
        if(press) rocket.Press(ev);
        if(Controller.Tooltips.Count==0 && rocket.GetTooltip(ev) is {} hint)
            Controller.Tooltips.Add(hint);
    }

    protected override void OnUpdate()
    {
        if (Rockets <= 0) { GameObject.Destroy(); return; }
        CheckRocket(Input.Pressed("use"));
    }
}
