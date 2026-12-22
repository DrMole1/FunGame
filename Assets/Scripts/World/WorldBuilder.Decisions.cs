using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

// Même monde chez tous les joueurs. Le tirage vient de la graine, mais beaucoup de choix dépendent d'un calcul à virgule ou de la
// physique ("cette place est-elle libre ?", "à quelle hauteur est le sol ?"), dont le dernier chiffre change d'une plateforme à l'autre
// (Windows et l'éditeur calculent en double précision, le navigateur en simple). Un seul choix différent, et tout le tirage qui suit
// change. L'hôte note donc chacun de ses choix pendant la génération d'une zone ; les autres joueurs génèrent la leur avec les siens
// (GameSession.SpotSync : envoyés une fois par zone, pendant le chargement).
// Règle pour tout nouveau décor : un choix qui dépend de la physique ou d'une comparaison de positions passe par Say (ou Known / Learn).
public static partial class WorldBuilder
{
    // Journaux séparés : un décalage dans l'un (joueur et hôte qui ne se posent plus la même question) ne gâche pas les autres.
    const int MainLog = 0, ChalkLog = 1, LampLog = 2, EyeLog = 3, DecorChalkLog = 4, TileLog = 5, LogCount = 6;

    public class Decisions
    {
        readonly ChoiceLog[] logs = new ChoiceLog[LogCount];
        public int section;
        public readonly bool replay;

        public Decisions() { for (int k = 0; k < LogCount; k++) logs[k] = new ChoiceLog(); }

        // Choix de l'hôte ; un texte illisible donne des journaux vides (décalés dès la première question : choix locaux).
        public Decisions(string text)
        {
            replay = true;
            string[] parts = text.Split('!');
            for (int k = 0; k < LogCount; k++) logs[k] = new ChoiceLog(k < parts.Length ? parts[k] : "");
        }

        internal ChoiceLog Current => logs[section];

        public string Write()
        {
            var parts = new string[LogCount];
            for (int k = 0; k < LogCount; k++) parts[k] = logs[k].Write();
            return string.Join("!", parts);
        }

        // Aucun décalage, tous les choix de l'hôte utilisés.
        public bool Complete { get { foreach (var l in logs) if (!l.Finished) return false; return true; } }
        public string State { get { var s = new string[LogCount]; for (int k = 0; k < LogCount; k++) s[k] = logs[k].State; return string.Join(", ", s); } }
    }

    // Suite de réponses : oui / non (un bit), nombres (au millimètre, de 1 à 5 octets), et un octet de contrôle toutes les 128 questions.
    internal class ChoiceLog
    {
        const int CheckEvery = 128;
        readonly List<byte> bits = new List<byte>(), values = new List<byte>();
        readonly bool replay;
        int bitCount, asked, bitAt, valueAt;
        uint hash;
        public bool lost;

        public ChoiceLog() { }

        public ChoiceLog(string text)
        {
            replay = true;
            string[] parts = text.Split(':');
            try
            {
                bitCount = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                bits.AddRange(Unpack(System.Convert.FromBase64String(parts[1])));
                values.AddRange(System.Convert.FromBase64String(parts[2]));
                lost = bitCount > bits.Count * 8;
            }
            catch (System.Exception) { lost = true; }
        }

        public string Write() => bitCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":"
            + System.Convert.ToBase64String(Pack(bits)) + ":" + System.Convert.ToBase64String(values.ToArray());

        // Octets répétés (longues suites de oui ou de non) : octet, puis nombre de répétitions en plus.
        static byte[] Pack(List<byte> raw)
        {
            var packed = new List<byte>();
            for (int k = 0; k < raw.Count; )
            {
                byte b = raw[k];
                int run = 1;
                while (k + run < raw.Count && raw[k + run] == b && run < 256) run++;
                packed.Add(b);
                if (b == 0 || b == 255) packed.Add((byte)(run - 1));
                else run = 1;
                k += run;
            }
            return packed.ToArray();
        }

        static List<byte> Unpack(byte[] packed)
        {
            var raw = new List<byte>();
            for (int k = 0; k < packed.Length; k++)
            {
                byte b = packed[k];
                int run = b == 0 || b == 255 ? packed[++k] + 1 : 1;
                while (run-- > 0) raw.Add(b);
            }
            return raw;
        }

        public bool Finished => !lost && (!replay || bitAt == bitCount && valueAt == values.Count);
        public string State => (lost ? "décalé" : Finished ? "ok" : "incomplet") + " (" + asked + " questions)";

        // Une question, posée à la ligne 'tag' du code : la même suite chez l'hôte et chez le joueur, sinon le journal est abandonné.
        void Ask(int tag)
        {
            hash = unchecked((hash ^ (uint)tag) * 16777619u + 1u);
            if (++asked % CheckEvery != 0) return;
            byte check = (byte)(hash ^ hash >> 8 ^ hash >> 16 ^ hash >> 24);
            if (!replay) values.Add(check);
            else if (valueAt >= values.Count || values[valueAt++] != check) lost = true;
        }

        public bool Bool(bool local, int tag)
        {
            if (lost) return local;
            Ask(tag);
            if (!replay)
            {
                if ((bitCount & 7) == 0) bits.Add(0);
                if (local) bits[bitCount >> 3] |= (byte)(1 << (bitCount & 7));
                bitCount++;
                return local;
            }
            if (lost || bitAt >= bitCount) { lost = true; return local; }
            bool said = (bits[bitAt >> 3] >> (bitAt & 7) & 1) != 0;
            bitAt++;
            return said;
        }

        // Au millimètre chez l'hôte aussi : tous travaillent avec la même valeur.
        public float Float(float local, int tag)
        {
            if (lost) return local;
            Ask(tag);
            if (!replay)
            {
                int n = Mathf.RoundToInt(Mathf.Clamp(local, -1e6f, 1e6f) * 1000f);
                uint z = unchecked((uint)(n << 1 ^ n >> 31));
                while (z >= 128) { values.Add((byte)(z & 127 | 128)); z >>= 7; }
                values.Add((byte)z);
                return n / 1000f;
            }
            uint read = 0;
            for (int shift = 0; !lost && shift < 35; shift += 7)
            {
                if (valueAt >= values.Count) { lost = true; break; }
                byte b = values[valueAt++];
                read |= (uint)(b & 127) << shift;
                if (b < 128) return ((int)(read >> 1) ^ -(int)(read & 1)) / 1000f;
            }
            lost = true;
            return local;
        }
    }

    static Decisions decisions;    // de la zone en cours de génération (null en dehors : choix locaux)
    static int learning;           // une fonction entière est en train de répondre : ses propres questions ne sont pas notées

    static bool Replaying => decisions != null && learning == 0 && decisions.replay && !decisions.Current.lost;

    // Le choix de l'hôte (chez lui : 'local', qui est noté).
    static bool Say(bool local, [CallerLineNumber] int tag = 0) => decisions == null || learning > 0 ? local : decisions.Current.Bool(local, tag);
    static float Say(float local, [CallerLineNumber] int tag = 0) => decisions == null || learning > 0 ? local : decisions.Current.Float(local, tag);
    static Vector3 Say(Vector3 local, [CallerLineNumber] int tag = 0) => new Vector3(Say(local.x, tag), Say(local.y, tag), Say(local.z, tag));

    // Fonction sans effet (ni tirage, ni objet créé) qui répond oui ou non : chez un joueur, la réponse de l'hôte sans rien calculer.
    static bool Known(int tag, out bool answer)
    {
        answer = false;
        if (!Replaying) return false;
        answer = decisions.Current.Bool(false, tag);
        return !decisions.Current.lost;
    }

    // Exécute une étape de la génération avec le journal de la zone.
    static IEnumerator WithDecisions(ZoneBuild build, IEnumerator steps)
    {
        while (true)
        {
            bool more;
            decisions = build.Decisions;
            learning = 0;
            try { more = steps.MoveNext(); }
            finally { decisions = null; learning = 0; }
            if (!more) yield break;
            yield return null;
        }
    }

    // Tirages arrondis (1/1024) : exacts en simple comme en double précision, et jamais à un milliardième près d'une limite.
    static float Rand(System.Random rnd, float min, float max)
    {
        double v = System.Math.Round((min + rnd.NextDouble() * ((double)max - (double)min)) * 1024.0) / 1024.0;
#if UNITY_EDITOR
        // Essais : imite l'écart de calcul d'une autre plateforme.
        if (TestJitter > 0.0) v += (testRnd.NextDouble() * 2.0 - 1.0) * TestJitter;
#endif
        return (float)v;
    }

    // Nombre de marches, de morceaux... : avec une marge, pour qu'un quotient "juste" (3,0000001 ou 2,9999999) donne partout le même.
    const float StepMargin = 3e-4f;
    static int CeilSteps(float v) => Mathf.CeilToInt(v - StepMargin);
    // (Ces deux-là décident de la taille des salles et des fosses : la réponse de l'hôte.)
    static int FloorSteps(float v, [CallerLineNumber] int tag = 0) => Mathf.RoundToInt(Say((float)Mathf.FloorToInt(v + StepMargin), tag));
    static int RoundSteps(float v, [CallerLineNumber] int tag = 0) => Mathf.RoundToInt(Say((float)Mathf.FloorToInt(v + 0.5f + StepMargin), tag));

#if UNITY_EDITOR
    public static double TestJitter;
    static readonly System.Random testRnd = new System.Random(1);
#endif

    // Yeux de la zone : construits après elle. Ceux qui n'ont pas de surface derrière eux sont écartés ici, à la fin de la génération.
    static List<(Transform parent, Vector3 pos, Vector3 normal, float size)> zoneEyes;

    static void ReleaseZoneEyes()
    {
        var eyes = zoneEyes;
        zoneEyes = null;
        if (eyes == null) return;
        Physics.SyncTransforms();
        foreach (var e in eyes)
        {
            bool held = e.parent != null && EyeHasSurface(e.parent, e.pos, e.normal);
            if (!Say(held) || e.parent == null) continue;
            var eye = e;
            WorldStreamer.Enqueue(() => { if (eye.parent != null) BuildEye(eye.parent, eye.pos, eye.normal, eye.size); });
        }
    }

    static bool EyeHasSurface(Transform parent, Vector3 pos, Vector3 normal)
    {
        Vector3 wp = parent.TransformPoint(pos), wn = parent.TransformDirection(normal).normalized;
        return wn.y <= -0.5f || Physics.Raycast(wp + wn * 0.5f, -wn, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Empreinte du contenu de la zone (objets avec collision et lampes, dans l'ordre), pour signaler un monde différent chez un joueur.
    public static string Fingerprint(ZoneRefs zone)
    {
        uint h = 2166136261;
        int count = 0, lamps = 0;
        foreach (var c in zone.root.GetComponentsInChildren<Collider>(true))
        {
            count++;
            foreach (char ch in c.name) h = unchecked((h ^ ch) * 16777619u);
        }
        foreach (var l in zone.root.GetComponentsInChildren<FlickerLight>(true))
        {
            lamps++;
            h = unchecked((h ^ (l.Lightless ? 7u : 3u)) * 16777619u);
        }
        return count + "." + lamps + "." + h.ToString("x8");
    }
}
