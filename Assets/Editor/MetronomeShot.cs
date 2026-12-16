using System.Collections.Generic;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : face au Métronome du Hub 0, la caméra part à quelques mètres devant lui et
// s'avance lentement vers lui, en un seul plan (TrackingShots). Comme un joueur qui le regarde, elle penche à son rythme
// (roulis de MetronomeDevice.HeadTilt degrés, au balancement de son balancier ; OrbitCamera, coupée pendant le tournage, ne le fait plus).
public static class MetronomeShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Metronome_Hub0";
    public static float Duration = 2.5f;
    public static float StartDistance = 4.5f, EndDistance = 1.4f;
    // Hauteur de l'œil au-dessus du sol (celle d'un joueur à la première personne) et du point visé au-dessus du pied du Métronome.
    public static float EyeHeight = 1.6f, AimHeight = 0.3f;
    public static float Fov = 50f;

    public static MetronomeDevice Device;
    static Vector3 aim;

    // Le Métronome posé dans le Hub 0 (ou null).
    public static MetronomeDevice Find()
    {
        foreach (var m in MetronomeDevice.All) if (m != null && HubZero.Holds(m.transform.position)) return m;
        return null;
    }

    public static string Begin(bool record)
    {
        Clear();
        Device = Find();
        if (Device == null) return "pas de Métronome dans le Hub 0";
        Transform t = Device.transform;
        aim = t.position + Vector3.up * AimHeight;
        // Le balancier est à l'avant du corps (+z de l'objet) : la caméra vient de là.
        Vector3 front = new Vector3(t.forward.x, 0f, t.forward.z).normalized;
        float floor = Physics.Raycast(t.position + front * StartDistance + Vector3.up * 0.5f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point.y : t.position.y;
        Vector3 from = aim + front * StartDistance, to = aim + front * EndDistance;
        from.y = to.y = floor + EyeHeight;
        TrackingShots.OutputPath = OutputPath;
        TrackingShots.ShotTime = Duration;
        TrackingShots.Fov = Fov;
        TrackingShots.Begin(new List<TrackingShots.Shot> { new TrackingShots.Shot(from, to, -front, Fov, Fov) }, record);
        TrackingShots.LookAt = (i, k) => aim;
        Camera.onPreCull += Tilt;   // après TrackingShots : il a placé la caméra
        return "départ " + from.ToString("F2") + " arrivée " + to.ToString("F2") + " sol " + floor.ToString("F2");
    }

    public static void Clear()
    {
        Camera.onPreCull -= Tilt;
        Device = null;
    }

    static void Tilt(Camera c)
    {
        if (!TrackingShots.Running) { Clear(); TrackingShots.ShotTime = 1f; return; }
        if (c != Camera.main || Device == null) return;
        Vector3 pos = c.transform.position;
        c.transform.rotation = Quaternion.LookRotation(aim - pos, Vector3.up) * Quaternion.Euler(0f, 0f, MetronomeDevice.HeadTilt * Device.Swing);
    }
}
