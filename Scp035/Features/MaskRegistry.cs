using System.Collections.Generic;
using MER.Features.Objects;
using UnityEngine;

namespace Scp035.Features;

internal static class MaskRegistry
{
    private static readonly Dictionary<SchematicObject, int> Dropped = new();

    internal static int NewMaskLives => Mathf.Max(1, Scp035.Singleton.Config.MaxLifetimePerMask) - 1;

    internal static void Drop(Vector3 position, float yaw, int lives)
    {
        Vector3 floor = Physics.Raycast(position, Vector3.down, out RaycastHit hit, 3f, 1) ? hit.point : position + Vector3.down * 0.95f;

        SchematicObject mask = MaskSchematic.Spawn(floor + Vector3.up * 0.09f, Quaternion.Euler(-90f, yaw, 0f));
        if (mask != null)
            Dropped[mask] = lives;
    }

    internal static bool TryTake(SchematicObject mask, out int lives)
    {
        if (mask == null || !Dropped.TryGetValue(mask, out lives))
        {
            lives = 0;
            return false;
        }

        Dropped.Remove(mask);
        return true;
    }

    internal static void Clear()
    {
        foreach (SchematicObject mask in Dropped.Keys)
            MaskSchematic.Destroy(mask);

        Dropped.Clear();
    }
}