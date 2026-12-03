using System.Collections.Generic;
using UnityEngine;

// V0.7.31 (17.4, Liste des Sujets) : dans les cimetières des Châteaux des zones 1 à 6, huit stèles portent, écrites à la main en noir en
// bas à droite de leur face, les initiales des sujets. Elles sont réparties entre les Châteaux de ces zones (il y en a toujours au
// moins un) d'après la graine : chaque joueur voit les mêmes, sans message réseau. En russe, les lettres sont en cyrillique.
public static partial class WorldBuilder
{
    const string Stele = "PierreTombale1";
    static readonly string[] SteleNames = { "I.N.Z.", "N.P.T.", "S.D.T.", "V.N.K.", "T.I.F.", "E.M.F.", "S.V.K.", "M.D.K." };
    static readonly string[] SteleNamesRu = { "И.Н.З.", "Н.П.Т.", "С.Д.Т.", "В.Н.К.", "Т.И.Ф.", "Э.М.Ф.", "С.В.К.", "М.Д.К." };

    // Inscriptions du Château de cette zone : la k-ième revient au Château k (modulo leur nombre).
    static List<int> SteleNamesOf(int seed, int zone)
    {
        var castles = new List<int>();
        for (int z = 1; z <= GameRules.BothStructuresZones; z++)
            if (Terrains.StructureOf(seed, z) == TerrainKind.Chateau) castles.Add(z);
        var names = new List<int>();
        int mine = castles.IndexOf(zone);
        if (mine >= 0)
            for (int k = mine; k < SteleNames.Length; k += castles.Count) names.Add(k);
        return names;
    }

    static void EngraveSteles(Maze m, ChateauPlan plan, Transform props, List<Vector2Int> cells, HashSet<Vector2Int> landings,
        List<(Vector3 p, float r)> placed, List<GameObject> steles, System.Random rnd)
    {
        var names = SteleNamesOf(plan.seed, m.zone);
        if (names.Count == 0) return;
        // Pas assez de stèles tirées : on en ajoute (d'abord à l'écart des autres tombes, puis un peu plus serrées).
        for (int attempt = 0; attempt < 1500 && steles.Count < names.Count && cells.Count > 0; attempt++)
        {
            var cell = cells[rnd.Next(cells.Count)];
            if (attempt < 1000 && landings.Contains(cell)) continue;
            Vector3 cc = m.Center(cell.x, cell.y);
            Vector3 p = new Vector3(cc.x + Rand(rnd, -2f, 2f), -CemeteryDepth, cc.z + Rand(rnd, -2f, 2f));
            if (!CemeteryFree(m, plan, cell, p, placed, attempt < 500 ? 0.8f : 0.4f)) continue;
            var go = GameArt.SpawnModelFloor(Stele, props, ModelHeight(Stele));
            if (go == null) return;
            RoundPlan tower = NearestRound(plan, p);
            Vector3 look = tower != null ? Flat3(tower.center - p) : Vector3.forward;
            go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? -look : Vector3.forward));
            placed.Add((p, 0.5f));
            AddPropCollider(go);
            steles.Add(go);
        }
        if (steles.Count < names.Count) Debug.LogWarning("Stèles : " + steles.Count + " sur " + names.Count + " en zone " + m.zone);
        Shuffle(steles, rnd);
        for (int i = 0; i < names.Count && i < steles.Count; i++) SteleText.Write(steles[i], names[i]);
    }

    // Inscription d'une stèle, réécrite au changement de langue.
    public class SteleText : MonoBehaviour
    {
        TextMesh text;
        int index;

        public static void Write(GameObject stele, int index)
        {
            Bounds b = GameArt.LocalBounds(stele.transform);
            // Face avant de la stèle, en bas à droite (vue de face : le -X local quand on regarde vers -Z).
            var pos = new Vector3(b.center.x + b.size.x * SteleTextAt.x, b.min.y + b.size.y * SteleTextAt.y, b.center.z + b.size.z * SteleTextAt.z);
            var tm = GameArt.CreateText(stele.transform, "Inscription", pos, 0.011f, new Color(0.02f, 0.02f, 0.02f),
                TextAnchor.MiddleRight, TextAlignment.Right);
            tm.transform.localRotation = Quaternion.Euler(0f, 180f, 2f);
            if (ProtocolBoard.Hand != null)
            {
                tm.font = ProtocolBoard.Hand;
                tm.GetComponent<MeshRenderer>().sharedMaterial = ProtocolBoard.HandMaterial;
            }
            var st = tm.gameObject.AddComponent<SteleText>();
            st.text = tm;
            st.index = index;
            st.Refresh();
            Loc.Changed += st.Refresh;
        }

        void OnDestroy() => Loc.Changed -= Refresh;

        void Refresh()
        {
            if (text != null) text.text = (Loc.Current == Lang.Ru ? SteleNamesRu : SteleNames)[index];
        }
    }

    // Place de l'inscription, en fractions de l'encombrement de la stèle (x et z : depuis son centre ; y : depuis le sol).
    static readonly Vector3 SteleTextAt = new Vector3(-0.29f, 0.265f, 0.114f);
}
