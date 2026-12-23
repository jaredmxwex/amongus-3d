using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Objetos de la nave de la sala de espera que se pueden usar, y las estrellas de fuera.
public class LobbyShip : MonoBehaviour
{
    public static LobbyShip I { get; private set; }
    /// Pestaña del menú y apartado que abre cada objeto.
    public static readonly (string name, string sign, Vector3 at, int tab, int part)[] Things = {
        ("Personalizar", "PERSONALIZAR", new Vector3(3.0f, 1.5f, -1.7f), 1, 0), ("Elegir sombrero", "SOMBREROS", new Vector3(-3.1f, 1.5f, 1.35f), 1, 1), ("Ajustes de la sala", "AJUSTES", new Vector3(2.0f, 1.6f, 2.25f), 2, 0),
    };
    readonly List<Transform> signs = new List<Transform>(); Transform stars; GameObject props; Light[] lamps;

    void Awake() { I = this; lamps = GetComponentsInChildren<Light>(); }
    void OnDestroy() { if (I == this) I = null; }
    void Start()
    {
        props = new GameObject("Objetos"); props.transform.SetParent(transform, false); Transform P(float x, float y, float z, float yaw) { var g = new GameObject("Objeto").transform; g.SetParent(props.transform, false); g.localPosition = new Vector3(x, y, z); g.localRotation = Quaternion.Euler(0, yaw, 0); return g; }
        Cosmetics.HatProp(P(-3.3f, 1.35f, 1.2f, 20), 1, 0.6f); Cosmetics.HatProp(P(-2.75f, 1.35f, 1.5f, -30), 3, 0.5f); Cosmetics.HatProp(P(-3.3f, 1.35f, 1.75f, 0), 4, 0.45f);
        Transform c = P(2.0f, 1.35f, 2.25f, 0); Mesh cube = Stage.MeshOf(PrimitiveType.Cube); Stage.Piece(cube, c, new Vector3(0, 0.04f, 0), new Vector3(0.6f, 0.08f, 0.4f), Paint.C(0x3A424C), default, false); Stage.Piece(cube, c, new Vector3(0, 0.2f, -0.04f), new Vector3(0.1f, 0.3f, 0.08f), Paint.C(0x59636F), default, false);
        Transform s = new GameObject("Pantalla").transform; s.SetParent(c, false); s.localPosition = new Vector3(0, 0.45f, 0); s.localRotation = Quaternion.Euler(-14, 0, 0); Stage.Piece(cube, s, Vector3.zero, new Vector3(0.92f, 0.58f, 0.06f), Paint.C(0x2B3038), default, false); Stage.Piece(cube, s, new Vector3(0, 0, 0.02f), new Vector3(0.82f, 0.48f, 0.04f), Paint.C(0x1D6FA8), default, false);
        for (int i = 0; i < 4; i++) { Stage.Piece(cube, s, new Vector3(-0.12f, 0.15f - i * 0.1f, 0.035f), new Vector3(0.44f, 0.035f, 0.03f), Paint.C(0xBFE9FF), default, false); Stage.Piece(cube, s, new Vector3(0.27f, 0.15f - i * 0.1f, 0.035f), new Vector3(0.13f, 0.05f, 0.03f), Paint.C(i % 2 == 0 ? 0x57E07A : 0xFFD24A), default, false); }
        foreach (var t in Things)
        {
            var g = new GameObject("Letrero", typeof(Canvas)); g.transform.SetParent(props.transform, false); g.transform.localPosition = t.at + Vector3.up * 0.85f; g.transform.localScale = Vector3.one * 0.0075f; g.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; ((RectTransform)g.transform).sizeDelta = new Vector2(300, 40);
            Text l = Ui.Label(g.transform, t.sign, 28, TextAnchor.MiddleCenter, Ui.Yellow); Ui.Fill(l.rectTransform); l.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f); signs.Add(g.transform);
        }
        MakeStars();
    }

    void MakeStars()
    {
        var v = new List<Vector3>(); var t = new List<int>(); var r = new System.Random(5); const float far = 140;
        for (int i = 0; i < 900; i++)
        {
            float y = (float)r.NextDouble() * 2 - 1, a = (float)r.NextDouble() * Mathf.PI * 2, q = Mathf.Sqrt(1 - y * y), size = 0.1f + 0.5f * Mathf.Pow((float)r.NextDouble(), 4); Vector3 d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q), x = Vector3.Cross(d, Mathf.Abs(y) > 0.9f ? Vector3.right : Vector3.up).normalized * size, z = Vector3.Cross(x, d); int k = v.Count;
            v.AddRange(new[] { d * far - x - z, d * far - x + z, d * far + x + z, d * far + x - z }); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        var m = new Mesh { name = "Estrellas" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); var g = new GameObject("Estrellas", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = m; var k2 = new Material(Shader.Find("Universal Render Pipeline/Unlit")); k2.SetFloat("_Cull", 0); k2.SetColor("_BaseColor", new Color(0.9f, 0.94f, 1)); var e = g.GetComponent<MeshRenderer>(); e.sharedMaterial = k2; e.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; stars = g.transform;
    }

    void LateUpdate()
    {
        Session s = Session.I; Camera cam = FirstPerson.I != null ? FirstPerson.I.cam : null; if (cam == null) return; bool lobby = s.InRoom && s.phase == Phase.Lobby, space = lobby || !s.InRoom;
        props.SetActive(lobby); stars.gameObject.SetActive(space); foreach (Light l in lamps) l.enabled = space; if (space) { stars.position = cam.transform.position; stars.rotation = Quaternion.Euler(Time.time * 0.35f, 0, 0); }
        if (lobby) foreach (Transform g in signs) g.rotation = cam.transform.rotation;
    }

    /// Objeto que el jugador tiene delante, o -1.
    public int Near(Vector3 me, Camera cam)
    {
        int found = -1; float best = 2.4f; for (int i = 0; i < Things.Length; i++) { Vector3 p = transform.TransformPoint(Things[i].at), d = p - me; d.y = 0; Vector3 look = cam.transform.forward; look.y = 0; if (d.magnitude < best && Vector3.Dot(d.normalized, look.normalized) > 0.3f) { best = d.magnitude; found = i; } } return found;
    }
}
