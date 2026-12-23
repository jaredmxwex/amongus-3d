using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Menú Impostor3D > Crear tripulante.
/// Versión para Unity de crear_tripulante3.py (Blender), con los mismos parámetros.
/// Las medidas usan los ejes de Blender: X ancho, Y fondo (frente = -Y), Z alto.
public static class TripulanteBuilder
{
    // Cuerpo y piernas
    const float W = 0.85f, D = 0.70f, BODY_H = 1.00f;
    const float LEG_H = 0.40f, LEG_W = 0.36f, LEG_D = 0.36f;
    // Visor
    const float VISOR_W = 0.62f, VISOR_H = 0.34f, VISOR_Z = 1.05f, VISOR_X = 0f, VISOR_OUT = 0.12f, VISOR_RIM = 0.025f;
    // Sombra bajo el visor
    const float SHADOW_H = 0.16f, SHADOW_W = 0.58f, SHADOW_DX = -0.03f;
    // Mochila
    const float PACK_W = 0.64f, PACK_D = 0.26f, PACK_H = 0.60f, PACK_Z = 0.85f, PACK_FRAME = 0.07f, PACK_RECESS = 0.05f;
    const int VENT_COUNT = 3;
    const float VENT_W = 0.34f, VENT_H = 0.05f, VENT_DEPTH = 0.07f;
    // Cables
    const float CABLE_X = 0.14f, CABLE_T = 0.06f, CABLE_UP = 0.14f;

    // Los tres primeros se tiñen con el color del jugador (ver Tripulante.cs).
    static readonly (string name, string hex)[] Colors = {
        ("Jugador_Cuerpo", "#E3242B"), ("Jugador_Sombra", "#A81B20"), ("Mochila_Panel", "#7A1217"),
        ("Visor_Cristal", "#86C8F0"), ("Visor_Lateral", "#2F4F6B"), ("Visor_Borde", "#74D0E4"),
        ("Visor_Brillo", "#FFFFFF"), ("Mochila_Rejilla", "#0D0D0D"), ("Mochila_Cable", "#B9C3D3"),
    };
    const int Cuerpo = 0, Sombra = 1, Panel = 2, Cristal = 3, Lateral = 4, Borde = 5, Brillo = 6, Rejilla = 7, Cable = 8;

    const string Dir = "Assets/Personajes/Tripulante/";
    public const string PrefabPath = Dir + "Tripulante.prefab";
    const string PlayerPath = "Assets/Prefabs/Jugador.prefab";

    class Shape
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<int>[] t;
        public Shape(int materials) { t = new List<int>[materials]; for (int i = 0; i < materials; i++) t[i] = new List<int>(); }

        // Blender (X, Y, Z) -> Unity: el frente pasa de -Y a +Z.
        static Vector3 U(Vector3 b) => new Vector3(-b.x, b.z, -b.y);

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int m)
        {
            Vector3 A = U(a), B = U(b), C = U(c), E = U(d), N = U(normal);
            if (Vector3.Dot(Vector3.Cross(B - A, C - A), N) < 0) (B, E) = (E, B);
            int i = v.Count;
            v.AddRange(new[] { A, B, C, E });
            n.AddRange(new[] { N, N, N, N });
            t[m].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, int m, int front = -1)
        {
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            Quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), Vector3.down, front < 0 ? m : front);
            Quad(P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1), Vector3.up, m);
            Quad(P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1), Vector3.left, m);
            Quad(P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1), Vector3.right, m);
            Quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0), Vector3.back, m);
            Quad(P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), Vector3.forward, m);
        }

        public Mesh Save(string name)
        {
            string path = Dir + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.subMeshCount = t.Length;
            for (int i = 0; i < t.Length; i++) mesh.SetTriangles(t[i], i);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    [MenuItem("Impostor3D/Crear tripulante")]
    public static void Build()
    {
        Directory.CreateDirectory(Dir);
        AssetDatabase.Refresh();

        var materials = new Material[Colors.Length];
        for (int i = 0; i < Colors.Length; i++) materials[i] = GetMaterial(Colors[i].name, Colors[i].hex);

        var shape = new Shape(Colors.Length);
        Torso(shape);
        Visor(shape);
        Backpack(shape);
        Mesh bodyMesh = shape.Save("Cuerpo");

        // Pierna con el origen en la cadera, para girarla al caminar.
        var leg = new Shape(1);
        leg.Box(-LEG_W / 2, LEG_W / 2, -LEG_D / 2, LEG_D / 2, -LEG_H, 0, 0);
        Mesh legMesh = leg.Save("Pierna");

        var root = new GameObject("Tripulante");
        var crew = root.AddComponent<Tripulante>();
        crew.body = Piece(root, "Cuerpo", bodyMesh, materials).GetComponent<Renderer>();
        float legX = W / 2 - LEG_W / 2;
        crew.leftLeg = Piece(root, "Pierna_L", legMesh, materials[Cuerpo]).transform;
        crew.rightLeg = Piece(root, "Pierna_R", legMesh, materials[Cuerpo]).transform;
        crew.leftLeg.localPosition = new Vector3(legX, LEG_H, 0);
        crew.rightLeg.localPosition = new Vector3(-legX, LEG_H, 0);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        PutOnPlayer(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("[Impostor3D] Tripulante creado y puesto en el Jugador.");
    }

    static void PutOnPlayer(GameObject prefab)
    {
        if (!File.Exists(PlayerPath)) return;
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            Transform visual = player.transform.Find("Visual");
            if (visual != null && visual.Find("Tripulante") != null) return; // ya está: se actualiza solo
            if (visual != null) Object.DestroyImmediate(visual.gameObject);
            visual = new GameObject("Visual").transform;
            visual.SetParent(player.transform, false);
            var crew = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visual);
            crew.name = "Tripulante";

            var controller = player.GetComponent<CharacterController>();
            controller.height = LEG_H + BODY_H;
            controller.center = new Vector3(0, (LEG_H + BODY_H) / 2 + controller.skinWidth, 0);
            controller.stepOffset = 0.05f; // sube umbrales, pero no bancas ni mesas
            PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(player); }
    }

    static void Torso(Shape s)
    {
        // La cara frontal es una cuadrícula 3x3: la celda bajo el visor lleva la sombra pintada.
        float vz0 = VISOR_Z - VISOR_H / 2, px0 = VISOR_X + SHADOW_DX - SHADOW_W / 2;
        float[] xs = { -W / 2, px0, px0 + SHADOW_W, W / 2 };
        float[] zs = { LEG_H, vz0 - SHADOW_H, vz0, LEG_H + BODY_H };
        float ya = -D / 2, yb = D / 2;
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 3; k++)
                s.Quad(new Vector3(xs[i], ya, zs[k]), new Vector3(xs[i + 1], ya, zs[k]), new Vector3(xs[i + 1], ya, zs[k + 1]),
                    new Vector3(xs[i], ya, zs[k + 1]), Vector3.down, i == 1 && k == 1 ? Sombra : Cuerpo);

        float x0 = xs[0], x1 = xs[3], z0 = zs[0], z1 = zs[3];
        s.Quad(new Vector3(x0, yb, z0), new Vector3(x1, yb, z0), new Vector3(x1, yb, z1), new Vector3(x0, yb, z1), Vector3.up, Cuerpo);
        s.Quad(new Vector3(x0, ya, z0), new Vector3(x0, yb, z0), new Vector3(x0, yb, z1), new Vector3(x0, ya, z1), Vector3.left, Cuerpo);
        s.Quad(new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x1, yb, z1), new Vector3(x1, ya, z1), Vector3.right, Cuerpo);
        s.Quad(new Vector3(x0, ya, z1), new Vector3(x1, ya, z1), new Vector3(x1, yb, z1), new Vector3(x0, yb, z1), Vector3.forward, Cuerpo);
        s.Quad(new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x0, yb, z0), Vector3.back, Cuerpo);
    }

    static void Visor(Shape s)
    {
        float yOut = -D / 2 - VISOR_OUT, yIn = -D / 2 + 0.03f;
        float x0 = VISOR_X - VISOR_W / 2, x1 = VISOR_X + VISOR_W / 2;
        float z0 = VISOR_Z - VISOR_H / 2, z1 = VISOR_Z + VISOR_H / 2;
        s.Box(x0, x1, yOut, yIn, z0, z1, Lateral, Cristal);

        float a = yOut - 0.003f, b = yOut + 0.001f, r = VISOR_RIM;
        if (r > 0)
        {
            s.Box(x1 - r, x1, a, b, z0, z1, Borde);
            s.Box(x0, x1 - r, a, b, z0, z0 + r, Borde);
        }
        const float t = 0.06f;
        float hx = x0 + 0.08f, hz = z1 - 0.02f;
        s.Box(hx, hx + 0.22f, a, b, hz - t, hz, Brillo);
        s.Box(hx, hx + t, a, b, hz - 0.17f, hz - t, Brillo);
    }

    static void Backpack(Shape s)
    {
        float y0 = D / 2, ya = y0 - 0.01f, yb = y0 + PACK_D, t = PACK_FRAME;
        float x0 = -PACK_W / 2, x1 = PACK_W / 2, z0 = PACK_Z - PACK_H / 2, z1 = PACK_Z + PACK_H / 2;
        s.Box(x0, x1, ya, yb, z1 - t, z1, Sombra);
        s.Box(x0, x1, ya, yb, z0, z0 + t, Sombra);
        s.Box(x0, x0 + t, ya, yb, z0 + t, z1 - t, Sombra);
        s.Box(x1 - t, x1, ya, yb, z0 + t, z1 - t, Sombra);

        float ix0 = x0 + t, ix1 = x1 - t, iz0 = z0 + t, iz1 = z1 - t;
        float yPanel = yb - PACK_RECESS, yFloor = yPanel - VENT_DEPTH;
        s.Box(ix0, ix1, ya, yFloor + 0.002f, iz0, iz1, Rejilla);

        float sx0 = -VENT_W / 2, sx1 = VENT_W / 2;
        s.Box(ix0, sx0, yFloor, yPanel, iz0, iz1, Panel);
        s.Box(sx1, ix1, yFloor, yPanel, iz0, iz1, Panel);
        float strip = (iz1 - iz0 - VENT_COUNT * VENT_H) / (VENT_COUNT + 1);
        for (int i = 0; i <= VENT_COUNT; i++)
        {
            float z = iz0 + i * (strip + VENT_H);
            s.Box(sx0, sx1, yFloor, yPanel, z, z + strip, Panel);
        }

        float yc = y0 + PACK_D / 2, h = CABLE_T / 2, top = z1 + CABLE_UP;
        foreach (float x in new[] { -CABLE_X, CABLE_X })
        {
            s.Box(x - h, x + h, yc - h, yc + h, z1 - 0.02f, top, Cable);
            s.Box(x - h, x + h, y0 - 0.03f, yc + h, top - CABLE_T, top, Cable);
        }
    }

    static GameObject Piece(GameObject root, string name, Mesh mesh, params Material[] materials)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return go;
    }

    static Material GetMaterial(string name, string hex)
    {
        string path = Dir + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        ColorUtility.TryParseHtmlString(hex, out Color color);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
