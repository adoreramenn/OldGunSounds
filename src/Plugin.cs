using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace OldGunSounds;

[BepInPlugin("com.ramen.oldgunsounds", "Old Gun Sounds", "1.0.0")]
[BepInDependency("com.sptushonka.core")]
public class Plugin : BasePlugin
{
    public static ManualLogSource LogSource;
    public static ConfigEntry<bool> Enabled;
    public static ConfigEntry<bool> Echo;

    public override void Load()
    {
        LogSource = Log;
        Enabled = Config.Bind("Old Gun Sounds", "Enabled", true,
            "Play one shot at a time from the full auto recordings of guns made for older versions of the game.");
        Echo = Config.Bind("Old Gun Sounds", "Echo", true,
            "Play the gun's own echo after a shot.");

        try
        {
            // The last one starts everything, so nothing happens if an earlier one fails
            new FadePatch().Enable();
            new PlayScheduledPatch().Enable();
            new PlayPatch().Enable();
            new InitPatch().Enable();
            new FireBulletPatch().Enable();
            Log.LogInfo("Old Gun Sounds loaded");
        }
        catch (Exception ex)
        {
            Log.LogError($"Failed to enable: {ex}");
        }
    }
}
