using System;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace OldGunSounds;

/// <summary>Finds the echo when the gun is made, because searching takes too long in the middle of a fight.</summary>
public class InitPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(WeaponSoundPlayer), nameof(WeaponSoundPlayer.InitInternal));
    }

    [PatchPrefix]
    public static void Prefix(WeaponSoundPlayer __instance)
    {
        try
        {
            if (Plugin.Enabled.Value)
            {
                OldSound.Find(__instance, __instance.Body);
                OldSound.Find(__instance, __instance.BodySilenced);
            }
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError(ex);
        }
    }
}

public class FireBulletPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(WeaponSoundPlayer), nameof(WeaponSoundPlayer.FireBullet));
    }

    [PatchPrefix]
    public static void Prefix(WeaponSoundPlayer __instance)
    {
        Shots.Firing = Plugin.Enabled.Value ? __instance : null;
    }

    [PatchPostfix]
    public static void Postfix()
    {
        Shots.Firing = null;
    }
}

/// <summary>Automatic fire, and everyone else's guns.</summary>
public class PlayScheduledPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(BetterSource), nameof(BetterSource.PlayScheduled));
    }

    [PatchPostfix]
    public static void Postfix(BetterSource __instance, double time, AudioClip clip1, AudioClip clip2, float balance)
    {
        if (Shots.Firing is null)
        {
            return;
        }

        try
        {
            Shots.OnPlay(__instance, time, clip1, clip2, balance);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError(ex);
        }
    }
}

/// <summary>Single shots from your own gun.</summary>
public class PlayPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(BetterSource), nameof(BetterSource.Play));
    }

    [PatchPostfix]
    public static void Postfix(BetterSource __instance, AudioClip clip1, AudioClip clip2, float balance)
    {
        if (Shots.Firing is null)
        {
            return;
        }

        try
        {
            Shots.OnPlay(__instance, null, clip1, clip2, balance);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError(ex);
        }
    }
}

public class FadePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(BetterSource), nameof(BetterSource.ScheduleFadeAndEnd));
    }

    [PatchPrefix]
    public static bool Prefix(BetterSource __instance)
    {
        try
        {
            return !Shots.IsCut(__instance);
        }
        catch (Exception ex)
        {
            Plugin.LogSource.LogError(ex);
            return true;
        }
    }
}
