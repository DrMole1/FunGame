using UnityEngine;
using UnityEngine.UI;

// V0.8.2 (17.3) : fondu au noir de l'écran du joueur local (chute dans la boîte de Rasput du Hub 0, téléportation d'un ascenseur à
// l'autre). Le noir monte ou descend en douceur (courbe lissée) ; rien ne passe par le réseau.
public class ScreenFade : MonoBehaviour
{
    static ScreenFade instance;

    Image black;
    float alpha, from, to, duration, elapsed;
    // Arrivée au lobby : le noir reste opaque tant que le logo Unity est affiché, et une image longue ne fait pas sauter le fondu.
    bool sceneStart;
    const float SceneStartMaxFrame = 0.05f;

    public static float Alpha => instance != null ? instance.alpha : 0f;

    // Le noir va jusqu'à 'target' (0 : transparent, 1 : noir) en 'seconds'.
    public static void To(float target, float seconds)
    {
        if (instance == null)
        {
            if (target <= 0f) return;
            var go = new GameObject("ScreenFade");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ScreenFade>();
            var canvas = UiKit.CreateCanvas(go.transform, "FonduCanvas", 990);
            var panel = UiKit.Panel(canvas.transform, "Noir", Vector2.zero, Color.black);
            var rt = (RectTransform)panel.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            instance.black = panel.GetComponent<Image>();
            instance.black.raycastTarget = false;
        }
        instance.from = instance.alpha;
        instance.to = Mathf.Clamp01(target);
        instance.duration = Mathf.Max(0.0001f, seconds);
        instance.elapsed = 0f;
        instance.sceneStart = false;
        instance.enabled = true;
        instance.Apply();
    }

    // Arrivée au lobby : noir opaque aussitôt, puis retour à l'écran normal en 'seconds'.
    public static void FromBlack(float seconds)
    {
        To(1f, 0f);
        instance.alpha = 1f;
        To(0f, seconds);
        instance.sceneStart = true;
    }

    // Retour immédiat à l'écran normal (nouvelle partie, retour au lobby).
    public static void Clear()
    {
        if (instance == null) return;
        instance.alpha = instance.to = 0f;
        instance.elapsed = instance.duration;
        instance.Apply();
    }

    void Update()
    {
        if (elapsed >= duration) return;
        if (sceneStart && !UnityEngine.Rendering.SplashScreen.isFinished) return;
        elapsed += sceneStart ? Mathf.Min(Time.unscaledDeltaTime, SceneStartMaxFrame) : Time.unscaledDeltaTime;
        alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
        Apply();
    }

    void Apply()
    {
        if (elapsed >= duration) alpha = to;
        black.color = new Color(0f, 0f, 0f, alpha);
        black.gameObject.SetActive(alpha > 0.001f);
    }
}
