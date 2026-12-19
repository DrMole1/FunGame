using System.Collections.Generic;
using UnityEngine;

// Impulsion lumineuse qui court le long du câble d'un glyphe, du glyphe à la porte de la Neutral Room, quand on l'actionne : une boule
// de lumière, derrière laquelle le câble reste blanc. Purement visuel (ni son, ni message), joué chez chaque joueur.
public class CablePulse : MonoBehaviour
{
    // Vitesse (m/s) et durée la plus longue (s) : un long câble est parcouru plus vite.
    const float Speed = 25f, MaxDuration = 7f;
    const float HaloSize = 0.9f, CoreSize = 0.09f, LightRange = 5f, LightPower = 2f;
    static readonly int HeadId = Shader.PropertyToID("_Head");

    Vector3[] points;   // dans le repère du câble
    float[] distances;
    Renderer cable;
    MaterialPropertyBlock block;
    Transform head, halo;
    static Material haloMaterial;
    float at, speed;
    int segment;

    public bool Running => head != null;
    // Durée du trajet (s), la même chez tous les joueurs.
    public float Duration => Mathf.Min(distances[distances.Length - 1] / Speed, MaxDuration);

    public void Init(Renderer renderer, List<Vector3> line, float[] along)
    {
        cable = renderer;
        points = line.ToArray();
        distances = along;
        enabled = false;
    }

    // Le câble a déjà son matériau allumé : il s'éclaire à mesure que l'impulsion avance.
    public void Play()
    {
        Stop();
        if (!isActiveAndEnabled && !gameObject.activeInHierarchy) return;
        float length = distances[distances.Length - 1];
        speed = Mathf.Max(Speed, length / MaxDuration);
        at = 0f;
        segment = 0;
        head = new GameObject("Impulsion").transform;
        head.SetParent(transform, false);
        AddPart(PrimitiveType.Sphere, CoreSize, GameArt.Glow("ImpulsionCoeur", Color.white, 3f));
        halo = AddPart(PrimitiveType.Quad, HaloSize, HaloMaterial);
        var glow = head.gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.9f, 0.95f, 1f);
        glow.range = LightRange;
        glow.intensity = LightPower;
        glow.shadows = LightShadows.None;
        enabled = true;
        Place();
    }

    Transform AddPart(PrimitiveType shape, float size, Material material)
    {
        var r = GameArt.Prim(shape, head, Vector3.zero, Vector3.one * size, material).GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return r.transform;
    }

    // Lueur ronde, dégradée jusqu'à rien au bord.
    static Material HaloMaterial
    {
        get
        {
            if (haloMaterial != null) return haloMaterial;
            const int n = 64;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "ImpulsionHalo", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[n * n];
            for (int k = 0; k < pixels.Length; k++)
            {
                float x = (k % n + 0.5f) / n * 2f - 1f, y = (k / n + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                pixels[k] = new Color32(235, 243, 255, (byte)(255f * a * a * a));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return haloMaterial = new Material(Shader.Find("Sprites/Default")) { name = "ImpulsionHalo", mainTexture = texture };
        }
    }

    // Face à la caméra, un peu devant le câble : le sol et le mur ne la coupent pas.
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (halo != null && cam != null) FaceHalo(cam.transform.position);
    }

    void FaceHalo(Vector3 eye)
    {
        Vector3 toEye = eye - head.position;
        float distance = toEye.magnitude;
        if (distance < 0.05f) return;
        halo.position = head.position + toEye / distance * Mathf.Min(HaloSize * 0.5f, distance * 0.5f);
        halo.rotation = Quaternion.LookRotation(-toEye);
    }

    // Fin immédiate : le câble prend l'aspect de son matériau.
    public void Stop()
    {
        if (head != null) Destroy(head.gameObject);
        head = halo = null;
        if (cable != null) cable.SetPropertyBlock(null);
        enabled = false;
    }

    void Update()
    {
        at += speed * Time.deltaTime;
        if (head == null || at >= distances[distances.Length - 1]) Stop();
        else Place();
    }

    void Place()
    {
        while (segment < points.Length - 2 && distances[segment + 1] < at) segment++;
        head.localPosition = Vector3.Lerp(points[segment], points[segment + 1], Mathf.InverseLerp(distances[segment], distances[segment + 1], at));
        if (block == null) block = new MaterialPropertyBlock();
        block.SetFloat(HeadId, at);
        cable.SetPropertyBlock(block);
    }

    // Zone éteinte (joueur loin) pendant le trajet.
    void OnDisable()
    {
        if (head != null) Stop();
    }
}
