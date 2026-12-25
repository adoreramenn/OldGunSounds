using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using UnityEngine;

namespace OldGunSounds;

/// <summary>
/// A firing sound from an older version of the game: one full auto loop for each distance, plus a separate sound with
/// the echo. The game no longer knows about the echo, but it is still in the gun's bundle.
/// </summary>
public sealed class OldSound
{
    private static readonly Dictionary<IntPtr, OldSound> Known = [];
    private static readonly HashSet<IntPtr> Reloaded = [];

    private readonly SoundBank _tail;
    private readonly Dictionary<IntPtr, (int Environment, int Distance)> _clips;

    /// <summary>Volume of the echo compared to the shot.</summary>
    public float TailVolume { get; }

    private OldSound(SoundBank body, SoundBank tail, Dictionary<IntPtr, (int, int)> clips)
    {
        _tail = tail;
        _clips = clips;
        TailVolume = tail != null && body.BaseVolume > 0f ? tail.BaseVolume / body.BaseVolume : 1f;
    }

    public bool Contains(AudioClip clip)
    {
        return clip != null && _clips.ContainsKey(clip.Pointer);
    }

    /// <summary>The echo that was recorded in the same place and from the same distance.</summary>
    public AudioClip GetTail(AudioClip clip)
    {
        if (_tail == null || clip == null || !_clips.TryGetValue(clip.Pointer, out var place))
        {
            return null;
        }

        var environments = _tail.Environments;
        if (environments == null || environments.Length == 0)
        {
            return null;
        }

        var distances = environments[Math.Min(place.Environment, environments.Length - 1)]?.Clips;
        if (distances == null || place.Distance >= distances.Length)
        {
            return null;
        }

        var tails = distances[place.Distance]?.Clips;
        return tails == null || tails.Length == 0 ? null : tails[UnityEngine.Random.Range(0, tails.Length)];
    }

    /// <returns>Null if this is a normal sound.</returns>
    public static OldSound Find(WeaponSoundPlayer player, SoundBank bank)
    {
        if (player == null || bank == null || player.Non_auto)
        {
            return null;
        }

        if (Known.TryGetValue(bank.Pointer, out OldSound sound))
        {
            return sound;
        }

        return Known[bank.Pointer] = Create(player, bank);
    }

    private static OldSound Create(WeaponSoundPlayer player, SoundBank bank)
    {
        var clips = GetLoops(bank);
        if (clips == null)
        {
            return null;
        }

        SoundBank tail = FindTail(bank);
        if (tail == null && Reload(player))
        {
            tail = FindTail(bank);
        }

        if (tail != null)
        {
            Keep(tail);
        }
        else if (!HasLoopName(bank))
        {
            // Could just as well be a new sound with a single recording
            return null;
        }

        // The game may give this address to something else once it's gone
        Keep(bank);
        Plugin.LogSource.LogInfo(
            $"{player.name}: {bank.name} is an old full auto loop, echo: {(tail == null ? "not found" : tail.name)}");
        return new OldSound(bank, tail, clips);
    }

    /// <summary>
    /// Every automatic gun in the game has several recordings of a shot. The old loops are on their own.
    /// </summary>
    private static Dictionary<IntPtr, (int, int)> GetLoops(SoundBank bank)
    {
        var environments = bank.Environments;
        if (environments == null)
        {
            return null;
        }

        Dictionary<IntPtr, (int, int)> clips = [];
        for (int i = 0; i < environments.Length; i++)
        {
            var distances = environments[i]?.Clips;
            for (int j = 0; distances != null && j < distances.Length; j++)
            {
                var recordings = distances[j]?.Clips;
                if (recordings == null || recordings.Length == 0)
                {
                    continue;
                }

                if (recordings.Length > 1)
                {
                    return null;
                }

                // Some guns have no recording for far away
                AudioClip clip = recordings[0];
                if (clip == null)
                {
                    continue;
                }

                // 16 shots take 1.2 to 2.2 seconds
                if (clip.length is < 0.8f or > 4f)
                {
                    return null;
                }

                clips.TryAdd(clip.Pointer, (i, j));
            }
        }

        return clips.Count > 0 ? clips : null;
    }

    private static bool HasLoopName(SoundBank bank)
    {
        foreach (var environment in bank.Environments)
        {
            foreach (var distance in environment.Clips)
            {
                foreach (AudioClip clip in distance.Clips)
                {
                    if (clip != null && clip.name.Contains("loop", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>ak74_main_silenced has ak74_tail_silenced, TR76_main has TR76_main_tail.</summary>
    private static SoundBank FindTail(SoundBank bank)
    {
        string name = bank.name;
        string[] names = [name.Replace("_main", "_tail", StringComparison.OrdinalIgnoreCase), name + "_tail"];
        foreach (SoundBank other in Resources.FindObjectsOfTypeAll<SoundBank>())
        {
            if (other.Pointer != bank.Pointer && names.Contains(other.name, StringComparer.OrdinalIgnoreCase)
                && other.Environments is { Length: > 0 } environments
                && environments[0]?.Clips is { Length: > 0 } distances
                && distances[0]?.Clips is { Length: > 0 } clips && clips[0] != null)
            {
                return other;
            }
        }

        return null;
    }

    /// <summary>
    /// Nothing uses the echo, so the game can throw it out of memory. Loading the gun again brings it back.
    /// </summary>
    private static bool Reload(WeaponSoundPlayer player)
    {
        string file = "/" + player.name.Replace("(Clone)", string.Empty).Trim() + ".prefab";
        bool loaded = false;
        foreach (AssetBundle bundle in Resources.FindObjectsOfTypeAll<AssetBundle>())
        {
            if (bundle.isStreamedSceneAssetBundle)
            {
                continue;
            }

            foreach (string asset in bundle.GetAllAssetNames())
            {
                if (asset.EndsWith(file, StringComparison.OrdinalIgnoreCase) && Reloaded.Add(bundle.Pointer))
                {
                    bundle.LoadAsset(asset);
                    loaded = true;
                }
            }
        }

        return loaded;
    }

    private static void Keep(SoundBank bank)
    {
        bank.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        foreach (var environment in bank.Environments)
        {
            if (environment?.Clips == null)
            {
                continue;
            }

            foreach (var distance in environment.Clips)
            {
                if (distance?.Clips == null)
                {
                    continue;
                }

                foreach (AudioClip clip in distance.Clips)
                {
                    if (clip != null)
                    {
                        clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                        if (clip.loadState == AudioDataLoadState.Unloaded)
                        {
                            clip.LoadAudioData();
                        }
                    }
                }
            }
        }
    }
}
