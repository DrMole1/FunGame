using System.Collections.Generic;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : Le Fou rit en gesticulant (animation Cri et saccades de l'alerte, sans les
// yeux rouges), filmé en trois plans d'une seconde avec un léger zoom progressif (TrackingShots) : gros plan sur la tête,
// tête et mains, puis de la tête aux jambes (sans les pieds). Chaque plan montre son propre passage du Cri (debout, bras
// levés vers la tête, redressement après s'être plié en deux) ; la caméra suit la tête en douceur. Son : son rire
// Fou_Alerte (3,1 s), lancé à la première image tournée.
public static class FouLaughShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Fou_Rire";
    public static float Shake = 1f;   // ampleur des saccades (1 : celles de l'alerte)
    // Passage du Cri (2,8 s, en boucle) joué pendant chaque plan : début (s) et vitesse.
    public static float[] ClipStart = { 0.0f, 0.3f, 1.9f };
    public static float[] ClipSpeed = { 0.85f, 0.7f, 1f };
    public static string Log = "";

    const float ClipLength = 2.8f;
    static GameObject root;
    static Transform model;
    static Animator animator;
    static CreatureArt data;
    static bool soundPlayed;
    static int startFrame, lastFrame, smoothShot = -1;
    static Vector3 smoothLook;

    public static Transform Head, HandL, HandR;

    // Pose le Fou (pieds en 'feet', face au point 'camera') et lance les trois plans ; 'record' : enregistrement .mp4.
    public static void Begin(Vector3 feet, Vector3 camera, bool record)
    {
        Vector3 d = camera - feet;
        d.y = 0f;
        d.Normalize();
        Place(feet, Quaternion.LookRotation(d).eulerAngles.y);
        var list = new List<TrackingShots.Shot>();
        // 1 : gros plan sur la tête, de face.
        Vector3 c1 = feet + Vector3.up * 2.15f;
        list.Add(new TrackingShots.Shot(c1 + d * 1.75f, c1 + d * 1.5f, -d, 30f, 27f));
        // 2 : tête et mains, de trois quarts (30°).
        Vector3 d2 = Quaternion.Euler(0f, 30f, 0f) * d, c2 = feet + Vector3.up * 1.95f;
        list.Add(new TrackingShots.Shot(c2 + d2 * 2.85f, c2 + d2 * 2.55f, -d2, 40f, 36f));
        // 3 : de la tête aux jambes (sans les pieds), de l'autre côté (-25°), un peu en contre-plongée.
        Vector3 d3 = Quaternion.Euler(0f, -25f, 0f) * d, c3 = feet + Vector3.up * 1.25f;
        list.Add(new TrackingShots.Shot(c3 + d3 * 3.5f, c3 + d3 * 3.25f, -d3, 42f, 38f));
        TrackingShots.OutputPath = OutputPath;
        TrackingShots.Begin(list, record);
        TrackingShots.LookAt = Look;
    }

    // Pose le Fou (pieds en 'feet', tourné de 'yaw' degrés), en train de crier.
    public static GameObject Place(Vector3 feet, float yaw)
    {
        Clear();
        data = Resources.Load<CreatureArt>("FouArt");
        root = new GameObject("Fou_Tournage");
        root.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
        var m = Object.Instantiate(data.model, root.transform);
        m.transform.localPosition = Vector3.up * data.lift;
        m.transform.localRotation = Quaternion.identity;
        m.transform.localScale = Vector3.one * data.scale;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        animator = m.GetComponent<Animator>();
        if (animator == null) animator = m.AddComponent<Animator>();
        animator.runtimeAnimatorController = data.controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.speed = 0f;
        animator.Play("Scream", 0, 0f);
        model = m.transform;
        Head = animator.GetBoneTransform(HumanBodyBones.Head);
        HandL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        HandR = animator.GetBoneTransform(HumanBodyBones.RightHand);
        soundPlayed = false;
        startFrame = Time.frameCount;
        lastFrame = -1;
        smoothShot = -1;
        Log = "";
        Camera.onPreCull += PreCull;
        return root;
    }

    public static void Clear()
    {
        Camera.onPreCull -= PreCull;
        if (root != null) Object.Destroy(root);
        root = null;
    }

    // Point visé : la tête (plan 1), la tête et les mains (plan 2), un cadre fixe de la tête aux jambes (plan 3) ; lissé.
    static Vector3 Look(int shot, float k)
    {
        if (root == null) return Vector3.zero;
        Vector3 feet = root.transform.position;
        Vector3 raw;
        if (shot == 0) raw = Head.position + Vector3.up * 0.05f;
        else if (shot == 1) raw = Vector3.Lerp(Head.position + Vector3.up * 0.1f, (HandL.position + HandR.position) * 0.5f, 0.4f);
        else raw = new Vector3(Head.position.x, feet.y + 1.55f, Head.position.z);
        if (shot != smoothShot) { smoothShot = shot; smoothLook = raw; }
        else smoothLook = Vector3.Lerp(smoothLook, raw, 0.3f);
        return smoothLook;
    }

    // Pose du Cri du plan en cours, puis saccades de l'alerte (Fou.AnimateModel) : avant TrackingShots (même événement,
    // abonné avant lui), pour que la caméra vise la pose de l'image.
    static void PreCull(Camera c)
    {
        if (root == null || model == null) { Clear(); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (TrackingShots.Running)
        {
            int shot = Mathf.Clamp(TrackingShots.ShotIndex, 0, ClipStart.Length - 1);
            float clip = ClipStart[shot] + TrackingShots.ShotProgress * ClipSpeed[shot];
            animator.Play("Scream", 0, Mathf.Repeat(clip, ClipLength) / ClipLength);
            animator.Update(0f);
        }
        float time = (Time.frameCount - startFrame) / 30f;
        float t = time * 26f;
        Vector3 j = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, Mathf.PerlinNoise(t, t) - 0.5f);
        float jerk = Mathf.Floor(time * 9f) % 2f == 0f ? 1f : -1f;
        model.localPosition = Vector3.up * data.lift + new Vector3(j.x * 0.07f, Mathf.Abs(j.y) * 0.04f, j.z * 0.05f) * Shake;
        model.localRotation = Quaternion.Euler(new Vector3(j.z * 8f, j.x * 12f, j.y * 9f + jerk * 4f) * Shake);
        if (!soundPlayed && TrackingShots.Rolling)
        {
            soundPlayed = true;
            GameAudio.Play2D("fou_alert", 1f, 0f);
            Log += " rire à l'image " + Time.frameCount + " ;";
        }
    }
}
