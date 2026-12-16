using System.Collections.Generic;
using System.Linq;
using CustomPlayerEffects;
using LabApi.Features.Extensions;
using LabApi.Features.Wrappers;
using MEC;
using MER.Features.Objects;
using PlayerRoles;
using Scp035.ApiFeatures;
using Scp035.Configs;
using UncomplicatedCustomRoles.API.Enums;
using UncomplicatedCustomRoles.API.Features;
using UncomplicatedCustomRoles.Extensions;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Scp035.Features;

internal static class Scp035Manager
{
    private const int RoleIdStart = 3500;

    private static readonly Dictionary<int, Scp035Role> Registered = new();

    internal static bool IsScp035(Player player)
    {
        return player != null && player.TryGetSummonedInstance(out SummonedCustomRole summoned) && summoned.Role is Scp035Role;
    }

    internal static void OnPlayersSpawned()
    {
        List<Player> humans = [];
        List<Player> scps = [];
        int alive = 0;

        foreach (Player player in Player.ReadyList)
        {
            if (!player.IsAlive)
                continue;

            alive++;

            if (player.IsSCP)
                scps.Add(player);
            else
                humans.Add(player);
        }

        bool conditionsMet = alive >= Scp035.Singleton.Config.MinimumPlayers && Random.Range(0, 100) < Scp035.Singleton.Config.SpawnChance;

        LogManager.Debug($"SCP-035 spawn check: {humans.Count} eligible players, {alive} total alive, minimum required: {Scp035.Singleton.Config.MinimumPlayers}, chance: {Scp035.Singleton.Config.SpawnChance}% -> {conditionsMet}.");

        if (Scp035.Singleton.Config.DisableSpawning)
        {
            if (Scp035.Singleton.Config.DisableLocker)
            {
                LogManager.Debug("SCP-035 spawning and the pedestal are both disabled, nothing to do.");
                return;
            }

            if (conditionsMet)
            {
                MaskPedestal.IsClaimable = true;
                LogManager.Debug("The mask on the pedestal is claimable this round.");
            }
            else
            {
                LogManager.Debug("Pedestal conditions were not met, removing the mask.");
                MaskPedestal.ClearMask();
            }

            return;
        }

        if (!conditionsMet)
        {
            if (!Scp035.Singleton.Config.DisableLocker && MaskPedestal.Mask != null)
            {
                MaskPedestal.IsClaimable = true;
                LogManager.Debug("Automatic spawn chance failed, the pedestal mask is claimable as a fallback.");
            }

            return;
        }

        Player chosen = Choose(humans, scps);
        if (chosen == null)
        {
            LogManager.Debug("No eligible player to become SCP-035, skipping the spawn.");
            return;
        }

        Spawn(chosen, true, true);
    }

    private static Player Choose(List<Player> humans, List<Player> scps)
    {
        if (Scp035.Singleton.Config.SelectFromScps && scps is { Count: > 0 })
        {
            LogManager.Debug($"Selecting SCP-035 from the {scps.Count} SCP player(s).");
            return scps[Random.Range(0, scps.Count)];
        }

        if (humans.Count <= 0)
            return null;

        LogManager.Debug("Selecting SCP-035 from the non-SCP players.");
        return humans[Random.Range(0, humans.Count)];
    }

    internal static bool Spawn(Player player, bool playIntro, bool teleport, SchematicObject mask = null, int lives = -1)
    {
        if (!player.IsReady)
            return false;

        RoleTypeId appearance = player.Role;

        if (appearance.IsScp() || appearance.IsDead())
            appearance = Scp035.Singleton.Config.DefaultScp035Role;

        LogManager.Debug($"Spawning SCP-035 for {player.Nickname} ({player.UserId}); intro: {playIntro}, " + $"teleport: {teleport}, appearance: {appearance}, mask: {(mask != null ? "existing" : "new")}.");

        player.DropEverything();

        if (appearance != player.Role)
            player.SetRole(appearance);

        if (teleport)
        {
            if (Scp035Location.TryGetSpawnPosition(out Vector3 spawnPosition))
            {
                player.Position = spawnPosition;
                FacePedestal(player, spawnPosition);
            }
            else
            {
                Scp035Location.WarnMissingRoom();
            }
        }

        if (!playIntro)
        {
            Assign(player, appearance, mask, lives);
            return true;
        }

        if (mask == null)
            mask = MaskPedestal.Detach();
        if (mask == null)
            mask = MaskSchematic.Spawn(player.Position, player.Rotation);
        if (mask == null)
        {
            Assign(player, appearance, null, lives);
            return true;
        }

        player.EnableEffect<Ensnared>();
        player.EnableEffect<HeavyFooted>(255);
        MaskPedestal.Open();
        MaskSchematic.Wear(mask, player, true);

        Timing.KillCoroutines($"Scp035-{player.UserId}");
        Timing.RunCoroutine(IntroCoroutine(player, appearance, mask, lives), $"Scp035-{player.UserId}");
        return true;
    }

    internal static void PlayPickupAnnouncement()
    {
        Config config = Scp035.Singleton.Config;
        if (!config.EnablePickupAnnouncement || string.IsNullOrWhiteSpace(config.PickupAnnouncement))
            return;

        LogManager.Debug("Playing the SCP-035 pickup announcement.");
        Announcer.Message(config.PickupAnnouncement, config.PickupAnnouncementSubtitles ?? string.Empty);
    }

    internal static void Release(Scp035Role role)
    {
        if (role == null)
            return;

        if (Registered.Remove(role.Id))
            CustomRole.Unregister(role.Id);
    }

    internal static void Reset()
    {
        foreach (int id in Registered.Keys.ToArray())
            CustomRole.Unregister(id);

        Registered.Clear();
    }

    private static void FacePedestal(Player player, Vector3 from)
    {
        if (!MaskPedestal.TryGetFocusPoint(out Vector3 target))
        {
            Room chamber = Scp035Location.Chamber;
            if (chamber != null)
                player.Rotation = chamber.Rotation;

            return;
        }

        Vector3 direction = target - from;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        player.Rotation = Quaternion.LookRotation(direction);
    }

    private static IEnumerator<float> IntroCoroutine(Player player, RoleTypeId appearance, SchematicObject mask, int lives)
    {
        float elapsed = 0f;

        while (elapsed < 3f)
        {
            if (!player.IsReady)
            {
                MaskSchematic.Destroy(mask);
                yield break;
            }

            FacePedestal(player, player.Position);

            yield return Timing.WaitForOneFrame;
            elapsed += Time.deltaTime;
        }

        player.DisableEffect<Ensnared>();
        player.DisableEffect<HeavyFooted>();

        LogManager.Debug($"Possession animation finished, handing the SCP-035 role to {player.Nickname}.");
        Assign(player, appearance, mask, lives);
    }

    private static void Assign(Player player, RoleTypeId appearance, SchematicObject mask, int lives)
    {
        Scp035Role template = Scp035.Singleton.Config.Scp035Role ?? new Scp035Role();
        Scp035Role instance = template.Clone();
        if (instance == null)
        {
            LogManager.Error("Failed to build the SCP-035 role from the Scp035Plugin.Singleton.Config, the player keeps its current role.");
            MaskSchematic.Destroy(mask);
            return;
        }

        instance.Id = CustomRole.GetFirstFreeId(RoleIdStart);
        instance.Role = appearance;
        instance.RoleAppearance = appearance;
        instance.Mask = mask;
        instance.MaskLives = lives < 0 ? MaskRegistry.NewMaskLives : lives;

        LoadStatusType status = CustomRole.Register(instance);
        if (status != LoadStatusType.Success)
        {
            LogManager.Error($"Failed to register the SCP-035 role for {player.Nickname}: {status}.");
            MaskSchematic.Destroy(mask);
            return;
        }

        Registered[instance.Id] = instance;
        player.SetCustomRole(instance);
    }
}