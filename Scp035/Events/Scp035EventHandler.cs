using InventorySystem.Items;
using LabApi.Events.Arguments.Interfaces;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.CustomHandlers;
using LabApi.Features.Wrappers;
using MER.Features.Objects;
using PlayerRoles;
using Scp035.ApiFeatures;
using Scp035.Configs;
using Scp035.Features;
using Scp035.Integrations;
using UncomplicatedCustomRoles.API.Features;
using UncomplicatedCustomRoles.Extensions;

namespace Scp035.Events;

internal sealed class Scp035EventHandler : CustomEventsHandler
{
    public override void OnServerWaitingForPlayers()
    {
        VersionManager.CheckForUpdates();

        Scp035Manager.Reset();
        MaskRegistry.Clear();
        MaskPedestal.Reset();

        Scp035.Singleton.Config.Validate();

        UciIntegration.Initialise();
        CedModIntegration.Initialise();

        if (Scp035.Singleton.Config.DisableSpawning && Scp035.Singleton.Config.DisableLocker)
            return;

        MaskPedestal.Setup();
    }

    public override void OnPlayerDying(PlayerDyingEventArgs ev)
    {
        Player player = ev.Player;
        if (!ev.IsAllowed || player == null || !player.TryGetSummonedInstance(out SummonedCustomRole summoned) || summoned.Role is not Scp035Role role)
            return;

        role.DropMask(player, IsLastScpAlive(player));
    }

    public override void OnPlayerPickingUpItem(PlayerPickingUpItemEventArgs ev)
    {
        if (ev.IsAllowed)
            TryDeny(ev.Player, ev.Pickup, ev);
    }

    public override void OnPlayerSearchedToy(PlayerSearchedToyEventArgs ev)
    {
        TryClaim(ev.Player, ev.Interactable);
    }

    public override void OnPlayerInteractedToy(PlayerInteractedToyEventArgs ev)
    {
        TryClaim(ev.Player, ev.Interactable);
    }

    public override void OnPlayerSearchingPickup(PlayerSearchingPickupEventArgs ev)
    {
        TryDeny(ev.Player, ev.Pickup, ev);
    }

    public override void OnPlayerSearchingArmor(PlayerSearchingArmorEventArgs ev)
    {
        if (ev.IsAllowed)
            TryDeny(ev.Player, ev.BodyArmorPickup, ev);
    }

    public override void OnPlayerPickingUpArmor(PlayerPickingUpArmorEventArgs ev)
    {
        if (ev.IsAllowed)
            TryDeny(ev.Player, ev.BodyArmorPickup, ev);
    }

    public override void OnPlayerCuffing(PlayerCuffingEventArgs ev)
    {
        if (ev.IsAllowed && Scp035Manager.IsScp035(ev.Target))
            ev.IsAllowed = false;
    }

    private static bool TryDeny(Player player, Pickup pickup, ICancellableEvent ev)
    {
        if (pickup == null || !Scp035Manager.IsScp035(player))
            return false;

        if (pickup.Type == ItemType.SCP1344 || pickup.Category == ItemCategory.SpecialWeapon)
        {
            ev.IsAllowed = false;
            return true;
        }

        if (!UciIntegration.IsPickupBlocked(pickup, out string itemName))
            return false;

        ev.IsAllowed = false;
        SendBlockedHint(player, itemName);
        return true;
    }

    private static void SendBlockedHint(Player player, string itemName)
    {
        UciIntegrationConfig settings = Scp035.Singleton.Config.UciIntegration;
        if (settings == null || string.IsNullOrWhiteSpace(settings.BlockedHint))
            return;

        string text = settings.BlockedHint.Replace("{item}", string.IsNullOrWhiteSpace(itemName) ? "this item" : itemName);

        player.SendHint(text, settings.BlockedHintDuration);
    }

    private static void TryClaim(Player player, InteractableToy interactable)
    {
        SchematicObject mask = interactable?.GameObject.GetComponentInParent<SchematicObject>();
        if (mask == null || player == null || Scp035Manager.IsScp035(player))
            return;

        if (MaskPedestal.IsClaimable && MaskPedestal.Mask == mask)
        {
            if (Scp035Manager.Spawn(player, false, false, MaskPedestal.Detach()))
                Scp035Manager.PlayPickupAnnouncement();
            return;
        }

        if (MaskRegistry.TryTake(mask, out int lives) && Scp035Manager.Spawn(player, false, false, mask, lives - 1))
            Scp035Manager.PlayPickupAnnouncement();
    }

    private static bool IsLastScpAlive(Player dying)
    {
        foreach (Player player in Player.ReadyList)
        {
            if (player == dying || !player.IsAlive)
                continue;

            if (player.IsSCP)
                return false;

            if (player.TryGetSummonedInstance(out SummonedCustomRole role) && role.Role.Team == Team.SCPs)
                return false;
        }

        return true;
    }
}