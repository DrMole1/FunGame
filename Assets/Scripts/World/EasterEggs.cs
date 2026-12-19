using UnityEngine;

// Ce que voit la caméra du joueur (secrets du chapitre 15, chien secret 17.7) : purement local, rien sur le réseau.
public static class EasterEggs
{
    // Le joueur regarde ce point : assez près, presque au centre de l'écran, et rien (mur, décor) entre la caméra et lui.
    public static bool Looking(Camera cam, Vector3 point, float range, float maxAngle)
    {
        Vector3 to = point - cam.transform.position;
        float dist = to.magnitude;
        if (dist > range || dist < 0.1f || Vector3.Angle(cam.transform.forward, to) > maxAngle) return false;
        return Visible(cam, point, dist);
    }

    // Dans le champ de la caméra et sans obstacle (le personnage du joueur ne compte pas).
    public static bool Seen(Camera cam, Vector3 point, float range)
    {
        Vector3 vp = cam.WorldToViewportPoint(point);
        if (vp.z <= 0f || vp.z > range || vp.x < 0.08f || vp.x > 0.92f || vp.y < 0.08f || vp.y > 0.92f) return false;
        return Visible(cam, point, (point - cam.transform.position).magnitude);
    }

    static bool Visible(Camera cam, Vector3 point, float dist)
    {
        Vector3 from = cam.transform.position, dir = (point - from) / dist;
        foreach (var hit in Physics.RaycastAll(from, dir, dist - 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            return false;
        }
        return true;
    }
}
