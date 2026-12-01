using System.Collections.Generic;
using UnityEngine;

// Lambeaux du drap noir du Roi (V0.7.28, 19 Note 01) : les chaînes d'os ajoutées au modèle par RoiSetup (jupe "Drap_<s>_<n>",
// bandes des bras "Bande_<n>_<k>") suivent une petite physique de particules : inertie, gravité et rappel vers la pose
// du modèle. La jupe est poussée par les cuisses et ne traverse pas les jambes. Purement visuel (chez chaque joueur), et
// seulement quand le Roi est à l'écran.
public class RoiCloth
{
    class Chain
    {
        public Transform[] bones;      // os de la chaîne, du haut vers le bas
        public Transform tip;          // bout (sans poids), donne la longueur du dernier os
        public Quaternion[] rest;      // rotations locales du modèle
        public Vector3[] pos, prev;    // particules : articulations et bout (pos[0] suit le modèle)
        public bool skirt;
        public float left, right;      // influence des cuisses gauche et droite (jupe)
    }

    // Jupe : assez raide pour garder sa forme ; bandes des bras : pendent librement.
    const float SkirtDamping = 0.88f, SkirtStiffness = 7f, SkirtGravity = 0.35f;
    const float StripDamping = 0.93f, StripStiffness = 2.5f, StripGravity = 1f;
    const float LegFollow = 0.85f;

    readonly List<Chain> chains = new List<Chain>();
    readonly Transform hips, root;
    readonly Transform[] legTop = new Transform[2], legKnee = new Transform[2], legFoot = new Transform[2];
    readonly Vector3[] legRest = new Vector3[2];    // direction de la cuisse au repos, dans le repère des hanches
    readonly Renderer renderer;
    bool live;

    public bool Valid => chains.Count > 0;

    public RoiCloth(Animator animator)
    {
        root = animator.transform;
        renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        legTop[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        legKnee[0] = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        legFoot[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        legTop[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        legKnee[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        legFoot[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        // Au moment de la création, le modèle est dans sa pose de liaison (jambes droites).
        for (int k = 0; k < 2; k++)
            if (hips != null && legTop[k] != null && legKnee[k] != null)
                legRest[k] = hips.InverseTransformDirection(legKnee[k].position - legTop[k].position);

        var byName = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
        for (int s = 0; byName.ContainsKey("Drap_" + s + "_0"); s++) Add(byName, "Drap_" + s + "_", true, root);
        for (int n = 0; byName.ContainsKey("Bande_" + n + "_0"); n++) Add(byName, "Bande_" + n + "_", false, root);
    }

    void Add(Dictionary<string, Transform> byName, string prefix, bool skirt, Transform root)
    {
        var list = new List<Transform>();
        for (int k = 0; byName.TryGetValue(prefix + k, out Transform b); k++) list.Add(b);
        if (list.Count == 0 || !byName.TryGetValue(prefix + "bout", out Transform tip)) return;
        var c = new Chain
        {
            bones = list.ToArray(), tip = tip, skirt = skirt,
            rest = new Quaternion[list.Count],
            pos = new Vector3[list.Count + 1], prev = new Vector3[list.Count + 1],
        };
        for (int k = 0; k < list.Count; k++) c.rest[k] = list[k].localRotation;
        if (skirt && hips != null)
        {
            // Côté du secteur, dans le repère du modèle (+X : la droite du Roi).
            float x = root.InverseTransformPoint(list[0].position).x - root.InverseTransformPoint(hips.position).x;
            float side = Mathf.Clamp(x / 0.2f, -1f, 1f);
            c.left = Mathf.Clamp01(0.5f - side * 0.5f);
            c.right = Mathf.Clamp01(0.5f + side * 0.5f);
        }
        chains.Add(c);
    }

    // Après l'Animator et les gestes du Roi (bras, épée).
    public void Step(float dt)
    {
        if (renderer != null && !renderer.isVisible)
        {
            live = false;
            return;
        }
        dt = Mathf.Clamp(dt, 0.0001f, 1f / 30f);
        Quaternion swingL = LegSwing(0), swingR = LegSwing(1);
        float scale = root.lossyScale.y;
        Vector3 gravityStep = Physics.gravity * dt * dt;
        foreach (var c in chains)
        {
            int n = c.bones.Length;
            // Pose du modèle (cible), et longueur des segments.
            for (int k = 0; k < n; k++) c.bones[k].localRotation = c.rest[k];
            Vector3 origin = c.bones[0].position;
            Quaternion swing = c.skirt ? Quaternion.Slerp(Quaternion.identity, swingL, c.left * LegFollow) * Quaternion.Slerp(Quaternion.identity, swingR, c.right * LegFollow) : Quaternion.identity;
            bool reset = !live || (c.pos[0] - origin).sqrMagnitude > 2.25f;
            float damping = c.skirt ? SkirtDamping : StripDamping;
            float pull = 1f - Mathf.Exp(-(c.skirt ? SkirtStiffness : StripStiffness) * dt);
            float gravity = c.skirt ? SkirtGravity : StripGravity;
            c.pos[0] = origin;
            c.prev[0] = origin;
            for (int k = 1; k <= n; k++)
            {
                Vector3 joint = k < n ? c.bones[k].position : c.tip.position;
                Vector3 target = origin + swing * (joint - origin);
                // Bandes des bras : elles pendent (la pose du modèle, faite bras à l'horizontale, les mettrait en travers).
                if (!c.skirt) target = c.pos[k - 1] + Vector3.down * Vector3.Distance(joint, k == 1 ? origin : c.bones[k - 1].position);
                Vector3 parentTarget = k == 1 ? origin : origin + swing * (c.bones[k - 1].position - origin);
                float length = Vector3.Distance(joint, k == 1 ? origin : c.bones[k - 1].position);
                if (reset)
                {
                    c.pos[k] = c.prev[k] = target;
                    continue;
                }
                Vector3 p = c.pos[k];
                Vector3 velocity = (p - c.prev[k]) * damping;
                c.prev[k] = p;
                p += velocity + gravityStep * gravity;
                p += (target - p) * pull;
                // Longueur du segment conservée.
                Vector3 d = p - c.pos[k - 1];
                p = c.pos[k - 1] + (d.sqrMagnitude > 1e-8f ? d.normalized : (target - parentTarget).normalized) * length;
                if (c.skirt) p = PushOutOfLegs(p, scale);
                c.pos[k] = p;
            }
            // Os orientés vers leurs particules, de haut en bas.
            for (int k = 0; k < n; k++)
            {
                Vector3 from = (k + 1 < n ? c.bones[k + 1].position : c.tip.position) - c.bones[k].position;
                Vector3 to = c.pos[k + 1] - c.pos[k];
                if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                    c.bones[k].rotation = Quaternion.FromToRotation(from, to) * c.bones[k].rotation;
            }
        }
        live = true;
    }

    // Rotation de la cuisse depuis sa pose de repos (par rapport aux hanches) : la jupe la suit en partie.
    Quaternion LegSwing(int k)
    {
        if (hips == null || legTop[k] == null || legKnee[k] == null) return Quaternion.identity;
        return Quaternion.FromToRotation(hips.TransformDirection(legRest[k]), legKnee[k].position - legTop[k].position);
    }

    Vector3 PushOutOfLegs(Vector3 p, float scale)
    {
        for (int k = 0; k < 2; k++)
        {
            if (legTop[k] == null || legKnee[k] == null) continue;
            p = PushOut(p, legTop[k].position, legKnee[k].position, 0.12f * scale);
            if (legFoot[k] != null) p = PushOut(p, legKnee[k].position, legFoot[k].position, 0.1f * scale);
        }
        return p;
    }

    static Vector3 PushOut(Vector3 p, Vector3 a, Vector3 b, float radius)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        Vector3 closest = a + ab * t;
        Vector3 d = p - closest;
        float dist = d.magnitude;
        if (dist >= radius || dist < 1e-5f) return p;
        return closest + d / dist * radius;
    }
}
