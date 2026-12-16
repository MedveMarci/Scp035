using System;
using System.IO;
using System.Linq;
using AdminToys;
using LabApi.Features.Wrappers;
using MER.Events.Arguments;
using MER.Events.Handlers;
using MER.Features;
using MER.Features.Objects;
using MER.Features.Serializable.Schematics;
using Mirror;
using Scp035.ApiFeatures;
using UnityEngine;

namespace Scp035.Features;

internal static class MaskSchematic
{
    private static RuntimeAnimatorController _controller;

    internal static void Register()
    {
        Schematic.SchematicSpawning += OnSchematicSpawning;
    }

    internal static void Unregister()
    {
        Schematic.SchematicSpawning -= OnSchematicSpawning;
    }

    private static void OnSchematicSpawning(SchematicSpawningEventArgs ev)
    {
        if (ev.Name != "Scp035Mask" || ev.Data?.Blocks == null)
            return;

        foreach (SchematicBlockData block in ev.Data.Blocks)
        {
            if (string.IsNullOrEmpty(block.AnimatorName))
                continue;

            if (_controller == null)
                _controller = LoadController(Path.Combine(ev.Data.Path, block.AnimatorName));

            block.AnimatorName = null;
        }
    }

    private static RuntimeAnimatorController LoadController(string path)
    {
        if (!File.Exists(path))
        {
            LogManager.Error($"The animator of the 'Scp035Mask' schematic is missing: {path}");
            return null;
        }

        AssetBundle bundle = AssetBundle.LoadFromFile(path);
        if (bundle == null)
        {
            LogManager.Error($"Failed to load the animator of the 'Scp035Mask' schematic: {path}");
            return null;
        }

        RuntimeAnimatorController controller = bundle.LoadAllAssets<RuntimeAnimatorController>().FirstOrDefault();

        bundle.Unload(false);
        return controller;
    }

    internal static SchematicObject Spawn(Vector3 position, Quaternion rotation)
    {
        SchematicObject mask;
        try
        {
            mask = ObjectSpawner.SpawnSchematic("Scp035Mask", position, rotation);
        }
        catch (Exception exception)
        {
            LogManager.Error($"Failed to spawn the 'Scp035Mask' schematic.\n{exception}");
            return null;
        }

        if (mask == null)
        {
            LogManager.Error("Failed to spawn the 'Scp035Mask' schematic. Make sure it is in the MER schematics folder.");
            return null;
        }

        Transform anim = mask.transform.Find("Anim/Mask");
        if (anim != null && _controller != null)
            anim.gameObject.AddComponent<Animator>().runtimeAnimatorController = _controller;

        Transform face = mask.transform.Find("Anim/Mask");
        if (face != null)
            mask.Position += position - face.position;

        return mask;
    }

    internal static void Wear(SchematicObject mask, Player player, bool playPutOn)
    {
        mask.transform.SetParent(player.GameObject.transform, false);
        mask.transform.localPosition = Vector3.zero;
        mask.transform.localRotation = Quaternion.identity;

        foreach (InvisibleInteractableToy interactable in mask.GetComponentsInChildren<InvisibleInteractableToy>())
            NetworkServer.Destroy(interactable.gameObject);

        Animator animator = mask.GetComponentInChildren<Animator>();
        if (playPutOn && animator != null)
            animator.Play("PutOn");
    }

    internal static void HideFrom(SchematicObject mask, Player player)
    {
        NetworkConnectionToClient connection = player.ReferenceHub.connectionToClient;
        if (connection == null)
            return;

        Hide(mask.GetComponent<NetworkIdentity>(), connection);
        foreach (NetworkIdentity identity in mask.NetworkIdentities)
            Hide(identity, connection);
    }

    internal static void Destroy(SchematicObject mask)
    {
        if (mask != null)
            mask.Destroy();
    }

    private static void Hide(NetworkIdentity identity, NetworkConnectionToClient connection)
    {
        if (identity == null || !identity.observers.ContainsKey(connection.connectionId))
            return;

        identity.RemoveObserver(connection);
        connection.RemoveFromObserving(identity, false);
    }
}