using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// V0.8.1 (commande /dev, hôte) : en haut à droite de l'écran, sous les indications de /fps, les rapports d'erreurs (exceptions,
// erreurs) envoyés par les autres joueurs. Refaire la commande cache les rapports. Les rapports reçus avant la commande sont gardés
// (les derniers seulement) et apparaissent dès qu'elle est tapée.
public class DevDisplay : MonoBehaviour
{
    const int MaxLines = 12;
    const float FpsHeight = 80f;

    static DevDisplay instance;
    static readonly List<string> reports = new List<string>();
    static bool dirty;

    Text label;
    RectTransform rect;
    bool belowFps;

    public static bool Visible => instance != null && instance.gameObject.activeSelf;

    // Affiche les rapports, ou les cache s'ils le sont déjà ; renvoie vrai s'ils sont désormais affichés.
    public static bool Toggle()
    {
        if (instance == null)
        {
            var go = new GameObject("DevDisplay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DevDisplay>();
            instance.Build();
            return true;
        }
        bool on = !instance.gameObject.activeSelf;
        instance.gameObject.SetActive(on);
        dirty = true;
        return on;
    }

    // Hôte : un rapport reçu d'un joueur (gardé même si l'affichage est caché).
    public static void Add(string player, string message, string where)
    {
        string line = "[" + System.DateTime.Now.ToString("HH:mm:ss") + "] " + player + " : " + message
            + (string.IsNullOrEmpty(where) ? "" : "\n    " + where);
        reports.Add(line);
        if (reports.Count > MaxLines) reports.RemoveAt(0);
        dirty = true;
    }

    // Nouvelle partie : les rapports de la précédente sont oubliés.
    public static void Clear()
    {
        reports.Clear();
        dirty = true;
    }

    void Build()
    {
        // Au-dessus des menus et du HUD, comme /fps.
        var canvas = UiKit.CreateCanvas(transform, "DevCanvas", 950);
        label = UiKit.Label(canvas.transform, "", 13, FontStyle.Bold, new Color(1f, 0.55f, 0.5f), 600, TextAnchor.UpperRight);
        rect = UiKit.Place(label.gameObject, new Vector2(1f, 1f), new Vector2(-14f, -10f));
        rect.sizeDelta = new Vector2(760f, 600f);
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        belowFps = !FpsDisplay.Visible;
        dirty = true;
    }

    void Update()
    {
        // Sous les indications de /fps quand elles sont affichées, tout en haut sinon.
        if (belowFps != FpsDisplay.Visible)
        {
            belowFps = FpsDisplay.Visible;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, belowFps ? -10f - FpsHeight : -10f);
        }
        if (!dirty) return;
        dirty = false;
        label.text = reports.Count == 0 ? Loc.T("Aucun rapport d'erreur.") : string.Join("\n", reports);
    }
}
