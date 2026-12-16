using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// V0.8.6 (performances, point 1) : à la fin de la génération d'une zone, le petit décor immobile (colonnes, blocs, piliers, sphères,
// meubles...) est fusionné en un maillage par bloc de 10 m (les mêmes blocs que les murs : chaque morceau garde à peu près les mêmes
// lampes et le même reflet), par matériau, calque et réglage d'ombre. Il y a ainsi bien moins d'objets à trier et à dessiner à
// chaque image.
// Jamais : un objet animé ou interactif (un script, un Animator, un Rigidbody, des particules sur lui ou au-dessus de lui), un
// monticule ou un Super Monticule, un morceau du bâti (murs, sols, plafonds, marches), le Hub 0, un objet teinté à part (MaterialPropertyBlock), un câble, un grand maillage (murs, sols,
// plafonds, déjà découpés en blocs), un modèle dont le maillage n'est pas lisible.
// Les originaux gardent leur collision : seul leur affichage est coupé (IsMergedSource). Coupé par GameRules.PerfMergeDecor.
public static partial class WorldBuilder
{
    // Taille maximale (m) d'un objet fusionné, et nombre d'objets traités entre deux images.
    const float MergeMaxSize = 5f;
    const int MergePerStep = 1500;
    public const string MergedName = "DecorFusionne";

    static readonly HashSet<Renderer> mergedSources = new HashSet<Renderer>();

    // Objet de décor dont l'affichage a été repris par un maillage fusionné (il est caché, mais il est toujours là).
    public static bool IsMergedSource(Renderer r) => r != null && mergedSources.Contains(r);

    struct MergeKey : System.IEquatable<MergeKey>
    {
        public Transform container;
        public Material material;
        public int layer, cx, cy, cz;
        public ShadowCastingMode shadows;
        public bool receive;

        public bool Equals(MergeKey o) => container == o.container && material == o.material && layer == o.layer && cx == o.cx && cy == o.cy
            && cz == o.cz && shadows == o.shadows && receive == o.receive;
        public override bool Equals(object obj) => obj is MergeKey o && Equals(o);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = container != null ? container.GetInstanceID() : 0;
                h = h * 31 + (material != null ? material.GetInstanceID() : 0);
                h = h * 31 + layer;
                h = h * 31 + cx;
                h = h * 31 + cy;
                h = h * 31 + cz;
                h = h * 31 + (int)shadows;
                return h * 2 + (receive ? 1 : 0);
            }
        }
    }

    class MergeGroup
    {
        public readonly List<CombineInstance> parts = new List<CombineInstance>();
        public readonly List<MeshRenderer> sources = new List<MeshRenderer>();
        public int vertices;
    }

    static IEnumerator MergeStaticDecor(Transform zoneRoot, Transform exclude)
    {
        if (!GameRules.PerfMergeDecor || zoneRoot == null) yield break;
        // Pour chaque parent : peut-on fusionner ce qu'il contient ? (gardé une fois calculé)
        var allowed = new Dictionary<Transform, bool>();
        bool Allowed(Transform t)
        {
            if (t == null || t == zoneRoot) return true;
            if (allowed.TryGetValue(t, out bool known)) return known;
            bool ok = t != exclude && !IsMoundName(t.name) && t.GetComponent<MonoBehaviour>() == null && t.GetComponent<Animator>() == null
                && t.GetComponent<Rigidbody>() == null && t.GetComponent<ParticleSystem>() == null && t.GetComponent<LODGroup>() == null
                && Allowed(t.parent);
            allowed[t] = ok;
            return ok;
        }
        // Le conteneur : l'ancêtre posé directement sous la zone (le maillage fusionné y est rangé, et suit son sort).
        // (Un objet posé directement sous la zone : la zone elle-même.)
        Transform ContainerOf(Transform r)
        {
            Transform t = r.parent;
            if (t == null || t == zoneRoot) return zoneRoot;
            while (t.parent != null && t.parent != zoneRoot) t = t.parent;
            return t.parent == zoneRoot ? t : zoneRoot;
        }

        var groups = new Dictionary<MergeKey, MergeGroup>();
        var renderers = zoneRoot.GetComponentsInChildren<MeshRenderer>(false);
        int seen = 0;
        foreach (var r in renderers)
        {
            if (++seen % MergePerStep == 0) yield return null;
            if (!Mergeable(r, out MeshFilter mf)) continue;
            if (!Allowed(r.transform.parent)) continue;
            Bounds b = r.bounds;
            if (b.size.x > MergeMaxSize || b.size.y > MergeMaxSize || b.size.z > MergeMaxSize) continue;
            Transform container = ContainerOf(r.transform);
            var key = new MergeKey
            {
                container = container,
                material = r.sharedMaterial,
                layer = r.gameObject.layer,
                cx = Mathf.FloorToInt(b.center.x / LightChunk),
                cy = Mathf.FloorToInt(b.center.y / LightChunk),
                cz = Mathf.FloorToInt(b.center.z / LightChunk),
                shadows = r.shadowCastingMode,
                receive = r.receiveShadows,
            };
            if (!groups.TryGetValue(key, out var group)) groups[key] = group = new MergeGroup();
            group.parts.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = 0, transform = container.worldToLocalMatrix * r.localToWorldMatrix });
            group.sources.Add(r);
            group.vertices += mf.sharedMesh.vertexCount;
        }
        yield return null;

        int built = 0;
        foreach (var pair in groups)
        {
            MergeGroup group = pair.Value;
            if (group.sources.Count < 2) continue;
            MeshRenderer first = group.sources[0];
            var mesh = new Mesh { name = MergedName };
            if (group.vertices > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(group.parts.ToArray(), true, true, false);
            mesh.RecalculateBounds();
            var go = new GameObject(MergedName) { layer = pair.Key.layer };
            go.transform.SetParent(pair.Key.container, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = pair.Key.material;
            mr.shadowCastingMode = pair.Key.shadows;
            mr.receiveShadows = pair.Key.receive;
            mr.lightProbeUsage = first.lightProbeUsage;
            mr.reflectionProbeUsage = first.reflectionProbeUsage;
            foreach (var source in group.sources)
            {
                source.enabled = false;
                mergedSources.Add(source);
            }
            if (++built % 100 == 0) yield return null;
        }
        mergedSources.RemoveWhere(s => s == null);
    }

    public static bool IsArchitectureName(string name) => name.Length > 2 && name[0] == 'Z' && char.IsDigit(name[1]) && name.IndexOf('_') > 0
        || name.StartsWith("Architecture") || name.StartsWith("Liaison");

    static bool IsMoundName(string name) => name.StartsWith("Monticule") || name.StartsWith("SuperMonticule");

    // Petit objet de décor fusionnable : un seul maillage lisible, un seul matériau, rien d'autre qu'une collision sur lui.
    static bool Mergeable(MeshRenderer r, out MeshFilter mf)
    {
        mf = null;
        if (r == null || !r.enabled || r.name == "Cable" || r.name == MergedName || IsMoundName(r.name) || r.HasPropertyBlock()) return false;
        // Jamais les morceaux du bâti (murs, sols, plafonds, marches : "Z3_Bloc_6_3_Damier"...) : regroupés, ils prendraient les lampes
        // du centre de leur bloc, d'où des coupures nettes de lumière d'un morceau de mur à l'autre.
        if (IsArchitectureName(r.name)) return false;
        mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.sharedMesh.subMeshCount != 1) return false;
        var materials = r.sharedMaterials;
        if (materials.Length != 1 || materials[0] == null) return false;
        foreach (var c in r.GetComponents<Component>())
            if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider)) return false;
        return true;
    }
}
