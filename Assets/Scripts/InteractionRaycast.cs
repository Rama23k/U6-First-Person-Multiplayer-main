using UnityEngine;

public static class InteractionRaycast
{
    /// Decides what E targets: a pickup (priority) or a drawer.
    /// Anything else (a wall, for example) blocks the ray.
    public static void Resolve(
        Ray ray,
        float range,
        LayerMask mask,
        Transform ignoreRoot,
        out PickupItem pickup,
        out InteractiveDrawer drawer)
    {
        pickup = null;
        drawer = null;

        RaycastHit[] hits = Physics.RaycastAll(
            ray, range, mask, QueryTriggerInteraction.Ignore);

        System.Array.Sort(
            hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;

            // Ignore the player's own parts
            if (ignoreRoot != null && t.IsChildOf(ignoreRoot))
                continue;

            PickupItem p = t.GetComponentInParent<PickupItem>();
            if (p != null)
            {
                // Paper inside a closed drawer counts as part of the drawer
                if (p.IsLockedInClosedDrawer)
                    continue;

                pickup = p;
                return; // the paper wins
            }

            InteractiveDrawer d =
                t.GetComponentInParent<InteractiveDrawer>();

            if (d != null)
            {
                if (drawer == null)
                    drawer = d;

                continue; // keep going, a paper may be behind it
            }

            // Anything else blocks the ray
            break;
        }
    }
}
