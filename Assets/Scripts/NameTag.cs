using UnityEngine;

// Pseudo affiché au-dessus d'un joueur, toujours tourné vers la caméra et masqué par les murs.
public class NameTag : MonoBehaviour
{
    public float height = 1.05f;

    Transform tagRoot;
    TextMesh label, shadow;

    public void Set(string playerName, Color color)
    {
        if (tagRoot == null) Build();
        label.text = playerName;
        shadow.text = playerName;
        label.color = Color.Lerp(color, Color.white, 0.55f);
    }

    // V0.8 (commandes /pseudo on et /pseudo off, chez le joueur qui les tape) : pseudos affichés par défaut.
    public static bool Enabled { get; private set; } = true;
    static readonly System.Collections.Generic.List<NameTag> all = new System.Collections.Generic.List<NameTag>();
    bool wanted = true;

    public static void SetEnabled(bool on)
    {
        Enabled = on;
        all.RemoveAll(t => t == null);
        foreach (var t in all) t.Apply();
    }

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDestroy() => all.Remove(this);

    public void Show(bool visible)
    {
        wanted = visible;
        Apply();
    }

    void Apply()
    {
        if (tagRoot != null) tagRoot.gameObject.SetActive(wanted && Enabled);
    }

    void Build()
    {
        tagRoot = new GameObject("NameTag").transform;
        tagRoot.SetParent(transform, false);
        tagRoot.localPosition = Vector3.up * height;

        shadow = CreateText("Shadow", new Color(0f, 0f, 0f, 0.75f));
        shadow.transform.localPosition = new Vector3(0.025f, -0.025f, 0.01f);
        label = CreateText("Label", Color.white);
        Apply();
    }

    TextMesh CreateText(string objName, Color color)
    {
        var tm = GameArt.CreateText(tagRoot, objName, Vector3.zero, 0.04f, color, TextAnchor.LowerCenter);
        tm.fontStyle = FontStyle.Bold;
        tm.richText = false;
        return tm;
    }

    void LateUpdate()
    {
        if (tagRoot == null) return;
        Camera cam = Camera.main;
        tagRoot.position = transform.position + Vector3.up * height;
        if (cam != null) tagRoot.rotation = cam.transform.rotation;
    }
}
