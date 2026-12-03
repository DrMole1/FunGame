using UnityEngine;
using UnityEngine.UI;

// Le chien du secret (17.7, V0.7.32) : le modèle du Perso 9, debout, la tête levée vers la caméra ; puis le texte rouge sang.
public class SecretDog : MonoBehaviour
{
    const float Height = 1.8f;

    public static GameObject Create(Vector3 pos, float yaw)
    {
        var go = new GameObject("ChienSecret");
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var prefab = Resources.Load<GameObject>("SecretDog");
        if (prefab == null) return go;
        var m = Instantiate(prefab, go.transform);
        Bounds b = GameArt.LocalBounds(go.transform);
        m.transform.localScale *= Height / Mathf.Max(0.01f, b.size.y);
        b = GameArt.LocalBounds(go.transform);
        m.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        return go;
    }

    public static GameObject CreateText(Vector3 pos, float yaw)
    {
        var go = new GameObject("TexteSecret");
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var tm = GameArt.CreateText(go.transform, "Manuscrit", Vector3.zero, LivDoor.SignCharSize * GameRules.SecretDogTextScale, new Color(0.45f, 0.01f, 0.01f));
        if (ProtocolBoard.Hand != null)
        {
            tm.font = ProtocolBoard.Hand;
            tm.GetComponent<MeshRenderer>().sharedMaterial = ProtocolBoard.HandMaterial;
        }
        tm.fontSize = 64;
        tm.transform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
        var s = go.AddComponent<SecretDog>();
        s.text = tm;
        s.Refresh();
        Loc.Changed += s.Refresh;
        return go;
    }

    TextMesh text;

    void OnDestroy() => Loc.Changed -= Refresh;

    // Coupé en lignes d'une trentaine de caractères.
    void Refresh()
    {
        if (text == null) return;
        string line = "", all = "";
        foreach (string word in Loc.T("Nul souci plus lancinant pour l'homme resté incliné que de trouver au plus vite devant qui rester libre.").Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > 28) { all += line + "\n"; line = word; }
            else line += (line.Length > 0 ? " " : "") + word;
        }
        text.text = all + line;
    }
}

// Écran du joueur brouillé (neige de télévision).
public class CameraStatic : MonoBehaviour
{
    float until;
    RawImage image;

    public static void Play(float seconds)
    {
        var go = new GameObject("CameraBrouillee");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var child = new GameObject("Neige");
        child.transform.SetParent(go.transform, false);
        var s = go.AddComponent<CameraStatic>();
        s.image = child.AddComponent<RawImage>();
        s.image.raycastTarget = false;
        s.image.color = new Color(1f, 1f, 1f, 0.75f);
        var rt = s.image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        s.image.texture = ControlScreen.Snow;
        s.until = Time.time + seconds;
        GameAudio.Play2D("tv_static", 0.5f);
    }

    void Update()
    {
        if (Time.time >= until) { Destroy(gameObject); return; }
        image.uvRect = new Rect(Random.value, Random.value, 2f, 2f);
    }
}

// Portrait de Pavlov (19, Note 02) : 2 s après la porte du Bureau L.I.V. poussée, il tombe et finit adossé au mur, au sol.
public class FallingPortrait : MonoBehaviour
{
    public static FallingPortrait Current { get; private set; }
    const float Delay = 2f, Gravity = 9.81f, Lean = 14f;
    Vector3 restPos, fallenPos;
    Quaternion restRot, fallenRot;
    float timer = -1f;
    bool landed;

    public static void Attach(Transform pivot, bool fallen)
    {
        if (pivot == null) return;
        var f = pivot.gameObject.AddComponent<FallingPortrait>();
        f.restPos = pivot.localPosition;
        f.restRot = pivot.localRotation;
        Vector3 inward = pivot.forward;
        Vector3 local = pivot.parent != null ? pivot.parent.InverseTransformDirection(inward) : inward;
        Bounds b = GameArt.LocalBounds(pivot);
        Quaternion flat = Quaternion.LookRotation(local, Vector3.up);
        f.fallenRot = flat * Quaternion.Euler(-Lean, 0f, 0f);
        float half = b.extents.y;
        // Le bas écarté du mur, le haut appuyé contre lui.
        f.fallenPos = new Vector3(f.restPos.x, half * Mathf.Cos(Lean * Mathf.Deg2Rad) + 0.02f, f.restPos.z) + local * (half * Mathf.Sin(Lean * Mathf.Deg2Rad) + 0.02f);
        Current = f;
        f.Set(fallen, false);
    }

    public void Set(bool fallen, bool animate)
    {
        timer = fallen && animate ? 0f : -1f;
        landed = fallen && !animate;
        transform.localPosition = landed ? fallenPos : restPos;
        transform.localRotation = landed ? fallenRot : restRot;
    }

    void Update()
    {
        if (timer < 0f || landed) return;
        timer += Time.deltaTime;
        float t = timer - Delay;
        if (t < 0f) return;
        float drop = restPos.y - fallenPos.y, k = Mathf.Clamp01(0.5f * Gravity * t * t / Mathf.Max(0.01f, drop));
        transform.localPosition = Vector3.Lerp(restPos, fallenPos, k);
        transform.localRotation = Quaternion.Slerp(restRot, fallenRot, k);
        if (k < 1f) return;
        landed = true;
        GameAudio.Play3D("door_push", transform.position, 1f, 20f, 0.05f, 0.7f);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
