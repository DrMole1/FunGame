using UnityEngine;

// Visée au centre de l'écran, interactions (E / clic gauche) et sélection d'inventaire (1 à 5), touches modifiables (Controls).
public class PlayerInteractor : MonoBehaviour
{
    static readonly GameAction[] SlotActions =
    {
        GameAction.Slot1, GameAction.Slot2, GameAction.Slot3, GameAction.Slot4, GameAction.Slot5, GameAction.Slot6,
    };

    PlayerStatus status;
    Interactable current;

    public Interactable Current => current;

    void Awake() => status = GetComponent<PlayerStatus>();

    void OnDisable() => SetCurrent(null);

    void Update()
    {
        GameSession session = GameSession.Instance;
        // Dans le Canon, ni ramasser, ni poser, ni interagir : le clic tire.
        bool active = session != null && !PlayerController.InputLocked && !status.Dead && !GameSession.InCannon;
        SetCurrent(active ? FindTarget() : null);
        if (!active) return;

        for (int i = 0; i < SlotActions.Length; i++)
            if (Controls.Down(SlotActions[i]))
                status.Select(i);

        // Un seul contrôle (E par défaut, et toujours le clic gauche) : interagir avec ce qui est visé, sinon utiliser
        // l'objet sélectionné.
        bool click = Controls.Pressed(GameAction.Interact);
        if (click && current != null && !current.InfoOnly)
        {
            // Interagir n'utilise pas l'objet sélectionné dans l'inventaire (Rasputz et la Balise du Hub le lisent au moment du clic).
            current.Interact();
        }
        else if (click && status[status.Selected] != ItemType.None)
        {
            session.UseSelectedItem();
        }
        // Godmod (V0.6) : case vide sélectionnée, un clic sur le sol pose une Balise (V0.7.10).
        else if (click && session.Godmode)
        {
            session.GodPlaceBeacon();
        }
    }

    const float SeeThroughDepth = 0.6f;

    Interactable FindTarget()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            return null;
        var it = hit.collider.GetComponentInParent<Interactable>();
        // V0.7.21 (Note 08) : un objet interactif à peine derrière ce que touche le regard (le Collier à Laisse au cou d'une cible
        // humaine, dont la boîte de collision l'englobe ; un pommeau de douche au-dessus d'une baignoire) reste visable.
        if (it == null || !it.CanInteract)
        {
            // Seulement derrière un objet du décor (qui a un rendu), jamais à travers un mur ou un sol (collisions seules).
            if (hit.collider.GetComponentInChildren<Renderer>() == null) return null;
            it = null;
            float bestD = float.MaxValue;
            foreach (var h in Physics.RaycastAll(ray, hit.distance + SeeThroughDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                var cand = h.collider.GetComponentInParent<Interactable>();
                if (cand == null || !cand.CanInteract || h.distance >= bestD) continue;
                bestD = h.distance;
                it = cand;
                hit = h;
            }
            if (it == null) return null;
        }
        Vector3 pos = transform.position;
        float dist = Vector3.Distance(hit.collider.ClosestPoint(pos), pos);
        return dist <= it.Range ? it : null;
    }

    void SetCurrent(Interactable it)
    {
        if (it == current) return;
        if (current != null) current.SetHighlight(false);
        current = it;
        if (current != null) current.SetHighlight(true);
    }
}
