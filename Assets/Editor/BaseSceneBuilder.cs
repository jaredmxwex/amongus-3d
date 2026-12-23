using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Menú Impostor3D > Crear escena base.
/// Arma una nave sencilla con 5 salas, 4 tareas, jugador y cámara.
public static class BaseSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Nave.unity";
    const string MaterialFolder = "Assets/Materiales";

    const float WallHeight = 3f;
    const float WallThickness = 0.3f;
    const float DoorWidth = 4f;

    static Material floorMat, wallMat, propMat, suitMat, visorMat, lightMat;

    [MenuItem("Impostor3D/Crear escena base")]
    static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Crear escena base",
                "Ya existe la escena Nave. Si sigues, se reemplaza y pierdes sus cambios.",
                "Reemplazar", "Cancelar")) return;
        Build();
    }

    public static void Build()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/Prefabs");
        Directory.CreateDirectory(MaterialFolder);
        AssetDatabase.Refresh();

        floorMat = Mat("Piso", new Color(0.32f, 0.36f, 0.42f));
        wallMat = Mat("Pared", new Color(0.62f, 0.68f, 0.75f));
        propMat = Mat("Mueble", new Color(0.2f, 0.45f, 0.6f));
        suitMat = Mat("Traje", new Color(0.95f, 0.45f, 0.15f));
        visorMat = Mat("Visor", new Color(0.1f, 0.15f, 0.25f));
        lightMat = Mat("Indicador", Color.white);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sun = new GameObject("Luz").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(55, -35, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.55f);

        BuildMap();
        GameObject player = BuildPlayer();

        var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.09f);
        camObject.AddComponent<AudioListener>();
        camObject.AddComponent<ThirdPersonCamera>().target = player.transform;
        camObject.transform.SetPositionAndRotation(
            player.transform.position + new Vector3(0, 4.5f, -5.2f), Quaternion.Euler(30, 0, 0));

        // Las tareas van aparte del mapa, para conservarlas al cambiarlo.
        var game = new GameObject("Juego");
        game.AddComponent<GameManager>().player = player.transform;
        Task(game.transform, "Reparar motor", new Vector3(0, 0, 23.5f));
        Task(game.transform, "Subir datos", new Vector3(23.5f, 0, 0));
        Task(game.transform, "Revisar oxígeno", new Vector3(0, 0, -23.5f));
        Task(game.transform, "Arreglar cables", new Vector3(-23.5f, 0, 0));

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[Impostor3D] Escena base creada en " + ScenePath);
    }

    static void BuildMap()
    {
        Transform map = new GameObject("Mapa").transform;

        Room(map, "Comedor", Vector3.zero, 14, true, true, true, true);
        Room(map, "Motores", new Vector3(0, 0, 20), 10, false, true, false, false);
        Room(map, "Laboratorio", new Vector3(20, 0, 0), 10, false, false, false, true);
        Room(map, "Soporte vital", new Vector3(0, 0, -20), 10, true, false, false, false);
        Room(map, "Electricidad", new Vector3(-20, 0, 0), 10, false, false, true, false);

        Corridor(map, new Vector3(0, 0, 11), 0);
        Corridor(map, new Vector3(0, 0, -11), 0);
        Corridor(map, new Vector3(11, 0, 0), 90);
        Corridor(map, new Vector3(-11, 0, 0), 90);

        Transform props = new GameObject("Muebles").transform;
        props.SetParent(map);
        foreach (var p in new[] { new Vector3(-4, 0, 4), new Vector3(4, 0, 4), new Vector3(-4, 0, -4), new Vector3(4, 0, -4) })
            Box(props, "Mesa", p + Vector3.up * 0.4f, new Vector3(2, 0.8f, 2), propMat);
        Box(props, "Motor", new Vector3(-3.2f, 1, 22), new Vector3(2, 2, 4), propMat);
        Box(props, "Motor", new Vector3(3.2f, 1, 22), new Vector3(2, 2, 4), propMat);
        Box(props, "Camilla", new Vector3(22, 0.4f, 3.2f), new Vector3(3, 0.8f, 1.4f), propMat);
        Box(props, "Tanque", new Vector3(3.2f, 1, -22), new Vector3(1.6f, 2, 1.6f), propMat);
        Box(props, "Armario", new Vector3(-22, 1, 3.6f), new Vector3(3, 2, 1), propMat);
    }

    static void Room(Transform map, string name, Vector3 center, float size, bool north, bool south, bool east, bool west)
    {
        Transform room = new GameObject(name).transform;
        room.SetParent(map);
        room.position = center;
        Box(room, "Piso", Vector3.down * 0.1f, new Vector3(size, 0.2f, size), floorMat);
        Wall(room, size, 0, north);
        Wall(room, size, 180, south);
        Wall(room, size, 90, east);
        Wall(room, size, 270, west);
    }

    static void Wall(Transform room, float size, float angle, bool door)
    {
        Transform side = new GameObject("Lado").transform;
        side.SetParent(room, false);
        side.localRotation = Quaternion.Euler(0, angle, 0);
        float z = size / 2 - WallThickness / 2;
        if (!door)
        {
            Box(side, "Pared", new Vector3(0, WallHeight / 2, z), new Vector3(size, WallHeight, WallThickness), wallMat);
            return;
        }
        float part = (size - DoorWidth) / 2;
        float x = (DoorWidth + part) / 2;
        Box(side, "Pared", new Vector3(-x, WallHeight / 2, z), new Vector3(part, WallHeight, WallThickness), wallMat);
        Box(side, "Pared", new Vector3(x, WallHeight / 2, z), new Vector3(part, WallHeight, WallThickness), wallMat);
    }

    static void Corridor(Transform map, Vector3 center, float angle)
    {
        const float length = 8f;
        Transform hall = new GameObject("Pasillo").transform;
        hall.SetParent(map);
        hall.SetPositionAndRotation(center, Quaternion.Euler(0, angle, 0));
        Box(hall, "Piso", Vector3.down * 0.1f, new Vector3(DoorWidth, 0.2f, length), floorMat);
        float x = (DoorWidth + WallThickness) / 2;
        Box(hall, "Pared", new Vector3(-x, WallHeight / 2, 0), new Vector3(WallThickness, WallHeight, length), wallMat);
        Box(hall, "Pared", new Vector3(x, WallHeight / 2, 0), new Vector3(WallThickness, WallHeight, length), wallMat);
    }

    static GameObject BuildPlayer()
    {
        // Si ya hay un jugador guardado, se usa ese para no perder su personaje.
        var saved = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Jugador.prefab");
        if (saved != null)
        {
            var existing = (GameObject)PrefabUtility.InstantiatePrefab(saved);
            existing.transform.position = new Vector3(0, 0.1f, 0);
            return existing;
        }

        var player = new GameObject("Jugador") { layer = 2 }; // Ignore Raycast
        player.transform.position = new Vector3(0, 0.1f, 0);
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.7f;
        controller.radius = 0.4f;
        controller.center = new Vector3(0, 0.9f, 0);
        player.AddComponent<PlayerController>();

        // Todo lo visible cuelga de "Visual": es lo que se cambia al importar un personaje.
        Transform visual = new GameObject("Visual").transform;
        visual.SetParent(player.transform, false);
        Part(visual, PrimitiveType.Capsule, "Cuerpo", new Vector3(0, 0.75f, 0), new Vector3(0.7f, 0.5f, 0.6f), suitMat);
        Part(visual, PrimitiveType.Sphere, "Casco", new Vector3(0, 1.4f, 0), new Vector3(0.65f, 0.6f, 0.65f), suitMat);
        Part(visual, PrimitiveType.Sphere, "Visor", new Vector3(0, 1.42f, 0.16f), new Vector3(0.5f, 0.36f, 0.42f), visorMat);
        Part(visual, PrimitiveType.Cylinder, "Antena", new Vector3(0.18f, 1.78f, 0), new Vector3(0.04f, 0.14f, 0.04f), visorMat);
        Part(visual, PrimitiveType.Capsule, "Pierna izq", new Vector3(-0.17f, 0.28f, 0), new Vector3(0.26f, 0.28f, 0.28f), visorMat);
        Part(visual, PrimitiveType.Capsule, "Pierna der", new Vector3(0.17f, 0.28f, 0), new Vector3(0.26f, 0.28f, 0.28f), visorMat);

        // Devuelve el jugador de la escena, no el archivo prefab que retorna Unity.
        PrefabUtility.SaveAsPrefabAssetAndConnect(
            player, "Assets/Prefabs/Jugador.prefab", InteractionMode.AutomatedAction);
        return player;
    }

    static void Task(Transform parent, string name, Vector3 position)
    {
        var station = new GameObject("Tarea - " + name);
        station.transform.SetParent(parent);
        station.transform.position = position;
        Box(station.transform, "Consola", new Vector3(0, 0.5f, 0), new Vector3(1, 1, 0.8f), propMat);
        GameObject lamp = Part(station.transform, PrimitiveType.Sphere, "Indicador",
            new Vector3(0, 1.25f, 0), Vector3.one * 0.35f, lightMat);
        var task = station.AddComponent<TaskStation>();
        task.taskName = name;
        task.indicator = lamp.GetComponent<Renderer>();
    }

    static void Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        Place(GameObject.CreatePrimitive(PrimitiveType.Cube), parent, name, position, scale, material);
    }

    /// Pieza decorativa, sin colisión.
    static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(part.GetComponent<Collider>());
        Place(part, parent, name, position, scale, material);
        return part;
    }

    static void Place(GameObject go, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static Material Mat(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
