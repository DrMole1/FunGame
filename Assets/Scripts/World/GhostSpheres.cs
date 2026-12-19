using System.Collections.Generic;
using UnityEngine;

// Sphères fantomatiques d'une zone (décor sans collision, WorldBuilder.AddBigSphere) : un personnage qui y entre, puis qui en sort,
// en arrache à chaque fois une volute de fumée de la même matière (GhostVolute), née dans la sphère, sous sa surface. Posé sur la racine de la zone, jamais sur les sphères : elles restent
// fusionnables (WorldBuilder.Merge), et une zone masquée ne calcule rien.
// Purement local : chacun le déduit des positions des joueurs, déjà connues. Rien sur le réseau (les formes diffèrent d'un écran à l'autre).
public class GhostSpheres : MonoBehaviour
{
    // Corps du personnage : segment vertical autour de son centre. Marge (m) pour entrer dans la sphère, puis pour en sortir.
    const float BodyHalf = 0.55f, EnterMargin = 0.05f, ExitMargin = 0.3f;
    // Profondeur (m) de la source sous la surface de la sphère, et élan minimal (m/s) d'une volute.
    const float SourceDepth = 0.2f, MinPush = 2f;
    // Au-delà, la volute ne se verrait pas ; plus vite (m/s), c'est une téléportation ou un boulet de Canon recalé.
    const float ViewRange = 40f, MaxSpeed = 40f;

    struct Ball { public Transform transform; public Vector3 center; public float radius; public Material material; }
    class Passage { public int ball = -1; public Vector3 last, velocity; public bool known; }

    readonly List<Ball> balls = new List<Ball>();
    readonly Dictionary<PlayerPresence, Passage> passages = new Dictionary<PlayerPresence, Passage>();

    public void Add(Transform sphere, Material material) => balls.Add(new Ball
    {
        transform = sphere, center = sphere.position, radius = sphere.lossyScale.x * 0.5f, material = material,
    });

    void OnDisable() => passages.Clear();

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || Time.deltaTime <= 0f) return;
        Vector3 eye = cam.transform.position;
        foreach (var player in PlayerPresence.All)
        {
            // La position affichée, pas celle du réseau (en avance).
            Vector3 at = player.transform.position;
            if (!player.Alive || player.Teleporting || player.InCannon || (at - eye).sqrMagnitude > ViewRange * ViewRange)
            {
                passages.Remove(player);
                continue;
            }
            if (!passages.TryGetValue(player, out var pass)) passages[player] = pass = new Passage { last = at };
            Vector3 velocity = (at - pass.last) / Time.deltaTime;
            pass.last = at;
            if (velocity.sqrMagnitude > MaxSpeed * MaxSpeed)
            {
                pass.ball = -1;
                pass.velocity = Vector3.zero;
                pass.known = false;
                continue;
            }
            pass.velocity = Vector3.Lerp(pass.velocity, velocity, 1f - Mathf.Exp(-12f * Time.deltaTime));

            if (pass.ball >= 0)
            {
                Ball ball = balls[pass.ball];
                if (Inside(ball, at, ExitMargin)) continue;
                pass.ball = -1;
                Emit(ball, at, pass.velocity, false);
            }
            for (int i = 0; i < balls.Count; i++)
                if (Inside(balls[i], at, EnterMargin))
                {
                    if (balls[i].transform == null || !balls[i].transform.gameObject.activeInHierarchy) break;
                    pass.ball = i;
                    // Apparu ou téléporté dans la sphère : il n'y est pas entré.
                    if (pass.known) Emit(balls[i], at, pass.velocity, true);
                    break;
                }
            pass.known = true;
        }
    }

    // Source de la volute : dans la sphère, juste sous sa surface, du côté du personnage. À l'entrée, la fumée part
    // là où il va ; à la sortie, elle s'échappe vers l'extérieur.
    static void Emit(in Ball ball, Vector3 at, Vector3 velocity, bool entering)
    {
        if (ball.transform == null) return;
        at.y = Mathf.Clamp(ball.center.y, at.y - BodyHalf, at.y + BodyHalf);
        Vector3 outward = at - ball.center;
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.up;
        Vector3 source = ball.center + outward * Mathf.Max(ball.radius - SourceDepth, ball.radius * 0.5f);
        float speed = velocity.magnitude;
        Vector3 direction = !entering ? outward : speed > 0.1f ? velocity / speed : -outward;
        GhostVolute.Emit(source, direction * Mathf.Max(speed, MinPush), ball.radius, ball.material);
    }

    static bool Inside(in Ball ball, Vector3 at, float margin)
    {
        at.y = Mathf.Clamp(ball.center.y, at.y - BodyHalf, at.y + BodyHalf);
        float reach = ball.radius + margin;
        return (at - ball.center).sqrMagnitude < reach * reach;
    }
}

// Volute de fumée arrachée à une sphère fantomatique : quelques filets enroulés, tirés au hasard à chaque fois, dessinés avec la matière
// même de la sphère (shader FunGame/Translucent, _Volute). Elle part dans la direction donnée, ralentit, monte, s'étire, puis se désagrège.
// Objets et maillages réutilisés : au plus MaxCount volutes (la plus ancienne est reprise).
public class GhostVolute : MonoBehaviour
{
    const int MaxCount = 12, Rings = 22, Sides = 7;
    const float Life = 1.7f, Drag = 2.2f, Rise = 0.1f;

    static readonly int VoluteId = Shader.PropertyToID("_Volute"), AgeId = Shader.PropertyToID("_Age"), SeedId = Shader.PropertyToID("_Seed"), WispsId = Shader.PropertyToID("_Wisps");
    static readonly List<GhostVolute> pool = new List<GhostVolute>();
    static readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
    static readonly List<Vector2> uvs = new List<Vector2>();
    static readonly List<int> triangles = new List<int>();

    Mesh mesh;
    MeshRenderer body;
    MaterialPropertyBlock block;
    Vector3 velocity;
    float age, life, size, spin;

    public static void Emit(Vector3 at, Vector3 velocity, float sphereRadius, Material material)
    {
        pool.RemoveAll(v => v == null);
        GhostVolute volute = null;
        foreach (var v in pool)
        {
            if (!v.gameObject.activeSelf) { volute = v; break; }
            if (pool.Count >= MaxCount && (volute == null || v.age > volute.age)) volute = v;
        }
        if (volute == null)
        {
            var go = new GameObject("VoluteFantome");
            volute = go.AddComponent<GhostVolute>();
            volute.mesh = new Mesh { name = "VoluteFantome" };
            volute.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = volute.mesh;
            volute.body = go.AddComponent<MeshRenderer>();
            volute.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            volute.body.receiveShadows = false;
            volute.block = new MaterialPropertyBlock();
            pool.Add(volute);
        }
        volute.Begin(at, velocity, sphereRadius, material);
    }

    void Begin(Vector3 at, Vector3 push, float sphereRadius, Material material)
    {
        Shape(mesh);
        age = 0f;
        life = Life * Random.Range(0.8f, 1.2f);
        size = Mathf.Lerp(0.32f, 0.5f, Mathf.InverseLerp(0.4f, 1.4f, sphereRadius)) * Random.Range(0.85f, 1.15f);
        spin = Random.Range(-25f, 25f);
        velocity = Vector3.ClampMagnitude(push, 6f) * 0.18f;
        // Les filets (-Z) s'étirent dans le sens du départ.
        transform.SetPositionAndRotation(at, Quaternion.LookRotation(-push));
        body.sharedMaterial = material;
        block.SetFloat(VoluteId, 1f);
        block.SetFloat(SeedId, Random.Range(0f, 50f));
        block.SetFloat(WispsId, 8f);
        gameObject.SetActive(true);
        Apply();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt / life;
        if (age >= 1f)
        {
            gameObject.SetActive(false);
            return;
        }
        velocity *= Mathf.Exp(-Drag * dt);
        transform.position += (velocity + Vector3.up * Rise) * dt;
        transform.Rotate(0f, spin * dt, 0f, Space.World);
        Apply();
    }

    void Apply()
    {
        transform.localScale = Vector3.one * size * Mathf.Lerp(0.7f, 1.35f, 1f - (1f - age) * (1f - age));
        block.SetFloat(AgeId, age);
        body.SetPropertyBlock(block);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    // Forme au hasard : 5 à 8 filets partis de la source, étirés dans le sens du départ (-Z), qui s'enroulent de plus en plus serré.
    static void Shape(Mesh mesh)
    {
        vertices.Clear(); normals.Clear(); uvs.Clear(); triangles.Clear();
        int strands = Random.Range(5, 9);
        for (int s = 0; s < strands; s++)
        {
            Vector3 p = Vector3.Scale(Random.insideUnitSphere, new Vector3(0.28f, 0.4f, 0.2f));
            Vector3 dir = (Vector3.back * 0.8f + Random.insideUnitSphere * 1.1f).normalized;
            Vector3 axis = Vector3.Cross(dir, Random.onUnitSphere).normalized;
            if (axis == Vector3.zero) axis = Vector3.right;
            float step = Random.Range(0.8f, 1.7f) / Rings, thick = Random.Range(0.11f, 0.26f);
            float turn = Random.Range(2f, 9f), tighten = Random.Range(4f, 22f), twist = Random.Range(-5f, 5f);
            Vector3 side = axis;
            int first = vertices.Count;
            for (int k = 0; k <= Rings; k++)
            {
                float t = k / (float)Rings;
                // Épais près du départ, effilé aux deux bouts.
                float r = thick * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Lerp(0.02f, 0.98f, t), 0.7f)), 0.8f);
                side = Vector3.ProjectOnPlane(side, dir).normalized;
                Vector3 up = Vector3.Cross(dir, side);
                for (int j = 0; j <= Sides; j++)
                {
                    float a = j * Mathf.PI * 2f / Sides;
                    Vector3 n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    vertices.Add(p + n * r);
                    normals.Add(n);
                    uvs.Add(new Vector2(t, j / (float)Sides));
                    if (k == Rings || j == Sides) continue;
                    int v = first + k * (Sides + 1) + j, w = v + Sides + 1;
                    triangles.Add(v); triangles.Add(v + 1); triangles.Add(w);
                    triangles.Add(v + 1); triangles.Add(w + 1); triangles.Add(w);
                }
                p += dir * step;
                dir = (Quaternion.AngleAxis(turn + tighten * t * t, axis) * dir).normalized;
                axis = Quaternion.AngleAxis(twist, dir) * axis;
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        // Marge pour la déformation du shader.
        Bounds b = mesh.bounds;
        b.Expand(1f);
        mesh.bounds = b;
    }
}
