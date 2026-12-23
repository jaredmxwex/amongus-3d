using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Nave de la sala de espera: usa el modelo de Assets/Mapas/Nave y le pone sus materiales.
public static class NaveBuilder
{
    const string Dir = "Assets/Mapas/Nave/"; public const float Scale = 1.4f;
    static readonly Dictionary<string, string> Maps = new Dictionary<string, string> {
        ["asa_nave"] = "nave_asa_asa_nave", ["Barras"] = "Barra_Barras", ["Cadeiras"] = "Cadeira_Cadeiras", ["Caixas"] = "Caixote_Caixas", ["Chao"] = "chao_Chao", ["corpo_nave"] = "nave_corpo_nave", ["Corpo_turbina"] = "nave_corpoturbina_Corpo_turbina",
        ["note_corpo"] = "Notebook_note_corpo", ["note_tela"] = "Notebook_note_tela", ["Parede"] = "parede_Parede", ["partes_turbina"] = "nave_parteturbina_partes_turbina", ["navetras"] = "navetras", ["Portao"] = "Portao_Portao", ["Portao_Detalhes"] = "Portao_Portao_Detalhes", ["surport_turbina"] = "conexaoturbina_surport_turbina",
    };
    static readonly Dictionary<string, Color> Plain = new Dictionary<string, Color> {
        ["Cintos"] = new Color(0.62f, 0.62f, 0.64f), ["Suporte_cadeiras"] = new Color(0.36f, 0.38f, 0.42f), ["Turbinas_cano"] = new Color(0.3f, 0.31f, 0.34f), ["note_teclas"] = new Color(0.12f, 0.12f, 0.14f), ["note_corpo"] = new Color(0.46f, 0.48f, 0.52f),
    };
    static readonly HashSet<string> Solid = new HashSet<string> { "Parede", "Portao", "Caixas", "corpo_nave", "Suporte_cadeiras", "Cadeiras" };

    public static GameObject Build(Vector3 at)
    {
        Night("parede_Parede"); Night("nave_corpo_nave");
        foreach (string f in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir + "Texturas" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f); bool n = f.Contains("_Normal"); if (ti.maxTextureSize == 1024 && n == (ti.textureType == TextureImporterType.NormalMap)) continue;
            ti.maxTextureSize = 1024; ti.textureType = n ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.SaveAndReimport();
        }
        var mi = (ModelImporter)AssetImporter.GetAtPath(Dir + "Nave.obj");
        if (!mi.isReadable || mi.importNormals != ModelImporterNormals.Import || mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { mi.isReadable = true; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.SaveAndReimport(); }
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Nave.obj")); root.name = "Nave"; root.transform.position = at; root.transform.localScale = Vector3.one * Scale;
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
        {
            string[] names = r.sharedMaterials.Select(m => m.name).ToArray(); r.sharedMaterials = names.Select(Mat).ToArray();
            r.gameObject.isStatic = true; if (names.Any(Solid.Contains)) r.gameObject.AddComponent<MeshCollider>(); if (names.Contains("FOGO") || names.Contains("vidro_nave")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return root;
    }

    /// Copia de una textura en azul noche: conserva el relieve y las manchas, sin el verde ni el óxido.
    static void Night(string name)
    {
        string to = Dir + "Texturas/" + name + "_Noche.png"; if (System.IO.File.Exists(to)) return; var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes(Dir + "Texturas/" + name + "_BaseColor.png")); Color32[] p = t.GetPixels32(); Color a = new Color(0.03f, 0.045f, 0.11f), b = new Color(0.13f, 0.18f, 0.34f);
        double sum = 0; foreach (Color32 c in p) sum += c.r * 0.3 + c.g * 0.59 + c.b * 0.11; float mid = (float)(sum / p.Length);
        for (int i = 0; i < p.Length; i++) { float l = (p[i].r * 0.3f + p[i].g * 0.59f + p[i].b * 0.11f - mid) / 255f; p[i] = Color.Lerp(a, b, Mathf.Clamp01(0.42f + l * 1.3f)); }
        t.SetPixels32(p); System.IO.File.WriteAllBytes(to, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(to);
    }

    static Material Mat(string name)
    {
        string path = Dir + "Materiales/" + name + ".mat"; bool glow = name == "FOGO" || name == "lampada" || name == "note_tela", glass = name == "vidro_nave"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader sh = Shader.Find("Universal Render Pipeline/" + (glow || glass ? "Unlit" : "Simple Lit")); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } m.shader = sh;
        Color c = Plain.TryGetValue(name, out Color q) ? q : name == "FOGO" ? new Color(1, 0.55f, 0.12f) : name == "lampada" ? new Color(1, 0.72f, 0.4f) : Color.white;
        if (Maps.TryGetValue(name, out string t))
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Texturas/" + t + (name == "Parede" || name == "corpo_nave" ? "_Noche.png" : "_BaseColor.png"))); var n = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Texturas/" + t + "_Normal.png");
            if (n != null && !glow) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        }
        if (glass) { m.SetFloat("_Surface", 1); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_ZWrite", 0); m.SetFloat("_Cull", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; c = new Color(0.45f, 0.75f, 0.95f, 0.22f); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.2f); EditorUtility.SetDirty(m); return m;
    }
}
