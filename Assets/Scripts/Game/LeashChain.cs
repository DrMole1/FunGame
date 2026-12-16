using System.Collections.Generic;
using UnityEngine;

// Chaîne de laisse (Collier à Laisse, Pion Dominateur) : une corde pesante de points reliés, simulée chez chaque joueur, dont
// chaque maillon est solide. Les points tombent, se tendent entre la main du maître et le cou du soumis, et chaque déplacement
// est balayé contre le décor : aucun maillon ne traverse un mur, la chaîne s'enroule autour des coins et repose sur le sol.
public class LeashChain
{
    const float Segment = 0.16f, Radius = 0.03f, Skin = 0.005f, Gravity = 9.81f, Damping = 0.985f, GroundGrip = 0.5f;
    const int Iterations = 12;

    public readonly List<Transform> Links = new List<Transform>();
    readonly Vector3[] pos, prev, from;
    readonly bool[] crossed;   // segment qui traversait déjà le décor à l'image précédente (chaîne reposée droite à travers un mur)
    readonly int last;
    readonly float rest;
    bool reset = true;
    Vector3 lastA, lastB;

    static readonly RaycastHit[] hits = new RaycastHit[16];
    static readonly Dictionary<Collider, bool> solid = new Dictionary<Collider, bool>();

    public LeashChain(float length)
    {
        int count = Mathf.Max(3, Mathf.CeilToInt(length / Segment) + 1);
        pos = new Vector3[count];
        prev = new Vector3[count];
        from = new Vector3[count];
        crossed = new bool[count - 1];
        last = count - 1;
        rest = length / last;
    }

    // Maître ou soumis absent : la chaîne disparaît et repartira droite.
    public void Hide()
    {
        foreach (var l in Links) if (l != null && l.gameObject.activeSelf) l.gameObject.SetActive(false);
        reset = true;
    }

    public void Destroy()
    {
        foreach (var l in Links) if (l != null) Object.Destroy(l.gameObject);
        Links.Clear();
    }

    public void Step(Vector3 a, Vector3 b, Transform root, float dt)
    {
        // Première image, ou téléportation d'un bout (Hub, /tp) : chaîne reposée en ligne droite.
        if (reset || (a - lastA).sqrMagnitude > 9f || (b - lastB).sqrMagnitude > 9f || PathLength() > rest * last * 3f)
        {
            for (int i = 0; i <= last; i++) pos[i] = prev[i] = Vector3.Lerp(a, b, (float)i / last);
            for (int s = 0; s < last; s++) crossed[s] = !Clear(pos[s], pos[s + 1]);
            reset = false;
        }
        lastA = a;
        lastB = b;
        dt = Mathf.Min(dt, 1f / 30f);
        Vector3 fall = Vector3.down * Gravity * dt * dt;
        for (int i = 1; i < last; i++)
        {
            from[i] = pos[i];
            Vector3 v = (pos[i] - prev[i]) * Damping;
            prev[i] = pos[i];
            pos[i] += v + fall;
        }
        pos[0] = a;
        pos[last] = b;
        for (int it = 0; it < Iterations; it++)
        {
            bool forward = (it & 1) == 0;
            for (int s = 0; s < last; s++)
            {
                int i = forward ? s : last - 1 - s;
                Vector3 d = pos[i + 1] - pos[i];
                float len = d.magnitude;
                if (len < 1e-5f) continue;
                float w0 = i == 0 ? 0f : 1f, w1 = i + 1 == last ? 0f : 1f;
                if (w0 + w1 == 0f) continue;
                Vector3 corr = d * ((len - rest) / len / (w0 + w1));
                pos[i] += corr * w0;
                pos[i + 1] -= corr * w1;
            }
        }
        // Chaque maillon va de sa place précédente à la nouvelle sans traverser le décor : il s'arrête contre la paroi et glisse.
        for (int i = 1; i < last; i++)
            if (Sweep(from[i], ref pos[i])) prev[i] = Vector3.Lerp(from[i], pos[i], GroundGrip);
        // Le fer entre deux maillons ne traverse pas non plus le décor : tirée en travers d'un coin, la chaîne y reste accrochée
        // (les maillons qui feraient passer leur segment à travers le mur restent où ils étaient).
        for (int pass = 0; pass < 16; pass++)
        {
            bool changed = false;
            for (int s = 0; s < last; s++)
            {
                if (crossed[s] || Clear(pos[s], pos[s + 1])) continue;
                changed |= Revert(s) | Revert(s + 1);
            }
            if (!changed) break;
        }
        for (int s = 0; s < last; s++) crossed[s] = !Clear(pos[s], pos[s + 1]);
        Draw(root);
    }

    bool Revert(int i)
    {
        if (i == 0 || i == last || pos[i] == from[i]) return false;
        pos[i] = prev[i] = from[i];
        return true;
    }

    void Draw(Transform root)
    {
        while (Links.Count < last) Links.Add(ChainLink.Create(root));
        for (int k = 0; k < Links.Count; k++)
        {
            var link = Links[k];
            if (!link.gameObject.activeSelf) link.gameObject.SetActive(true);
            Vector3 d = pos[k + 1] - pos[k];
            link.position = (pos[k] + pos[k + 1]) * 0.5f;
            link.rotation = (d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : Quaternion.identity) * Quaternion.Euler(0f, 0f, k % 2 == 0 ? 0f : 90f);
            link.localScale = Vector3.one * 0.6f;
        }
    }

    float PathLength()
    {
        float total = 0f;
        for (int i = 0; i < last; i++) total += Vector3.Distance(pos[i], pos[i + 1]);
        return total;
    }

    // Dernier coin autour duquel la chaîne s'enroule, vu du maître (chaîne tirée tendue, de coin en coin), et longueur de chaîne
    // déjà prise avant lui : le soumis est retenu à ce coin, jamais à travers un mur. Faux si la chaîne va droit au soumis.
    public bool Corner(out Vector3 corner, out float before)
    {
        corner = pos[0];
        before = 0f;
        if (reset) return false;
        int cur = 0;
        while (cur < last - 1 && !Clear(pos[cur], pos[last]))
        {
            int next = cur + 1;
            while (next + 1 < last && Clear(pos[cur], pos[next + 1])) next++;
            before += Vector3.Distance(pos[cur], pos[next]);
            cur = next;
        }
        corner = pos[cur];
        return cur > 0;
    }

    // Déplacement balayé (sphère de la taille d'un maillon), deux glissades au plus. Vrai si le maillon a touché le décor.
    static bool Sweep(Vector3 start, ref Vector3 end)
    {
        Vector3 move = end - start;
        float dist = move.magnitude;
        if (dist < 1e-4f) return false;
        bool touched = false;
        for (int k = 0; k < 3; k++)
        {
            Vector3 dir = move / dist;
            if (!Cast(start, Radius, dir, dist, out RaycastHit hit))
            {
                end = start + move;
                return touched;
            }
            touched = true;
            float travel = Mathf.Max(0f, hit.distance - Skin);
            start += dir * travel;
            move = Vector3.ProjectOnPlane(dir * (dist - travel), hit.normal);
            dist = move.magnitude;
            if (dist < 1e-4f) break;
        }
        end = start;
        return touched;
    }

    static bool Clear(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float dist = d.magnitude;
        return dist < 1e-4f || !Cast(a, 0f, d / dist, dist, out _);
    }

    // Décor seulement : ni joueurs, ni entités, ni objets qui roulent (ils ne retiennent pas la chaîne).
    static bool Cast(Vector3 origin, float radius, Vector3 dir, float dist, out RaycastHit best)
    {
        int n = radius > 0f
            ? Physics.SphereCastNonAlloc(origin, radius, dir, hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            : Physics.RaycastNonAlloc(origin, dir, hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        best = default;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            // Distance nulle : départ déjà dans le collider (maillon coincé) ; on le laisse en sortir.
            if (h.distance <= 0f || h.collider == null || !Solid(h.collider)) continue;
            if (!found || h.distance < best.distance) { best = h; found = true; }
        }
        return found;
    }

    static bool Solid(Collider c)
    {
        if (solid.TryGetValue(c, out bool s)) return s;
        if (solid.Count > 4096) solid.Clear();
        var body = c.attachedRigidbody;
        s = (body == null || body.isKinematic)
            && c.GetComponentInParent<Entity>() == null
            && c.GetComponentInParent<PlayerController>() == null
            && c.GetComponentInParent<CharacterAvatar>() == null;
        solid[c] = s;
        return s;
    }
}
