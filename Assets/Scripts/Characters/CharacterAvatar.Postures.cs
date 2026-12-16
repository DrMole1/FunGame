using UnityEngine;

// V0.8.9 : postures accroupie et assise retravaillées, posées par-dessus l'animation (comme la position assise de l'arrivée).
// - S'accroupir (SneakIdle, Sneak) : les genoux plient (les hanches descendent, les pieds restent où l'animation les pose) et le dos
//   se penche en avant, la tête relevée pour garder le regard devant soi. À l'arrêt, la base est l'idle (bras le long du corps) au
//   lieu d'une image figée de la marche accroupie.
// - S'asseoir (accroupi sans bouger, SetSeated) : à quatre pattes, les genoux et les mains à terre, les tibias et le dessus des pieds
//   posés au sol derrière les genoux, la tête relevée.
// Tout est mesuré sur le skin (longueurs des os prises sur la pose courante) : rien n'est réglé pour un seul personnage.
public partial class CharacterAvatar
{
    // Accroupi : descente des hanches (part de la longueur de jambe), dos penché, tête relevée.
    // En marche accroupie, l'animation plie déjà les jambes : la descente ajoutée est moindre ('CrouchWalkDrop').
    const float CrouchDrop = 0.34f, CrouchWalkDrop = 0.2f, CrouchSpine = 30f, CrouchChest = 16f, CrouchNeck = -12f, CrouchHead = -18f;
    // À genoux : avancée du genou sous la hanche (part de la cuisse), et marge des mains au-dessus du sol.
    const float KneelKneeAhead = 0.2f, KneelHandLift = 0.02f;
    float crouchWeight;

    bool Crouching => State == AnimState.SneakIdle || State == AnimState.Sneak;

    void CrouchPose(float w)
    {
        if (!legsMeasured || hips == null || w <= 0f) return;
        Transform m = model.transform;
        Vector3 fwd = m.forward, right = m.right, up = m.up;
        // Pieds de l'animation, avant de descendre : ils restent posés.
        Vector3 leftStand = leftFoot.position, rightStand = rightFoot.position;
        Quaternion leftRot = leftFoot.rotation, rightRot = rightFoot.rotation;
        m.localPosition += Vector3.down * (w * legLength * (State == AnimState.Sneak ? CrouchWalkDrop : CrouchDrop));
        foreach (int side in new[] { 1, -1 })
        {
            Transform upLeg = side > 0 ? rightUpperLeg : leftUpperLeg, lowLeg = side > 0 ? rightLowerLeg : leftLowerLeg;
            Transform foot = side > 0 ? rightFoot : leftFoot;
            Vector3 pole = upLeg.position + fwd * legLength + up * (legLength * 0.2f);
            SolveArm(upLeg, lowLeg, foot, side > 0 ? rightStand : leftStand, pole, 1f);
            foot.rotation = side > 0 ? rightRot : leftRot;
        }
        Tilt(spine, right, CrouchSpine * w);
        Tilt(chest, right, CrouchChest * w);
        Tilt(neck, right, CrouchNeck * w);
        Tilt(head, right, CrouchHead * w);
    }

    void KneelPose(float sit)
    {
        if (!legsMeasured || hips == null || sit <= 0f) return;
        Transform m = model.transform;
        Vector3 fwd = m.forward, right = m.right, up = m.up;
        float groundY = transform.TransformPoint(modelPos).y;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sit * 1.6f));

        // Hauteur des hanches : genou au sol (une demi-épaisseur de cuisse), un peu en avant de la hanche.
        float thigh = 0.5f * (Vector3.Distance(leftUpperLeg.position, leftLowerLeg.position) + Vector3.Distance(rightUpperLeg.position, rightLowerLeg.position));
        float shin = 0.5f * (Vector3.Distance(leftLowerLeg.position, leftFoot.position) + Vector3.Distance(rightLowerLeg.position, rightFoot.position));
        float kneeY = groundY + thighRadius * 0.6f, ahead = thigh * KneelKneeAhead;
        float legTopY = 0.5f * (leftUpperLeg.position.y + rightUpperLeg.position.y);
        float wantTop = kneeY + Mathf.Sqrt(Mathf.Max(0f, thigh * thigh - ahead * ahead));
        Vector3 standL = leftFoot.position, standR = rightFoot.position;
        Quaternion shinToFootL = Quaternion.Inverse(leftLowerLeg.rotation) * leftFoot.rotation;
        Quaternion shinToFootR = Quaternion.Inverse(rightLowerLeg.rotation) * rightFoot.rotation;
        m.localPosition += Vector3.down * (sit * Mathf.Max(0f, legTopY - wantTop));

        foreach (int side in new[] { 1, -1 })
        {
            Transform upLeg = side > 0 ? rightUpperLeg : leftUpperLeg, lowLeg = side > 0 ? rightLowerLeg : leftLowerLeg;
            Transform foot = side > 0 ? rightFoot : leftFoot;
            Vector3 hip = upLeg.position;
            Vector3 knee = hip + fwd * ahead;
            knee.y = kneeY;
            // Tibia couché derrière le genou, cheville à peine au-dessus du sol (dessus du pied à terre).
            Vector3 ankle = knee - fwd * (shin * 0.97f);
            ankle.y = groundY + Mathf.Min(ankleHeight, thighRadius) * 0.6f;
            Vector3 target = Vector3.Lerp(side > 0 ? standR : standL, ankle, sit);
            Quaternion u0 = upLeg.rotation, l0 = lowLeg.rotation;
            SolveArm(upLeg, lowLeg, foot, target, knee + fwd * thigh, 1f);
            upLeg.rotation = Quaternion.Slerp(u0, upLeg.rotation, k);
            lowLeg.rotation = Quaternion.Slerp(l0, lowLeg.rotation, k);
            // Le pied garde son angle avec le tibia, puis s'étend vers l'arrière : la pointe suit le tibia, à plat.
            Quaternion keep = lowLeg.rotation * (side > 0 ? shinToFootR : shinToFootL);
            Quaternion flat = Quaternion.AngleAxis(-80f, right) * keep;
            foot.rotation = Quaternion.Slerp(foot.rotation, flat, k);
        }

        // Buste penché en avant jusqu'à ce que les mains touchent le sol sous les épaules (angle cherché pour ce skin).
        if (spine == null || upperArm == null || leftUpperArm == null) return;
        Vector3 pivot = spine.position;
        Vector3 shoulders = 0.5f * (upperArm.position + leftUpperArm.position) - pivot;
        float reach = armLength * 0.92f + KneelHandLift, lo = 0f, hi = 85f;
        for (int it = 0; it < 14; it++)
        {
            float mid = 0.5f * (lo + hi);
            float h = pivot.y + (Quaternion.AngleAxis(mid, right) * shoulders).y - groundY;
            if (h > reach) lo = mid; else hi = mid;
        }
        float lean = hi * sit;
        Tilt(spine, right, lean * 0.65f);
        Tilt(chest, right, lean * 0.35f);
        // Tête relevée : le regard reste devant soi.
        Tilt(neck, right, -lean * 0.45f);
        Tilt(head, right, -lean * 0.4f);

        foreach (int side in new[] { 1, -1 })
        {
            Transform arm = side > 0 ? upperArm : leftUpperArm, fore = side > 0 ? lowerArm : leftLowerArm, wrist = side > 0 ? hand : leftHand;
            if (arm == null || fore == null || wrist == null) continue;
            Vector3 palmAt = arm.position + right * (side * armLength * 0.08f) + fwd * (armLength * 0.12f);
            palmAt.y = groundY + KneelHandLift + thighRadius * 0.25f;
            Vector3 target = Vector3.Lerp(wrist.position, palmAt, sit);
            Quaternion a0 = arm.rotation, f0 = fore.rotation, w0 = wrist.rotation;
            // Coude vers l'arrière et un peu vers l'extérieur.
            SolveArm(arm, fore, wrist, target, arm.position - fwd * armLength + right * (side * armLength * 0.3f), 1f);
            if (handsMeasured)
            {
                Vector3 fingers = fwd;
                Vector3 palm = -up;
                Vector3 fa = side > 0 ? rightFingerAxis : leftFingerAxis, pa = side > 0 ? rightPalmAxis : leftPalmAxis;
                wrist.rotation = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(fa, pa));
            }
            arm.rotation = Quaternion.Slerp(a0, arm.rotation, k);
            fore.rotation = Quaternion.Slerp(f0, fore.rotation, k);
            wrist.rotation = Quaternion.Slerp(w0, wrist.rotation, k);
        }
    }
}
