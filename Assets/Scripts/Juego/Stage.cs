using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// Estudio 3D escondido lejos del mapa: graba al personaje de verdad para las pantallas, animaciones y retratos.
public class Stage : MonoBehaviour
{
    static readonly HashSet<Camera> mine = new HashSet<Camera>(); static bool hooked, fog; static int count;
    static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>(); static Material ink, flat; static readonly Dictionary<Texture, Material> textured = new Dictionary<Texture, Material>();
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    public static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
    public Camera cam; public RenderTexture rt; public bool keep;

    // Cada estudio ocupa el primer sitio libre, para que uno nunca salga en la foto de otro.
    static readonly List<Stage> places = new List<Stage>();
    static int Slot(Stage s) { int i = places.FindIndex(p => p == null); if (i < 0) { i = places.Count; places.Add(s); } else places[i] = s; return i; }
    public static Stage Create(int w, int h, Vector3 eye, Vector3 look, float fov)
    {
        if (!hooked)
        {
            hooked = true; // la oscuridad del mapa no entra al estudio
            RenderPipelineManager.beginCameraRendering += (_, c) => { if (mine.Contains(c)) { fog = RenderSettings.fog; RenderSettings.fog = false; } };
            RenderPipelineManager.endCameraRendering += (_, c) => { if (mine.Contains(c)) RenderSettings.fog = fog; };
        }
        var s = new GameObject("Estudio").AddComponent<Stage>(); s.transform.position = new Vector3(0, 400 + 60 * Slot(s), 0);
        bool phone = Application.isMobilePlatform; if (phone && w >= 1000) { w = w * 3 / 5; h = h * 3 / 5; } // en celular, menos nitidez y más velocidad
        s.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = phone ? 2 : 4 };
        s.cam = new GameObject("Cámara").AddComponent<Camera>(); s.cam.transform.SetParent(s.transform, false); s.cam.transform.localPosition = eye; s.cam.transform.localRotation = Quaternion.LookRotation(look - eye);
        s.cam.fieldOfView = fov; s.cam.nearClipPlane = 0.1f; s.cam.farClipPlane = 40; s.cam.clearFlags = CameraClearFlags.SolidColor; s.cam.backgroundColor = Color.clear; s.cam.allowHDR = false; s.cam.targetTexture = s.rt; mine.Add(s.cam); return s;
    }
    void OnDestroy() { mine.Remove(cam); if (cam != null) cam.targetTexture = null; if (!keep && rt != null) { rt.Release(); Destroy(rt); } }

    public RawImage Show(Transform parent)
    {
        var i = Ui.Empty(parent, "Escena 3D").gameObject.AddComponent<RawImage>(); i.texture = rt; i.raycastTarget = false; i.gameObject.AddComponent<StageView>().stage = this; return i;
    }

    // ------------------------------------------------------------ piezas
    static Mesh cone, ring;
    /// Cono de 1 x 1 x 1 con la base en y = -0,5.
    public static Mesh Cone { get { if (cone != null) return cone; const int n = 24; var v = new List<Vector3>(); var t = new List<int>(); for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n; Vector3 p = new Vector3(Mathf.Cos(a) / 2, -0.5f, Mathf.Sin(a) / 2), q = new Vector3(Mathf.Cos(b) / 2, -0.5f, Mathf.Sin(b) / 2); int k = v.Count; v.AddRange(new[] { p, Vector3.up / 2, q, p, q, Vector3.down / 2 }); t.AddRange(new[] { k, k + 1, k + 2, k + 3, k + 4, k + 5 }); } return cone = Finish("Cono", v, t); } }
    /// Aro acostado de 1 de ancho y 0,1 de grueso.
    public static Mesh Ring { get { if (ring != null) return ring; const int n = 32, m = 8; var v = new List<Vector3>(); var t = new List<int>(); for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) { float a = i * Mathf.PI * 2 / n, b = j * Mathf.PI * 2 / m, r = 0.45f + 0.05f * Mathf.Cos(b); v.Add(new Vector3(Mathf.Cos(a) * r, 0.05f * Mathf.Sin(b), Mathf.Sin(a) * r)); int p = i * m + j, q = i * m + (j + 1) % m, p2 = (i + 1) % n * m + j, q2 = (i + 1) % n * m + (j + 1) % m; t.AddRange(new[] { p, q, q2, p, q2, p2 }); } return ring = Finish("Aro", v, t); } }
    static Mesh Finish(string name, List<Vector3> v, List<int> t) { var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
    /// Pieza suelta de un solo color, para la ropa y los objetos que se arman desde código.
    public static Transform Piece(Mesh mesh, Transform parent, Vector3 pos, Vector3 size, Color c, Vector3 rot, bool outline)
    {
        var g = new GameObject("Pieza", typeof(MeshFilter), typeof(MeshRenderer)) { layer = parent.gameObject.layer }; g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(rot); g.transform.localScale = size; g.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = c.a < 0.99f ? Session.I.ghostMaterial : Lit; var b = new MaterialPropertyBlock(); b.SetColor(BaseColor, c); r.SetPropertyBlock(b); if (c.a < 0.99f) r.shadowCastingMode = ShadowCastingMode.Off; else if (outline) Outline(r); return g.transform;
    }
    static Texture2D swatch; static readonly Dictionary<Color32, int> swatches = new Dictionary<Color32, int>(); static Material solidPieces, clearPieces; const int Side = 32;
    static Vector2 Swatch(Color32 c)
    {
        if (swatch == null) { swatch = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave }; swatches.Clear(); }
        if (!swatches.TryGetValue(c, out int i)) { i = swatches.Count % (Side * Side); swatches[c] = i; swatch.SetPixel(i % Side, i / Side, c); swatch.Apply(); } return new Vector2((i % Side + 0.5f) / Side, (i / Side + 0.5f) / Side);
    }
    /// Une todas las piezas de un grupo en una sola malla: así quince jugadores vestidos no frenan el juego.
    public static void Merge(Transform group, float alpha)
    {
        var all = new List<CombineInstance>(); var old = new List<GameObject>(); var b = new MaterialPropertyBlock();
        foreach (MeshFilter f in group.GetComponentsInChildren<MeshFilter>())
        {
            f.GetComponent<MeshRenderer>().GetPropertyBlock(b); Color c = b.GetColor(BaseColor); c.a = 1; Mesh q = Instantiate(f.sharedMesh); var uv = new Vector2[q.vertexCount]; Vector2 at = Swatch(c); for (int i = 0; i < uv.Length; i++) uv[i] = at; q.uv = uv; q.uv2 = null;
            all.Add(new CombineInstance { mesh = q, transform = group.worldToLocalMatrix * f.transform.localToWorldMatrix }); old.Add(f.gameObject);
        }
        if (all.Count == 0) return; var m = new Mesh { name = "Unida" }; m.CombineMeshes(all.ToArray(), true, true); foreach (CombineInstance i in all) Destroy(i.mesh); foreach (GameObject g in old) { g.SetActive(false); Destroy(g); }
        if (solidPieces == null) { solidPieces = new Material(Lit) { hideFlags = HideFlags.HideAndDontSave }; clearPieces = new Material(Session.I.ghostMaterial) { hideFlags = HideFlags.HideAndDontSave }; foreach (Material k in new[] { solidPieces, clearPieces }) { k.SetTexture("_BaseMap", swatch); k.SetColor(BaseColor, Color.white); } clearPieces.SetColor(BaseColor, new Color(1, 1, 1, 0.35f)); }
        group.gameObject.AddComponent<MeshFilter>().sharedMesh = m; group.gameObject.AddComponent<OwnMesh>(); var r = group.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = alpha < 0.99f ? clearPieces : solidPieces; if (alpha < 0.99f) r.shadowCastingMode = ShadowCastingMode.Off;
    }
    public static Mesh MeshOf(PrimitiveType t)
    {
        if (meshes.TryGetValue(t, out Mesh m) && m != null) return m;
        GameObject g = GameObject.CreatePrimitive(t); m = g.GetComponent<MeshFilter>().sharedMesh; DestroyImmediate(g); return meshes[t] = m;
    }
    static Material Lit => Session.I.crewPrefab.GetComponent<Tripulante>().leftLeg.GetComponent<Renderer>().sharedMaterial;
    static Material Flat => flat != null ? flat : flat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
    static Material InkMat { get { if (ink == null) { ink = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave }; ink.SetColor(BaseColor, Paint.Ink); ink.SetFloat("_Cull", 1); } return ink; } }

    /// Contorno negro: la misma malla un poco más grande, vista por dentro.
    public static void Outline(Renderer r, float t = 0.022f)
    {
        Mesh m = r.GetComponent<MeshFilter>().sharedMesh; Bounds b = m.bounds; Vector3 l = r.transform.lossyScale; var k = Vector3.one;
        for (int i = 0; i < 3; i++) { float size = b.size[i] * Mathf.Abs(l[i]); if (size > 0.0001f) k[i] = (size + t * 2) / size; }
        var g = new GameObject("Contorno", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(r.transform, false); g.transform.localScale = k; g.transform.localPosition = Vector3.Scale(b.center, Vector3.one - k);
        g.GetComponent<MeshFilter>().sharedMesh = m; var mats = new Material[m.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = InkMat; var o = g.GetComponent<MeshRenderer>(); o.sharedMaterials = mats; o.shadowCastingMode = ShadowCastingMode.Off;
    }
    public Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Color c, Vector3 rot = default, bool outline = true, Texture tex = null, bool glow = false)
    {
        var g = new GameObject("Pieza", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent != null ? parent : transform, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(rot); g.transform.localScale = size;
        g.GetComponent<MeshFilter>().sharedMesh = MeshOf(type); var r = g.GetComponent<MeshRenderer>(); Material m = glow ? Flat : Lit;
        if (c.a < 0.99f || glow && tex != null) m = Session.I.ghostMaterial;
        if (tex != null) { if (!textured.TryGetValue(tex, out Material q) || q == null) { q = new Material(m) { hideFlags = HideFlags.HideAndDontSave }; q.SetTexture("_BaseMap", tex); textured[tex] = q; } m = q; }
        r.sharedMaterial = m; var b = new MaterialPropertyBlock(); b.SetColor(BaseColor, c); r.SetPropertyBlock(b); if (c.a < 0.99f || glow) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; } else if (outline) Outline(r); return g.transform;
    }
    public Transform Group(Transform parent, Vector3 pos, Vector3 rot = default) { var g = new GameObject("Grupo"); g.transform.SetParent(parent != null ? parent : transform, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(rot); return g.transform; }

    public Tripulante Crew(Look look, Vector3 pos, float yaw, float scale = 1, float shade = 1, bool walks = false)
    {
        var t = Instantiate(Session.I.crewPrefab, transform).GetComponent<Tripulante>(); t.transform.localPosition = pos; t.transform.localRotation = Quaternion.Euler(0, yaw, 0); t.transform.localScale = Vector3.one * scale;
        Color c = Palette.Get(look.color) * shade; c.a = 1; t.SetColor(c); Outline(t.body); Outline(t.leftLeg.GetComponent<Renderer>()); Outline(t.rightLeg.GetComponent<Renderer>()); Cosmetics.Dress(t, look, true, 1, shade); t.enabled = walks; return t;
    }

    /// Brazo: se estira entre dos puntos locales.
    public Transform Arm(Transform parent, Color c, float width = 0.17f) { Transform a = Part(PrimitiveType.Cube, parent, Vector3.zero, new Vector3(width, width, 1), c, default, false); Outline(a.GetComponent<Renderer>(), 0.02f); return a; }
    public static void Stretch(Transform arm, Vector3 a, Vector3 b) { Vector3 d = b - a; if (d.sqrMagnitude < 0.00001f) d = Vector3.forward * 0.01f; arm.localPosition = (a + b) / 2; arm.localRotation = Quaternion.LookRotation(d); Vector3 s = arm.localScale; s.z = d.magnitude; arm.localScale = s; }
    /// Mano abierta: los dedos apuntan a +Z y la palma hacia abajo.
    public Transform Hand(Transform parent, Color c, bool fist = false, float size = 1)
    {
        Transform h = Group(parent, Vector3.zero); h.localScale = Vector3.one * size; Color d = Paint.Mul(c, 0.86f); Part(PrimitiveType.Cube, h, new Vector3(0, 0, 0), new Vector3(0.26f, 0.1f, 0.22f), c);
        if (fist) { Part(PrimitiveType.Cube, h, new Vector3(0, -0.06f, 0.08f), new Vector3(0.26f, 0.14f, 0.12f), d); return h; }
        for (int i = 0; i < 4; i++) { float x = -0.105f + i * 0.07f; Part(PrimitiveType.Cube, h, new Vector3(x * 1.25f, -0.015f, 0.19f - Mathf.Abs(i - 1.4f) * 0.015f), new Vector3(0.055f, 0.075f, 0.2f), d, new Vector3(8, (i - 1.5f) * 11, 0)); }
        Part(PrimitiveType.Cube, h, new Vector3(0.16f, -0.02f, 0.02f), new Vector3(0.06f, 0.075f, 0.17f), d, new Vector3(8, 52, 0)); return h;
    }
    /// Punto del estudio (local) a posición dentro de la imagen, de 0 a 1.
    public Vector2 Project(Vector3 local) => cam.WorldToViewportPoint(transform.TransformPoint(local));
}

/// Borra su malla al desaparecer.
public class OwnMesh : MonoBehaviour { void OnDestroy() => Destroy(GetComponent<MeshFilter>().sharedMesh); }

/// Une la imagen con su estudio: solo graba mientras se ve y se borra con ella.
public class StageView : MonoBehaviour
{
    public Stage stage;
    void OnEnable() { if (stage != null) stage.cam.enabled = true; }
    void OnDisable() { if (stage != null) stage.cam.enabled = false; }
    void OnDestroy() { if (stage != null) Destroy(stage.gameObject); }
}

/// Retrato de cada aspecto, grabado una sola vez con el personaje 3D.
public static class Portrait
{
    static readonly Dictionary<Look, RenderTexture> big = new Dictionary<Look, RenderTexture>(), small = new Dictionary<Look, RenderTexture>(), pets = new Dictionary<Look, RenderTexture>();
    public static Texture Get(Look look, bool tiny = false)
    {
        look = look.Worn; var done = tiny ? small : big; if (!Stage.CanDraw || Session.I == null) return null;
        if (done.TryGetValue(look, out RenderTexture t) && t != null && t.IsCreated()) return t;
        Stage s = Stage.Create(tiny ? 156 : 312, tiny ? 200 : 400, new Vector3(0, 1.22f, -5), new Vector3(0, 1.0f, 0), 25.6f); s.Crew(look, new Vector3(0.03f, 0, 0), 152); return done[look] = Take(s);
    }
    public static Texture Pet(Look look)
    {
        if (!Stage.CanDraw) return null; look = new Look { color = look.color, pet = look.pet }; if (pets.TryGetValue(look, out RenderTexture t) && t != null && t.IsCreated()) return t;
        Stage s = Stage.Create(156, 200, new Vector3(0, 1.1f, -4), new Vector3(0, look.pet == 6 ? 0.75f : 0.42f, 0), 17); Cosmetics.BuildPet(s.Group(null, Vector3.zero, new Vector3(0, 150, 0)), look.pet, look, true); return pets[look] = Take(s);
    }
    static RenderTexture Take(Stage s)
    {
        s.cam.enabled = false; s.cam.Render(); var t = new RenderTexture(s.rt.width, s.rt.height, 0, s.rt.format); Graphics.Blit(s.rt, t); UnityEngine.Object.Destroy(s.gameObject); return t;
    }
    /// Las miniaturas del vestuario se borran al cerrarlo.
    public static void DropSmall() { foreach (var d in new[] { small, pets }) { foreach (RenderTexture t in d.Values) if (t != null) { t.Release(); UnityEngine.Object.Destroy(t); } d.Clear(); } }
}

/// Corredor de los datos: el personaje lleva la carpeta de un lado al otro.
public class Runner : MonoBehaviour
{
    Stage stage; Tripulante crew; Transform folder; const float Edge = 2.5f; public bool run; RawImage image;
    public static Runner Make(Transform parent, Look look, float x, float y, float w, float h)
    {
        Stage s = Stage.Create((int)(w * 1.5f), (int)(h * 1.5f), new Vector3(0, 1.15f, -8), new Vector3(0, 0.72f, 0), 2 * Mathf.Atan(0.95f / 8) * Mathf.Rad2Deg); RawImage i = s.Show(parent); Ui.At(i, 0.5f, 0.5f, x, y, w, h);
        var r = i.gameObject.AddComponent<Runner>(); r.stage = s; r.image = i; r.crew = s.Crew(look, new Vector3(-Edge, 0, 0), 100, 1, 1, true); r.crew.cyclesPerMeter = 0.62f; r.crew.swing = 42;
        Color c = Palette.Get(look.color); r.folder = s.Group(r.crew.transform, new Vector3(0, 0.62f, 0.58f)); s.Part(PrimitiveType.Cube, r.folder, new Vector3(0, 0.02f, 0.035f), new Vector3(0.5f, 0.4f, 0.03f), Color.white); s.Part(PrimitiveType.Cube, r.folder, Vector3.zero, new Vector3(0.58f, 0.4f, 0.05f), Paint.C(0xE8B83A)); s.Part(PrimitiveType.Cube, r.folder, new Vector3(0, -0.03f, 0.075f), new Vector3(0.58f, 0.34f, 0.03f), Paint.C(0xF6CF5C)); s.Part(PrimitiveType.Cube, r.folder, new Vector3(-0.17f, 0.22f, 0), new Vector3(0.2f, 0.06f, 0.05f), Paint.C(0xE8B83A));
        foreach (float k in new[] { -0.33f, 0.33f }) { Transform a = s.Arm(r.crew.transform, c, 0.13f); Stage.Stretch(a, new Vector3(k * 1.25f, 0.72f, 0.05f), new Vector3(k, 0.58f, 0.6f)); s.Part(PrimitiveType.Cube, r.crew.transform, new Vector3(k * 0.95f, 0.57f, 0.64f), new Vector3(0.15f, 0.16f, 0.16f), Paint.Mul(c, 0.86f)); }
        return r;
    }
    void Update()
    {
        crew.gameObject.SetActive(run); if (!run) return;
        Vector3 p = crew.transform.localPosition; p.x += 2.7f * Time.unscaledDeltaTime; if (p.x > Edge) p.x = -Edge; crew.transform.localPosition = p;
        folder.localRotation = Quaternion.Euler(Mathf.Sin(Time.unscaledTime * 14) * 6, 0, Mathf.Sin(Time.unscaledTime * 9) * 4);
        float edge = Mathf.Clamp01((Edge - Mathf.Abs(p.x)) * 2.2f); crew.transform.localScale = Vector3.one * Mathf.Max(0.05f, edge); // sale de una carpeta y entra en la otra
    }
}

/// Luz verde del escáner médico, visible para todos los que estén cerca.
public class ScanFx : MonoBehaviour
{
    readonly Transform[] rings = new Transform[3]; Transform beam; Light lamp;
    public static ScanFx Make(Transform parent)
    {
        var f = new GameObject("Escáner").AddComponent<ScanFx>(); f.transform.SetParent(parent, false); Transform P(float y, float w, float h, float a)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(f.transform, false); g.transform.localPosition = Vector3.up * y; g.transform.localScale = new Vector3(w, h, w); var r = g.GetComponent<Renderer>(); r.sharedMaterial = Session.I.ghostMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
            var b = new MaterialPropertyBlock(); b.SetColor("_BaseColor", new Color(0.25f, 1, 0.5f, a)); r.SetPropertyBlock(b); return g.transform;
        }
        P(0.03f, 1.75f, 0.015f, 0.55f); f.beam = P(0.95f, 1.6f, 0.95f, 0.045f); for (int i = 0; i < 3; i++) f.rings[i] = P(0, 1.7f, 0.015f, 0.3f);
        f.lamp = f.gameObject.AddComponent<Light>(); f.lamp.type = LightType.Point; f.lamp.color = new Color(0.3f, 1, 0.5f); f.lamp.range = 5; f.lamp.intensity = 1.4f; f.gameObject.SetActive(false); return f;
    }
    void Update()
    {
        for (int i = 0; i < 3; i++) rings[i].localPosition = Vector3.up * (0.95f + 0.85f * Mathf.Sin(Time.time * 2.4f + i * 0.55f));
        float k = 1.6f + 0.05f * Mathf.Sin(Time.time * 18); beam.localScale = new Vector3(k, 0.95f, k); lamp.intensity = 1.4f + 0.5f * Mathf.Sin(Time.time * 7);
    }
}
