using System.Runtime.InteropServices;
using UnityEngine;

// Appels vers le plugin PeerNet.jslib. Les réponses reviennent par SendMessage
// sur le GameObject "NetworkManager" (voir NetworkGame).
// Hors navigateur (build Windows, éditeur) : NativePeer, le même protocole en C#.
public static class PeerNet
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void PeerNet_Host(string id);
    [DllImport("__Internal")] static extern void PeerNet_Join(string hostId);
    [DllImport("__Internal")] static extern void PeerNet_Send(string to, string msg);
    [DllImport("__Internal")] static extern void PeerNet_Broadcast(string msg);
    [DllImport("__Internal")] static extern void PeerNet_SendFast(string to, string msg);
    [DllImport("__Internal")] static extern void PeerNet_BroadcastFast(string msg);
    [DllImport("__Internal")] static extern void PeerNet_Leave();
    [DllImport("__Internal")] static extern void PeerNet_HostQuit();
    [DllImport("__Internal")] static extern void PeerNet_CopyText(string text);
    [DllImport("__Internal")] static extern void PeerNet_Kick(string id);
    [DllImport("__Internal")] static extern int PeerNet_TimezoneOffset();
    [DllImport("__Internal")] static extern int PeerNet_IsPointerLocked();
    [DllImport("__Internal")] static extern void PeerNet_SetRenderScale(float scale);

    public const bool Available = true;
    public static void Host(string id) => PeerNet_Host(id);
    public static void Join(string hostId) => PeerNet_Join(hostId);
    public static void Send(string to, string msg) => PeerNet_Send(to, msg);
    public static void Broadcast(string msg) => PeerNet_Broadcast(msg);
    // Non fiable et non ordonné (positions) : un message peut se perdre ou arriver après un plus récent.
    public static void SendFast(string to, string msg) => PeerNet_SendFast(to, msg);
    public static void BroadcastFast(string msg) => PeerNet_BroadcastFast(msg);
    public static void Leave() => PeerNet_Leave();
    // V0.8.1 : l'hôte quitte : HQ à tous les clients, connexions fermées un peu après (le temps que HQ parte).
    public static void HostQuit() => PeerNet_HostQuit();
    public static void CopyText(string text) => PeerNet_CopyText(text);
    public static void Kick(string id) => PeerNet_Kick(id);
    // La souris est réellement capturée par le navigateur (il peut refuser, alors qu'Unity la croit verrouillée).
    public static bool PointerLocked => PeerNet_IsPointerLocked() != 0;
    public static void SetRenderScale(float scale) => PeerNet_SetRenderScale(scale);
    // Heure locale du navigateur (DateTime.Now renvoie l'heure UTC en WebGL).
    public static System.DateTime LocalNow => System.DateTime.UtcNow.AddMinutes(-PeerNet_TimezoneOffset());
#else
    // Build Windows et éditeur : le même réseau PeerJS, en C# (NativePeer, package Unity WebRTC). Compatible avec les
    // joueurs du navigateur (mêmes codes de partie).
    public const bool Available = true;
    public static bool PointerLocked => Cursor.lockState == CursorLockMode.Locked;
    public static void SetRenderScale(float scale) { }
    public static void Host(string id) => NativePeer.Host(id);
    public static void Join(string hostId) => NativePeer.Join(hostId);
    public static void Send(string to, string msg) => NativePeer.Send(to, msg);
    public static void Broadcast(string msg) => NativePeer.Broadcast(msg);
    public static void SendFast(string to, string msg) => NativePeer.SendFast(to, msg);
    public static void BroadcastFast(string msg) => NativePeer.BroadcastFast(msg);
    public static void Leave() => NativePeer.Leave();
    public static void HostQuit() => NativePeer.HostQuit();
    public static void CopyText(string text) => GUIUtility.systemCopyBuffer = text;
    public static void Kick(string id) => NativePeer.Kick(id);
    public static System.DateTime LocalNow => System.DateTime.Now;
#endif
}
