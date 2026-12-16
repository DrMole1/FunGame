using System.Collections.Generic;
using UnityEngine;

// V0.8.9 : un document tenu (Protocole, Notices, Journaux, Liste des sujets, Lettre) ne traverse jamais le corps du personnage.
// Le profil avant du corps (ventre, poitrine, menton, museau ; bras exclus) est relevé sur le maillage par tranches de hauteur, une
// fois par skin, par posture (debout, accroupi, assis) et par document : à la prise en main ou au changement, puis 0,5 s plus tard,
// la pose une fois posée. L'inclinaison est choisie à ce moment-là seulement (la plus proche de l'habituelle, -20°, qui garde la
// plaque à 3 cm du corps) et reste fixe ensuite : la plaque ne change plus d'angle en marchant. Les petits écarts de la marche
// sont rattrapés en éloignant un peu la plaque (1 cm du corps au moins), en douceur ; tout changement d'angle est lissé.
public partial class CharacterAvatar
{
    const float BoardUsualTilt = -20f, BoardTiltMin = -75f, BoardTiltMax = 20f, BoardTiltStep = 2.5f;
    // Écart minimal entre la plaque et le corps (épaisseur de la plaque comprise) ; marge prise pour choisir l'angle ; tranches du profil.
    const float BoardClearance = 0.01f, BoardChoiceMargin = 0.02f, ProfileBin = 0.02f, ProfileSettle = 0.5f;
    const int ProfileBins = 160;

    readonly float[] bodyFront = new float[ProfileBins];
    float profileHalfWidth = -1f, profileAgainAt = -1f;
    int profilePosture = -1;
    GameObject profileModel, armBonesModel;
    readonly HashSet<Transform> armBones = new HashSet<Transform>();
    Mesh profileMesh;
    bool profileReady;

    // Lissage : l'angle rejoint le nouveau en 0,35 s environ ; la plaque s'écarte vite (0,06 s) et se rapproche lentement.
    const float BoardTiltSmooth = 0.35f, BoardPushOut = 0.06f, BoardPushIn = 0.4f;
    float boardTiltShown = BoardUsualTilt, boardTiltVel, boardTiltTarget = BoardUsualTilt, boardPushShown, boardPushVel, boardLastAt = -10f;

    int PostureKey => seatedWeight > 0.5f ? 2 : crouchWeight > 0.5f ? 1 : 0;

    float BoardTilt(Vector3 gripCenter, float w, float h, out float push)
    {
        float halfWidth = w * 0.5f + 0.02f;
        bool fresh = Time.time - boardLastAt > 0.5f;
        boardLastAt = Time.time;
        bool changed = fresh || profileModel != model || profilePosture != PostureKey || Mathf.Abs(halfWidth - profileHalfWidth) > 0.005f;
        if (changed) profileAgainAt = Time.time + ProfileSettle;
        if (changed || (profileAgainAt > 0f && Time.time >= profileAgainAt))
        {
            if (!changed) profileAgainAt = -1f;
            profileReady = RefreshBodyProfile(halfWidth);
            profilePosture = PostureKey;
            boardTiltTarget = profileReady ? BoardTiltTarget(gripCenter, h) : BoardUsualTilt;
            if (fresh) { boardTiltShown = boardTiltTarget; boardTiltVel = 0f; boardPushShown = 0f; boardPushVel = 0f; }
        }
        boardTiltShown = Mathf.SmoothDamp(boardTiltShown, boardTiltTarget, ref boardTiltVel, BoardTiltSmooth);
        float need = profileReady ? Mathf.Max(0f, BoardDeficit(gripCenter, h, boardTiltShown, BoardClearance)) : 0f;
        boardPushShown = Mathf.SmoothDamp(boardPushShown, need, ref boardPushVel, need > boardPushShown ? BoardPushOut : BoardPushIn);
        push = boardPushShown;
        return boardTiltShown;
    }

    // Avancée qui manque à la plaque, inclinée de 'a', pour rester à 'clearance' devant le corps (négative : assez loin).
    float BoardDeficit(Vector3 gripCenter, float h, float a, float clearance)
    {
        Transform m = model.transform;
        Vector3 fwd = m.forward, up = m.up, origin = m.position;
        Vector3 boardUp = Quaternion.LookRotation(-fwd, up) * Quaternion.Euler(a, 0f, 0f) * Vector3.up;
        Vector3 bottom = gripCenter - boardUp * (h * GripHeight);
        float deficit = float.MinValue;
        for (int k = 0; k <= 12; k++)
        {
            Vector3 p = bottom + boardUp * (h * k / 12f) - origin;
            float need = FrontAt(Vector3.Dot(p, up));
            if (need > float.MinValue) deficit = Mathf.Max(deficit, need + clearance - Vector3.Dot(p, fwd));
        }
        return deficit;
    }

    // L'angle le plus proche de l'habituel qui laisse la marge de choix ; à défaut, celui qui s'en approche le plus.
    float BoardTiltTarget(Vector3 gripCenter, float h)
    {
        float best = BoardUsualTilt, bestDeficit = float.MaxValue;
        int count = Mathf.CeilToInt((BoardTiltMax - BoardTiltMin) / BoardTiltStep) * 2;
        for (int n = 0; n <= count; n++)
        {
            float a = BoardUsualTilt + (n % 2 == 0 ? 1f : -1f) * BoardTiltStep * ((n + 1) / 2);
            if (a < BoardTiltMin || a > BoardTiltMax) continue;
            float deficit = BoardDeficit(gripCenter, h, a, BoardClearance + BoardChoiceMargin);
            if (deficit <= 0f) return a;
            if (deficit < bestDeficit) { bestDeficit = deficit; best = a; }
        }
        return best;
    }

    // Avancée maximale du corps (vers l'avant du personnage) à cette hauteur (tranche voisine comprise) ; MinValue : rien.
    float FrontAt(float y)
    {
        int b = Mathf.FloorToInt(y / ProfileBin);
        float f = float.MinValue;
        for (int i = b - 1; i <= b + 1; i++)
            if (i >= 0 && i < ProfileBins) f = Mathf.Max(f, bodyFront[i]);
        return f;
    }

    bool RefreshBodyProfile(float halfWidth)
    {
        if (model == null) return false;
        profileModel = model;
        profileHalfWidth = halfWidth;
        if (armBonesModel != model)
        {
            armBonesModel = model;
            armBones.Clear();
            foreach (var root in new[] { upperArm, leftUpperArm })
                if (root != null) foreach (var t in root.GetComponentsInChildren<Transform>(true)) armBones.Add(t);
        }
        for (int i = 0; i < ProfileBins; i++) bodyFront[i] = float.MinValue;
        Transform m = model.transform;
        Vector3 fwd = m.forward, up = m.up, right = m.right, origin = m.position;
        bool any = false;
        if (profileMesh == null) profileMesh = new Mesh();
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Mesh mesh = smr.sharedMesh;
            if (!smr.enabled || mesh == null || !mesh.isReadable) continue;
            BoneWeight[] weights = mesh.boneWeights;
            Transform[] bones = smr.bones;
            smr.BakeMesh(profileMesh, true);
            Vector3[] verts = profileMesh.vertices;
            if (weights.Length != verts.Length) continue;
            Matrix4x4 world = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < verts.Length; i++)
            {
                int bi = weights[i].boneIndex0;
                if (bi >= 0 && bi < bones.Length && armBones.Contains(bones[bi])) continue;
                Vector3 p = world.MultiplyPoint3x4(verts[i]) - origin;
                if (Mathf.Abs(Vector3.Dot(p, right)) > halfWidth) continue;
                int b = Mathf.FloorToInt(Vector3.Dot(p, up) / ProfileBin);
                if (b < 0 || b >= ProfileBins) continue;
                float f = Vector3.Dot(p, fwd);
                if (f > bodyFront[b]) { bodyFront[b] = f; any = true; }
            }
        }
        return any;
    }

    void OnDestroy()
    {
        if (profileMesh != null) Destroy(profileMesh);
    }
}
