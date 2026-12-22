using System.Collections.Generic;
using UnityEngine;

// V0.9.2 : les puits du Château portent une vraie Cloche Décorative (l'objet ramassable, posé par l'hôte comme les Cloches suspendues
// des zones) à la place de la petite cloche du modèle Puit, retirée du maillage. Le puits est 1,5 fois plus grand qu'avant : la
// Cloche (GameRules.BellHeight) pend sous la traverse, au-dessus de la margelle. Sa collision suit sa forme (plus de boîte qui
// l'englobe) : on vise la Cloche, et on l'atteint depuis le bord de la margelle.
public static partial class WorldBuilder
{
    public const float WellGrow = 1.5f;
    // Repères du modèle Puit (mesurés), en part de sa hauteur : bas de la traverse, axe de la petite cloche, boîte de la petite
    // cloche et de sa ficelle (dans le repère du puits posé, au sol, centré).
    const float WellBeamBottom = 0.693f, WellBellAxis = 0.0085f;
    static readonly Vector3 WellBellMin = new Vector3(-0.031f, 0.533f, -0.0425f), WellBellMax = new Vector3(0.048f, 0.690f, 0.0425f);
    // Chaîne de la Cloche (m, puits à sa taille normale) ; jeu laissé sous le plafond.
    const float WellBellChain = 0.15f, WellCeilingGap = 0.2f;
    const string WellMeshName = "Puit_SansCloche";

    static readonly Dictionary<Mesh, Mesh> wellMeshes = new Dictionary<Mesh, Mesh>();
    static bool wellWarned;

    // Juste après SpawnModelFloor("Puit", ..., ModelHeight("Puit")) (échelle 1) : la petite cloche disparaît du maillage.
    static void PrepareWell(GameObject well)
    {
        float h = ModelHeight("Puit");
        foreach (var mf in well.GetComponentsInChildren<MeshFilter>())
        {
            Mesh src = mf.sharedMesh;
            if (src == null || src.name == WellMeshName) continue;
            if (!wellMeshes.TryGetValue(src, out Mesh stripped) || stripped == null)
                wellMeshes[src] = stripped = StripWellBell(src, well.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix, h);
            if (stripped != null) mf.sharedMesh = stripped;
        }
    }

    static Mesh StripWellBell(Mesh src, Matrix4x4 toWell, float h)
    {
        if (!src.isReadable)
        {
            if (!wellWarned) Debug.LogWarning("Puit : maillage non lisible, la petite cloche du modèle reste (et pas de Cloche Décorative).");
            wellWarned = true;
            return null;
        }
        Vector3[] v = src.vertices;
        var inside = new bool[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = toWell.MultiplyPoint3x4(v[i]) / h;
            inside[i] = p.x > WellBellMin.x && p.x < WellBellMax.x && p.y > WellBellMin.y && p.y < WellBellMax.y
                && p.z > WellBellMin.z && p.z < WellBellMax.z;
        }
        var mesh = Object.Instantiate(src);
        mesh.name = WellMeshName;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] tri = mesh.GetTriangles(s);
            var keep = new List<int>(tri.Length);
            for (int t = 0; t < tri.Length; t += 3)
                if (!(inside[tri[t]] && inside[tri[t + 1]] && inside[tri[t + 2]])) { keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]); }
            mesh.SetTriangles(keep, s);
        }
        return mesh;
    }

    // Une fois tout le mobilier posé (et les puits réduits pour tenir dans leur salle) : sous un plafond trop bas, le puits rapetisse
    // encore ; sa collision suit sa forme ; la Cloche Décorative de chaque puits est notée (l'hôte la pose, GameSession.PlaceHangingBells).
    static void WellBells(Transform props, ZoneRefs refs)
    {
        Physics.SyncTransforms();
        float h = ModelHeight("Puit");
        var wells = new List<Transform>();
        // (Seulement les puits posés, qui ont leur collision : ceux qui n'ont pas trouvé de place seront détruits en fin d'image.)
        foreach (Transform t in props) if (t.name == "Puit" && t.GetComponent<Collider>() != null) wells.Add(t);
        foreach (var well in wells)
        {
            var mf = well.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != WellMeshName) continue;
            foreach (var c in well.GetComponents<Collider>()) { c.enabled = false; Object.Destroy(c); }
            // Plafond au-dessus du puits (sans le puits lui-même, dont la collision vient de partir).
            float scale = well.localScale.y;
            Vector3 foot = well.position;
            foreach (var c in well.GetComponentsInChildren<Collider>()) c.enabled = false;
            if (Say(Physics.Raycast(foot + Vector3.up * 0.5f, Vector3.up, out RaycastHit hit, h * scale + 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
            {
                float room = Say(hit.point.y) - foot.y - WellCeilingGap;
                if (room < h * scale) well.localScale *= Mathf.Max(0.3f, room / (h * scale));
            }
            scale = well.localScale.y;
            var col = mf.gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mf.sharedMesh;
            // La Cloche pend sous la traverse ; si le puits a dû rapetisser, elle descend dans le puits (le fond est au sol).
            Vector3 beam = well.TransformPoint(new Vector3(WellBellAxis * h, WellBeamBottom * h, 0f));
            float chain = WellBellChain * scale;
            refs.wellBellSpots.Add((beam + Vector3.down * (chain + GameRules.BellHeight), chain, well.eulerAngles.y));
        }
    }
}
