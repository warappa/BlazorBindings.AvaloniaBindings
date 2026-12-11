namespace ControlGallery.Views.Collections.ListView;

public record Weapon(string Name, string Type, string? Image);

public static class Weapons
{
    public static readonly Weapon[] Items = [
        new("Gauntlet", "Melee", "Weapons/gauntlet.png"),
        new("Machine Gun", "Hitscan", "Weapons/machine_gun.png"),
        new("Shotgun", "Hitscan", "Weapons/shotgun.png"),
        new("Grenade Launcher", "Missile", "Weapons/grenade_launcher.png"),
        new("Rocket Launcher", "Missile", "Weapons/rocket_launcher.png"),
        new("Lightning Gun", "Beam", "Weapons/lightning_gun.png"),
        new("Railgun", "Hitscan", "Weapons/railgun.png"),
        new("Plasma Gun", "Missile", "Weapons/plasma_gun.png"),
        new("BFG10K", "Missile", "Weapons/bfg10k.png")
    ];
}
