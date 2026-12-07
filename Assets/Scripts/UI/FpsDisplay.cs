using UnityEngine;
using UnityEngine.UI;

// V0.8 (commande /fps, chez le joueur qui la tape) : en haut à droite de l'écran, le nombre d'images par seconde, la durée de l'image
// la plus lente de la dernière seconde (pour repérer les à-coups) et la résolution réelle de l'image dessinée (pour voir l'effet du
// plein écran et du réglage "Résolution"). Refaire la commande cache ces indications. Mis à jour une fois par seconde, sans
// déchet mémoire entre deux mises à jour.
public class FpsDisplay : MonoBehaviour
{
    static FpsDisplay instance;

    Text label;
    int frames;
    float elapsed, slowest;

    public static bool Visible => instance != null && instance.gameObject.activeSelf;

    // Affiche les indications, ou les cache si elles le sont déjà ; renvoie vrai si elles sont désormais affichées.
    public static bool Toggle()
    {
        if (instance == null)
        {
            var go = new GameObject("FpsDisplay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FpsDisplay>();
            instance.Build();
            return true;
        }
        bool on = !instance.gameObject.activeSelf;
        instance.gameObject.SetActive(on);
        if (on) instance.Restart();
        return on;
    }

    void Build()
    {
        // Au-dessus des menus et du HUD.
        var canvas = UiKit.CreateCanvas(transform, "FpsCanvas", 950);
        label = UiKit.Label(canvas.transform, "", 16, FontStyle.Bold, Color.white, 70, TextAnchor.UpperRight);
        var rt = UiKit.Place(label.gameObject, new Vector2(1f, 1f), new Vector2(-14f, -10f));
        rt.sizeDelta = new Vector2(320f, 70f);
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        label.text = "…";
        Restart();
    }

    void Restart()
    {
        frames = 0;
        elapsed = slowest = 0f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        frames++;
        elapsed += dt;
        if (dt > slowest) slowest = dt;
        if (elapsed < 1f) return;
        int fps = Mathf.RoundToInt(frames / elapsed);
        label.text = fps + " " + Loc.T("images/s") + "\n"
            + Loc.F("Image la plus lente : {0} ms", Mathf.RoundToInt(slowest * 1000f)) + "\n"
            + Screen.width + " × " + Screen.height;
        Restart();
    }
}
