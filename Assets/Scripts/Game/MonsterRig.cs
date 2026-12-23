using System.Collections.Generic;
using UnityEngine;

// Pièces articulées des Cauchemars dont le modèle est livré en plusieurs parties (Assets/Models/MonstresV1, installés par
// "FunGame/Monstres V1/...") : mâchoire ("Machoire"), yeux ("OeilG", "OeilD"), griffes ("Doigt_<L|R><n>_<a|b|c>"). Tout est
// orienté par le code, à partir de la pose de liaison du modèle : les axes y sont relevés une fois pour toutes, sans dépendre
// de l'orientation des os dans le FBX. Rien ne passe par le réseau : chaque joueur anime ces pièces d'après l'état de l'entité.
public class MonsterRig
{
    // Os supplémentaire, avec sa pose de repos et les axes du modèle (droite, haut, avant) dans le repère de son parent.
    class Part
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 restPos, right, up, forward, metre;   // metre : un mètre (du modèle) vers le haut
    }

    readonly Transform root;
    readonly Part jaw;
    readonly Part[] eyes = new Part[2];
    readonly Vector3[] gaze = new Vector3[2];
    readonly Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
    readonly SkinnedMeshRenderer renderer;
    readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

    public bool HasJaw => jaw != null;
    public bool HasEyes => eyes[0] != null && eyes[1] != null;

    // À appeler juste après la création du modèle, encore dans sa pose de liaison.
    public MonsterRig(Transform modelRoot)
    {
        root = modelRoot;
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
        renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
        jaw = Read("Machoire");
        eyes[0] = Read("OeilG");
        eyes[1] = Read("OeilD");
        for (int i = 0; i < 2; i++) if (eyes[i] != null) gaze[i] = eyes[i].forward;
    }

    public Transform Find(string name) => byName.TryGetValue(name, out var t) ? t : null;

    Part Read(string name)
    {
        Transform t = Find(name);
        if (t == null) return null;
        Transform p = t.parent;
        return new Part
        {
            bone = t, rest = t.localRotation, restPos = t.localPosition,
            right = p.InverseTransformDirection(root.right), up = p.InverseTransformDirection(root.up),
            forward = p.InverseTransformDirection(root.forward), metre = p.InverseTransformVector(root.TransformVector(Vector3.up)),
        };
    }

    // ================= Mâchoire =================

    // Ouverture (degrés), descente (m) et travers (degrés, mâchoire déboîtée).
    public void Jaw(float angle, float drop = 0f, float slant = 0f)
    {
        if (jaw == null) return;
        jaw.bone.localRotation = Quaternion.AngleAxis(slant, jaw.forward) * Quaternion.AngleAxis(angle, jaw.right) * jaw.rest;
        jaw.bone.localPosition = jaw.restPos - jaw.metre * drop;
    }

    // ================= Yeux =================

    public Transform Eye(int i) => eyes[i]?.bone;
    public Vector3 EyeCenter => HasEyes ? (eyes[0].bone.position + eyes[1].bone.position) * 0.5f : root.position;
    public Vector3 HeadForward => HasEyes ? eyes[0].bone.parent.TransformDirection(eyes[0].forward) : root.forward;

    // Les yeux se tournent vers un point du monde, à 'max' degrés au plus du devant de la tête.
    public void LookAt(Vector3 point, float max, float speed, float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            if (eyes[i] == null) continue;
            Vector3 d = eyes[i].bone.parent.InverseTransformDirection(point - eyes[i].bone.position);
            Turn(i, d.sqrMagnitude < 1e-6f ? eyes[i].forward : Vector3.RotateTowards(eyes[i].forward, d.normalized, max * Mathf.Deg2Rad, 0f), speed, dt);
        }
    }

    // Regard donné par rapport à la tête (degrés : vers sa droite, vers le haut).
    public void LookLocal(float yaw, float pitch, float speed, float dt)
    {
        for (int i = 0; i < 2; i++) LookLocal(i, yaw, pitch, speed, dt);
    }

    // Un seul œil.
    public void LookLocal(int i, float yaw, float pitch, float speed, float dt)
    {
        if (eyes[i] != null) Turn(i, Quaternion.AngleAxis(yaw, eyes[i].up) * Quaternion.AngleAxis(-pitch, eyes[i].right) * eyes[i].forward, speed, dt);
    }

    void Turn(int i, Vector3 direction, float speed, float dt)
    {
        gaze[i] = Vector3.RotateTowards(gaze[i], direction, speed * Mathf.Deg2Rad * dt, 0f);
        eyes[i].bone.localRotation = Quaternion.FromToRotation(eyes[i].forward, gaze[i]) * eyes[i].rest;
    }

    public void ScaleEyes(float scale)
    {
        for (int i = 0; i < 2; i++) if (eyes[i] != null) eyes[i].bone.localScale = Vector3.one * scale;
    }

    // Lueur d'une des matières du modèle (nom de la pièce : "oeil", "vitre", "cercle"), propre à cette entité.
    public void Glow(string slot, Color color)
    {
        if (renderer == null) return;
        var mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null || !mats[i].name.EndsWith("_" + slot)) continue;
            block.SetColor("_EmissionColor", color);
            renderer.SetPropertyBlock(block, i);
        }
    }

    // ================= Griffes =================

    public class Finger
    {
        public Transform[] joints;
        public Quaternion[] rest;
        public Vector3[] axis;
        public int index;
        public bool left;

        // Plie chaque phalange (positif : vers la paume).
        public void Bend(int joint, float angle)
        {
            if (joint < joints.Length) joints[joint].localRotation = Quaternion.AngleAxis(angle, axis[joint]) * rest[joint];
        }
    }

    // Doigts "Doigt_<L|R><n>_a, _b, _c" : l'axe de chaque phalange la referme vers le bas (paume vers le sol dans la pose de liaison).
    public List<Finger> Fingers()
    {
        var list = new List<Finger>();
        foreach (string side in new[] { "L", "R" })
            for (int n = 0; ; n++)
            {
                string key = "Doigt_" + side + n + "_";
                var joints = new List<Transform>();
                foreach (string s in new[] { "a", "b", "c" }) { var t = Find(key + s); if (t != null) joints.Add(t); }
                if (joints.Count < 2) break;
                var f = new Finger { joints = joints.ToArray(), rest = new Quaternion[joints.Count], axis = new Vector3[joints.Count], index = n, left = side == "L" };
                for (int k = 0; k < joints.Count; k++)
                {
                    int a = Mathf.Min(k, joints.Count - 2);
                    Vector3 along = joints[a + 1].position - joints[a].position;
                    f.rest[k] = joints[k].localRotation;
                    // (Même axe pour tout le doigt : celui de sa première phalange, à plat.)
                    Vector3 flat = Vector3.ProjectOnPlane(joints[1].position - joints[0].position, root.up);
                    if (flat.sqrMagnitude < 1e-8f) flat = along;
                    f.axis[k] = joints[k].parent.InverseTransformDirection(Vector3.Cross(flat, -root.up).normalized);
                }
                list.Add(f);
            }
        return list;
    }

    // ================= Outils =================

    // Volume relevé d'un son enregistré à l'instant 't' (s) de sa lecture, de 0 à 1 ; 'fallback' s'il n'a pas été relevé.
    public static float Voice(string sound, float t, float fallback)
    {
        float[] e = SoundBank.Envelope(sound);
        if (e == null) return fallback;
        float x = t * GameSounds.EnvelopeRate;
        int i = Mathf.FloorToInt(x);
        if (i < 0 || i >= e.Length - 1) return 0f;
        return Mathf.Lerp(e[i], e[i + 1], x - i);
    }

    // IK à deux os : le pied revient à sa place, le genou plié vers l'avant.
    public static void SolveLeg(Transform upper, Transform lower, Transform foot, Vector3 target, Transform body)
    {
        Vector3 a = upper.position, b = lower.position, c = foot.position;
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
        float dist = Mathf.Clamp(Vector3.Distance(a, target), Mathf.Abs(ab - bc) + 0.001f, ab + bc - 0.001f);
        float current = Vector3.Angle(a - b, c - b);
        float wanted = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - dist * dist) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 axis = body.right;
        // Le sens de flexion qui envoie le genou vers l'avant.
        Quaternion bendA = Quaternion.AngleAxis(current - wanted, axis), bendB = Quaternion.AngleAxis(wanted - current, axis);
        Vector3 cA = b + bendA * (c - b), cB = b + bendB * (c - b);
        Vector3 kneeA = a + Quaternion.FromToRotation(cA - a, target - a) * (b - a);
        Vector3 kneeB = a + Quaternion.FromToRotation(cB - a, target - a) * (b - a);
        bool useA = Vector3.Dot(kneeA - (a + target) * 0.5f, body.forward) >= Vector3.Dot(kneeB - (a + target) * 0.5f, body.forward);
        lower.rotation = (useA ? bendA : bendB) * lower.rotation;
        upper.rotation = Quaternion.FromToRotation(foot.position - a, target - a) * upper.rotation;
    }

    // Ressort amorti : 'value' rejoint 'target' en rebondissant (raideur, amortissement).
    public struct Spring
    {
        public float value, speed;

        public void Step(float target, float stiffness, float damping, float dt)
        {
            // Petits pas : stable même quand une image dure longtemps.
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 25);
            float h = Mathf.Min(dt, 0.2f) / n;
            for (int i = 0; i < n; i++)
            {
                speed += ((target - value) * stiffness - speed * damping) * h;
                value += speed * h;
            }
        }
    }

    // Pose donnée par l'Animator à des os que le code modifie ensuite. Hors champ ou à l'arrêt, l'Animator ne les réécrit plus :
    // Restore() repart alors de la pose qu'il avait donnée, pour ne pas cumuler les modifications d'une image à l'autre.
    public class PoseKeeper
    {
        readonly Transform[] bones;
        readonly Quaternion[] animated, written;
        readonly Vector3[] animatedPos, writtenPos;
        bool has;

        public PoseKeeper(params Transform[] list)
        {
            bones = System.Array.FindAll(list, b => b != null);
            animated = new Quaternion[bones.Length];
            written = new Quaternion[bones.Length];
            animatedPos = new Vector3[bones.Length];
            writtenPos = new Vector3[bones.Length];
        }

        public void Restore()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (has && bones[i].localRotation == written[i]) bones[i].localRotation = animated[i];
                if (has && bones[i].localPosition == writtenPos[i]) bones[i].localPosition = animatedPos[i];
                animated[i] = bones[i].localRotation;
                animatedPos[i] = bones[i].localPosition;
            }
        }

        public void Save()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                written[i] = bones[i].localRotation;
                writtenPos[i] = bones[i].localPosition;
            }
            has = true;
        }
    }
}
