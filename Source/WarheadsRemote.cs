[Icon("settings_remote"), Title("AW Detonator"), ClassName("aw_detonator"), Group("#tool.group.tools")]
public sealed class WarheadsRemote : ToolMode
{
    readonly Dictionary<ArcadeCharge, float> linked = new();
    float seconds;
    public override string Description => "Right-click to link. Crouch and right-click to adjust the delay. Left-click to trigger.";
    protected override string ToolgunScreenText => $"AW   {linked.Count}   {seconds}s";
    protected override void OnStart()
    {
        base.OnStart();
        RegisterAction( ToolInput.Primary, () => $"Trigger ({linked.Count})", Fire );
        RegisterAction( ToolInput.Secondary, () => "Link", Pick );
        RegisterAction( ToolInput.Reload, () => "Clear", ClearLinks );
    }
    void Pick()
    {
        
        if(Input.Down("duck")){seconds=(seconds+1)%31;return;}
        var hit = TraceSelect();
        if ( !hit.IsValid() ) return;
        var charge = hit.GameObject.Root.GetComponent<ArcadeCharge>();
        if ( !charge.IsValid() || charge.Spent || linked.ContainsKey(charge) ) return;
        linked[charge]=seconds; Sound.Play("ui.spawn",charge.WorldPosition);
    }
    void Fire()
    {
        if ( !Networking.IsHost ) return;
        foreach ( var item in linked )
            if ( item.Key.IsValid() ) item.Key.Remote( Player.GameObject, item.Value );
        linked.Clear();
    }
    void ClearLinks()
    {
        seconds=0;
        linked.Clear();
    }
    protected override void OnDisabled()
    {
        ClearLinks();
        base.OnDisabled();
    }
}
