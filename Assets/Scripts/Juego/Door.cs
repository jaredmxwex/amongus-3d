using UnityEngine;

/// Puerta de una sala. Está escondida bajo el suelo y sube cuando un impostor la sabotea.
public class Door : MonoBehaviour
{
    public int room; public Transform panel; public Vector3 size;
    Collider solid; bool closed;

    void Awake() { solid = panel.GetComponent<Collider>(); solid.enabled = false; Place(0); }

    void Place(float up) { panel.localPosition = new Vector3(0, Mathf.Lerp(-size.y, size.y, up) / 2 - 0.02f, 0); panel.gameObject.SetActive(up > 0.001f); raised = up; }
    float raised;

    void Update()
    {
        Session s = Session.I; bool want = s.InRoom && s.phase == Phase.Playing && Session.Now < s.doorUntil[room];
        if (want != closed) { closed = want; Sfx.At("puerta", transform.position + Vector3.up, 16); if (closed) PushOut(); }
        solid.enabled = closed;
        float target = closed ? 1 : 0; if (raised != target) Place(Mathf.MoveTowards(raised, target, Time.deltaTime * 4));
    }

    /// Quien esté justo en el marco sale hacia el lado donde tiene el cuerpo.
    void PushOut()
    {
        FirstPerson f = FirstPerson.I; if (f == null || !Session.I.Alive || Session.I.vent >= 0) return;
        Vector3 p = transform.InverseTransformPoint(f.transform.position); float clear = size.z / 2 + 0.5f;
        if (Mathf.Abs(p.x) > size.x / 2 + 0.3f || Mathf.Abs(p.z) > clear) return;
        p.z = p.z >= 0 ? clear : -clear; f.Place(transform.TransformPoint(p));
    }
}
