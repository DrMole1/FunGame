using UnityEngine;
using UnityEngine.UI;

// Effet léger de télévision par-dessus l'écran de chargement : une fois quand l'écran noir apparaît, une autre au son Zip de la
// fermeture éclair. Coupures : des bandes horizontales de l'image (texte et chien) décrochent vers la gauche ou la droite, par à-coups,
// avec un signal brouillé (shader FunGame/LoadingTv).
public class LoadingTv : MonoBehaviour
{
    const float FadeIn = 0.06f;
    // Part de la durée, à la fin, pendant laquelle l'effet s'éteint.
    const float FadeOutShare = 0.5f;
    // La génération fige parfois le jeu : une image ne compte pas pour plus que cette durée, sinon l'effet du début ne se verrait pas.
    const float MaxFrame = 0.2f;
    // Coupures : durée d'un décrochage (secondes) et décalage maximal (unités d'interface).
    const float CutTimeMin = 0.05f, CutTimeMax = 0.12f, CutShift = 110f;
    // Nombre de bandes (autant de _Cut dans le shader) et chance, à chaque décrochage, que chacune soit visible.
    const int CutCount = 2;
    const float CutChance = 0.45f;

    static readonly int StrengthId = Shader.PropertyToID("_Strength"), ClockId = Shader.PropertyToID("_Clock");

    // Une bande : fond noir qui cache l'image d'origine, et copie décalée du texte et du chien, découpée à la bande.
    class Cut
    {
        public int shaderId;
        public RectTransform strip, content;
        public Text label;
        public RawImage dog;
        public float low, high, shift;
        public bool on;
    }

    readonly Cut[] cuts = new Cut[CutCount];
    // Tirage à part : celui d'Unity sert à la génération des zones.
    readonly System.Random random = new System.Random();
    RectTransform screen;
    Text label;
    RawImage dog, image;
    Material material;
    float elapsed, duration, clock, nextCut;

    public static LoadingTv Create(Transform parent, Text label)
    {
        Material material = GameArt.LoadingTv;
        if (material == null) return null;
        var source = parent.GetComponentInChildren<LoadingDog>(true);
        RawImage dog = source != null ? source.GetComponent<RawImage>() : null;
        var cuts = new Cut[CutCount];
        for (int i = 0; i < cuts.Length; i++) cuts[i] = CreateCut(parent, i, label, dog);

        // Le brouillage en dernier, par-dessus les bandes.
        var go = new GameObject("EffetTelevision", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        UiKit.Stretch((RectTransform)go.transform);
        var tv = go.AddComponent<LoadingTv>();
        cuts.CopyTo(tv.cuts, 0);
        tv.screen = (RectTransform)parent;
        tv.label = label;
        tv.dog = dog;
        tv.material = material;
        tv.image = go.GetComponent<RawImage>();
        tv.image.texture = Texture2D.whiteTexture;
        tv.image.material = material;
        tv.image.raycastTarget = false;
        tv.Stop();
        return tv;
    }

    static Cut CreateCut(Transform parent, int index, Text label, RawImage dog)
    {
        var cut = new Cut { shaderId = Shader.PropertyToID("_Cut" + index) };
        var strip = new GameObject("Coupure" + index, typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        strip.transform.SetParent(parent, false);
        cut.strip = (RectTransform)strip.transform;
        strip.GetComponent<Image>().color = Color.black;
        strip.GetComponent<Image>().raycastTarget = false;
        var content = new GameObject("Contenu", typeof(RectTransform));
        content.transform.SetParent(strip.transform, false);
        cut.content = (RectTransform)content.transform;
        cut.content.anchorMin = cut.content.anchorMax = cut.content.pivot = Vector2.zero;
        cut.label = Instantiate(label.gameObject, content.transform).GetComponent<Text>();
        cut.label.raycastTarget = false;
        if (dog != null)
        {
            var copy = Instantiate(dog.gameObject, content.transform);
            // La copie suit le dessin du chien d'origine, sans galoper de son côté.
            DestroyImmediate(copy.GetComponent<LoadingDog>());
            cut.dog = copy.GetComponent<RawImage>();
        }
        strip.SetActive(false);
        return cut;
    }

    public void Play(float seconds)
    {
        duration = seconds;
        elapsed = nextCut = 0f;
        enabled = image.enabled = true;
        Apply();
    }

    public void Stop()
    {
        enabled = image.enabled = false;
        foreach (var cut in cuts) cut.strip.gameObject.SetActive(false);
    }

    // Après le galop du chien et la mise à jour du pourcentage.
    void LateUpdate()
    {
        float step = Mathf.Min(Time.unscaledDeltaTime, MaxFrame);
        elapsed += step;
        clock = (clock + step) % 100f;
        if (elapsed >= duration) Stop();
        else Apply();
    }

    float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

    void Apply()
    {
        float strength = Mathf.Clamp01((elapsed + 0.02f) / FadeIn) * Mathf.Clamp01((duration - elapsed) / (duration * FadeOutShare));
        material.SetFloat(StrengthId, strength);
        material.SetFloat(ClockId, clock);
        if (elapsed >= nextCut)
        {
            nextCut = elapsed + Range(CutTimeMin, CutTimeMax);
            for (int i = 0; i < cuts.Length; i++) Roll(cuts[i], i, strength);
        }
        foreach (var cut in cuts)
        {
            if (!cut.on) continue;
            cut.label.text = label.text;
            if (dog != null) cut.dog.uvRect = dog.uvRect;
        }
    }

    // Nouvelle place d'une bande ; les coupures se font plus rares et plus courtes quand l'effet s'éteint.
    void Roll(Cut cut, int index, float strength)
    {
        cut.on = random.NextDouble() < CutChance * Mathf.Sqrt(strength);
        cut.strip.gameObject.SetActive(cut.on);
        if (!cut.on)
        {
            material.SetVector(cut.shaderId, Vector4.zero);
            return;
        }
        // Une bande moyenne, qui passe toujours sur le texte ou le chien ; l'autre fine, n'importe où.
        float height = index == 0 ? Range(0.04f, 0.09f) : Range(0.012f, 0.035f);
        cut.low = index == 0 ? Range(0.17f, 0.54f - height) : Range(0f, 1f - height);
        cut.high = cut.low + height;
        cut.shift = Range(0.3f, 1f) * CutShift * (0.4f + 0.6f * strength) * (random.Next(2) == 0 ? -1f : 1f);

        cut.strip.anchorMin = new Vector2(0f, cut.low);
        cut.strip.anchorMax = new Vector2(1f, cut.high);
        cut.strip.offsetMin = cut.strip.offsetMax = Vector2.zero;
        Vector2 size = screen.rect.size;
        cut.content.sizeDelta = size;
        cut.content.anchoredPosition = new Vector2(cut.shift, -cut.low * size.y);
        material.SetVector(cut.shaderId, new Vector4(cut.low, cut.high, Range(1f, 90f), 1f));
    }
}
