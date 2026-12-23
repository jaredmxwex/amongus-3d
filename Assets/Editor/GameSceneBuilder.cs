using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// Arma la escena del juego online a partir de la escena del mapa Skeld, y crea el ejecutable.
public static class GameSceneBuilder
{
    const string Source = "Assets/Scenes/Skeld.unity", Target = "Assets/Scenes/Juego.unity", Folder = "Assets/Juego";

    [MenuItem("Impostor3D/Crear escena del juego online")]
    static void FromMenu()
    {
        if (System.IO.File.Exists(Target) && !EditorUtility.DisplayDialog("Crear escena del juego", "Se volverá a crear Juego.unity y se perderán los cambios hechos a mano en esa escena.", "Crear", "Cancelar")) return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    [MenuItem("Impostor3D/Crear ejecutable para Windows")]
    static void BuildFromMenu() { if (BuildPlayer("Builds/Amongus 3D/Amongus 3D.exe", BuildOptions.None)) EditorUtility.RevealInFinder("Builds/Amongus 3D/Amongus 3D.exe"); }

    public static bool BuildPlayer(string path, BuildOptions options)
    {
        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Target }, locationPathName = path, target = BuildTarget.StandaloneWindows64, options = options });
        Debug.Log($"Ejecutable: {r.summary.result}, {r.summary.totalErrors} errores, {r.summary.totalSize / 1048576} MB");
        return r.summary.result == BuildResult.Succeeded;
    }

    [MenuItem("Impostor3D/Crear APK para Android")]
    static void ApkFromMenu() { if (BuildApk("Builds/Android/Amongus 3D.apk", BuildOptions.None, AndroidArchitecture.ARM64)) EditorUtility.RevealInFinder("Builds/Android/Amongus 3D.apk"); }

    /// Necesita un Unity con el módulo de Android. Los ajustes son solo de Android: la versión de PC no cambia.
    public static bool BuildApk(string path, BuildOptions options, AndroidArchitecture cpu)
    {
        var a = UnityEditor.Build.NamedBuildTarget.Android; PlayerSettings.SetApplicationIdentifier(a, "com.jadxyluito.amongus3d"); PlayerSettings.SetScriptingBackend(a, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = cpu;
        PlayerSettings.Android.forceInternetPermission = true; PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false; EditorUserBuildSettings.buildAppBundle = false;
        var light = new SerializedObject(AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/Mobile_RPAsset.asset")); light.FindProperty("m_SupportsHDR").boolValue = false; light.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8; light.FindProperty("m_ShadowDistance").floatValue = 22; light.FindProperty("m_RenderScale").floatValue = 0.85f; light.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Target }, locationPathName = path, target = BuildTarget.Android, options = options });
        Debug.Log($"APK: {r.summary.result}, {r.summary.totalErrors} errores, {r.summary.totalSize / 1048576} MB");
        return r.summary.result == BuildResult.Succeeded;
    }

    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Juego");
        var scene = EditorSceneManager.OpenScene(Source);
        EditorSceneManager.SaveScene(scene, Target, true);
        scene = EditorSceneManager.OpenScene(Target);
        foreach (GameObject g in scene.GetRootGameObjects())
            if (g.name == "Juego" || g.name == "Jugador" || g.GetComponentInChildren<Camera>(true) != null) Object.DestroyImmediate(g);
        GameObject map = scene.GetRootGameObjects().First(g => g.name == "Mapa");
        CleanScanner(map); Physics.SyncTransforms();

        var game = new GameObject("Juego online"); var session = game.AddComponent<Session>(); game.AddComponent<VoiceCapture>(); game.AddComponent<GameUi>();
        session.crewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Personajes/Tripulante/Tripulante.prefab");
        session.ghostMaterial = Transparent("Fantasma"); session.corpsePrefab = Corpse(session.crewPrefab);

        var world = new GameObject("Estaciones").AddComponent<GameWorld>(); world.mapRoot = map.transform;
        var made = new List<Station>(); for (int i = 0; i < SkeldMap.Stations.Length; i++) made.Add(MakeStation(i, world.transform, made)); world.stations = made.ToArray();
        Doors(world.transform); Cameras(world.transform); Lobby(); Player();

        // Si la niebla está apagada aquí, Unity quita del ejecutable la visión limitada.
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Target, true), new EditorBuildSettingsScene(Source, false), new EditorBuildSettingsScene("Assets/Scenes/Nave.unity", false) };
        PlayerSettings.runInBackground = true; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720; PlayerSettings.resizableWindow = true;
        Debug.Log($"Escena del juego creada con {made.Count} puntos de tarea.");
    }

    /// El mapa trae un disco verde flotando sobre el escáner, que le cortaría la cabeza al personaje. Se quita en una copia de la malla; el archivo original no se toca.
    static void CleanScanner(GameObject map)
    {
        const string path = Folder + "/MapaSinDisco.asset"; Vector3 pad = new Vector3(-14.96f, 0, 2.03f); MeshFilter f = map.GetComponentsInChildren<MeshFilter>().OrderByDescending(x => x.sharedMesh.vertexCount).First(); Mesh old = f.sharedMesh, m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null)
        {
            m = Object.Instantiate(old); m.name = "MapaSinDisco"; Vector3[] v = m.vertices; int cut = 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] t = m.GetTriangles(s); var keep = new List<int>(t.Length); for (int i = 0; i < t.Length; i += 3) { Vector3 q = f.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3); if (q.y > 1.4f && q.y < 1.65f && new Vector2(q.x - pad.x, q.z - pad.z).magnitude < 1.9f) cut++; else { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); } }
                if (keep.Count != t.Length) m.SetTriangles(keep, s);
            }
            if (cut != 70) Debug.LogError("Disco del escáner: se esperaban 70 triángulos y salieron " + cut); AssetDatabase.CreateAsset(m, path);
        }
        f.sharedMesh = m; foreach (MeshCollider c in map.GetComponentsInChildren<MeshCollider>()) if (c.sharedMesh == old) c.sharedMesh = m;
    }

    static void Doors(Transform parent)
    {
        Material metal = Lit("Puerta", new Color(0.45f, 0.5f, 0.56f)), stripe = Lit("Puerta franja", new Color(0.9f, 0.7f, 0.15f));
        foreach (var d in SkeldMap.Doors)
        {
            Vector3 c = SkeldMap.Plan(d.x, d.y), side = d.horizontal ? Vector3.forward : Vector3.right, from = c + Vector3.up; float a = 4, b = 4;
            if (Physics.Raycast(from, side, out RaycastHit h, 5, 1)) a = h.distance; if (Physics.Raycast(from, -side, out h, 5, 1)) b = h.distance;
            var go = new GameObject("Puerta " + d.room); go.transform.SetParent(parent); go.transform.SetPositionAndRotation(c + side * (a - b) / 2, Quaternion.LookRotation(Vector3.Cross(side, Vector3.up)));
            var door = go.AddComponent<Door>(); door.room = System.Array.IndexOf(SkeldMap.DoorRooms, d.room); door.size = new Vector3(a + b + 0.1f, 2.4f, 0.2f);
            GameObject p = Part(go, PrimitiveType.Cube, Vector3.zero, door.size, metal, true).gameObject; p.name = "Hoja"; door.panel = p.transform; Part(p, PrimitiveType.Cube, new Vector3(0, -0.05f, 0), new Vector3(1, 0.08f, 1.15f), stripe);
        }
    }

    static void Cameras(Transform parent)
    {
        var all = new GameObject("Cámaras de seguridad").AddComponent<SecurityCams>(); all.transform.SetParent(parent); var cams = new List<Camera>(); var lamps = new List<Renderer>();
        foreach (var d in SkeldMap.Cameras)
        {
            Vector3 at = SkeldMap.Plan(d.x, d.y) + Vector3.up * 2.15f, to = SkeldMap.Plan(d.toX, d.toY) + Vector3.up * 0.5f; var go = new GameObject(d.name); go.transform.SetParent(all.transform); go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            Part(go, PrimitiveType.Cube, new Vector3(0, 0, -0.2f), new Vector3(0.18f, 0.16f, 0.32f), Lit("Consola", new Color(0.32f, 0.37f, 0.44f))); lamps.Add(Part(go, PrimitiveType.Sphere, new Vector3(0.05f, 0.1f, -0.06f), Vector3.one * 0.06f, Unlit("Luz de tarea")));
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = 75; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f); cam.enabled = false; cams.Add(cam);
        }
        all.cams = cams.ToArray(); all.lamps = lamps.ToArray();
    }

    static void Player()
    {
        var p = new GameObject("Jugador local") { layer = 2 }; p.transform.position = SkeldMap.MeetingSpawn(0, 10);
        var c = p.AddComponent<CharacterController>(); c.height = 1.4f; c.radius = 0.4f; c.center = new Vector3(0, 0.72f, 0); c.stepOffset = 0.05f; c.skinWidth = 0.04f;
        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); cam.fieldOfView = 72; cam.nearClipPlane = 0.06f; cam.clearFlags = CameraClearFlags.SolidColor;
        p.AddComponent<FirstPerson>().cam = cam;
    }

    // ------------------------------------------------------------ puntos de tarea
    static Station MakeStation(int index, Transform parent, List<Station> made)
    {
        StationDef d = SkeldMap.Stations[index]; Vector3 at = SkeldMap.Plan(d.x, d.y);
        if (!Reach(at, 5, out Vector3 nav)) throw new System.Exception($"{d.room}/{d.mini}: no se puede llegar");
        var go = new GameObject($"{index:00} {d.room} - {d.mini}"); go.transform.SetParent(parent); var st = go.AddComponent<Station>(); st.index = index; st.stand = nav;
        Material box = Lit("Consola", new Color(0.32f, 0.37f, 0.44f)), screen = Lit("Pantalla", new Color(0.05f, 0.12f, 0.18f)), lamp = Unlit("Luz de tarea");

        if (d.floor)
        {
            float y = 0; if (Physics.Raycast(at + Vector3.up * 2.2f, Vector3.down, out RaycastHit down, 3, 1)) y = Mathf.Max(0, down.point.y); go.transform.position = new Vector3(at.x, y, at.z);
            if (d.mini == Mini.Emergency) { Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(0.6f, 0.05f, 0.6f), box); st.lamp = Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.13f, 0), new Vector3(0.42f, 0.05f, 0.42f), lamp); }
            else if (d.mini == Mini.Admin) { st.lamp = Part(go, PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(0.7f, 0.04f, 0.4f), lamp); }
            else if (d.mini == Mini.Scan) { go.transform.position = new Vector3(at.x, FirstPerson.PadHeight, at.z); st.lamp = Part(go, PrimitiveType.Cylinder, new Vector3(0, -0.3f, 0), new Vector3(3.45f, 0.015f, 3.45f), lamp); } // el círculo es el del mapa; la luz es un aro al pie
            else
            {
                if (y > 0.2f) go.transform.position = nav; // si el punto cae sobre un mueble, al lado
                Part(go, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(0.5f, 0.8f, 0.35f), box); Transform top = Part(go, PrimitiveType.Cube, new Vector3(0, 0.85f, 0), new Vector3(0.85f, 0.06f, 0.55f), screen).transform; top.localRotation = Quaternion.Euler(-20, 0, 0); st.lamp = Part(go, PrimitiveType.Cube, new Vector3(0, 0.98f, 0.26f), new Vector3(0.85f, 0.06f, 0.06f), lamp);
            }
            return st;
        }

        // En la pared más cercana, sin encimarse con otra consola.
        float best = float.MaxValue; RaycastHit wall = default; Vector3 from = nav + Vector3.up * 1.1f;
        for (int i = 0; i < 72; i++)
        {
            Vector3 dir = Quaternion.Euler(0, i * 5, 0) * Vector3.forward; if (!Physics.Raycast(from, dir, out RaycastHit h, 7, 1)) continue;
            Vector3 n = Facing(h, dir); if (Mathf.Abs(n.y) > 0.2f) continue;
            // Tiene que haber pared plana a los dos lados, no un borde de puerta.
            Vector3 side = Vector3.Cross(Vector3.up, n).normalized * 0.38f; bool flat = true;
            foreach (float k in new[] { -1f, 1f }) foreach (float up in new[] { -0.25f, 0.3f })
                if (!Physics.Raycast(h.point + n * 0.4f + side * k + Vector3.up * up, -n, out RaycastHit e, 0.6f, 1) || Mathf.Abs(e.distance - 0.4f) > 0.08f) flat = false;
            float cost = h.distance + (flat ? 0 : 3) + (made.Any(m => Vector3.Distance(m.transform.position, h.point) < 1.3f) ? 6 : 0);
            Vector3 front = h.point + n * 0.8f; front.y = 0; if (SkeldMap.RoomAt(front) != d.room) cost += 8; if (!Reach(front, 1.4f, out _)) cost += 8;
            if (cost < best) { best = cost; wall = h; wall.normal = n; }
        }
        if (best == float.MaxValue) throw new System.Exception($"{d.room}/{d.mini}: no hay pared cerca");
        Vector3 nn = wall.normal; nn.y = 0; nn.Normalize(); go.transform.SetPositionAndRotation(new Vector3(wall.point.x, 1.1f, wall.point.z) + nn * 0.04f, Quaternion.LookRotation(nn));
        Vector3 near = wall.point + nn * 0.8f; near.y = 0; if (Reach(near, 1.6f, out Vector3 s)) st.stand = s;
        Part(go, PrimitiveType.Cube, Vector3.zero, new Vector3(0.8f, 0.6f, 0.08f), box); Part(go, PrimitiveType.Cube, new Vector3(0, -0.02f, 0.035f), new Vector3(0.68f, 0.42f, 0.04f), screen); st.lamp = Part(go, PrimitiveType.Cube, new Vector3(0, 0.35f, 0.03f), new Vector3(0.8f, 0.07f, 0.09f), lamp);
        var c = new GameObject("Texto", typeof(Canvas)); c.transform.SetParent(go.transform, false); c.transform.localPosition = new Vector3(0, -0.02f, 0.06f); c.transform.localRotation = Quaternion.Euler(0, 180, 0); c.transform.localScale = Vector3.one * 0.002f;
        c.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; ((RectTransform)c.transform).sizeDelta = new Vector2(330, 200); var t = new GameObject("Nombre").AddComponent<Text>(); t.transform.SetParent(c.transform, false); t.rectTransform.sizeDelta = new Vector2(330, 200);
        t.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fuentes/LiberationSans.ttf"); t.fontSize = 46; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(0.6f, 0.95f, 1); t.text = Label(d); return st;
    }

    /// Punto más cercano al que se llega caminando desde la cafetería (no encima de un mueble ni detrás de una pared).
    static bool Reach(Vector3 at, float range, out Vector3 found)
    {
        NavMesh.SamplePosition(SkeldMap.MeetingSpawn(0, 10), out NavMeshHit start, 3, NavMesh.AllAreas); var path = new NavMeshPath(); found = at; float best = float.MaxValue;
        for (float r = 0; r <= range; r += 0.35f) for (int i = 0; i < (r == 0 ? 1 : 16); i++)
        {
            if (!NavMesh.SamplePosition(at + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * r, out NavMeshHit h, 0.5f, NavMesh.AllAreas)) continue;
            Vector3 d = h.position - at; d.y = 0; if (d.magnitude >= best || d.magnitude > range) continue;
            if (NavMesh.CalculatePath(start.position, h.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { best = d.magnitude; found = h.position; }
        }
        return best < float.MaxValue;
    }

    static Vector3 Facing(RaycastHit h, Vector3 dir) => Vector3.Dot(h.normal, dir) > 0 ? -h.normal : h.normal;

    static string Label(StationDef d) => d.mini switch
    {
        Mini.Wiring => "CABLES", Mini.SwipeCard => "TARJETA", Mini.Download => "DESCARGA", Mini.Upload => "SUBIR DATOS", Mini.Garbage => d.room == "Oxígeno" ? "CONDUCTO" : "BASURA", Mini.DivertPower => "DESVIAR ENERGÍA", Mini.AcceptPower => "ENERGÍA",
        Mini.Calibrate => "CALIBRAR", Mini.Align => "ALINEAR", Mini.FuelFill => "GASOLINA", Mini.FuelEngine => "TANQUE", Mini.Sample => "MUESTRAS", Mini.Chart => "RUMBO", Mini.Steering => "DIRECCIÓN", Mini.Filter => "FILTRO O2", Mini.Manifolds => "COLECTORES",
        Mini.Shields => "ESCUDOS", Mini.FixLights => "LUCES", Mini.FixReactor => "MANO", Mini.FixOxygen => "CÓDIGO O2", Mini.FixComms => "RADIO", Mini.Cameras => "CÁMARAS", _ => "",
    };

    // ------------------------------------------------------------ sala de espera y cuerpo
    static void Lobby()
    {
        GameObject r = NaveBuilder.Build(SkeldMap.LobbyOrigin); r.name = "Nave de la sala"; var world = new GameObject("Sala de espera"); world.transform.position = SkeldMap.LobbyOrigin; r.transform.SetParent(world.transform, true); world.AddComponent<LobbyShip>();
        // Suelo liso, rampa en los escalones y paredes invisibles para que nadie se salga por las ventanas.
        void Solid(float x, float y, float z, float w, float h, float l, float tilt = 0) { var g = new GameObject("Tope") { isStatic = true }; g.transform.SetParent(world.transform, false); g.transform.localPosition = new Vector3(x, y, z); g.transform.localRotation = Quaternion.Euler(tilt, 0, 0); g.AddComponent<BoxCollider>().size = new Vector3(w, h, l); }
        Solid(0, -0.25f, 0, 14, 0.5f, 14); Solid(0, 0.19f, -3.6f, 12, 0.5f, 6.8f); float tilt = Mathf.Atan2(0.44f, 0.75f) * Mathf.Rad2Deg; Solid(0, 0.22f - 0.1f * Mathf.Cos(tilt * Mathf.Deg2Rad), 0.175f - 0.1f * Mathf.Sin(tilt * Mathf.Deg2Rad), 12, 0.2f, 0.87f, tilt);
        Solid(5.75f, 2.5f, 0, 0.4f, 6, 14); Solid(-5.75f, 2.5f, 0, 0.4f, 6, 14); Solid(0, 2.5f, 5.75f, 14, 6, 0.4f); Solid(0, 2.5f, -5.4f, 14, 6, 0.4f); Solid(0, 6.4f, 0, 14, 0.3f, 14);
        Material glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Mapas/Nave/Materiales/vidro_nave.mat"); glass.SetColor("_BaseColor", new Color(0.45f, 0.7f, 1, 0.07f)); EditorUtility.SetDirty(glass); Part(world, PrimitiveType.Cube, new Vector3(0, 2.3f, 6.05f), new Vector3(7.6f, 4.4f, 0.03f), glass); Part(world, PrimitiveType.Cube, new Vector3(0, 6.15f, 0.4f), new Vector3(9.6f, 0.03f, 8.6f), glass);
        foreach (var (p, c, i, range) in new[] { (new Vector3(0, 4.4f, 2.8f), new Color(0.85f, 0.95f, 1), 26f, 13f), (new Vector3(-2.8f, 4f, -2.2f), new Color(0.9f, 0.96f, 1), 20f, 11f), (new Vector3(2.8f, 4f, -2.2f), new Color(0.9f, 0.96f, 1), 20f, 11f), (new Vector3(0, 2.75f, -4.6f), new Color(1, 0.6f, 0.3f), 5f, 5f), (new Vector3(2.9f, 1.9f, -0.9f), new Color(0.6f, 1, 0.4f), 2f, 2.5f) })
        { var g = new GameObject("Luz"); g.transform.SetParent(world.transform, false); g.transform.localPosition = p; var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = i; l.range = range; }
    }

    static GameObject Corpse(GameObject crew)
    {
        var go = new GameObject("Cuerpo"); var t = crew.GetComponent<Tripulante>(); Mesh leg = t.leftLeg.GetComponent<MeshFilter>().sharedMesh; Material skin = t.leftLeg.GetComponent<Renderer>().sharedMaterial, bone = Lit("Hueso", new Color(0.93f, 0.91f, 0.82f)), cut = Lit("Corte", new Color(0.55f, 0.1f, 0.12f));
        Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.84f, 0.24f, 0.72f), skin); Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.545f, 0), new Vector3(0.76f, 0.01f, 0.64f), cut); Part(go, PrimitiveType.Cylinder, new Vector3(0, 0.7f, 0), new Vector3(0.12f, 0.16f, 0.12f), bone);
        Part(go, PrimitiveType.Sphere, new Vector3(-0.07f, 0.88f, 0), Vector3.one * 0.19f, bone); Part(go, PrimitiveType.Sphere, new Vector3(0.07f, 0.88f, 0), Vector3.one * 0.19f, bone);
        foreach (float x in new[] { -0.23f, 0.23f }) { var l = new GameObject("Pierna", typeof(MeshFilter), typeof(MeshRenderer)); l.transform.SetParent(go.transform, false); l.GetComponent<MeshFilter>().sharedMesh = leg; l.GetComponent<MeshRenderer>().sharedMaterial = skin; l.transform.localPosition = new Vector3(x, 0.22f, 0.3f); l.transform.localRotation = Quaternion.Euler(-90, 0, 0); }
        GameObject p = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/Cuerpo.prefab"); Object.DestroyImmediate(go); return p;
    }

    static Renderer Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 size, Material m, bool solid = false)
    {
        GameObject g = GameObject.CreatePrimitive(type); if (!solid) Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(parent.transform, false); g.transform.localPosition = pos; g.transform.localScale = size; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; return r;
    }
    static Material Asset(string name, string shader)
    {
        string path = $"{Folder}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); } return m;
    }
    static Material Lit(string name, Color c) { Material m = Asset(name, "Universal Render Pipeline/Simple Lit"); m.SetColor("_BaseColor", c); return m; }
    static Material Unlit(string name) => Asset(name, "Universal Render Pipeline/Unlit");
    static Material Transparent(string name)
    {
        Material m = Asset(name, "Universal Render Pipeline/Unlit"); m.SetFloat("_Surface", 1); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetColor("_BaseColor", new Color(1, 1, 1, 0.35f)); return m;
    }
}
