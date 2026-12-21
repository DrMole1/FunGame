using UnityEngine;
using UnityEngine.UI;

// Traits de craie grise gribouillés autour des panneaux noirs des menus (Lobby, pause, Modifier Contrôles), sans cesse redessinés, comme
// dans les angles de l'Échiquier (shader FunGame/ChalkUI). Ils suivent le bord déchiré de la peinture et se croisent dans les coins.
public class ChalkEdges : MaskableGraphic
{
    // Le gris des traits de l'Échiquier (matériau ChalkLine).
    static readonly Color Grey = new Color(0.5f, 0.5f, 0.5f);
    // Demi-largeur du ruban (le trait tremble dedans) et distance entre deux points du tracé, en unités d'interface.
    const float HalfWidth = 7f, Step = 6f;
    // Longueur à l'échelle des traits de l'Échiquier.
    const float AlongScale = 0.014f;
    // Plusieurs passages de la main : le premier suit le bord, les autres s'en écartent de part et d'autre (jusqu'à tant) et le croisent.
    static readonly float[] Strands = { 0f, 7f, 10f };
    const float SwayLength = 45f;

    // Dépassement aux coins.
    const float Overshoot = 4f;

    int brushSeed;
    Vector2 painted;

    // 'painted' et 'brushSeed' : taille et graine du coup de pinceau du panneau (UiKit.Paint).
    public static void Create(RectTransform panel, Vector2 painted, int brushSeed)
    {
        var go = new GameObject("BordsCraie", typeof(RectTransform), typeof(CanvasRenderer), typeof(LayoutElement));
        go.transform.SetParent(panel, false);
        // Sous le contenu du panneau, et hors de sa mise en page.
        go.transform.SetAsFirstSibling();
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        UiKit.Stretch((RectTransform)go.transform);
        var edges = go.AddComponent<ChalkEdges>();
        edges.brushSeed = brushSeed;
        edges.painted = painted;
        edges.material = GameArt.ChalkUI;
        edges.raycastTarget = false;
        edges.color = Grey;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 1f || r.height < 1f || painted.y < 1f) return;
        for (int k = 0; k < Strands.Length; k++)
        {
            Edge(vh, r, UiKit.Side.Left, Strands[k], 5f + k * 31f);
            Edge(vh, r, UiKit.Side.Right, Strands[k], 17f + k * 31f);
            Edge(vh, r, UiKit.Side.Bottom, Strands[k], 11f + k * 31f);
            Edge(vh, r, UiKit.Side.Top, Strands[k], 23f + k * 31f);
        }
    }

    // Un bord, de bas en haut ou de gauche à droite, d'un coin de la peinture à l'autre.
    void Edge(VertexHelper vh, Rect r, UiKit.Side side, float sway, float seed)
    {
        bool upright = side == UiKit.Side.Left || side == UiKit.Side.Right, high = side == UiKit.Side.Right || side == UiKit.Side.Top;
        float length = upright ? r.height : r.width, depth = upright ? r.width : r.height;
        float corner = high ? 1f : 0f;
        float from = UiKit.PanelEdge(upright ? UiKit.Side.Bottom : UiKit.Side.Left, corner, painted, brushSeed) * length - Overshoot;
        float to = length - UiKit.PanelEdge(upright ? UiKit.Side.Top : UiKit.Side.Right, corner, painted, brushSeed) * length + Overshoot;
        int points = Mathf.CeilToInt((to - from) / Step);
        for (int k = 0; k <= points; k++)
        {
            float at = Mathf.Lerp(from, to, (float)k / points), inset = sway * (Mathf.PerlinNoise(at / SwayLength, seed * 1.37f) * 2f - 0.8f);
            float edge = UiKit.PanelEdge(side, Mathf.Clamp01(at / length), painted, brushSeed) * depth + inset;
            float across = high ? depth - edge : edge, along = at * AlongScale;
            int i = vh.currentVertCount;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = across + s * HalfWidth;
                Add(vh, r.min + (upright ? new Vector2(a, at) : new Vector2(at, a)), along, s * HalfWidth, seed);
            }
            if (k == 0) continue;
            vh.AddTriangle(i - 2, i, i + 1);
            vh.AddTriangle(i - 2, i + 1, i - 1);
        }
    }

    void Add(VertexHelper vh, Vector2 p, float along, float across, float seed)
    {
        var v = UIVertex.simpleVert;
        v.position = p;
        v.color = color;
        v.uv0 = new Vector4(along, across, seed, 0f);
        vh.AddVert(v);
    }
}
