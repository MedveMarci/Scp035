using LabApi.Features.Wrappers;
using MEC;
using MER.Features.Objects;
using Mirror;
using Scp035.ApiFeatures;
using UnityEngine;
using BaseLocker = MapGeneration.Distributors.Locker;
using Locker = LabApi.Features.Wrappers.Locker;
using Object = UnityEngine.Object;

namespace Scp035.Features;

internal static class MaskPedestal
{
    private static Locker _pedestal;

    internal static SchematicObject Mask { get; private set; }

    internal static bool IsClaimable { get; set; }

    internal static bool TryGetFocusPoint(out Vector3 point)
    {
        if (Mask != null)
        {
            point = Mask.Position;
            return true;
        }

        if (_pedestal is { IsDestroyed: false })
        {
            point = _pedestal.Position;
            return true;
        }

        return Scp035Location.TryGetPedestalPosition(out point);
    }

    internal static void Open()
    {
        _pedestal?.OpenAllChambers();
    }

    internal static void ClearMask()
    {
        IsClaimable = false;

        MaskSchematic.Destroy(Mask);
        Mask = null;
    }

    internal static SchematicObject Detach()
    {
        IsClaimable = false;

        SchematicObject mask = Mask;
        Mask = null;
        return mask;
    }

    internal static void Reset()
    {
        ClearMask();

        if (_pedestal is { IsDestroyed: false })
            _pedestal.Destroy();

        _pedestal = null;
    }

    internal static void Setup()
    {
        Reset();

        if (!Scp035Location.TryGetPedestalPlacement(out Vector3 position, out Quaternion rotation))
        {
            Scp035Location.WarnMissingRoom();
            return;
        }

        if (!NetworkClient.prefabs.TryGetValue(1763950070, out GameObject prefab) || !prefab.TryGetComponent(out BaseLocker lockerPrefab))
        {
            LogManager.Error("Failed to find the pedestal prefab, the SCP-035 mask was not spawned.");
            return;
        }

        BaseLocker pedestal = Object.Instantiate(lockerPrefab);
        pedestal.transform.SetPositionAndRotation(position, rotation);

        NetworkServer.Spawn(pedestal.gameObject);

        Timing.CallDelayed(0.25f, () => Adopt(pedestal));
    }

    private static void Adopt(BaseLocker pedestal)
    {
        if (pedestal == null)
            return;

        Locker wrapper = Locker.Get(pedestal);
        if (wrapper == null || wrapper.Chambers.Count == 0)
        {
            LogManager.Error("The SCP-035 pedestal has no chambers.");
            return;
        }

        foreach (Pickup item in wrapper.Chambers[0].GetAllItems())
            item.Destroy();

        _pedestal = wrapper;
        Mask = MaskSchematic.Spawn(pedestal.transform.TransformPoint(new Vector3(0f, 1.395f, 0.36f)), pedestal.transform.rotation);
    }
}