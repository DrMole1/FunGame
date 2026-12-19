using System.Collections.Generic;
using UnityEngine;

// Lumière reçue par les traits de craie de l'Échiquier (shader FunGame/ChalkLine) : plus l'endroit est sombre, moins ils se voient.
// Chaque point d'un trait garde ses quatre lampes les plus fortes (calculées à la construction, WorldBuilder.Chalk) ; le niveau actuel
// de chaque lampe (clignotements, Couvre Feu, réglage de luminosité) est lu dans une petite texture, une case par lampe. Aucune passe
// de rendu en plus. S'y ajoutent la lumière ambiante et la lampe du joueur.
public static class ChalkLight
{
    const int Width = 64, Height = 64;
    static readonly int LevelsId = Shader.PropertyToID("_ChalkLevels"), PlayerId = Shader.PropertyToID("_ChalkPlayer"), PlayerRangeId = Shader.PropertyToID("_ChalkPlayerRange");

    static readonly ushort[] levels = new ushort[Width * Height];
    static readonly Stack<int> free = new Stack<int>();
    static int used;
    static Texture2D texture;
    static bool dirty;

    // Case d'une nouvelle lampe (-1 : plus de place, ses traits l'ignorent).
    public static int Take()
    {
        int slot = free.Count > 0 ? free.Pop() : used < levels.Length ? used++ : -1;
        if (slot >= 0) Set(slot, Brightness.Factor);
        return slot;
    }

    public static void Release(int slot)
    {
        if (slot >= 0) free.Push(slot);
    }

    public static void Set(int slot, float level)
    {
        if (slot < 0) return;
        ushort half = Mathf.FloatToHalf(level);
        if (levels[slot] == half) return;
        levels[slot] = half;
        dirty = true;
    }

    public static void Flush()
    {
        if (texture == null)
        {
            texture = new Texture2D(Width, Height, TextureFormat.RHalf, false, true)
            {
                name = "NiveauxLampes", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            dirty = true;
        }
        if (!dirty) return;
        dirty = false;
        texture.SetPixelData(levels, 0);
        texture.Apply(false);
        Shader.SetGlobalTexture(LevelsId, texture);
    }

    // Lampe portée par le joueur local (éteinte : intensité nulle).
    public static void SetPlayer(Light lamp)
    {
        Vector4 v = lamp.transform.position;
        v.w = lamp.isActiveAndEnabled ? lamp.intensity * lamp.color.linear.grayscale : 0f;
        Shader.SetGlobalVector(PlayerId, v);
        Shader.SetGlobalFloat(PlayerRangeId, lamp.range);
    }

    // Atténuation d'une lumière ponctuelle du rendu (la même dans le shader). 't' : distance / portée.
    public static float Attenuation(float t) => t >= 1f ? 0f : Mathf.Clamp01((1f - t) * 5f) / (1f + 25f * t * t);
}
