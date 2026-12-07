using System.Collections.Generic;
using UnityEngine;

// V0.8 (17.3) : le Hub 0, au bout du tunnel caché de la Salle du Tableau. Un Hub sans Bouton Rouge, sans Écran des Logs, sans porte
// de sortie. Son Terminal ne vend rien (il affiche son message, en noir) ; son Rasputz est sorti de sa boîte, immobile, inoffensif,
// et ce n'est plus un objet interactif. Tout y est terne : couleurs grisées et effacées, lumières un peu plus faibles, qui clignotent
// parfois frénétiquement (effet visuel, propre à chaque joueur : rien ne passe par le réseau).
public class HubZero : MonoBehaviour
{
    // Couleurs : un peu grisées et ternies ; lumières un peu plus faibles que dans les autres Hubs.
    const float Washout = 0.4f, Dull = 0.92f, LightPower = 0.8f;
    const float RasputzLean = 11f;

    Light[] lights;
    float[] power;
    float nextBurst, burstEnd, nextToggle;

    public static void Dress(WorldBuilder.HubRefs h)
    {
        var terminal = TerminalStation.Create(h.terminalAnchor);
        terminal.Mute = true;
        Rasputz.Create(h.rasputzAnchor).Freeze(RasputzLean);
        Washed(h.root);
        var hz = h.root.gameObject.AddComponent<HubZero>();
        hz.lights = h.root.GetComponentsInChildren<Light>(true);
        hz.power = new float[hz.lights.Length];
        for (int i = 0; i < hz.lights.Length; i++)
        {
            // Les lampes du chapiteau seulement (pas la lueur de colère de Rasputz, éteinte).
            hz.power[i] = hz.lights[i].intensity * LightPower;
            hz.lights[i].intensity = hz.power[i];
        }
        hz.nextBurst = Time.time + Random.Range(3f, 8f);
        h.hubProbe.RenderProbe();
    }

    // Matériaux recopiés (ils sont partagés avec les autres Hubs), couleur grisée ; les textes des écrans gardent la leur.
    static void Washed(Transform root)
    {
        var copies = new Dictionary<Material, Material>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<TextMesh>() != null || r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.HasProperty("_Color")) continue;
                if (!copies.TryGetValue(m, out var copy))
                {
                    copy = new Material(m) { name = m.name + " (Hub 0)" };
                    Color c = m.color;
                    float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    Color faded = Color.Lerp(c, new Color(grey, grey, grey, c.a), Washout) * Dull;
                    faded.a = c.a;
                    copy.color = faded;
                    if (copy.HasProperty("_Glossiness")) copy.SetFloat("_Glossiness", copy.GetFloat("_Glossiness") * 0.6f);
                    copies[m] = copy;
                }
                mats[i] = copy;
            }
            r.sharedMaterials = mats;
        }
    }

    void Update()
    {
        if (lights == null) return;
        float t = Time.time;
        if (t >= burstEnd && t >= nextBurst)
        {
            // Une crise de clignotement : 0,4 à 1,6 s, puis 4 à 12 s de calme.
            burstEnd = t + Random.Range(0.4f, 1.6f);
            nextBurst = burstEnd + Random.Range(4f, 12f);
            nextToggle = t;
        }
        if (t < burstEnd)
        {
            if (t < nextToggle) return;
            nextToggle = t + Random.Range(0.03f, 0.09f);
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].intensity = power[i] * (Random.value < 0.45f ? Random.Range(0f, 0.15f) : Random.Range(0.7f, 1.15f));
            return;
        }
        if (nextToggle >= 0f)
        {
            nextToggle = -1f;
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].intensity = power[i];
        }
    }
}
