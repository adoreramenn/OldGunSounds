using System;
using System.Collections.Generic;
using Audio.ReverbSubsystem;
using Audio.SpatialSystem;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace OldGunSounds;

/// <summary>Cuts single shots out of the loops and plays the echo after them, like the old game did.</summary>
public static class Shots
{
    /// <summary>All of the old loops have this many shots, evenly spaced.</summary>
    private const int ShotsInLoop = 16;

    /// <summary>More echoes than this at once from one gun only make noise.</summary>
    private const int MaxTails = 3;

    private sealed class Gun
    {
        public double LastStart = double.MinValue;
        public int LastIndex = -1;
        public readonly List<Tail> Tails = [];
    }

    private readonly record struct Tail(BetterSource Source, IntPtr Clip, double Start, double End);

    private static readonly Dictionary<IntPtr, Gun> Guns = [];

    // Sources that play a single shot, and the loop they play it from
    private static readonly Dictionary<IntPtr, IntPtr> Cut = [];

    /// <summary>The gun that the game is playing a shot of right now.</summary>
    public static WeaponSoundPlayer Firing;

    /// <summary>The game's own fade would let the loop run on into the next shot.</summary>
    public static bool IsCut(BetterSource source)
    {
        if (!Cut.TryGetValue(source.Pointer, out IntPtr loop))
        {
            return false;
        }

        AudioClip clip = source.Source1 == null ? null : source.Source1.clip;
        if (clip != null && clip.Pointer == loop)
        {
            return true;
        }

        // The game uses its sources again for other sounds
        Cut.Remove(source.Pointer);
        return false;
    }

    /// <param name="time">When the game starts the sound, null if it already did.</param>
    public static void OnPlay(BetterSource source, double? time, AudioClip clip1, AudioClip clip2, float balance)
    {
        WeaponSoundPlayer player = Firing;
        if (player == null || source == null || source.Source1 == null)
        {
            return;
        }

        OldSound sound = OldSound.Find(player, player._currentActiveBank);
        if (sound == null || (!sound.Contains(clip1) && !sound.Contains(clip2)))
        {
            return;
        }

        // The echo below goes through here too
        Firing = null;

        double now = AudioSettings.dspTime;
        double start = time ?? now + BufferLength;
        if (Guns.Count > 100)
        {
            Guns.Clear();
        }

        if (!Guns.TryGetValue(player.Pointer, out Gun gun))
        {
            Guns[player.Pointer] = gun = new Gun();
        }

        AudioClip main = source.Source1.clip;
        if (main == null)
        {
            return;
        }

        float pitch = source.Source1.pitch > 0.01f ? source.Source1.pitch : 1f;
        double length = (double)main.samples / main.frequency / ShotsInLoop / pitch;

        // Later shots of a burst were recorded in this order. A new burst starts anywhere, so it sounds different.
        double sinceLast = start - gun.LastStart;
        bool burst = sinceLast > 0 && sinceLast < length * 1.6;
        int index = burst ? (gun.LastIndex + 1) % ShotsInLoop : UnityEngine.Random.Range(0, ShotsInLoop);
        if (!burst && index == gun.LastIndex)
        {
            index = (index + 1) % ShotsInLoop;
        }

        gun.LastStart = start;
        gun.LastIndex = index;

        foreach (AudioSource audio in GetAudioSources(source))
        {
            CutShot(audio, index, start, time == null);
        }

        double end = start + length;
        source._EndPlaybackTime_k__BackingField = end + 0.05;
        if (Cut.Count > 500)
        {
            Cut.Clear();
        }

        Cut[source.Pointer] = main.Pointer;

        StopTails(gun, burst, now);
        if (Plugin.Echo.Value)
        {
            PlayTail(gun, player, sound, source, clip1, clip2, balance, end);
        }
    }

    private static double BufferLength
    {
        get
        {
            AudioSettings.GetDSPBufferSize(out int samples, out int _);
            return (double)samples / AudioSettings.outputSampleRate;
        }
    }

    private static List<AudioSource> GetAudioSources(BetterSource source)
    {
        List<AudioSource> found = [source.Source1];

        // Two sources when the game mixes the recordings of two distances
        if (source.TryCast<SuperSource>() is { } super)
        {
            found.Add(super.Source2);
        }
        else if (source.TryCast<SuperSourceDistant>() is { } distant)
        {
            found.Add(distant._source2);
        }

        // And again for reverb
        if (source.TryCast<ReverbSuperSource>() is { } reverbSuper)
        {
            found.Add(reverbSuper._reverbSourceA);
            found.Add(reverbSuper._reverbSourceB);
        }
        else if (source.TryCast<ReverbSimpleSource>() is { } reverbSimple)
        {
            found.Add(reverbSimple._reverbSource);
        }

        found.RemoveAll(audio => audio == null);
        return found;
    }

    private static void CutShot(AudioSource audio, int index, double start, bool reschedule)
    {
        AudioClip clip = audio.clip;
        if (clip == null)
        {
            return;
        }

        if (reschedule)
        {
            if (!audio.isPlaying)
            {
                return;
            }

            // Without an exact start there is no exact end
            audio.Stop();
            audio.PlayScheduled(start);
        }

        float pitch = audio.pitch > 0.01f ? audio.pitch : 1f;
        audio.timeSamples = (int)((long)clip.samples * index / ShotsInLoop);
        audio.SetScheduledEndTime(start + (double)clip.samples / clip.frequency / ShotsInLoop / pitch);
    }

    private static void StopTails(Gun gun, bool burst, double now)
    {
        // Don't touch sources that have finished, they may be playing something else by now
        gun.Tails.RemoveAll(tail => tail.End <= now || tail.Source == null || tail.Source.Source1 == null
            || tail.Source.Source1.clip == null || tail.Source.Source1.clip.Pointer != tail.Clip);

        // The echo comes after the last shot of a burst. Slower shots let the previous one ring out.
        while (gun.Tails.Count > (burst ? 0 : MaxTails - 1))
        {
            Tail tail = gun.Tails[0];
            gun.Tails.RemoveAt(0);
            tail.Source.Stop(tail.Start > now ? 0f : 0.03f);
        }
    }

    private static void PlayTail(Gun gun, WeaponSoundPlayer player, OldSound sound, BetterSource shot, AudioClip clip1,
        AudioClip clip2, float balance, double start)
    {
        AudioClip tail1 = sound.GetTail(clip1);
        AudioClip tail2 = sound.GetTail(clip2);
        if (tail1 == null)
        {
            // 1 is all of the first clip
            (tail1, tail2, balance) = (tail2, null, 1f);
        }

        BetterAudio audio = MonoBehaviourSingleton<BetterAudio>.Instance;
        if (tail1 == null || audio == null)
        {
            return;
        }

        BetterSource source = audio.GetSource(BetterAudio.AudioSourceGroupType.Gunshots, true, true, false,
            EAudioCullingMode.None);
        if (source == null)
        {
            return;
        }

        bool firstPerson = player.IsFirstPersonView;
        source.Position = shot.Position;
        source.EnableReverb = shot.EnableReverb;
        source.SetBaseVolume(shot.BaseVolume * sound.TailVolume);
        source.SetRolloff(shot.MaxDistance);
        source.SetPitch(shot.Source1.pitch);
        source.SetMixerGroup(shot.MixerGroup);
        source.EnableStereo(firstPerson);
        source.IncludedInOcclusionProcess = shot.IncludedInOcclusionProcess;
        if (!firstPerson && shot.IncludedInOcclusionProcess)
        {
            // Muffled behind walls like the shot
            SpatialAudioSystem spatial = MonoBehaviourSingleton<SpatialAudioSystem>.Instance;
            IPlayer owner = player.playersBridge?.iPlayer;
            if (spatial != null && owner != null)
            {
                spatial.ProcessSourceOcclusion(owner, source, false, (EOcclusionTest)5);
            }
        }

        source.PlayScheduled(start, tail1, tail2, balance, !firstPerson);
        double end = source.EndPlaybackTime;
        audio.AddToAudioSourceQueue(source.Cast<TimeQueue.ITimeQueueItem>(), end);
        gun.Tails.Add(new Tail(source, tail1.Pointer, start, end));
    }
}
