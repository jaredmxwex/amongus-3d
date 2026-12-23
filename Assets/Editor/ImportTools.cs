using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Menú Impostor3D: usar modelos importados como mapa o personaje.
public static class ImportTools
{
    const float CharacterHeight = 1.7f;

    [MenuItem("Impostor3D/Usar modelo seleccionado como mapa", true)]
    [MenuItem("Impostor3D/Usar modelo seleccionado como personaje", true)]
    static bool ModelSelected() =>
        Selection.activeObject is GameObject go && EditorUtility.IsPersistent(go);

    [MenuItem("Impostor3D/Usar modelo seleccionado como mapa")]
    static void UseAsMap() => SetMap((GameObject)Selection.activeObject);

    [MenuItem("Impostor3D/Usar modelo seleccionado como personaje")]
    static void UseAsCharacter() => SetCharacter((GameObject)Selection.activeObject);

    public static GameObject SetMap(GameObject model)
    {
        // El mapa anterior no se borra: queda desactivado en la escena.
        GameObject old = GameObject.Find("/Mapa");
        if (old != null)
        {
            Undo.RecordObject(old, "Cambiar mapa");
            Undo.RegisterCompleteObjectUndo(old, "Cambiar mapa");
            old.name = "Mapa (anterior)";
            old.SetActive(false);
        }

        var root = new GameObject("Mapa");
        Undo.RegisterCreatedObjectUndo(root, "Cambiar mapa");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);

        // Centra el modelo y apoya su parte más baja en el suelo.
        Bounds bounds = GetBounds(instance);
        instance.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        int added = 0;
        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
            filter.gameObject.AddComponent<MeshCollider>();
            added++;
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Impostor3D] Mapa listo: {bounds.size.x:0.#} x {bounds.size.z:0.#} m, {added} colisiones nuevas. " +
                  "Si el tamaño no cuadra, cambia la escala de 'Mapa'. Luego mueve 'Jugador' y las tareas de 'Juego' a su sitio.");
        return root;
    }

    public static GameObject SetCharacter(GameObject model)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            Debug.LogError("[Impostor3D] No hay un Jugador en la escena. Abre Assets/Scenes/Nave.");
            return null;
        }

        Transform old = player.transform.Find("Visual");
        if (old != null)
        {
            Undo.RegisterCompleteObjectUndo(old.gameObject, "Cambiar personaje");
            old.name = "Visual (anterior)";
            old.gameObject.SetActive(false);
        }

        var visual = new GameObject("Visual");
        Undo.RegisterCreatedObjectUndo(visual, "Cambiar personaje");
        visual.transform.SetParent(player.transform, false);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, visual.transform);

        // Ajusta la altura y pone los pies en el suelo.
        Bounds bounds = GetBounds(instance);
        if (bounds.size.y > 0.0001f) instance.transform.localScale *= CharacterHeight / bounds.size.y;
        bounds = GetBounds(instance);
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        instance.transform.position += player.transform.position - feet;

        foreach (Collider c in instance.GetComponentsInChildren<Collider>()) c.enabled = false;

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Selection.activeGameObject = visual;
        Debug.Log("[Impostor3D] Personaje cambiado. Si camina de espaldas, gira 'Visual' 180 grados en Y.");
        return visual;
    }

    [MenuItem("Impostor3D/Arreglar materiales rosados")]
    static void FixPinkMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.shader == null || !m.shader.name.StartsWith("Standard")) continue;

            Texture albedo = m.GetTexture("_MainTex");
            Vector2 tiling = m.GetTextureScale("_MainTex");
            Vector2 offset = m.GetTextureOffset("_MainTex");
            Texture normal = m.GetTexture("_BumpMap");
            Color color = m.GetColor("_Color");

            Undo.RecordObject(m, "Arreglar materiales");
            m.shader = lit;
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureOffset("_BaseMap", offset);
            m.SetColor("_BaseColor", color);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Impostor3D] {count} materiales convertidos a URP.");
    }

    static Bounds GetBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }
}
