using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : trois Pions regardent la caméra, filmés en trois plans d'une seconde sous trois
// angles, avec un léger zoom progressif (TrackingShots). À chaque plan, un Pion saute (son vrai saut, Pion.PoseJump) et un autre
// ouvre la mâchoire (Pion.AnimateJaw). Les Pions sont de vraies entités (Entity.Create) que la partie ne connaît pas : sans
// simulation, leur affichage (Present) est mené ici, image par image ; leurs sauts et mâchoires aléatoires sont coupés.
public static class PionShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Pions_Echiquier";
    public static string Log = "";
    // Places des trois Pions autour du centre du groupe (repère du groupe, face à +Z) : un arc, celui du milieu en retrait.
    public static Vector3[] Spots = { new Vector3(-1.0f, 0f, 0.2f), new Vector3(0f, 0f, -0.35f), new Vector3(1.0f, 0f, 0.2f) };
    // Plan k : le Pion Jumpers[k] saute à JumpAt s, le Pion Jaws[k] ouvre la mâchoire à JawAt s. Le saut (1,25 s) dépasse
    // le plan : il est pris 'JumpSkip' s après son début (déjà accroupi, la coupe le cache) pour retomber avant la fin du plan.
    public static int[] Jumpers = { 1, 0, 2 }, Jaws = { 2, 1, 0 };
    public static float JumpAt = 0f, JumpSkip = 0.3f, JawAt = 0.12f, JawHoldTime = 0.3f, JawOpenAngle = 30f;

    const BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly FieldInfo HopTimer = typeof(Pion).GetField("hopTimer", Priv), HopNext = typeof(Pion).GetField("hopNext", Priv),
        JawTime = typeof(Pion).GetField("jawTime", Priv), JawNext = typeof(Pion).GetField("jawNext", Priv),
        JawHold = typeof(Pion).GetField("jawHold", Priv), JawAngle = typeof(Pion).GetField("jawAngle", Priv),
        JumpLength = typeof(Pion).GetField("jumpLength", Priv);

    public static GameObject Root;
    static readonly List<Pion> pions = new List<Pion>();
    static readonly List<TrackingShots.Shot> shots = new List<TrackingShots.Shot>();
    static int lastFrame, facedShot, jumpedShot, jawedShot;

    // Pose les trois Pions autour de 'center', le groupe tourné vers 'camera', et lance les trois plans.
    public static void Begin(Vector3 center, Vector3 camera, bool record)
    {
        Clear();
        Vector3 d = camera - center;
        d.y = 0f;
        d.Normalize();
        Root = new GameObject("Pions_Tournage");
        Root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(d));
        for (int i = 0; i < Spots.Length; i++)
        {
            Vector3 p = Root.transform.TransformPoint(Spots[i]);
            var pion = Entity.Create<Pion>(Root.transform, 900 + i, p, Root.transform.eulerAngles.y, null);
            HopNext.SetValue(pion, 1e9f);
            JawNext.SetValue(pion, 1e9f);
            pions.Add(pion);
        }
        Log = "saut " + ((float)JumpLength.GetValue(pions[0])).ToString("0.00") + " s ;";
        Vector3 c = center + Vector3.up * 0.75f;
        shots.Clear();
        // 1 : de face, à hauteur de leurs yeux.
        Vector3 f1 = center + d * 3.3f + Vector3.up * 0.95f, t1 = center + d * 2.95f + Vector3.up * 0.95f;
        shots.Add(new TrackingShots.Shot(f1, t1, c - f1, 40f, 36f));
        // 2 : de trois quarts gauche (40°), en plongée.
        Vector3 d2 = Quaternion.Euler(0f, 40f, 0f) * d;
        Vector3 f2 = center + d2 * 3.4f + Vector3.up * 2.0f, t2 = center + d2 * 3.05f + Vector3.up * 1.9f;
        shots.Add(new TrackingShots.Shot(f2, t2, c - f2, 42f, 38f));
        // 3 : de trois quarts droite (-45°), en contre-plongée.
        Vector3 d3 = Quaternion.Euler(0f, -45f, 0f) * d;
        Vector3 f3 = center + d3 * 3.1f + Vector3.up * 0.4f, t3 = center + d3 * 2.8f + Vector3.up * 0.4f;
        shots.Add(new TrackingShots.Shot(f3, t3, c + Vector3.up * 0.1f - f3, 44f, 40f));
        lastFrame = -1;
        facedShot = jumpedShot = jawedShot = -1;
        Camera.onPreCull += PreCull;
        TrackingShots.OutputPath = OutputPath;
        TrackingShots.Begin(shots, record);
    }

    public static void Clear()
    {
        Camera.onPreCull -= PreCull;
        pions.Clear();
        if (Root != null) Object.Destroy(Root);
        Root = null;
    }

    // Avant TrackingShots (même événement, abonné avant lui) : chaque Pion se tourne vers la caméra du plan, puis saut et mâchoire.
    static void PreCull(Camera cam)
    {
        if (Root == null) { Clear(); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        int shot = Mathf.Clamp(TrackingShots.ShotIndex, 0, shots.Count - 1);
        float time = TrackingShots.ShotProgress * TrackingShots.ShotTime;
        if (shot != facedShot)
        {
            facedShot = shot;
            Vector3 eye = Vector3.Lerp(shots[shot].from, shots[shot].to, 0.5f);
            foreach (var p in pions)
            {
                Vector3 to = eye - p.transform.position;
                to.y = 0f;
                p.transform.rotation = Quaternion.LookRotation(to);
            }
        }
        if (TrackingShots.Rolling)
        {
            if (jumpedShot != shot && time >= JumpAt)
            {
                jumpedShot = shot;
                // Present ajoute l'image en cours (1/30 s) avant de poser le saut.
                HopTimer.SetValue(pions[Jumpers[shot]], Mathf.Max(0f, JumpSkip - 1f / 30f));
                Log += " plan " + (shot + 1) + " saut Pion " + (Jumpers[shot] + 1) + " ;";
            }
            if (jawedShot != shot && time >= JawAt)
            {
                jawedShot = shot;
                var p = pions[Jaws[shot]];
                JawHold.SetValue(p, JawHoldTime);
                JawAngle.SetValue(p, JawOpenAngle);
                JawTime.SetValue(p, 0f);
                Log += " mâchoire Pion " + (Jaws[shot] + 1) + " ;";
            }
        }
        foreach (var p in pions)
        {
            JawNext.SetValue(p, 1e9f);
            p.Present(true, 1f / 30f);
        }
    }
}
