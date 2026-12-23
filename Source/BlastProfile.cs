// Sandbox units. Share one profile across variants carrying the same charge.
// Radius, damage and prop impulse rise together within each family.
public sealed class AWBlastProfile
{
    public float Radius, Damage, Push;
    public bool Unweld;

    public AWBlastProfile(float radius, float damage, float push)
    {
        Radius = radius;
        Damage = damage;
        Push = push;
        Unweld = push >= .85f;
    }

    internal static readonly Dictionary<string, AWBlastProfile> All = Build();

    static void Group(Dictionary<string, AWBlastProfile> table, float radius, float damage, float push, string ids)
    {
        var profile = new AWBlastProfile(radius, damage, push);
        foreach (var id in ids.Split(' ')) table.Add("aw_"+id, profile);
    }

    static Dictionary<string, AWBlastProfile> Build()
    {
        var t = new Dictionary<string, AWBlastProfile>(StringComparer.OrdinalIgnoreCase);
        // Props, training rounds and special payloads. Cluster sub-blasts are separate.
        Group(t, 90, 0, 0, "m390 balls trash");
        Group(t, 150, 15, .08f, "fart");
        Group(t, 220, 65, .18f, "shell_mustard");
        Group(t, 250, 105, .38f, "gas_canister");
        Group(t, 290, 135, .48f, "m61");
        Group(t, 320, 155, .55f, "barrel");
        Group(t, 350, 190, .60f, "tannerite");
        Group(t, 380, 240, .65f, "tnt");
        Group(t, 420, 290, .70f, "shell_in");
        Group(t, 460, 360, .75f, "cbu");
        Group(t, 510, 470, .81f, "c4");
        Group(t, 560, 610, .86f, "dirtybomb");
        Group(t, 640, 850, .95f, "shell_he type4");
        Group(t, 760, 1100, 1.04f, "aim hvar hydra rp3");
        Group(t, 890, 1450, 1.12f, "fab50");
        Group(t, 1050, 1950, 1.21f, "sparrow");
        Group(t, 1200, 2600, 1.31f, "tim fab100 gp100 gp250 sc100 nebel");
        Group(t, 1420, 3400, 1.42f, "sm2");
        // Fire bombs trade pressure for a broad, long-lived flame.
        Group(t, 1550, 2200, 1.05f, "fae mark77");

        // General purpose, guided and penetrating bombs.
        Group(t, 2050, 6200, 1.68f, "fab250 no25 m64 mk82 gp1000lb harpoon gp500 gbu38 sc250");
        Group(t, 2500, 8800, 1.84f, "agm62 bolt");
        Group(t, 3100, 12500, 2.01f, "fab500 no50 m65 mk83 jdam tomahawk gbu28 gp1000 sc500 v1");
        Group(t, 3750, 17000, 2.17f, "no80 r17 taepodong");
        Group(t, 4500, 23000, 2.34f, "mk84 m118 sc1000");
        Group(t, 5100, 29500, 2.48f, "blockbuster");
        Group(t, 5900, 40000, 2.63f, "sc1800");
        Group(t, 6900, 56000, 2.82f, "tallboy mop");
        Group(t, 7700, 69000, 2.95f, "fab5000");
        Group(t, 8500, 85000, 3.08f, "grandslam");
        Group(t, 9300, 102000, 3.19f, "blu82 t12");
        Group(t, 10650, 135000, 3.32f, "moab");
        Group(t, 12200, 165000, 3.45f, "foab");

        // Compressed game scale. Salted variants retain the parent blast.
        Group(t, 13200, 200000, 3.55f, "w48");
        Group(t, 14500, 270000, 3.66f, "m388");
        Group(t, 21500, 570000, 3.82f, "falcon");
        Group(t, 32000, 1700000, 4.00f, "thin_man");
        Group(t, 46000, 7000000, 4.24f, "littleboy littleboy_fizzle");
        Group(t, 58000, 10500000, 4.45f, "gadget fatman fatman_norm rds1");
        Group(t, 66000, 13200000, 4.60f, "b61");
        Group(t, 73000, 15500000, 4.74f, "mk5 mk5_dirt agm62nuke");
        Group(t, 82000, 19000000, 4.93f, "w88");
        Group(t, 99500, 24500000, 5.20f, "castle");
        Group(t, 115000, 28500000, 5.50f, "tsar");
        return t;
    }
}
